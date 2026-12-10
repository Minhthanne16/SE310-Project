using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Infrastructure.Repositories.Topics;

public class TopicRepository(ApplicationDbContext context) : ITopicRepository
{
    private const int MaxNumberAttempts = 3;

    public async Task<IReadOnlyList<PublicTopicSummary>> SearchCompletedAsync(string search, CancellationToken cancellationToken = default)
    {
        var query = from topic in context.ThesisTopics.AsNoTracking()
                    join round in context.ThesisRounds.AsNoTracking() on topic.RoundId equals round.Id
                    where topic.Status == TopicStatus.Completed
                    select new { topic.Id, topic.Title, topic.Field, round.PeriodLabel };
        if (search.Length > 0)
        {
            var term = search.ToLowerInvariant();
            query = query.Where(item => item.Title.ToLower().Contains(term) || item.Field.ToLower().Contains(term));
        }
        return await query.OrderByDescending(item => item.PeriodLabel).ThenBy(item => item.Title)
            .Select(item => new PublicTopicSummary(item.Id, item.Title, item.Field, item.PeriodLabel))
            .Take(100).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ThesisTopic>> ListByRoundAsync(Guid roundId, Guid? supervisorId = null, CancellationToken cancellationToken = default)
    {
        var query = context.ThesisTopics.AsNoTracking().Include(t => t.Supervisor).Include(t => t.Reviewer).Where(t => t.RoundId == roundId);
        if (supervisorId is { } id) query = query.Where(t => t.SupervisorId == id);
        return await query.OrderBy(t => t.Number).ToListAsync(cancellationToken);
    }

    public Task ReloadAsync(ThesisTopic topic, CancellationToken cancellationToken = default) =>
        context.Entry(topic).ReloadAsync(cancellationToken);

    public Task<ThesisTopic?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.ThesisTopics.Include(t => t.Supervisor).Include(t => t.Reviewer).Include(t => t.History).AsSplitQuery()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ThesisTopic>> ListByGroupAsync(Guid groupId, CancellationToken cancellationToken = default) =>
        await context.ThesisTopics.AsNoTracking().Include(t => t.Supervisor).Include(t => t.Reviewer).Include(t => t.History).AsSplitQuery()
            .Where(t => t.GroupId == groupId && t.Source == TopicSource.StudentProposal)
            .OrderByDescending(t => t.CreatedAt).ToListAsync(cancellationToken);

    public async Task AddAsync(ThesisTopic topic, CancellationToken cancellationToken = default)
    {
        // Số thứ tự = lớn nhất trong đợt + 1; hai GV gửi cùng lúc có thể lấy trùng số nên dựa vào
        // chỉ mục duy nhất (RoundId, Number) và thử lại với số mới.
        for (var attempt = 1; ; attempt++)
        {
            topic.Number = (await context.ThesisTopics.Where(t => t.RoundId == topic.RoundId)
                .MaxAsync(t => (int?)t.Number, cancellationToken) ?? 0) + 1;
            context.ThesisTopics.Add(topic);
            try
            {
                await context.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateException) when (attempt < MaxNumberAttempts)
            {
                context.Entry(topic).State = EntityState.Detached;
                foreach (var entry in topic.History) context.Entry(entry).State = EntityState.Detached;
            }
        }
    }

    public Task SaveAsync(CancellationToken cancellationToken = default) => context.SaveChangesAsync(cancellationToken);

    public async Task DeleteAsync(ThesisTopic topic, CancellationToken cancellationToken = default)
    {
        context.ThesisTopics.Remove(topic);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> UpdatePendingProposalAsync(Guid topicId, Guid supervisorId, string title, string field,
        string description, string? requirements, DateTime now, TopicHistoryEntry history,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var updated = await context.ThesisTopics
            .Where(t => t.Id == topicId && t.Source == TopicSource.StudentProposal && t.Status == TopicStatus.PendingApproval)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.SupervisorId, supervisorId)
                .SetProperty(t => t.Title, title)
                .SetProperty(t => t.Field, field)
                .SetProperty(t => t.Description, description)
                .SetProperty(t => t.Requirements, requirements)
                .SetProperty(t => t.UpdatedAt, now), cancellationToken);
        if (updated == 0) return false;

        context.TopicHistoryEntries.Add(history);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> TransitionPendingProposalAsync(Guid topicId, Guid? expectedSupervisorId, TopicStatus nextStatus, DateTime now,
        TopicHistoryEntry history, CancellationToken cancellationToken = default, IReadOnlyCollection<Notification>? notifications = null)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var updated = await context.ThesisTopics
            .Where(t => t.Id == topicId && t.Source == TopicSource.StudentProposal && t.Status == TopicStatus.PendingApproval)
            .Where(t => expectedSupervisorId == null || t.SupervisorId == expectedSupervisorId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, nextStatus).SetProperty(t => t.UpdatedAt, now), cancellationToken);
        if (updated == 0) return false;

