using Backend.Domain.Entities;

namespace Backend.Domain.Interfaces;

public interface IReminderRepository
{
    Task<IReadOnlyList<Guid>> ListSentRecipientsAsync(Guid roundId, string key, DateOnly dueDate, CancellationToken cancellationToken = default);
    // Ghi dấu đã nhắc và thông báo trong cùng một lần lưu (mỗi người một dấu, một thông báo). Trả về những người
    // vừa được gửi; người mà yêu cầu khác đã gửi trước bị bỏ qua.
    Task<IReadOnlyList<Guid>> TrySendAsync(IReadOnlyList<ReminderDispatch> dispatches, IReadOnlyList<Notification> notifications,
        CancellationToken cancellationToken = default);
}
