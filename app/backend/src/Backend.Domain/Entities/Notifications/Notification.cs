using Backend.Domain.Common;

namespace Backend.Domain.Entities;

// Một dòng cho mỗi người nhận; các dòng của cùng một lần gửi có chung BatchId.
// Trạng thái đọc nằm trên từng dòng nên riêng theo từng người nhận (DOMAIN_MODEL).
public class Notification : BaseEntity
{
    public Guid BatchId { get; set; }
    public Guid RecipientUserId { get; set; }
    // Null nghĩa là thông báo tự động của hệ thống.
    public Guid? SenderUserId { get; set; }
    public User? Sender { get; set; }
    public string Kind { get; set; } = NotificationKinds.Post;
    public string Text { get; set; } = string.Empty;
    // Đường dẫn nội bộ mở khi bấm vào thông báo.
    public string Href { get; set; } = "/";
    public DateTime? ReadAt { get; set; }
    // Đề tài của nhóm người nhận (thông báo gửi nhóm/sinh viên), để tab Thông báo của đề tài đọc lại; null với thông báo khác.
    public Guid? TopicId { get; set; }
}

// Một lần gửi thủ công (P08-S01) phía người gửi: nội dung gốc, phạm vi và trạng thái ẩn khỏi "Tôi đã gửi" (PDR-038).
// Id do máy khách sinh và trùng BatchId của các dòng Notification, nên gửi lặp cùng Id không tạo bản thứ hai.
public class NotificationPost : BaseEntity
{
    public Guid RoundId { get; set; }
    public Guid SenderId { get; set; }
    public User? Sender { get; set; }
    // Giáo vụ | Giảng viên
    public string SenderRole { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    // Mô tả phạm vi người nhận lúc gửi, ví dụ "Tất cả sinh viên của đợt" hoặc "Nhóm DT-001, DT-002".
    public string Audience { get; set; } = string.Empty;
    public int RecipientCount { get; set; }
    public DateTime? HiddenAt { get; set; }
    public Guid? HiddenById { get; set; }
}

public static class NotificationSenderRoles
{
    public const string AcademicAffairs = "Giáo vụ";
    public const string Lecturer = "Giảng viên";
}

// Quyết định biểu tượng trên chuông (artboard ThongBaoMenu).
public static class NotificationKinds
{
    public const string Assign = "assign";
    public const string Success = "success";
    public const string Reject = "reject";
    public const string Schedule = "schedule";
    public const string Comment = "comment";
    public const string Deadline = "deadline";
    public const string Result = "result";
    public const string Inbox = "inbox";
    public const string Post = "post";
    // Lời mời giữ chỗ và kết quả xác nhận/từ chối/hết hạn (PDR-068).
    public const string Reservation = "reservation";
}
