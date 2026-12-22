using Backend.Domain.Entities;

namespace Backend.Domain.Interfaces;

public interface IReminderRepository
{
    Task<IReadOnlyList<Guid>> ListSentRecipientsAsync(Guid roundId, string key, DateOnly dueDate, CancellationToken cancellationToken = default);
    // Id các đề tài của đợt đã có ít nhất một bản nộp loại này (bản đã lưu).
    Task<IReadOnlySet<Guid>> ListTopicIdsWithSubmissionAsync(Guid roundId, SubmissionKind kind, CancellationToken cancellationToken = default);
    // Giáo vụ đang hoạt động: người nhận cảnh báo quá hạn.
    Task<IReadOnlyList<Guid>> ListActiveStaffIdsAsync(CancellationToken cancellationToken = default);
    // Ghi dấu đã nhắc và thông báo trong cùng một lần lưu (mỗi người một dấu, một thông báo). Trả về những người
    // vừa được gửi; người mà yêu cầu khác đã gửi trước bị bỏ qua.
    Task<IReadOnlyList<Guid>> TrySendAsync(IReadOnlyList<ReminderDispatch> dispatches, IReadOnlyList<Notification> notifications,
        CancellationToken cancellationToken = default);
}
