# PDR-084 — Chốt giới hạn nhóm, thông báo, trang chủ và công bố lượt bảo vệ

## Trạng thái

Đã được người dùng xác nhận ngày 2026-12-15 cho các câu 12, 14, 27 và điều kiện công bố của câu 20. Quy tắc câu 20 dưới đây thay quyết định trước đó cho phép công bố khi nhóm chưa có báo cáo nhưng vẫn còn hạn. Các chi tiết còn mở của câu 20 được ghi bên dưới.

## Quyết định

1. **Thông báo (câu 12).** Nội dung một bài thông báo cho phép tối đa 4.000 ký tự. Giữ giới hạn đang dùng ở form và backend.
2. **Trang chủ (câu 14).** Đường dẫn `/` là trang giới thiệu công khai, có nút dẫn tới Đăng nhập. Giữ [PDR-081](PDR-081-trang-chu-cong-khai-uit-dkkltn.md).
3. **Quy mô nhóm (câu 27).** Trần chung của MVP là 2 sinh viên mỗi nhóm. Giá trị tối đa theo đợt và mặc định theo chương trình nằm trong khoảng 1–2, mặc định 2. Khi đợt mở, cấu hình tiếp tục khóa theo [PDR-069](PDR-069-so-sinh-vien-toi-da-moi-nhom.md). Trần áp dụng cho ghi danh, đề xuất và xác nhận giữ chỗ. Khi triển khai phải xử lý cấu hình cũ lớn hơn 2 và bảo toàn thành viên, bài nộp, phiếu điểm và lịch sử đã lưu.
4. **Công bố lượt bảo vệ (câu 20).** Giáo vụ được chuẩn bị hội đồng, phòng và giờ ở Nháp. Mỗi lượt chỉ được công bố khi đề tài của nhóm có ít nhất một báo cáo cuối kỳ hợp lệ và lượt đạt các điều kiện công bố khác. Lượt thiếu báo cáo giữ Nháp dù còn hạn, đang gia hạn hay đã quá hạn. Các lượt đủ điều kiện vẫn công bố, kể cả khi cùng hội đồng. Lượt Nháp không hiển thị lịch hoặc gửi thông báo công bố cho người tham gia.
5. **Báo cáo cuối kỳ hợp lệ.** Tính bản nộp chính thức của đúng đề tài và đúng loại Báo cáo cuối kỳ (`SubmissionKind.Final`), đã được backend chấp nhận và lưu thành công theo [PDR-058](PDR-058-nop-bao-cao-giua-ky-cuoi-ky.md), gồm kiểm tra PDF và dung lượng theo [PDR-039](PDR-039-chi-nhan-pdf-cho-ban-nop-hoc-thuat.md) và [PDR-040](PDR-040-gioi-han-pdf-hai-muoi-megabyte.md). Đề cương, báo cáo giữa kỳ, bản khóa luận, bản nháp và lượt tải lên chưa hoàn tất đều không được tính. Báo cáo được chấp nhận trong hạn gia hạn đáp ứng cùng điều kiện.
6. **Lý do theo từng lượt.** Backend kiểm tra lại tại thời điểm công bố và trả kết quả theo từng lượt trong `ApiResponse`, gồm mã đề tài hoặc lượt và nguyên nhân bị chặn. Giao diện Giáo vụ phân biệt thiếu báo cáo với các điều kiện chưa đạt khác như chưa đủ thành viên hội đồng hoặc thiếu phòng. Lý do thiếu báo cáo hiển thị ngay cả khi nhóm còn hạn.
7. **Báo Giáo vụ chậm nộp.** Hạn nộp có hiệu lực xác định thời điểm quá hạn và phát cảnh báo. Nếu hết hạn nộp trễ hoặc hạn riêng đang áp dụng mà nhóm vẫn thiếu báo cáo, hiển thị cảnh báo quá hạn cho Giáo vụ và gửi thông báo độc lập với thao tác công bố. Kiểm thử việc chạy lại tác vụ không gửi trùng cho cùng nhóm và hạn.

## Chi tiết còn mở của câu 20

- **Lượt đã công bố:** nộp thêm phiên bản hợp lệ vẫn giữ báo cáo cuối kỳ. Trường hợp bản hợp lệ bị rút hoặc vô hiệu hóa là ngoại lệ cần đặc tả riêng. Hướng người dùng đề nghị là giữ lượt đã công bố và báo Giáo vụ để xử lý. Quyết định này chưa tạo thêm quyền rút hay xóa báo cáo.
- Hướng xử lý ngoại lệ là cấp hạn nộp báo cáo cuối kỳ riêng cho nhóm, ghi hạn, lý do, người thực hiện và thời điểm. Luồng gia hạn hiện có trong [PDR-011](PDR-011-tham-quyen-xu-ly-nhom-chua-nop-ban-khoa-luan.md) chỉ áp dụng cho bản khóa luận, nên cần triển khai riêng cho báo cáo cuối kỳ. Chính sách số lần và giới hạn gia hạn cần được xác nhận khi đặc tả luồng.
- Cách xử lý nhóm vẫn thiếu báo cáo sau khi đã hết các hạn được phép, gồm rút khỏi lịch hay chuyển đợt, là quyết định riêng. Không tự động suy ra kết quả chấm điểm hoặc chuyển đợt từ việc chặn công bố lịch.

## Theo dõi triển khai

- **2026-12-15, nhánh `fix/audit-b10-s01-s02-reminders-and-reservations`:** cảnh báo quá hạn báo cáo cuối kỳ (B10) đã có. Tác vụ nhắc mốc chọn nhóm có đề tài đang thực hiện, đã quá hạn nộp hiệu lực (hạn thường, hoặc hạn trễ nếu mốc bật nộp trễ; ngày tính theo giờ Việt Nam) và chưa có bản nộp `Final` nào, rồi gửi thông báo trong hệ thống cho Giáo vụ đang hoạt động, một lần cho mỗi (nhóm, hạn) nhờ `ReminderDispatch` (khóa `final-overdue:{groupId}`, ngày = hạn hiệu lực). Không email, không gửi giảng viên hay sinh viên. **Còn mở:** hạn riêng cho báo cáo cuối kỳ của từng nhóm (câu 20), cách xử lý nhóm vẫn thiếu báo cáo sau mọi hạn.
- Đã làm ở PR #71: B01, B03 đến B07, B09 (xem AUDIT-2026-12-15).

- Câu 12 và 14 đã khớp hành vi hiện có.
- Câu 27 cần triển khai và kiểm thử tại Phase 02/03. Nhóm 3 người là ca bị từ chối cho luồng mới.
- Câu 20 cần thiết kế trạng thái công bố theo từng lượt, đối chiếu quyền xem/chấm, luồng báo cáo cuối kỳ và tác vụ thông báo. Nghiệm thu một hội đồng có cả lượt đủ và thiếu báo cáo, ca nộp trong hạn gia hạn rồi công bố lại, lời gọi API trực tiếp, nhiều nguyên nhân thiếu điều kiện và cảnh báo chỉ sau hạn. Theo dõi tại Phase 04/06/08.
