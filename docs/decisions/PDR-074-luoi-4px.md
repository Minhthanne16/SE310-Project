# PDR-074 · Đưa giá trị giao diện về lưới 4px

- Trạng thái: đã chốt (2026-12-01), theo yêu cầu của người dùng.
- Liên quan: [DESIGN.md](../DESIGN.md), [PDR-073](PDR-073-token-giao-dien-ba-lop.md), OQ-027, OQ-035, OQ-036, OQ-037.

> **Cập nhật 2026-12-01:** phần cỡ chữ (phần cỡ chữ của mục 1, mục 2, ý tiêu đề bảng 16px ở mục 8) đã được [PDR-076](PDR-076-thang-co-chu-theo-canvas.md) thay. Lưới 4px cho khoảng cách, kích thước, bo góc vẫn còn hiệu lực.

## Bối cảnh

CSS đã dựng và canvas dùng nhiều giá trị lẻ (13, 13.5, 14.5, 15px; bo 9 và 10px; khoảng cách 10, 14, 18px). Quy tắc thang 4px trước đây chỉ áp cho khai báo mới.

## Quyết định

1. Cỡ chữ, khoảng cách, kích thước, vị trí, bo góc và cỡ biểu tượng là bội số của 4, áp cho cả phần đã dựng.
2. Cỡ chữ: 14–17px thành 16px; từ 13.5px trở xuống thành 12px; 18 thành 20, 22 thành 24, 26 thành 28, 30 thành 32.
3. Bo góc: nút và ô nhập 8px, khối 12px, thẻ 16px, viên thuốc 999px.
4. Khoảng cách và kích thước làm tròn về bội 4 gần nhất, ở giữa thì làm tròn lên.
5. Ngoại lệ: 1px và 2px, bóng đổ, `letter-spacing`, điều kiện `@media`; màu inline và mã mẫu trong `features/products/` giữ nguyên.
6. Gộp nền `#fdf1d8` vào `--warn-bg`.
7. Do chữ to hơn: sidebar rộng 256px (trước 232px), cột tuần của Gantt rộng tối thiểu 40px và cuộn ngang.

8. Bổ sung cùng ngày theo phản hồi của người dùng: tiêu đề bảng 16px; dòng mô tả gói vào `InfoTip` (nút ⓘ cạnh tiêu đề), thay cho khối nền info đã thử trước đó; bộ lọc vai trò ở tab Giảng viên dùng `app-segmented`.

## Hệ quả

- Giao diện thay đổi thấy được: chữ nội dung, bảng, nút to hơn; chữ chip và chú thích nhỏ đi một chút.
- Canvas Claude Design và `DESIGN/03` còn ghi số cũ; khi lệch, `index.css` và quyết định này được ưu tiên.
- Lệnh kiểm tra lưới ở `DESIGN.md`.
