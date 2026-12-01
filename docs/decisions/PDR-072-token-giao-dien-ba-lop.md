# PDR-072: Token giao diện chia ba lớp

## Trạng thái

Đã chấp nhận theo yêu cầu trực tiếp của người dùng ngày 2026-12-01.

## Bối cảnh

`:root` trong `app/frontend/src/index.css` trước đây là một danh sách token phẳng chứa thẳng giá trị màu. Một số tệp (`submissions.css`, `rounds.css`, `index.css`) còn viết màu thẳng trong quy tắc, và thành phần dùng chung không có token riêng để chỉnh.

## Quyết định

1. Token chia ba lớp trong `index.css`:
   - **Nguyên thủy** `--p-*`: giá trị thô, nằm giữa hai dấu `PRIMITIVE:START` và `PRIMITIVE:END`. Đây là nơi duy nhất được viết màu trực tiếp.
   - **Ngữ nghĩa:** tên theo mục đích, trỏ về lớp nguyên thủy. Giữ toàn bộ tên cũ, nên CSS đang có không phải đổi tên.
   - **Thành phần:** `--button-*`, `--chip-*`, `--table-*`, `--card-*`, `--dialog-*`, `--drawer-*`, `--empty-*`, `--field-*`, `--toast-*`, trỏ về lớp ngữ nghĩa, chỉ cho thành phần dùng chung.
2. Mã mới dùng token ngữ nghĩa (hoặc token thành phần khi viết chính thành phần đó), không dùng `--p-*`, không viết màu thẳng. Quy tắc chi tiết ở [DESIGN.md](../DESIGN.md#token-ba-lớp).
3. Thêm sáu token ngữ nghĩa thay cho màu viết thẳng: `--current-week-bg`, `--submission-warn-bg`, `--legacy-focus-tint`, `--legacy-hover-bg`, `--legacy-error-line`, `--legacy-error-ink`. (Token thứ bảy `--suggest-bg-hover` được bỏ cùng ngày khi nút "Dùng ngày gợi ý" chuyển sang `app-button app-button-small`.) (`--submission-warn-bg` được bỏ theo [PDR-073](PDR-073-luoi-4px.md).)
4. Thành phần dùng chung được đặc tả tại [DESIGN/04](../DESIGN/04-dac-ta-thanh-phan.md), ghi đúng hiện trạng.

## Hệ quả

- Đổi bảng màu sửa ở lớp nguyên thủy; đổi một thành phần sửa ở token thành phần.
- Lệnh kiểm tra màu viết thẳng ở `DESIGN.md` dựa vào hai dấu `PRIMITIVE`, nên không được xóa hay đổi tên chúng.
- Quyết định này chỉ tổ chức lại token, không chốt thiết kế mới. Các điểm chưa chốt: [OQ-034 đến OQ-037](../OPEN_QUESTIONS.md).
- Chưa so sánh hình ảnh trên trình duyệt để xác nhận giao diện không đổi.
