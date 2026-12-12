using Backend.Domain.Common;

namespace Backend.Domain.Entities;

// Lời mời giữ chỗ khi Giảng viên gửi đề tài kèm Sinh viên (PDR-068, PDR-079 P9).
public enum ReservationStatus
{
    Pending = 1,
    Confirmed = 2,
    Declined = 3,
    Expired = 4,
    // Đề tài bị xóa hoặc Giảng viên bỏ Sinh viên khỏi danh sách.
    Cancelled = 5,
    // Sinh viên đã vào nhóm khác trong đợt (xác nhận giữ chỗ ở đề tài khác, ghi danh, vào nhóm hoặc đề xuất đề tài).
    Superseded = 6
}

public class TopicReservation : BaseEntity
{
    public Guid TopicId { get; set; }
    public Guid RoundId { get; set; }
    public Guid StudentId { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;
    public Guid CreatedById { get; set; }
    public DateTime? RespondedAt { get; set; }
}

// Kết quả xác nhận giữ chỗ trong một transaction (P9b).
public enum ReservationConfirmOutcome
{
    Confirmed,
    // Lời mời không còn ở trạng thái chờ (đã xử lý, đã hủy...).
    NotPending,
    // Sinh viên đã ở một nhóm khác trong đợt.
    StudentHasGroup,
    // Nhóm của đề tài đã đủ số Sinh viên.
    NoSeat
}

// Kết quả Sinh viên vào nhóm sẵn có của đề tài giữ chỗ (chỗ còn trống, G1).
public enum JoinGroupOutcome
{
    Joined,
    NoSeat,
    MemberTaken,
    TopicChanged
}
