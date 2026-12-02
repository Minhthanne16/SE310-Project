using Backend.Domain.Entities;

namespace Backend.Domain.Interfaces;

public interface IReminderRepository
{
    Task<IReadOnlyList<Guid>> ListSentRecipientsAsync(Guid roundId, string key, DateOnly dueDate, CancellationToken cancellationToken = default);
    // Ghi dấu đã nhắc và thông báo trong cùng một lần lưu; false nghĩa là yêu cầu khác vừa gửi trước.
    Task<bool> TrySendAsync(IReadOnlyList<ReminderDispatch> dispatches, IReadOnlyList<Notification> notifications,
        CancellationToken cancellationToken = default);
}