        context.TopicHistoryEntries.Add(history);
        if (notifications is not null) context.Notifications.AddRange(notifications);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<TopicReservation>> ListReservationsAsync(IReadOnlyCollection<Guid> topicIds,
        CancellationToken cancellationToken = default) =>
        topicIds.Count == 0 ? [] : await context.TopicReservations.AsNoTracking()
            .Where(r => topicIds.Contains(r.TopicId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TopicReservation>> ListStudentReservationsAsync(Guid roundId, IReadOnlyCollection<Guid> studentIds,
        CancellationToken cancellationToken = default) =>
        studentIds.Count == 0 ? [] : await context.TopicReservations.AsNoTracking()
            .Where(r => r.RoundId == roundId && studentIds.Contains(r.StudentId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TopicReservation>> ListPendingReservationsAsync(IReadOnlyCollection<Guid> roundIds,
        CancellationToken cancellationToken = default) =>
        roundIds.Count == 0 ? [] : await context.TopicReservations.AsNoTracking()
            .Where(r => roundIds.Contains(r.RoundId) && r.Status == ReservationStatus.Pending).ToListAsync(cancellationToken);

    public Task<TopicReservation?> GetReservationAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.TopicReservations.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task SaveReservationChangesAsync(IReadOnlyCollection<TopicReservation> added, IReadOnlyCollection<Guid> cancelIds,
        DateTime now, IReadOnlyCollection<TopicHistoryEntry> history, IReadOnlyCollection<Notification> notifications,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (cancelIds.Count > 0)
            await context.TopicReservations
                .Where(r => cancelIds.Contains(r.Id) && r.Status == ReservationStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Cancelled)
                    .SetProperty(r => r.RespondedAt, now), cancellationToken);
        context.TopicReservations.AddRange(added);
        context.TopicHistoryEntries.AddRange(history);
        context.Notifications.AddRange(notifications);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<bool> CloseReservationAsync(Guid id, ReservationStatus status, DateTime now,
        IReadOnlyCollection<TopicHistoryEntry> history, IReadOnlyCollection<Notification> notifications,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var updated = await context.TopicReservations
            .Where(r => r.Id == id && r.Status == ReservationStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, status).SetProperty(r => r.RespondedAt, now), cancellationToken);
        if (updated == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }
        context.TopicHistoryEntries.AddRange(history);
        context.Notifications.AddRange(notifications);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyDictionary<Guid, DateTime>> GetSeenAsync(Guid userId, IReadOnlyCollection<Guid> topicIds,
        CancellationToken cancellationToken = default) =>
        topicIds.Count == 0
            ? new Dictionary<Guid, DateTime>()
            : await context.TopicSeenMarkers.AsNoTracking()
                .Where(m => m.UserId == userId && topicIds.Contains(m.TopicId))
                .ToDictionaryAsync(m => m.TopicId, m => DateTime.SpecifyKind(m.SeenAt, DateTimeKind.Utc), cancellationToken);

    public async Task MarkSeenAsync(Guid topicId, Guid userId, DateTime now, CancellationToken cancellationToken = default)
    {
        // Cập nhật có điều kiện trước (đơn điệu); chưa có dòng thì thêm, thua tranh chấp khóa chính thì cập nhật lại.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var updated = await context.TopicSeenMarkers
                .Where(m => m.TopicId == topicId && m.UserId == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.SeenAt, m => m.SeenAt < now ? now : m.SeenAt), cancellationToken);
            if (updated > 0) return;
            context.TopicSeenMarkers.Add(new TopicSeenMarker { TopicId = topicId, UserId = userId, SeenAt = now });
            try
            {
                await context.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateException)
            {
                context.ChangeTracker.Clear();
            }
        }
    }

    public async Task<IReadOnlyList<TopicHistoryEntry>> ListHistoryAsync(IReadOnlyCollection<Guid> topicIds, string? category = null,
        IReadOnlyCollection<string>? actions = null, DateTime? since = null, CancellationToken cancellationToken = default)
    {
        if (topicIds.Count == 0) return [];
        var query = context.TopicHistoryEntries.AsNoTracking().Where(h => topicIds.Contains(h.TopicId));
        if (category is not null) query = query.Where(h => h.Category == category);
        if (actions is not null) query = query.Where(h => actions.Contains(h.Action));
        if (since is { } from) query = query.Where(h => h.CreatedAt >= from);
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0) return new Dictionary<Guid, string>();
        return await context.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);
    }

    public Task<DefenseSlot?> GetActiveDefenseAsync(Guid topicId, CancellationToken cancellationToken = default) =>
        context.DefenseSlots.AsNoTracking()
            .Include(s => s.Council).ThenInclude(c => c!.Chair)
            .Include(s => s.Council).ThenInclude(c => c!.Secretary)
            .FirstOrDefaultAsync(s => s.TopicId == topicId && s.Status == DefenseSlotStatus.Active, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetActiveCouncilNamesAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default) =>
        await context.DefenseSlots.AsNoTracking()
            .Where(s => topicIds.Contains(s.TopicId) && s.Status == DefenseSlotStatus.Active)
            .Select(s => new { s.TopicId, s.Council!.Name })
            .ToDictionaryAsync(s => s.TopicId, s => s.Name, cancellationToken);

    public async Task<IReadOnlyList<DefenseCouncilLog>> ListDefenseCorrectionsAsync(Guid councilId, CancellationToken cancellationToken = default) =>
        await context.DefenseCouncilLogs.AsNoTracking()
            .Where(l => l.CouncilId == councilId && l.Action == DefenseCouncilActions.Correction)
            .OrderBy(l => l.CreatedAt).ToListAsync(cancellationToken);
}
