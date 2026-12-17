using Backend.Domain.Entities;
using Backend.Domain.Interfaces;
using Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Infrastructure.Repositories.Notifications;

public sealed class ReminderRepository(ApplicationDbContext context) : IReminderRepository
{
    public async Task<IReadOnlyList<Guid>> ListSentRecipientsAsync(Guid roundId, string key, DateOnly dueDate,
        CancellationToken cancellationToken = default) =>
        await context.ReminderDispatches.AsNoTracking()
            .Where(d => d.RoundId == roundId && d.Key == key && d.DueDate == dueDate)
            .Select(d => d.RecipientUserId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<Guid>> ListTopicIdsWithSubmissionAsync(Guid roundId, SubmissionKind kind,
        CancellationToken cancellationToken = default) =>
        (await (from s in context.TopicSubmissions.AsNoTracking()
            join t in context.ThesisTopics on s.TopicId equals t.Id
            where t.RoundId == roundId && s.Kind == kind
            select s.TopicId).Distinct().ToListAsync(cancellationToken)).ToHashSet();

    public async Task<IReadOnlyList<Guid>> ListActiveStaffIdsAsync(CancellationToken cancellationToken = default) =>
        await context.Users.AsNoTracking().Where(u => u.Role == UserRole.AcademicAffairs && u.IsActive)
            .Select(u => u.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> TrySendAsync(IReadOnlyList<ReminderDispatch> dispatches,
        IReadOnlyList<Notification> notifications, CancellationToken cancellationToken = default)
    {
        if (await TrySaveAsync(dispatches, notifications, cancellationToken))
            return dispatches.Select(d => d.RecipientUserId).ToList();

        // QA-16: lô trùng một phần với lượt khác (trùng khóa hoặc deadlock). Ghi từng người một: giao dịch một dòng
        // không deadlock được, người đã được gửi bị bỏ qua, phần còn lại vẫn nhận.
        var sent = new List<Guid>();
        var byRecipient = notifications.ToLookup(n => n.RecipientUserId);
        foreach (var dispatch in dispatches)
            if (await TrySaveAsync([dispatch], byRecipient[dispatch.RecipientUserId].ToList(), cancellationToken))
                sent.Add(dispatch.RecipientUserId);
        return sent;
    }

    // false khi lô có người đã được gửi, hoặc cả lô bị database hủy do deadlock; lỗi khác ném ra.
    // SaveChanges là một transaction nên khi thất bại không có dấu hay thông báo nào được ghi.
    private async Task<bool> TrySaveAsync(IReadOnlyList<ReminderDispatch> dispatches,
        IReadOnlyList<Notification> notifications, CancellationToken cancellationToken)
    {
        context.ReminderDispatches.AddRange(dispatches);
        context.Notifications.AddRange(notifications);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (Exception error) when (error is DbUpdateException || error.InnerException is DbUpdateException)
        {
            context.ChangeTracker.Clear();
            if (dispatches.Count > 1) return false;
            var one = dispatches[0];
            if (await context.ReminderDispatches.AsNoTracking().AnyAsync(d => d.RoundId == one.RoundId && d.Key == one.Key
                    && d.DueDate == one.DueDate && d.RecipientUserId == one.RecipientUserId, cancellationToken))
                return false;
            throw;
        }
        catch
        {
            // Không để bản ghi lỗi nằm lại trong ChangeTracker và đi theo lượt gửi sau.
            context.ChangeTracker.Clear();
            throw;
        }
    }
}
