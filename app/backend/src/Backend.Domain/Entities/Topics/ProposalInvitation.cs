using Backend.Domain.Common;

namespace Backend.Domain.Entities;

// Lời mời hướng dẫn khi sinh viên gửi đề xuất tới nhiều giảng viên (PDR-092).
public enum ProposalInvitationStatus
{
    Pending = 1,
    Accepted = 2,
    Rejected = 3,
    // Giảng viên khác nhận trước, nhóm hủy/sửa đề xuất, hoặc hết hạn đăng ký.
    Cancelled = 4
}

public class ProposalInvitation : BaseEntity
{
    public Guid TopicId { get; set; }
    public Guid LecturerId { get; set; }
    public User? Lecturer { get; set; }
    public ProposalInvitationStatus Status { get; set; } = ProposalInvitationStatus.Pending;
    // Lý do từ chối, không bắt buộc.
    public string? Reason { get; set; }
    public DateTime? RespondedAt { get; set; }
}
