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

    public async Task<bool> TrySendAsync(IReadOnlyList<ReminderDispatch> dispatches, IReadOnlyList<Notification> notifications,
        CancellationToken cancellationToken = default)
    {
        context.ReminderDispatches.AddRange(dispatches);
        context.Notifications.AddRange(notifications);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // SaveChanges là một transaction nên không có thông báo nào được ghi.
            context.ChangeTracker.Clear();
            var first = dispatches[0];
            var recipients = dispatches.Select(d => d.RecipientUserId).ToList();
            if (await context.ReminderDispatches.AsNoTracking().AnyAsync(d => d.RoundId == first.RoundId
                    && d.Key == first.Key && d.DueDate == first.DueDate && recipients.Contains(d.RecipientUserId), cancellationToken))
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
