using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Infrastructure.Repositories.Evaluations;

public class ScoreRepository(ApplicationDbContext context) : IScoreRepository
{
    public async Task<IReadOnlyList<ScoreSheet>> ListByTopicsAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default) =>
        topicIds.Count == 0 ? [] : await context.ScoreSheets.AsNoTracking().Where(s => topicIds.Contains(s.TopicId)).ToListAsync(cancellationToken);

    public Task<Guid?> GetRoundIdAsync(Guid topicId, CancellationToken cancellationToken = default) =>
        context.ThesisTopics.AsNoTracking().Where(t => t.Id == topicId).Select(t => (Guid?)t.RoundId).FirstOrDefaultAsync(cancellationToken);

    public Task<bool> AnyForRoundRoleAsync(Guid roundId, GradingRole role, CancellationToken cancellationToken = default)
    {
        var roles = role == GradingRole.Committee ? new[] { ScoreRole.Chair, ScoreRole.Secretary }
            : role == GradingRole.Supervisor ? new[] { ScoreRole.Supervisor } : new[] { ScoreRole.Reviewer };
        return context.ScoreSheets.AnyAsync(s => roles.Contains(s.Role) &&
            context.ThesisTopics.Any(t => t.Id == s.TopicId && t.RoundId == roundId), cancellationToken);
    }

    public async Task<T> WithTopicLockAsync<T>(Guid topicId, Guid roundId, GradingRole? role, Func<Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (context.Database.IsNpgsql())
        {
            if (role is { } r)
            {
                // Cùng khóa với EvaluationTemplateRepository.WithAssignmentLockAsync nhưng ở chế độ chia sẻ: nhiều người chấm
                // song song được, còn đổi/gỡ mẫu (khóa độc quyền) phải chờ phiếu đang lưu xong.
                var lockKey = $"evaluation-assignment:{(int)r}:{roundId}";
                await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock_shared(hashtextextended({lockKey}, 0))", cancellationToken);
            }
            await context.Database.ExecuteSqlAsync($"SELECT 1 FROM \"ThesisTopics\" WHERE \"Id\" = {topicId} FOR UPDATE", cancellationToken);
        }
        var result = await action();
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<bool> MarkReviewerScoredAsync(Guid topicId, Guid reviewerId, DateTime now, CancellationToken cancellationToken = default) =>
        await context.ThesisTopics.Where(t => t.Id == topicId && t.ReviewerId == reviewerId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ReviewerFirstScoredAt, t => t.ReviewerFirstScoredAt ?? now), cancellationToken) == 1;

    public async Task<bool> MarkCouncilScoredAsync(Guid councilId, Guid memberId, DateTime now, CancellationToken cancellationToken = default) =>
        await context.DefenseCouncils.Where(c => c.Id == councilId && c.Status == CouncilStatus.Published &&
                (c.ChairId == memberId || c.SecretaryId == memberId))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.FirstScoredAt, c => c.FirstScoredAt ?? now), cancellationToken) == 1;

    public async Task SaveSheetAsync(ScoreSheet sheet, bool isNew, Guid topicId, TopicStatus status, DateTime now,
        IReadOnlyCollection<TopicHistoryEntry> history, IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default)
    {
        if (isNew) context.ScoreSheets.Add(sheet);
        else context.ScoreSheets.Update(sheet);
        context.TopicHistoryEntries.AddRange(history);
        context.Notifications.AddRange(notifications);
        await context.SaveChangesAsync(cancellationToken);
        await context.ThesisTopics.Where(t => t.Id == topicId && t.Status != status)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, status).SetProperty(t => t.UpdatedAt, now), cancellationToken);
    }

    public async Task<bool> TransitionAsync(Guid topicId, TopicStatus from, TopicStatus to, Guid actorId, DateTime now,
        TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default)
    {
        var query = context.ThesisTopics.Where(t => t.Id == topicId && t.Status == from);
        var updated = to switch
        {
            TopicStatus.Confirmed => await query.ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, to)
                .SetProperty(t => t.ResultConfirmedAt, now).SetProperty(t => t.ResultConfirmedById, actorId)
                .SetProperty(t => t.UpdatedAt, now), cancellationToken),
            TopicStatus.Completed => await query.ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, to)
                .SetProperty(t => t.ResultPublishedAt, now).SetProperty(t => t.ResultPublishedById, actorId)
                .SetProperty(t => t.UpdatedAt, now), cancellationToken),
            _ => await query.ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, to)
                .SetProperty(t => t.ResultConfirmedAt, (DateTime?)null).SetProperty(t => t.ResultConfirmedById, (Guid?)null)
                .SetProperty(t => t.UpdatedAt, now), cancellationToken)
        };
        if (updated == 0) return false;
        await AddNoticesAsync(history, notifications, cancellationToken);
        return true;
    }

    public async Task AddNoticesAsync(TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default)
    {
        context.TopicHistoryEntries.Add(history);
        context.Notifications.AddRange(notifications);
        await context.SaveChangesAsync(cancellationToken);
    }
}
