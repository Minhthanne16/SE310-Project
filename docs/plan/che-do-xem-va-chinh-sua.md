# Plan · Chế độ xem và nút "Chỉnh sửa" cho các mục nhập liệu

Lập ngày 2026-12-01. Trạng thái: **đã làm theo [PDR-075](../decisions/PDR-075-che-do-chi-xem-va-chinh-sua.md)**. Chốt ở mục 5: cả bốn đề xuất; chip "Chỉ xem" cạnh tiêu đề (thay băng đã thử trước), nút cùng dòng tiêu đề, hỏi lưu khi bấm sang chỗ khác. Chưa làm: chặn nút Quay lại của trình duyệt.

Cập nhật 2026-12-01 (chi tiết đợt theo canvas): mục bị khóa nay vẫn hiện chip "Chỉ xem" và nút Chỉnh sửa tắt kèm dòng lý do (thay quy tắc 7 dưới đây); "Thông tin đợt" và "Số đề tài mỗi giảng viên" gộp thành một mục.

## 1. Vấn đề

Nhiều mục cấu hình và thông tin cho sửa ngay khi mở trang. Người dùng có thể đổi giá trị ngoài ý muốn; riêng vai trò giảng viên trong đợt **lưu ngay khi bấm ô tick**, không có bước xác nhận.

## 2. Quy tắc đề xuất

1. Mở mục ở **chế độ xem**: ô nhập hiện giá trị nhưng không sửa được.
2. Đầu mục có nút **Chỉnh sửa** (biểu tượng bút), chỉ hiện khi người dùng được quyền sửa và trạng thái cho phép.
3. Bấm Chỉnh sửa: ô nhập mở, tiêu điểm vào ô đầu, cuối mục có **Hủy** và **Lưu**.
4. Lưu thành công: về chế độ xem, báo toast, tiêu điểm về nút Chỉnh sửa. Lưu lỗi: ở lại chế độ sửa, lỗi hiện tại chỗ.
5. Hủy khi đã đổi: hỏi "Bỏ thay đổi?". Hủy khi chưa đổi: thoát ngay.
6. Chuyển tab hoặc rời trang khi đang sửa dở: hỏi trước.
7. Mục bị khóa theo nghiệp vụ (đợt đã mở, đợt đã kết thúc): không có nút Chỉnh sửa, giữ dòng nêu lý do.
8. Mỗi mục sửa độc lập.

Mẫu đã có trong dự án: Hồ sơ cá nhân (`ProfilePage`, nút "Sửa hồ sơ") và ngăn chi tiết hội đồng (`CouncilDrawer`).

## 3. Phạm vi

### Cần làm

| Mục | Tệp | Hiện nay | Sau khi làm |
| --- | --- | --- | --- |
| Vai trò giảng viên trong đợt | `RoundParticipantsTab` | tick là lưu ngay, mỗi giảng viên một lần gọi API | tick vào bản nháp, bấm Lưu mới gửi |
| Thông tin đợt | `RoundConfigTab` | mở sẵn khi đợt Nháp | xem, rồi Chỉnh sửa |
| Số đề tài mỗi giảng viên | `RoundConfigTab` | mở sẵn khi đợt Nháp | xem, rồi Chỉnh sửa |
| Mốc thời gian | `RoundConfigTab` | mở sẵn khi đợt chưa kết thúc | xem, rồi Chỉnh sửa; "Tự điền 9 mốc" và "Dùng ngày gợi ý" chỉ hiện khi sửa |
| Cấu hình điểm | `GradingConfigSection` | mở sẵn khi đợt Nháp | xem, rồi Chỉnh sửa |
| Phân công phản biện (tab Đánh giá) | `ReviewerPanel` (`mode="edit"`) | chọn được ngay, đã có nút "Lưu và gửi thông báo" | xem, rồi Chỉnh sửa; nút lưu giữ nguyên nhãn và hộp xác nhận |

### Đã đúng mẫu, không đổi

Hồ sơ cá nhân, hội đồng (`CouncilDrawer`), mẫu phiếu (`TemplateDrawer`, gán mẫu trong ngăn kéo), sửa người dùng (`UserFormDrawer`), nhận xét đề cương.

### Không áp dụng

Form tạo mới, hộp thoại, ô tìm kiếm và bộ lọc, form nộp bài và nhận xét mới. Các chỗ này người dùng chủ động mở ra để nhập. Ô nhập trong `TopicResultPanel` và `SubmissionPanel` rà lại ở bước 4.

## 4. Các bước

Mỗi bước viết test trước, chạy `typecheck`, `lint`, `test`, xem ở 1280px và 390px.

1. **Phần dùng chung.** Hook `useEditMode` (bật, hủy, hỏi bỏ thay đổi, trả tiêu điểm) và thanh hành động `EditActions` (Chỉnh sửa / Hủy, Lưu), dùng `app-button` và `ConfirmDialog`. Thêm kiểu ô nhập ở chế độ xem vẫn đọc rõ.
   - Xong khi: test hook và thành phần qua.
2. **Vai trò giảng viên.** Làm trước vì đang lưu ngay.
   - Lưu: gọi `updateLecturerRoles` cho từng giảng viên đã đổi. Lỗi một phần thì báo rõ ai chưa lưu và giữ họ trong bản nháp.
   - Giữ quy tắc mỗi giảng viên ít nhất một vai trò, kiểm tra trước khi gửi.
3. **Tab Cấu hình và Cấu hình điểm.** Bốn mục. Nối cơ chế hỏi khi rời tab đang có ở `RoundDetailPage` (hiện chỉ cho tab Cấu hình) với tất cả mục đang sửa, gồm cả đổi mục con trong tab Đánh giá.
4. **Phân công phản biện** và rà hai tệp còn lại ở mục 3.
5. **Tài liệu.** Thêm quy tắc vào `docs/DESIGN.md` và `DESIGN/04`, ghi quyết định thành PDR mới, cập nhật `DESIGN/03` cho các màn đã đổi.

Test hiện có cho `RoundParticipantsTab` và `RoundDetailPage` giả định sửa được ngay nên sẽ phải thêm bước bấm Chỉnh sửa.

Không dự kiến đổi API hay database.

## 5. Cần chốt trước khi làm

| # | Câu hỏi | Đề xuất |
| --- | --- | --- |
| 1 | Vai trò giảng viên: gom lại rồi Lưu, hay vẫn lưu ngay nhưng chỉ khi đã bật chế độ sửa? | Gom rồi Lưu, để Hủy có tác dụng |
| 2 | Đợt Nháp vừa tạo, mốc còn trống: mở sẵn chế độ sửa không? | Có, chỉ khi mốc còn trống |
| 3 | Phân công phản biện đã có nút lưu và hộp xác nhận: có cần thêm chế độ xem không? | Có, cho đồng nhất |
| 4 | Có cho sửa nhiều mục cùng lúc không? | Có; mỗi mục lưu riêng |
