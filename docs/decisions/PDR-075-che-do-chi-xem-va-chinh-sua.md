# PDR-075 · Chế độ chỉ xem và chỉnh sửa

- Trạng thái: đã chốt (2026-12-01), theo yêu cầu của người dùng.
- Liên quan: [DESIGN.md](../DESIGN.md#chế-độ-chỉ-xem-và-chỉnh-sửa-bắt-buộc-cho-mọi-thao-tác-crud), [PDR-056](PDR-056-thong-bao-thao-tac-bang-toast.md), [plan](../plan/che-do-xem-va-chinh-sua.md).

> **Cập nhật 2026-12-01:** chữ trên chip đổi từ "Chế độ chỉ xem" thành "Chỉ xem" ([PDR-076](PDR-076-thang-co-chu-theo-canvas.md)).

## Bối cảnh

Nhiều mục cho sửa ngay khi mở trang; vai trò giảng viên trong đợt lưu ngay khi bấm ô tick.

## Quyết định

1. Mọi mục **sửa dữ liệu đã có** mở ở chế độ chỉ xem: ô nhập bị khóa, chip "Chỉ xem" cạnh tiêu đề, nút **Chỉnh sửa** cùng dòng tiêu đề.
2. Trong chế độ sửa, **Hủy** và **Lưu** nằm cùng chỗ với nút Chỉnh sửa. Không lưu tự động; thay đổi nằm trong bản nháp cho tới khi bấm Lưu (gồm cả vai trò giảng viên).
3. Lưu thành công thì về chỉ xem. Lưu lỗi (kể cả lỗi một phần) thì ở lại chế độ sửa, giữ phần chưa lưu.
4. Hủy khi có thay đổi thì hỏi "Bỏ thay đổi?". Bấm sang chỗ khác làm rời mục (liên kết, tab, mục con, đăng xuất, Mở/Kết thúc đợt) thì hỏi "Lưu thay đổi?" (Ở lại / Không lưu / Lưu); tải lại hoặc đóng trang thì trình duyệt cảnh báo. Bấm trong cùng trang thì không hỏi.
5. Mục còn trống hoàn toàn thì mở sẵn chế độ sửa (đợt Nháp chưa có mốc nào); lưu xong về chỉ xem.
6. Mục bị khóa theo nghiệp vụ vẫn hiện chip "Chỉ xem" và nút Chỉnh sửa ở trạng thái tắt, lý do đặt ngay dưới tiêu đề (đổi ngày 2026-12-01 theo bình luận của người dùng trên canvas; trước đó là không hiện nút).
7. Mỗi mục sửa và lưu độc lập.
8. Quy tắc áp cho mọi thao tác CRUD làm sau này.

## Không áp dụng

Form tạo mới, hộp thoại hoặc ngăn kéo người dùng chủ động mở để nhập, ô tìm kiếm và bộ lọc, form nộp bài và nhận xét mới. Xóa và gỡ vẫn dùng hộp xác nhận.

## Hệ quả

- Đã áp: thông tin đợt (gộp số đề tài mỗi giảng viên và số sinh viên mỗi nhóm, lưu chung một lần), mốc thời gian, cấu hình điểm, vai trò giảng viên, phân công phản biện trong tab Đánh giá.
- Chưa chặn nút Quay lại của trình duyệt.
- Lưu phân công phản biện, hoặc cấu hình điểm có chọn "lưu làm mặc định", từ hộp hỏi vẫn qua hộp xác nhận riêng; xác nhận xong người dùng bấm lại chỗ muốn đến.
- Phím mũi tên, Home, End trên tab đợt cũng hỏi như khi bấm.
- Mục bị khóa trong lúc đang sửa (đổi trạng thái đợt) thì thoát chế độ sửa.
- Đang có vai trò chưa lưu thì khóa "Nhập vai trò từ Excel"; gỡ giảng viên thì bỏ phần nháp của người đó.
- Các lệnh lưu trong tab Cấu hình chạy lần lượt để không ghi đè nhau.
