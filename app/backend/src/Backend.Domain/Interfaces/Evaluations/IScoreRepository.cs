using Backend.Domain.Entities;

namespace Backend.Domain.Interfaces;

// Phiếu điểm và vòng đời kết quả (P07, PDR-049/050/066).
public interface IScoreRepository
{
    // Phiếu của các đề tài, không theo dõi thay đổi.
    Task<IReadOnlyList<ScoreSheet>> ListByTopicsAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default);
    Task<Guid?> GetRoundIdAsync(Guid topicId, CancellationToken cancellationToken = default);
    // Đã có phiếu nào trong đợt dùng mẫu của vai trò này (khóa đổi mẫu, PDR-026).
    Task<bool> AnyForRoundRoleAsync(Guid roundId, GradingRole role, CancellationToken cancellationToken = default);
    // Chạy action trong một transaction giữ khóa dòng đề tài (lưu phiếu, xác nhận, công bố của cùng đề tài nối tiếp nhau)
    // và khóa chia sẻ của cặp (đợt, loại mẫu) để Giáo vụ không đổi mẫu giữa chừng (PDR-026). Không ở PostgreSQL thì bỏ khóa.
    Task<T> WithTopicLockAsync<T>(Guid topicId, Guid roundId, GradingRole? role, Func<Task<T>> action, CancellationToken cancellationToken = default);
    // Đặt dấu khóa đổi GVPB (PDR-023) nếu người chấm vẫn là GVPB hiện tại; false = vừa bị đổi.
    Task<bool> MarkReviewerScoredAsync(Guid topicId, Guid reviewerId, DateTime now, CancellationToken cancellationToken = default);
    // Đặt dấu khóa sửa hội đồng (PDR-018/019/020) nếu hội đồng còn công bố và người chấm còn là Chủ tịch/Thư ký.
    Task<bool> MarkCouncilScoredAsync(Guid councilId, Guid memberId, DateTime now, CancellationToken cancellationToken = default);
    // Thêm hoặc cập nhật phiếu, đặt trạng thái đề tài đã tính lại, ghi lịch sử và thông báo trong một lần lưu.
    Task SaveSheetAsync(ScoreSheet sheet, bool isNew, Guid topicId, TopicStatus status, DateTime now,
        IReadOnlyCollection<TopicHistoryEntry> history, IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default);
    // Chuyển trạng thái có điều kiện (Đã cho điểm → Đã xác nhận → Đã hoàn tất, Đã xác nhận → Đã cho điểm);
    // false khi đề tài không còn ở trạng thái from (thao tác lặp/đồng thời) và không ghi gì.
    Task<bool> TransitionAsync(Guid topicId, TopicStatus from, TopicStatus to, Guid actorId, DateTime now,
        TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default);
    Task AddNoticesAsync(TopicHistoryEntry history, IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default);
}
