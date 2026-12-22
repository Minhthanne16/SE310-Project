using Backend.Domain.Entities;

namespace Backend.Domain.Interfaces;

// Dữ liệu cần để dựng và kiểm tra phiếu điểm của một đề tài, đọc một lần, không theo dõi thay đổi.
public sealed class ScoreContext
{
    public required ThesisTopic Topic { get; init; }
    public required ThesisRound Round { get; init; }
    // Thành viên nhóm theo mã tăng dần; rỗng nếu đề tài chưa có nhóm.
    public required IReadOnlyList<User> Students { get; init; }
    public required bool HasFinal { get; init; }
    // Giáo vụ đang hoạt động: người nhận cảnh báo điểm CBPB dưới 5 (QĐ 159 Đ13, PDR-087).
    public required IReadOnlyList<Guid> StaffIds { get; init; }
    // Hội đồng đã công bố đang có lượt bảo vệ hiệu lực của đề tài (PDR-016), kèm Chủ tịch/Thư ký.
    public DefenseCouncil? Council { get; init; }
    // Mẫu đang gán cho đợt theo vai trò chấm, kèm tiêu chí.
    public required IReadOnlyDictionary<GradingRole, EvaluationTemplate> AssignedTemplates { get; init; }
    // Mọi mẫu được nhắc tới (đang gán hoặc phiếu đã dùng) theo id.
    public required IReadOnlyDictionary<Guid, EvaluationTemplate> Templates { get; init; }
    public required IReadOnlyList<ScoreSheet> Sheets { get; init; }
    public required IReadOnlyList<ScoreSheetLog> Logs { get; init; }
    // Người chấm, người nhập, người sửa theo id.
    public required IReadOnlyDictionary<Guid, User> Users { get; init; }
}

// Một lần lưu phiếu đã qua kiểm tra ở tầng ứng dụng; repository kiểm lại các điều kiện có thể đổi song song.
public sealed record ScoreSheetWrite(
    Guid TopicId,
    Guid StudentId,
    ScoreRole Role,
    Guid ActorId,
    Guid GraderId,
    Guid? CouncilId,
    // Chủ tịch đang sửa phiếu hội đồng (PDR-066); ngược lại người nhập là chính người chấm hoặc Thư ký.
    bool ChairEditing,
    string RoundKey,
    Guid TemplateId,
    int? ExpectedVersion,
    decimal Total,
    decimal MaxScore,
    decimal Score,
    decimal? PreviousScore,
    IReadOnlyList<ScoreSheetItem> Items,
    string? LogDetail,
    DateTime Now,
    // P07-S02: chạy sau khi đã khóa dòng đề tài, nhận trạng thái hiện tại và các phiếu đã lưu (chưa có phiếu đang ghi);
    // trả trạng thái mới, lịch sử, thông báo, hoặc lý do từ chối lưu.
    Func<TopicStatus, IReadOnlyList<ScoreSheet>, ScoreFollowUp>? FollowUp = null);

// Hệ quả của một lần lưu phiếu (PDR-049/066). Rejection khác null thì không lưu gì.
public sealed record ScoreFollowUp(
    string? Rejection,
    TopicStatus? Status,
    IReadOnlyList<TopicHistoryEntry> History,
    IReadOnlyList<Notification> Notifications);

public enum ScoreWriteOutcome
{
    Saved,
    // Đề tài không còn ở giai đoạn chấm (đã xác nhận, công bố, kết thúc).
    TopicLocked,
    // Người nhập không còn là GVHD/GVPB của đề tài.
    NotAssigned,
    // Hội đồng hoặc lượt bảo vệ vừa đổi, hoặc người nhập không còn là Thư ký/Chủ tịch.
    CouncilChanged,
    // Phiếu vừa được người khác lưu (phiên bản khác với bản đang sửa).
    VersionConflict,
    // Mẫu phiếu đang gán cho vai trò vừa đổi.
    TemplateChanged,
    // FollowUp từ chối (điểm đang nhập lệch, PDR-066).
    Rejected
}

public interface IScoreSheetRepository
{
    Task<ScoreContext?> LoadAsync(Guid topicId, CancellationToken cancellationToken = default);
    // Trong một transaction: khóa chia sẻ gán mẫu (PDR-026), câu UPDATE có điều kiện trên đề tài (dấu khóa PDR-023 khi là
    // phiếu phản biện) và hội đồng (dấu khóa PDR-018/020), chuyển `Đang cho điểm` ở phiếu đầu tiên (PDR-049), rồi lưu phiếu
    // và nhật ký. Thua tranh chấp thì không lưu gì.
    Task<ScoreWriteOutcome> SaveAsync(ScoreSheetWrite write, CancellationToken cancellationToken = default);
}
