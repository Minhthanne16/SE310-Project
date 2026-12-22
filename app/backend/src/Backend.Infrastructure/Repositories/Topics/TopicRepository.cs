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
        context.ThesisTopics.Include(t => t.Supervisor).Include(t => t.Reviewer).Include(t => t.History)
            .Include(t => t.Invitations).ThenInclude(i => i.Lecturer).AsSplitQuery()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ThesisTopic>> ListByGroupAsync(Guid groupId, CancellationToken cancellationToken = default) =>
        await context.ThesisTopics.AsNoTracking().Include(t => t.Supervisor).Include(t => t.Reviewer).Include(t => t.History)
            .Include(t => t.Invitations).ThenInclude(i => i.Lecturer).AsSplitQuery()
            .Where(t => t.GroupId == groupId && t.Source == TopicSource.StudentProposal)
            .OrderByDescending(t => t.CreatedAt).ToListAsync(cancellationToken);

    // Khóa dòng đợt (PostgreSQL) rồi đọc lại: thêm/sửa/xóa đề tài và công bố chạy lần lượt (PDR-048, B01).
    // Ngày đọc sau khi có khóa: request chờ khóa qua nửa đêm không được vượt hạn GV gửi.
    private async Task<bool> RoundOpenForEditsAsync(Guid roundId, Func<DateOnly> today, CancellationToken cancellationToken)
    {
        if (context.Database.IsNpgsql())
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ThesisRounds\" WHERE \"Id\" = {roundId} FOR UPDATE", cancellationToken);
        var date = today();
        return await context.ThesisRounds.AsNoTracking()
            .AnyAsync(r => r.Id == roundId && r.Status == RoundStatus.Running && r.TopicsPublishedAt == null
                && !context.RoundMilestones.Any(m => m.RoundId == roundId && m.Key == MilestoneKey.TopicSubmission && m.EndDate < date),
                cancellationToken);
    }

    // Khóa dòng đề tài (PostgreSQL) để các thay đổi giữ chỗ cùng đề tài chạy lần lượt (PDR-069, B04).
    private async Task LockTopicAsync(Guid topicId, CancellationToken cancellationToken)
    {
        if (context.Database.IsNpgsql())
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ThesisTopics\" WHERE \"Id\" = {topicId} FOR UPDATE", cancellationToken);
    }

    public async Task<bool> AddAsync(ThesisTopic topic, Func<DateOnly> today, Func<Task<bool>> andThen,
        CancellationToken cancellationToken = default)
    {
        // Số thứ tự = lớn nhất trong đợt + 1; hai GV gửi cùng lúc có thể lấy trùng số nên dựa vào
        // chỉ mục duy nhất (RoundId, Number) và thử lại với số mới.
        for (var attempt = 1; ; attempt++)
        {
            // Hủy transaction (không commit) khi đợt đã đổi trạng thái; mỗi lần thử một transaction vì lỗi trùng số làm hỏng transaction cũ.
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            if (!await RoundOpenForEditsAsync(topic.RoundId, today, cancellationToken)) return false;
            topic.Number = (await context.ThesisTopics.Where(t => t.RoundId == topic.RoundId)
                .MaxAsync(t => (int?)t.Number, cancellationToken) ?? 0) + 1;
            context.ThesisTopics.Add(topic);
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException) when (attempt < MaxNumberAttempts)
            {
                context.Entry(topic).State = EntityState.Detached;
                foreach (var entry in topic.History) context.Entry(entry).State = EntityState.Detached;
                continue;
            }
            if (!await andThen()) return false;
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
    }

    public Task SaveAsync(CancellationToken cancellationToken = default) => context.SaveChangesAsync(cancellationToken);

    public async Task<bool> SaveUnpublishedAsync(Guid roundId, Func<DateOnly> today, Func<Task<bool>> andThen,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await RoundOpenForEditsAsync(roundId, today, cancellationToken)) return false;
        await context.SaveChangesAsync(cancellationToken);
        if (!await andThen()) return false;
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(ThesisTopic topic, Func<DateOnly> today, IReadOnlyCollection<Notification> notifications,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await RoundOpenForEditsAsync(topic.RoundId, today, cancellationToken)) return false;
        await context.TopicReservations.Where(r => r.TopicId == topic.Id && r.Status == ReservationStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Cancelled), cancellationToken);
        context.Notifications.AddRange(notifications);
        context.ThesisTopics.Remove(topic);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private IQueryable<ThesisTopic> PendingProposal(Guid topicId, DateOnly? today) =>
        context.ThesisTopics.Where(t => t.Id == topicId && t.Source == TopicSource.StudentProposal && t.Status == TopicStatus.PendingApproval
            && (today == null || !context.RoundMilestones.Any(m => m.RoundId == t.RoundId
                && m.Key == MilestoneKey.TopicRegistration && m.EndDate < today)));

    public async Task<bool> UpdatePendingProposalAsync(Guid topicId, IReadOnlyList<Guid> lecturerIds, string title, string field,
        string description, string? requirements, DateTime now, TopicHistoryEntry history,
        Func<DateOnly> registrationToday, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockTopicAsync(topicId, cancellationToken);
        var updated = await PendingProposal(topicId, registrationToday())
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.SupervisorId, lecturerIds[0])
                .SetProperty(t => t.Title, title)
                .SetProperty(t => t.Field, field)
                .SetProperty(t => t.Description, description)
                .SetProperty(t => t.Requirements, requirements)
                .SetProperty(t => t.UpdatedAt, now), cancellationToken);
        if (updated == 0) return false;

        await context.ProposalInvitations
            .Where(i => i.TopicId == topicId && i.Status == ProposalInvitationStatus.Pending && !lecturerIds.Contains(i.LecturerId))
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, ProposalInvitationStatus.Cancelled).SetProperty(i => i.RespondedAt, now), cancellationToken);
        var invited = await context.ProposalInvitations.Where(i => i.TopicId == topicId).Select(i => i.LecturerId).ToListAsync(cancellationToken);
        context.ProposalInvitations.AddRange(lecturerIds.Except(invited)
            .Select(id => new ProposalInvitation { TopicId = topicId, LecturerId = id, CreatedAt = now }));
        context.TopicHistoryEntries.Add(history);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> TransitionPendingProposalAsync(Guid topicId, Guid? lecturerId, TopicStatus nextStatus, DateTime now,
        TopicHistoryEntry history, CancellationToken cancellationToken = default, IReadOnlyCollection<Notification>? notifications = null,
        Func<DateOnly>? registrationToday = null, string? reason = null)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Khóa dòng trước rồi mới đọc ngày: request chờ khóa phải dùng thời điểm sau khi có khóa, không phải lúc bắt đầu chờ.
        await LockTopicAsync(topicId, cancellationToken);
        var pending = PendingProposal(topicId, registrationToday?.Invoke());
        if (!await pending.AnyAsync(cancellationToken)) return false;
        var invitations = context.ProposalInvitations.Where(i => i.TopicId == topicId && i.Status == ProposalInvitationStatus.Pending);
        if (lecturerId is { } lecturer)
        {
            var answer = nextStatus == TopicStatus.Registered ? ProposalInvitationStatus.Accepted : ProposalInvitationStatus.Rejected;
            if (await invitations.Where(i => i.LecturerId == lecturer).ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.Status, answer).SetProperty(i => i.Reason, reason).SetProperty(i => i.RespondedAt, now), cancellationToken) == 0)
                return false;
            // Còn GV khác đang cân nhắc thì đề xuất vẫn chờ.
            if (nextStatus == TopicStatus.Rejected && await invitations.AnyAsync(cancellationToken))
                nextStatus = TopicStatus.PendingApproval;
            else if (nextStatus == TopicStatus.Registered)
                await pending.ExecuteUpdateAsync(s => s.SetProperty(t => t.SupervisorId, lecturer), cancellationToken);
        }
        if (nextStatus != TopicStatus.PendingApproval)
            await invitations.ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, ProposalInvitationStatus.Cancelled)
                .SetProperty(i => i.RespondedAt, now), cancellationToken);
        await pending.ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, nextStatus).SetProperty(t => t.UpdatedAt, now), cancellationToken);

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

    public async Task<bool> SaveReservationChangesAsync(Guid topicId, int maxGroupSize, bool pendingExpired,
        IReadOnlyCollection<TopicReservation> added, IReadOnlyCollection<Guid> cancelIds,
        DateTime now, IReadOnlyCollection<TopicHistoryEntry> history, IReadOnlyCollection<Notification> notifications,
        CancellationToken cancellationToken = default)
    {
        // Dùng chung transaction của AddAsync/SaveUnpublishedAsync nếu có: lưu đề tài và lời mời cùng thành hoặc cùng bại.
        await using var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken) : null;
        if (added.Count > 0)
        {
            // Đọc lại sức chứa sau khi khóa đề tài: request thua thấy lời mời của request thắng (QA-09).
            await LockTopicAsync(topicId, cancellationToken);
            // Cùng lời mời gửi hai lần: request sau thấy lời mời đã lưu thì không chèn trùng; gửi lại là thành công.
            var invited = added.Select(a => a.StudentId).ToList();
            if (await context.TopicReservations.AnyAsync(r => r.TopicId == topicId && invited.Contains(r.StudentId)
                    && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed)
                    && !cancelIds.Contains(r.Id), cancellationToken))
                return false;
            var groupId = await context.ThesisTopics.AsNoTracking().Where(t => t.Id == topicId).Select(t => t.GroupId).SingleAsync(cancellationToken);
            var members = groupId is { } g ? await context.GroupMembers.CountAsync(m => m.GroupId == g, cancellationToken) : 0;
            var pending = pendingExpired ? 0 : await context.TopicReservations
                .CountAsync(r => r.TopicId == topicId && r.Status == ReservationStatus.Pending && !cancelIds.Contains(r.Id), cancellationToken);
            if (members + pending + added.Count > maxGroupSize) return false;
        }
        if (cancelIds.Count > 0)
            await context.TopicReservations
                .Where(r => cancelIds.Contains(r.Id) && r.Status == ReservationStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Cancelled)
                    .SetProperty(r => r.RespondedAt, now), cancellationToken);
        context.TopicReservations.AddRange(added);
        context.TopicHistoryEntries.AddRange(history);
        context.Notifications.AddRange(notifications);
        await context.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return true;
    }

    // Đồng bộ tác vụ hết hạn với thao tác cập nhật mốc của đợt.
    private async Task LockRoundScheduleAsync(Guid roundId, CancellationToken cancellationToken)
    {
        if (context.Database.IsNpgsql())
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ThesisRounds\" WHERE \"Id\" = {roundId} FOR NO KEY UPDATE", cancellationToken);
    }

    public async Task<bool> CloseReservationAsync(Guid id, Guid roundId, ReservationStatus status, DateTime now,
        IReadOnlyCollection<TopicHistoryEntry> history, IReadOnlyCollection<Notification> notifications,
        Func<DateOnly> registrationToday, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockRoundScheduleAsync(roundId, cancellationToken);
        if (context.Database.IsNpgsql())
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"TopicReservations\" WHERE \"Id\" = {id} FOR NO KEY UPDATE", cancellationToken);

        var today = registrationToday();
        var expire = status == ReservationStatus.Expired;
        var updated = await context.TopicReservations
            .Where(r => r.Id == id && r.RoundId == roundId && r.Status == ReservationStatus.Pending)
            .Where(r => expire == context.RoundMilestones.Any(m =>
                m.RoundId == r.RoundId && m.Key == MilestoneKey.TopicRegistration && m.EndDate < today))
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

    public async Task<int> CloseRegistrationAsync(Guid roundId, DateTime now, DateOnly today,
        Func<Guid, TopicStatus, TopicStatus, TopicHistoryEntry> history, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockRoundScheduleAsync(roundId, cancellationToken);
        var stillDue = await context.ThesisRounds.AnyAsync(round =>
            round.Id == roundId && round.Status == RoundStatus.Running && round.TopicsPublishedAt != null
            && context.RoundMilestones.Any(m => m.RoundId == round.Id && m.Key == MilestoneKey.TopicRegistration && m.EndDate < today),
            cancellationToken);
        if (!stillDue) return 0;

        var candidates = await context.ThesisTopics.AsNoTracking()
            .Where(t => t.RoundId == roundId && (t.Status == TopicStatus.NotRegistered || t.Status == TopicStatus.Registered
                || t.Status == TopicStatus.PendingApproval))
            .Select(t => new { t.Id, t.Status }).ToListAsync(cancellationToken);
        var changed = 0;
        foreach (var candidate in candidates)
        {
            var next = candidate.Status switch
            {
                TopicStatus.NotRegistered => TopicStatus.NoGroup,
                TopicStatus.Registered => TopicStatus.InProgress,
                _ => TopicStatus.Cancelled
            };
            var updated = await context.ThesisTopics.Where(t => t.Id == candidate.Id && t.Status == candidate.Status)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, next).SetProperty(t => t.UpdatedAt, now), cancellationToken);
            if (updated == 0) continue;
            if (candidate.Status == TopicStatus.PendingApproval)
                await context.ProposalInvitations.Where(i => i.TopicId == candidate.Id && i.Status == ProposalInvitationStatus.Pending)
                    .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, ProposalInvitationStatus.Cancelled).SetProperty(i => i.RespondedAt, now), cancellationToken);
            context.TopicHistoryEntries.Add(history(candidate.Id, candidate.Status, next));
            changed++;
        }
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return changed;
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

    public async Task<IReadOnlySet<Guid>> GetPublishedDefenseTopicIdsAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default)
    {
        if (topicIds.Count == 0) return new HashSet<Guid>();
        var ids = await context.DefenseSlots.AsNoTracking()
            .Where(s => topicIds.Contains(s.TopicId) && s.Status == DefenseSlotStatus.Active && s.PublishedAt != null)
            .Select(s => s.TopicId)
            .ToListAsync(cancellationToken);
        return ids.ToHashSet();
    }

    public async Task<IReadOnlyList<DefenseCouncilLog>> ListDefenseCorrectionsAsync(Guid councilId, CancellationToken cancellationToken = default) =>
        await context.DefenseCouncilLogs.AsNoTracking()
            .Where(l => l.CouncilId == councilId && l.Action == DefenseCouncilActions.Correction)
            .OrderBy(l => l.CreatedAt).ToListAsync(cancellationToken);
}
