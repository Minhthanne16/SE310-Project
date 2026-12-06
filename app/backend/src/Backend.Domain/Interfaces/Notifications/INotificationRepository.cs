using Backend.Domain.Entities;

namespace Backend.Domain.Interfaces;

public interface INotificationRepository
{
    // Mới nhất trước, kèm Sender để hiển thị người gửi.
    Task<IReadOnlyList<Notification>> ListForRecipientAsync(Guid recipientId, int limit, CancellationToken cancellationToken = default);
    // Chỉ đổi dòng của chính người nhận còn chưa đọc; id của người khác bị bỏ qua. Trả số dòng đã đổi.
    Task<int> MarkReadAsync(Guid recipientId, IReadOnlyCollection<Guid> ids, DateTime readAt, CancellationToken cancellationToken = default);

    // Bài gửi thủ công kèm người gửi, không theo dõi thay đổi.
    Task<NotificationPost?> GetPostAsync(Guid id, CancellationToken cancellationToken = default);
    // Lưu bài gửi và các dòng người nhận trong một lần; false khi Id đã có (gửi lặp/đồng thời), không lưu gì.
    Task<bool> AddPostAsync(NotificationPost post, IReadOnlyCollection<Notification> rows, CancellationToken cancellationToken = default);
    // Bài của đợt mà người xem nhận được, hoặc do người xem gửi và chưa ẩn; mới nhất trước.
    // everyPost: Giáo vụ xem mọi bài của đợt ở tab Thông báo trang đợt (PDR-079); người khác chỉ bài mình gửi hoặc nhận.
    Task<IReadOnlyList<NotificationPost>> ListPostsAsync(Guid roundId, Guid viewerId, bool everyPost = false, CancellationToken cancellationToken = default);
    // Bài có người nhận thuộc nhóm của đề tài; mới nhất trước.
    Task<IReadOnlyList<NotificationPost>> ListPostsForTopicAsync(Guid topicId, CancellationToken cancellationToken = default);
    // Ẩn khỏi "Tôi đã gửi" của chính người gửi (PDR-038); lặp lại không đổi thời điểm ẩn đầu tiên.
    Task HidePostAsync(Guid postId, Guid senderId, DateTime now, CancellationToken cancellationToken = default);
}
