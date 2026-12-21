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
    // Gán Number tiếp theo của đợt rồi lưu; thử lại khi request khác vừa lấy cùng số. false khi đợt vừa được công bố
    // hoặc không còn Đang diễn ra (khóa đợt rồi kiểm lại, nên không chen vào sau công bố).
    Task<bool> AddAsync(ThesisTopic topic, Func<DateOnly> today, Func<Task<bool>> andThen, CancellationToken cancellationToken = default);
    Task SaveAsync(CancellationToken cancellationToken = default);
    // Lưu sửa đề tài đã nạp như SaveAsync nhưng chỉ khi đợt vẫn chưa công bố và còn Đang diễn ra; false = không lưu.
    Task<bool> SaveUnpublishedAsync(Guid roundId, Func<DateOnly> today, Func<Task<bool>> andThen, CancellationToken cancellationToken = default);
    // Đọc lại đề tài đang theo dõi sau một câu UPDATE trực tiếp.
    Task ReloadAsync(ThesisTopic topic, CancellationToken cancellationToken = default);
    // Xóa đề tài trước công bố cùng việc hủy lời mời đang chờ và báo sinh viên, một transaction; false khi đợt đã công bố.
    Task<bool> DeleteAsync(ThesisTopic topic, Func<DateOnly> today, IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default);
    // Các cập nhật đề xuất đều có điều kiện PendingApproval để chặn đua với duyệt/từ chối/hủy.
    // lecturerIds: danh sách GV được mời mới (PDR-092); lời mời chờ của GV bị bỏ khỏi danh sách chuyển Cancelled, GV mới thêm lời mời.
    Task<bool> UpdatePendingProposalAsync(Guid topicId, IReadOnlyList<Guid> lecturerIds, string title, string field, string description,
        string? requirements, DateTime now, TopicHistoryEntry history, Func<DateOnly> registrationToday, CancellationToken cancellationToken = default);
    // registrationToday (ngày giờ Việt Nam lúc ghi): khi có, chỉ chuyển nếu mốc đăng ký chưa kết thúc, đọc lại ngay trong câu lệnh
    // cập nhật nên yêu cầu đọc trước hạn rồi chờ khóa vẫn bị chặn sau hạn (PDR-064, B02).
    // lecturerId (PDR-092): GV trả lời lời mời của mình, phải còn Pending. Registered: GV thành GVHD, lời mời khác hủy.
    // Rejected: chỉ lời mời của GV bị từ chối; đề xuất chỉ chuyển Bị từ chối khi không còn lời mời chờ. null = nhóm hủy cả đề xuất.
    Task<bool> TransitionPendingProposalAsync(Guid topicId, Guid? lecturerId, TopicStatus nextStatus, DateTime now,
        TopicHistoryEntry history, CancellationToken cancellationToken = default, IReadOnlyCollection<Notification>? notifications = null,
        Func<DateOnly>? registrationToday = null, string? reason = null);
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
    // Khóa đề tài rồi đọc lại sức chứa: thành viên nhóm + lời mời còn hiệu lực + lời mời mới phải ≤ maxGroupSize (PDR-069);
    // false = không lưu gì. pendingExpired: mọi lời mời Pending đã quá hạn nên không giữ chỗ.
    Task<bool> SaveReservationChangesAsync(Guid topicId, int maxGroupSize, bool pendingExpired, IReadOnlyCollection<TopicReservation> added,
        IReadOnlyCollection<Guid> cancelIds, DateTime now, IReadOnlyCollection<TopicHistoryEntry> history,
        IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default);
    // Chuyển Pending sang trạng thái mới có điều kiện; false khi lời mời không còn chờ. Kèm lịch sử và thông báo.
    Task<bool> CloseReservationAsync(Guid id, Guid roundId, ReservationStatus status, DateTime now, IReadOnlyCollection<TopicHistoryEntry> history,
        IReadOnlyCollection<Notification> notifications, Func<DateOnly> registrationToday, CancellationToken cancellationToken = default);
    // Hết hạn đăng ký (PDR-064): trong một transaction chuyển Chưa đăng ký → Không có nhóm, Đã đăng ký → Đang thực hiện,
    // Chờ GV duyệt → Đã hủy; mỗi dòng cập nhật có điều kiện trạng thái cũ nên chạy lặp/song song không ghi trùng.
    // history tạo mục lịch sử (tác nhân Hệ thống) cho từng chuyển trạng thái; trả số đề tài đã chuyển.
    Task<int> CloseRegistrationAsync(Guid roundId, DateTime now, DateOnly today, Func<Guid, TopicStatus, TopicStatus, TopicHistoryEntry> history,
        CancellationToken cancellationToken = default);
    // Lần xem cuối của người dùng với các đề tài (huy hiệu "Mới", PDR-079).
    Task<IReadOnlyDictionary<Guid, DateTime>> GetSeenAsync(Guid userId, IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default);
    // Ghi nhận đã xem, idempotent và đơn điệu (giữ thời điểm muộn hơn); hai yêu cầu đồng thời không lỗi.
    Task MarkSeenAsync(Guid topicId, Guid userId, DateTime now, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default);
    // Lượt bảo vệ có hiệu lực của đề tài (PDR-016) kèm hội đồng, Chủ tịch, Thư ký; null khi chưa xếp hoặc hội đồng đã hủy.
    Task<DefenseSlot?> GetActiveDefenseAsync(Guid topicId, CancellationToken cancellationToken = default);
    // Tên hội đồng theo đề tài, chỉ tính lượt bảo vệ có hiệu lực (PDR-016).
    Task<IReadOnlyDictionary<Guid, string>> GetActiveCouncilNamesAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default);
    // Đề tài có lượt bảo vệ có hiệu lực đã công bố (PDR-084/085); dùng để ẩn danh tính phản biện trước công bố (B03).
    Task<IReadOnlySet<Guid>> GetPublishedDefenseTopicIdsAsync(IReadOnlyCollection<Guid> topicIds, CancellationToken cancellationToken = default);
    // Đính chính của hội đồng (PDR-018), cũ trước.
    Task<IReadOnlyList<DefenseCouncilLog>> ListDefenseCorrectionsAsync(Guid councilId, CancellationToken cancellationToken = default);
}

public record PublicTopicSummary(Guid Id, string Title, string Field, string Period);
