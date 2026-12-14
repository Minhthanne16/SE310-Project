# PDR-067: Tự điền mốc đợt và mở đợt khi đủ ba mốc đầu

> **Cập nhật 2026-12-15 theo [PDR-085](PDR-085-lich-nhap-cong-bo-phan-cong-va-gia-han-dang-ky.md):** Dãy thời lượng đã thành mặc định chính thức lúc tạo đợt. Hai ngoại lệ khi tự điền, điều kiện khi lưu và quyền chuẩn bị ở Nháp áp dụng theo PDR-085.

## Trạng thái

Đã chấp nhận theo xác nhận trực tiếp của người dùng ngày 2026-11-23. Thay [PDR-032](PDR-032-du-chin-moc-hop-le-truoc-khi-mo-dot.md) (đủ chín mốc mới mở đợt). Độ dài theo quyết định ban đầu từng là giá trị tạm. Mặc định lúc tạo đợt đã được chốt lại theo [PDR-085](PDR-085-lich-nhap-cong-bo-phan-cong-va-gia-han-dang-ky.md).

## Bối cảnh

Giáo vụ đang phải nhập ngày đầu/cuối cho cả chín mốc. Các mốc báo cáo và chấm điểm thường chưa biết chính xác khi mở đợt.

## Quyết định

1. **Tự điền khi tạo đợt:** Giáo vụ nhập ngày bắt đầu và hệ thống điền chín mốc theo độ dài mặc định. Thông thường mốc sau bắt đầu ngày mốc trước kết thúc. Mốc 8 bắt đầu cùng ngày bắt đầu mốc 6 và mốc 9 bắt đầu cùng ngày kết thúc mốc 7. Giáo vụ sửa được từng mốc.

   | # | Mốc | Độ dài mặc định khi tạo đợt |
   | --- | --- | --- |
   | 1 | GV gửi đề tài | 2 tuần |
   | 2 | Công bố đề tài · SV đăng ký | 2 tuần |
   | 3 | Đề cương | 2 tuần |
   | 4 | Báo cáo giữa kỳ | 4 tuần |
   | 5 | Báo cáo cuối kỳ | 4 tuần |
   | 6 | Lịch phản biện | 2 tuần |
   | 7 | Lịch bảo vệ | 2 tuần |
   | 8 | Thời gian cho điểm | 4 tuần (song song mốc 6–7) |
   | 9 | Chốt bản cuối · công bố | 2 tuần |

2. **Thứ tự khi lưu:** ngày bắt đầu từng mốc không sau ngày kết thúc. Ngày bắt đầu của các mốc thông thường có thể trùng nhau và giữ đúng thứ tự. Riêng mốc 8 không được bắt đầu trước ngày bắt đầu mốc 6, mốc 9 không được bắt đầu trước ngày kết thúc mốc 7.
3. **Xung đột khi sửa:** nếu sửa một mốc làm mốc sau vi phạm thứ tự, hệ thống cảnh báo và gợi ý ngày mới cho các mốc sau (dời theo khoảng lệch, giữ độ dài). Giáo vụ nhận gợi ý hoặc tự sửa; backend không lưu cấu hình vi phạm.
4. **Mở đợt:** đợt `Nháp` được mở khi **ba mốc đầu** (GV gửi đề tài, SV đăng ký, Đề cương) có thời gian hợp lệ. Mốc 4–9 có thể để trống và cấu hình sau, kể cả khi đợt đã `Đang diễn ra`; khi điền vẫn theo mục 2. Chức năng phụ thuộc một mốc còn trống chưa mở cho tới khi mốc được cấu hình. Riêng thao tác chuẩn bị hội đồng Nháp và phân công phản biện trước khi có lịch đủ trường theo [PDR-085](PDR-085-lich-nhap-cong-bo-phan-cong-va-gia-han-dang-ky.md).
5. Khác cấu hình điểm ([PDR-065](PDR-065-cau-hinh-diem-theo-dot.md)) bị khóa khi mở đợt, mốc vẫn sửa được sau khi mở; đổi mốc vẫn gửi thông báo như quy tắc hiện có. Cho nộp trễ vẫn theo [PDR-041](PDR-041-han-nop-tre-rieng-tung-moc.md).

## Hệ quả

- Kiểm thử: tự điền từ một ngày bắt đầu, sửa mốc giữa gây xung đột và nhận gợi ý, hai mốc trùng ngày bắt đầu, mốc sau bắt đầu trước mốc trước (chặn), mở đợt khi thiếu mốc 1–3 (chặn) và khi chỉ có mốc 1–3 (được), thêm mốc 4–9 sau khi mở.
- Các màn và tác vụ đọc mốc (Gantt, nộp bài, nhắc hạn, đóng đăng ký PDR-064) phải chịu được mốc trống.

## Trạng thái triển khai

- **2026-11-23:** Đã triển khai hoàn chỉnh trên nhánh `feat/giao-vu-23-11`:
  - Backend (A2): `RoundRules.ValidateMilestones` cho phép trùng ngày bắt đầu, ngoại lệ mốc 8 và mốc 9, `OpenRoundHandler` cho phép mở đợt khi đủ 3 mốc đầu, 5 test `RoundMilestoneRuleTests` đạt.
  - Frontend (A3): `RoundConfigTab` tự động điền 9 mốc theo ngày bắt đầu mốc 1 và độ dài từ điển, cảnh báo và tự gợi ý dời mốc kế tiếp khi có xung đột ngày, nhãn mốc và ngày gợi ý cho phép người dùng xem trước và áp dụng.
