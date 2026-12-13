# PDR-071: Trang chủ Giáo vụ và Giảng viên làm lối tắt thao tác

## Trạng thái

Đã chấp nhận theo xác nhận trực tiếp của người dùng ngày 2026-11-23. Danh sách trường hợp bất thường là **tạm**, xem [OQ-033](../OPEN_QUESTIONS.md).

> **Cập nhật 2026-12-06 ([PDR-079](PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** thay một phần. Thẻ đợt ở Trang chủ Giáo vụ mở thẳng `/giao-vu/dot/{id}` (bỏ `/giao-vu?dot=`); Trang chủ Giáo vụ gồm ba khối Cần xử lý (thêm nộp trễ, lệch điểm, giữ chỗ sắp hết hạn; có thao tác một nút ngay trên dòng), Mới cập nhật và Thẻ đợt. Trang chủ Giảng viên: thẻ đợt mở `/gv/dot/{id}`; các mục 1–5 của Trang chủ Giảng viên dưới đây không đổi. Việc theo dõi các nhóm đang hướng dẫn có thêm trang riêng "Đề tài đang hướng dẫn".

## Quyết định

### Trang chủ Giáo vụ

1. Trên cùng là khối **Cần xử lý** gom các trường hợp bất thường của mọi đợt Giáo vụ quản lý; mỗi dòng ghi đợt, số lượng và nút mở đúng chỗ thao tác, đã lọc sẵn đợt.
2. Danh sách bất thường (tạm): đề tài có lệch điểm; Sinh viên nộp trễ đề cương/giữa kỳ/cuối kỳ; Giảng viên dưới mức tối thiểu hoặc vượt tối đa số đề tài; Sinh viên chưa có nhóm khi đã hết đăng ký; Sinh viên giữ chỗ chưa xác nhận khi sắp hết hạn; đề tài đủ điều kiện nhưng chưa có phản biện hoặc chưa xếp hội đồng khi sắp tới lịch; hội đồng trùng giờ hoặc phòng; mốc chưa cấu hình khi mốc trước sắp kết thúc.
3. Bên dưới là thẻ từng đợt như hiện nay, thêm trạng thái đợt (Nháp, Đang diễn ra, Đã kết thúc), mốc đang chạy và số liệu nhanh (số đề tài, Sinh viên có nhóm, đã phân công phản biện, đã có điểm, có lệch). Bấm thẻ vào Chi tiết đợt như cũ.

### Trang chủ Giảng viên

Một danh sách gộp, không tách theo vai trò; mỗi dòng gắn nhãn vai trò (HD, PB, HĐ) và bấm vào là mở đúng chỗ thao tác, đã lọc sẵn đợt:

1. **Đợt đang tham gia:** vai trò trong đợt, mốc đang chạy, số đề tài đang hướng dẫn so với mức tối thiểu/tối đa.
2. **Việc cần làm có hạn** (sắp theo hạn gần nhất): đề cương chờ duyệt, đề xuất chờ trả lời, thiếu đề tài so với mức tối thiểu khi sắp hết hạn gửi, phiếu chấm của mình chưa nhập khi sắp hết Thời gian cho điểm, điểm của mình bị lệch cần sửa.
3. **Thay đổi mới nhất của đề tài:** Sinh viên nộp đề cương/giữa kỳ/cuối kỳ/phiên bản mới, nộp trễ, Sinh viên giữ chỗ xác nhận hoặc từ chối, mình vừa được phân công phản biện hoặc xếp vào hội đồng.
4. **Lịch hội đồng sắp tới:** ngày, giờ, phòng, số đề tài, nút mở phiếu chấm.
5. **Thông báo từ Giáo vụ.**

## Trạng thái triển khai

- **2026-12-12 (Trang chủ Giảng viên):** `GET /api/lecturer/home` gom đợt đang diễn ra mình tham gia (nhãn HD/PB/HĐ), việc cần làm, thay đổi mới nhất và lịch hội đồng; frontend `LecturerHomeSections`. Phương án tạm: không ngưỡng "sắp hết hạn", thay đổi trong 7 ngày (OQ-033(d), OQ-041(a)).
- **2026-11-23:** Đã triển khai Trang chủ Giáo vụ trên nhánh `feat/giao-vu-23-11` (bước A8):
  - Backend: endpoint `GET /api/statistics/overview` trả về danh sách đợt `rounds[]` và các trường hợp bất thường cần xử lý `alerts[]` (`LecturerBelowMin`, `LecturerAboveMax`, `StudentsWithoutGroup`, `TopicsWithoutReviewer`, `TopicsWithoutCouncil`, `CouncilConflicts`, `MilestoneMissing`).
  - Frontend: `RoundHomePage` hiển thị khối `AttentionList` trên cùng gom các việc cần xử lý kèm nhãn loại, tên đợt, số lượng và nút "Xử lý" dẫn đúng link đã lọc đợt; thẻ đợt hiển thị số liệu nhanh (đề tài, SV có nhóm, đã phân công PB, đã có điểm, có lệch; hiện "—" khi chưa có điểm).
  - Phần Trang chủ Giảng viên thuộc Phần B (B2) làm sau.
