using Backend.Domain.Entities;

namespace Backend.Domain.Interfaces;

public interface ITopicRepository
{
    Task<IReadOnlyList<PublicTopicSummary>> SearchCompletedAsync(string search, CancellationToken cancellationToken = default);
    // Đề tài của đợt kèm GVHD, không theo dõi thay đổi. supervisorId lọc theo GVHD.
    Task<IReadOnlyList<ThesisTopic>> ListByRoundAsync(Guid roundId, Guid? supervisorId = null, CancellationToken cancellationToken = default);
    // Đề xuất của cùng một nhóm, gồm bản ghi đã hủy để tra cứu lịch sử PDR-012.
    Task<IReadOnlyList<ThesisTopic>> ListByGroupAsync(Guid groupId, CancellationToken cancellationToken = default);
    // Đề tài kèm GVHD và lịch sử, có theo dõi thay đổi để sửa rồi gọi SaveAsync.
    Task<ThesisTopic?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    // Gán Number tiếp theo của đợt rồi lưu; thử lại khi request khác vừa lấy cùng số.
    Task AddAsync(ThesisTopic topic, CancellationToken cancellationToken = default);
    Task SaveAsync(CancellationToken cancellationToken = default);
    // Đọc lại đề tài đang theo dõi sau một câu UPDATE trực tiếp.
    Task ReloadAsync(ThesisTopic topic, CancellationToken cancellationToken = default);
    Task DeleteAsync(ThesisTopic topic, CancellationToken cancellationToken = default);
    // Các cập nhật đề xuất đều có điều kiện PendingApproval để chặn đua với duyệt/từ chối/hủy.
    Task<bool> UpdatePendingProposalAsync(Guid topicId, Guid supervisorId, string title, string field, string description,
        string? requirements, DateTime now, TopicHistoryEntry history, CancellationToken cancellationToken = default);
    Task<bool> TransitionPendingProposalAsync(Guid topicId, Guid? expectedSupervisorId, TopicStatus nextStatus, DateTime now,
        TopicHistoryEntry history, CancellationToken cancellationToken = default, IReadOnlyCollection<Notification>? notifications = null);
    // Lịch sử của các đề tài, không theo dõi thay đổi; lọc theo nhóm, hành động và thời điểm (UTC) nếu có.
    Task<IReadOnlyList<TopicHistoryEntry>> ListHistoryAsync(IReadOnlyCollection<Guid> topicIds, string? category = null,
        IReadOnlyCollection<string>? actions = null, DateTime? since = null, CancellationToken cancellationToken = default);
    // Giữ chỗ (PDR-068): lời mời của các đề tài, mọi trạng thái, không theo dõi thay đổi.
    Task<IReadOnlyList<TopicReservation>> ListReservationsAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default);
    // Lời mời của các sinh viên trong đợt (mọi đề tài, mọi trạng thái).
    Task<IReadOnlyList<TopicReservation>> ListStudentReservationsAsync(Guid roundId, IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken = default);
    // Lời mời đang chờ của mọi đợt cho trước (tác vụ hết hạn, Cần xử lý).
    Task<IReadOnlyList<TopicReservation>> ListPendingReservationsAsync(IReadOnlyCollection<Guid> roundIds, CancellationToken cancellationToken = default);
    Task<TopicReservation?> GetReservationAsync(Guid id, CancellationToken cancellationToken = default);
    // Thêm lời mời mới, hủy lời mời đang chờ (chỉ khi còn Pending), ghi lịch sử và thông báo trong một transaction.
    Task SaveReservationChangesAsync(IReadOnlyCollection<TopicReservation> added, IReadOnlyCollection<Guid> cancelIds, DateTime now,
        IReadOnlyCollection<TopicHistoryEntry> history, IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default);
    // Chuyển Pending sang trạng thái mới có điều kiện; false khi lời mời không còn chờ. Kèm lịch sử và thông báo.
    Task<bool> CloseReservationAsync(Guid id, ReservationStatus status, DateTime now, IReadOnlyCollection<TopicHistoryEntry> history,
        IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default);
    // Lần xem cuối của người dùng với các đề tài (huy hiệu "Mới", PDR-079).
    Task<IReadOnlyDictionary<Guid, DateTime>> GetSeenAsync(Guid userId, IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default);
    // Ghi nhận đã xem, idempotent và đơn điệu (giữ thời điểm muộn hơn); hai yêu cầu đồng thời không lỗi.
    Task MarkSeenAsync(Guid topicId, Guid userId, DateTime now, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default);
    // Lượt bảo vệ có hiệu lực của đề tài (PDR-016) kèm hội đồng, Chủ tịch, Thư ký; null khi chưa xếp hoặc hội đồng đã hủy.
    Task<DefenseSlot?> GetActiveDefenseAsync(Guid topicId, CancellationToken cancellationToken = default);
    // Tên hội đồng theo đề tài, chỉ tính lượt bảo vệ có hiệu lực (PDR-016).
    Task<IReadOnlyDictionary<Guid, string>> GetActiveCouncilNamesAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default);
    // Đính chính của hội đồng (PDR-018), cũ trước.
    Task<IReadOnlyList<DefenseCouncilLog>> ListDefenseCorrectionsAsync(Guid councilId, CancellationToken cancellationToken = default);
}

public record PublicTopicSummary(Guid Id, string Title, string Field, string Period);
