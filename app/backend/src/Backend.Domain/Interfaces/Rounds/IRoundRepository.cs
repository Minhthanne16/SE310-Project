using Backend.Domain.Entities;

namespace Backend.Domain.Interfaces;

// Sinh viên đang thuộc một đợt Đang diễn ra khác (PDR-029).
public sealed record RoundConflict(Guid UserId, string UserCode, string UserName, Guid RoundId, string RoundName);
public sealed record OpenRoundOutcome(bool Opened, IReadOnlyList<RoundConflict> Conflicts);
// Công bố danh sách đề tài: NotAvailable = đợt không còn Đang diễn ra hoặc đã công bố (kể cả vừa bị request khác công bố).
public enum PublishTopicsOutcome { Published, NotAvailable, NoTopics, OutsideWindow }
public sealed record FinishRoundOutcome(bool Finished, IReadOnlyList<string> PendingTopics);
public sealed record AddParticipantsOutcome(IReadOnlyList<RoundParticipant> Added, IReadOnlyList<RoundConflict> Conflicts,
    IReadOnlySet<Guid> ExistingIds, bool Finished);
public sealed record LecturerRoleBlockers(
    IReadOnlySet<Guid> SupervisorIds,
    IReadOnlySet<Guid> ReviewerIds,
    IReadOnlySet<Guid> CommitteeIds);

public interface IRoundRepository
{
    // Đợt kèm mốc và người tham gia, mới nhất trước. Không theo dõi thay đổi.
    Task<IReadOnlyList<ThesisRound>> ListAsync(RoundStatus? status, string? program, string? normalizedSearch, CancellationToken cancellationToken = default);
    // Đợt kèm mốc và người tham gia, có theo dõi thay đổi để sửa rồi gọi SaveAsync.
    Task<ThesisRound?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    // Đọc lại một mốc từ database. GetByIdAsync lần hai trong cùng request trả entity đã nạp, không thấy giá trị mới.
    Task<RoundMilestone?> GetMilestoneAsync(Guid roundId, MilestoneKey key, CancellationToken cancellationToken = default);
    Task<bool> NameExistsAsync(string normalizedName, Guid? exceptId, CancellationToken cancellationToken = default);
    // Ném DuplicateRoundNameException khi vi phạm tên đợt duy nhất.
    Task AddAsync(ThesisRound round, CancellationToken cancellationToken = default);
    // Lưu thay đổi của đợt đã nạp bằng GetByIdAsync (một lần lưu). Ném DuplicateRoundNameException khi trùng tên.
    Task SaveAsync(CancellationToken cancellationToken = default);
    // Lưu thay đổi cấu hình của đợt Nháp (thông tin/maxGroupSize/điểm + mặc định chương trình)
    // trong cùng transaction với khóa chung của OpenAsync; trả false nếu đợt không còn Nháp.
    Task<bool> SaveDraftConfigAsync(ThesisRound round, Action<ThesisRound> apply,
        Func<Task>? stageDefaults = null, CancellationToken cancellationToken = default);
    // Thêm thông báo để ghi cùng lần SaveAsync kế tiếp.
    void AddNotifications(IEnumerable<Notification> notifications);
    void AuditMilestones(Guid roundId, Guid? actorId, DateTime now, string details);
    // PDR-091: chỉ đánh dấu (lưu cùng SaveAsync) việc dời ngày bảo vệ của mọi hội đồng trong đợt.
    Task StageCouncilDateShiftAsync(Guid roundId, int days, CancellationToken cancellationToken = default);
    void AuditRegistrationExtended(Guid roundId, Guid? actorId, DateTime now, string details);
    // Ghi và lưu ngay một dòng "Xuất hồ sơ đợt" (PDR-079): người xuất và các mục, không ghi nội dung.
    Task AuditExportAsync(Guid roundId, Guid actorId, DateTime now, string sections, CancellationToken cancellationToken = default);
    Task<OpenRoundOutcome> OpenAsync(ThesisRound round, DateTime now, Guid? actorId,
        Func<IReadOnlyList<RoundParticipant>, IReadOnlyList<Notification>> notifications,
        CancellationToken cancellationToken = default);
    // Công bố trong một transaction: khóa đợt, kiểm lại trạng thái, ghi lịch sử mọi đề tài hiện có; chạy lặp không ghi trùng.
    Task<PublishTopicsOutcome> PublishTopicsAsync(Guid roundId, Guid? actorId, DateTime now, Func<ThesisRound, bool> inWindow, CancellationToken cancellationToken = default);
    Task<FinishRoundOutcome> FinishAsync(Guid roundId, DateTime now, Guid? actorId,
        Func<ThesisRound, IReadOnlyList<string>> pendingTopics, CancellationToken cancellationToken = default);
    // Xóa đợt cùng mốc và người tham gia.
    Task DeleteAsync(ThesisRound round, DateTime now, CancellationToken cancellationToken = default);

