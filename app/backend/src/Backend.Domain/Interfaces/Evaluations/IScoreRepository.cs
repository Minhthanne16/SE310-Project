using Backend.Domain.Entities;

namespace Backend.Domain.Interfaces;

// Đọc phiếu điểm và vòng đời kết quả (P07-S03, PDR-049/005). Lưu phiếu ở IScoreSheetRepository.
public interface IScoreRepository
{
    // Phiếu của các đề tài, không theo dõi thay đổi.
    Task<IReadOnlyList<ScoreSheet>> ListByTopicsAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default);
    // Chạy action trong một transaction giữ khóa dòng đề tài: xác nhận, công bố và lưu phiếu của cùng đề tài nối tiếp nhau.
    // Không ở PostgreSQL thì bỏ khóa.
    Task<T> WithTopicLockAsync<T>(Guid topicId, Func<Task<T>> action, CancellationToken cancellationToken = default);
    // Chuyển trạng thái có điều kiện (Đã cho điểm → Đã xác nhận → Đã hoàn tất, Đã xác nhận → Đã cho điểm);
    // false khi đề tài không còn ở trạng thái from (thao tác lặp/đồng thời) và không ghi gì.
    Task<bool> TransitionAsync(Guid topicId, TopicStatus from, TopicStatus to, Guid actorId, DateTime now,
        TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default);
    // dispatches: dấu đã nhắc (PDR-066, PDR-077) ghi cùng lần lưu; null khi không phải nhắc.
    Task AddNoticesAsync(TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications,
        IReadOnlyCollection<ReminderDispatch>? dispatches = null, CancellationToken cancellationToken = default);
}
