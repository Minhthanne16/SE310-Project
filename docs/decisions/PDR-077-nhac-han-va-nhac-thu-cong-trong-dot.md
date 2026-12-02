# PDR-077 · Nhắc trước hạn, nhắc thủ công và số liệu người tham gia trong chi tiết đợt

- Trạng thái: đã chốt (2026-12-01). Người dùng yêu cầu làm các chức năng chỉ có trên canvas đã duyệt của màn Chi tiết đợt; hành vi lấy theo script canvas `GiaoVu-DotKhoaLuan`. Phần canvas không định nghĩa nằm ở [OQ-040](../OPEN_QUESTIONS.md), vẫn mở: các ý đánh dấu **(tạm, chờ người dùng xác nhận)** dưới đây chỉ mô tả cách đang chạy, chưa phải quyết định.
- Liên quan: [PDR-034](PDR-034-sao-chep-khung-cau-hinh-dot.md), [PDR-064](PDR-064-dong-dang-ky-va-luu-trang-thai-het-han.md), [PDR-069](PDR-069-so-sinh-vien-toi-da-moi-nhom.md), [PDR-070](PDR-070-vai-tro-giang-vien-trong-dot.md), [DESIGN/03](../DESIGN/03-dac-ta-man-hinh.md).

## Quyết định

1. **Nhắc trước hạn theo mốc:** mỗi mốc có `1`, `3`, `7` ngày hoặc `Không nhắc`. Đợt tạo mới: Báo cáo cuối kỳ 7 ngày, tám mốc còn lại 3 ngày. Đợt sao chép lấy theo đợt nguồn. Đợt đã có trước thay đổi này là `Không nhắc` cho đến khi Giáo vụ chọn **(tạm, chờ người dùng xác nhận: OQ-040d)**.
2. Chỉ đợt `Đang diễn ra` được nhắc. Ngày tính theo giờ Việt Nam; cửa sổ gửi từ N ngày trước ngày kết thúc đến hết ngày kết thúc. Chưa đến cửa sổ hoặc đã qua hạn thì không gửi.
3. Người nhận theo "Thông báo cho" của mốc, bỏ tài khoản vô hiệu hóa. Giảng viên chỉ nhận khi có vai trò ở mục đó trong đợt; vai trò ứng với từng mốc **(tạm, chờ người dùng xác nhận: OQ-040a)**. Không xét hạn nộp trễ và không bỏ người đã nộp xong **(tạm, chờ người dùng xác nhận: OQ-040c)**.
4. Mỗi người nhận tối đa **một lần** cho mỗi mốc và ngày kết thúc. Đổi ngày kết thúc thì được nhắc lại cho ngày mới; đổi số ngày nhắc không gửi lại.
5. **Nhắc thủ công** chỉ Giáo vụ, người nhận do máy chủ tính, mỗi người tối đa một lần mỗi ngày (giờ Việt Nam) cho mỗi loại trong một đợt:
   - *Sinh viên chưa có đề tài:* đợt `Đang diễn ra`; sinh viên không thuộc nhóm đang giữ đề tài. Đề xuất đang chờ duyệt vẫn tính là có đề tài; đề xuất bị từ chối hoặc đã hủy thì không.
   - *Giảng viên dưới mức tối thiểu:* chỉ trong mốc "GV gửi đề tài" và trước khi công bố danh sách; giảng viên có vai trò Hướng dẫn, đếm đề tài giảng viên gửi (không tính đề tài sinh viên đề xuất).
   - Cả hai nút gửi ngay một nội dung cố định, không mở màn soạn **(tạm, chờ người dùng xác nhận: OQ-040f)**.
6. Thông báo nhắc dùng loại `deadline`; nhắc tự động là của Hệ thống, nhắc thủ công ghi người gửi.
7. **Số sinh viên tối đa mỗi nhóm:** ô "Lưu làm mặc định cho chương trình" lưu số đang đặt; đợt tạo sau của chương trình lấy theo (đợt sao chép vẫn lấy theo đợt nguồn). Lưu mặc định cấu hình điểm không còn ghi đè số này, và ngược lại.
8. **Cột và khối số liệu:**
   - Tab Giảng viên, "Đề tài nhận / mức": đề tài GV gửi cộng đề xuất đã chấp nhận, so mức của đợt; cờ `Chưa gửi đề tài`, `Dưới tối thiểu`, `Vượt tối đa` cho giảng viên Hướng dẫn (đợt Nháp không gắn cờ).
   - Tab Sinh viên: cột Đề tài, Đăng ký, Trạng thái đề tài. Cột Đăng ký ghi "—" khi sinh viên chưa có đề tài và danh sách chưa công bố **(tạm, chờ người dùng xác nhận: OQ-040e)**.
   - Tab Đề tài: khối "Theo giảng viên · số đề tài đã gửi" (ẩn khi đợt Nháp), lọc dưới tối thiểu, nút nhắc khi còn nhắc được.
9. Hệ thống **chưa** gửi thông báo khi mốc mở hoặc khi hết hạn. Thông báo khi Giáo vụ đổi ngày mốc của đợt đang diễn ra do P08-S01 (nhánh `main`) gửi, độc lập với nhắc trước hạn ở đây. Chân biểu đồ tiến độ, nút lưu mốc (nay là "Lưu cấu hình mốc") và toast chỉ nói đúng việc đang làm.

## Hệ quả

- API: `RoundMilestoneDto.remindDaysBefore`; `PUT /api/rounds/{id}` nhận `saveGroupSizeAsProgramDefault`; `POST /api/rounds/{id}/reminders/unassigned-students` và `.../reminders/lecturers-below-min` trả `{ sent, alreadyRemindedToday }`, 404 khi không có đợt, 409 khi không còn ai để nhắc, ngoài hạn hoặc đã nhắc hôm nay.
- Database: cột `RoundMilestones.RemindDaysBefore`, bảng `ReminderDispatches` (migration `AddMilestoneReminders`).
- Tác vụ nền `MilestoneReminderJob` quét năm phút một lần.
