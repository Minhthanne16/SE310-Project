using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Infrastructure.Repositories.Notifications;

public sealed class NotificationRepository(ApplicationDbContext context) : INotificationRepository
{
    public async Task<IReadOnlyList<Notification>> ListForRecipientAsync(Guid recipientId, int limit, CancellationToken cancellationToken = default)
    {
        return await context.Notifications.AsNoTracking()
            .Include(n => n.Sender)
            .Where(n => n.RecipientUserId == recipientId)
            .OrderByDescending(n => n.CreatedAt)
            .ThenBy(n => n.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> MarkReadAsync(Guid recipientId, IReadOnlyCollection<Guid> ids, DateTime readAt, CancellationToken cancellationToken = default)
    {
        var unread = await context.Notifications
            .Where(n => n.RecipientUserId == recipientId && n.ReadAt == null && ids.Contains(n.Id))
            .ToListAsync(cancellationToken);
        foreach (var notification in unread) notification.ReadAt = readAt;
        await context.SaveChangesAsync(cancellationToken);
        return unread.Count;
    }

    public Task<NotificationPost?> GetPostAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.NotificationPosts.AsNoTracking().Include(p => p.Sender).FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<bool> AddPostAsync(NotificationPost post, IReadOnlyCollection<Notification> rows, CancellationToken cancellationToken = default)
    {
        if (await context.NotificationPosts.AnyAsync(p => p.Id == post.Id, cancellationToken)) return false;
        context.NotificationPosts.Add(post);
        context.Notifications.AddRange(rows);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // Hai yêu cầu cùng Id chạy song song: khóa chính chặn bản thứ hai.
            context.ChangeTracker.Clear();
            if (await context.NotificationPosts.AnyAsync(p => p.Id == post.Id, cancellationToken)) return false;
            throw;
        }
    }

    public async Task<IReadOnlyList<NotificationPost>> ListPostsAsync(Guid roundId, Guid viewerId, bool everyPost = false, CancellationToken cancellationToken = default) =>
        await context.NotificationPosts.AsNoTracking().Include(p => p.Sender)
            .Where(p => p.RoundId == roundId && (everyPost || (p.SenderId == viewerId && p.HiddenAt == null)
                || context.Notifications.Any(n => n.BatchId == p.Id && n.RecipientUserId == viewerId)))
            .OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<NotificationPost>> ListPostsForTopicAsync(Guid topicId, CancellationToken cancellationToken = default) =>
        await context.NotificationPosts.AsNoTracking().Include(p => p.Sender)
            .Where(p => context.Notifications.Any(n => n.BatchId == p.Id && n.TopicId == topicId))
            .OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);

    public Task HidePostAsync(Guid postId, Guid senderId, DateTime now, CancellationToken cancellationToken = default) =>
        context.NotificationPosts.Where(p => p.Id == postId && p.SenderId == senderId && p.HiddenAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.HiddenAt, now).SetProperty(p => p.HiddenById, senderId), cancellationToken);
}
