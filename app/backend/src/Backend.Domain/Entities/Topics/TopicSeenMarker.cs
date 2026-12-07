namespace Backend.Domain.Entities;

// Lần cuối Giảng viên hướng dẫn xem đề tài (huy hiệu "Mới", PDR-079; OQ-041(b): tạm theo đề tài/GV,
// đánh dấu khi mở side panel hoặc không gian đề tài). Khóa chính (TopicId, UserId).
public class TopicSeenMarker
{
    public Guid TopicId { get; set; }
    public Guid UserId { get; set; }
    public DateTime SeenAt { get; set; }
}
