using Backend.Domain.Common;

namespace Backend.Domain.Entities;

// Dấu đã nhắc (PDR-077). Duy nhất theo (đợt, loại nhắc, ngày, người nhận) nên mỗi người
// nhận tối đa một lần. DueDate: nhắc mốc = ngày hết hạn của mốc; nhắc thủ công = ngày gửi.
// Nhắc lệch điểm (PDR-066) dùng loại "deviation:{mã đề tài}", tính theo ngày gửi.
public class ReminderDispatch : BaseEntity
{
    public Guid RoundId { get; set; }
    public string Key { get; set; } = string.Empty;
    public Guid RecipientUserId { get; set; }
    public DateOnly DueDate { get; set; }
}
