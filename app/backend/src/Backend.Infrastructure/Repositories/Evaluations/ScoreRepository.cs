using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Infrastructure.Repositories.Evaluations;

public class ScoreRepository(ApplicationDbContext context) : IScoreRepository
{
    public async Task<IReadOnlyList<ScoreSheet>> ListByTopicsAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default) =>
        topicIds.Count == 0 ? [] : await context.ScoreSheets.AsNoTracking().Where(s => topicIds.Contains(s.TopicId)).ToListAsync(cancellationToken);

    public async Task<T> WithTopicLockAsync<T>(Guid topicId, Func<Task<T>> action, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (context.Database.IsNpgsql())
            await context.Database.ExecuteSqlAsync($"SELECT 1 FROM \"ThesisTopics\" WHERE \"Id\" = {topicId} FOR UPDATE", cancellationToken);
        T result;
        try
        {
            result = await action();
        }
        catch
        {
            // Giao dịch tự hoàn tác khi hủy; bỏ cả bản ghi lỗi để không đi theo đề tài kế tiếp của lô.
            context.ChangeTracker.Clear();
            throw;
        }
        await transaction.CommitAsync(cancellationToken);
        return result;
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
        await AddNoticesAsync(history, notifications, null, cancellationToken);
        return true;
    }

    public async Task AddNoticesAsync(TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications,
        IReadOnlyCollection<ReminderDispatch>? dispatches = null, CancellationToken cancellationToken = default)
    {
        if (dispatches is not null) context.ReminderDispatches.AddRange(dispatches);
        context.TopicHistoryEntries.Add(history);
        context.Notifications.AddRange(notifications);
        await context.SaveChangesAsync(cancellationToken);
    }
}