    Task<AddParticipantsOutcome> AddParticipantsAsync(IReadOnlyList<RoundParticipant> participants, Guid? actorId, DateTime now, CancellationToken cancellationToken = default);
    // null = đã gỡ; chuỗi = lý do từ chối, kể cả khi dữ liệu vừa thay đổi.
    Task<string?> RemoveParticipantAsync(RoundParticipant participant, Guid? actorId, DateTime now, CancellationToken cancellationToken = default);
    Task<Dictionary<Guid, string>> GetRemovalBlockersAsync(Guid roundId, IReadOnlyCollection<RoundParticipant> participants, CancellationToken cancellationToken = default);

    // Người dùng đang hoạt động của vai trò, sắp theo mã.
    Task<IReadOnlyList<User>> GetActiveUsersAsync(UserRole role, CancellationToken cancellationToken = default);
    // Người dùng đang hoạt động khớp mã người dùng hoặc email (không phân biệt hoa thường).
    Task<IReadOnlyList<User>> GetActiveUsersByCodesOrEmailsAsync(UserRole role, IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default);
    // Trong các sinh viên đã cho, những ai đang ở đợt Đang diễn ra khác đợt exceptRoundId.
    Task<IReadOnlyList<RoundConflict>> FindRunningRoundConflictsAsync(Guid exceptRoundId, IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken = default);

    // PDR-065, PDR-069, OQ-033(e): Mặc định cấu hình theo chương trình.
    Task<ProgramRoundDefaults?> GetProgramDefaultsAsync(string program, CancellationToken cancellationToken = default);
    // Chỉ đánh dấu thay đổi (lưu cùng SaveAsync): số sinh viên tối đa mặc định, giữ nguyên cấu hình điểm.
    Task StageProgramGroupSizeAsync(string program, int maxGroupSize, Guid? actorId, DateTime now, CancellationToken cancellationToken = default);
    // Chỉ đánh dấu thay đổi (lưu cùng SaveAsync): cấu hình điểm mặc định, giữ nguyên số SV tối đa đang có.
    Task StageProgramGradingDefaultsAsync(ProgramRoundDefaults defaults, CancellationToken cancellationToken = default);
    // Lưu mặc định cấu hình điểm; không đổi số sinh viên tối đa mặc định đang có.
    Task SaveProgramDefaultsAsync(ProgramRoundDefaults defaults, CancellationToken cancellationToken = default);

    // PDR-070: Vai trò của Giảng viên trong đợt.
    Task<LecturerRoleBlockers> GetLecturerRoleBlockersAsync(Guid roundId, CancellationToken cancellationToken = default);
    Task<string?> UpdateLecturerRolesAsync(Guid roundId, Guid userId, bool isSupervisor, bool isReviewer, bool isCommittee, DateTime now, Guid? actorId, CancellationToken cancellationToken = default);
    Task SaveLecturerRolesBatchAsync(Guid roundId,
        IReadOnlyList<(Guid UserId, bool IsSupervisor, bool IsReviewer, bool IsCommittee)> updates,
        IReadOnlyList<(Guid UserId, bool IsSupervisor, bool IsReviewer, bool IsCommittee)> adds,
        DateTime now, Guid? actorId, CancellationToken cancellationToken = default);
}

public sealed class DuplicateRoundNameException(Exception? inner = null)
    : Exception("A thesis round with the same name already exists.", inner);
