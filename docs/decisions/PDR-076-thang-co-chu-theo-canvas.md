# PDR-076 · Hệ thống thiết kế theo canvas, thống nhất cỡ chữ

- Trạng thái: đã chốt (2026-12-01), theo yêu cầu của người dùng.
- Liên quan: [DESIGN.md](../DESIGN.md), [PDR-073](PDR-073-token-giao-dien-ba-lop.md), [PDR-074](PDR-074-luoi-4px.md), [PDR-075](PDR-075-che-do-chi-xem-va-chinh-sua.md), OQ-027.

## Bối cảnh

Ngày 2026-12-01 người dùng duyệt canvas Claude Design và yêu cầu viết lại `DESIGN.md`, dựng lại hệ thống thiết kế dựa trên canvas, đặc biệt là thống nhất cỡ chữ. Thang 4px của PDR-074 làm chữ nội dung, bảng, nút thành 16px, to hơn canvas.

## Quyết định

1. Thang cỡ chữ theo vai trò: 12 (chip, chú thích, phụ trợ), 14 (nội dung, bảng, ô nhập, nút, menu), 16 (nhấn mạnh, tiêu đề mục con, tab cấp trang), 18 (tiêu đề mục), 20 (tiêu đề hộp thoại), 28 (h1 trang). Cỡ trang trí 36px trở lên được giữ. Token `--font-size-*` trong `index.css`.
2. Chữ nội dung mặc định đổi từ 16px sang 14px; tiêu đề cột bảng 14px đậm 600.
3. Quyết định này **thay phần cỡ chữ** của PDR-074 (phần cỡ chữ của mục 1, mục 2 và ý "tiêu đề bảng 16px" ở mục 8). Khoảng cách, kích thước, bo góc vẫn theo lưới 4px.
4. Phông giao diện đổi từ Be Vietnam Pro sang Inter (subset `vietnamese`), theo canvas. JetBrains Mono giữ nguyên.
5. Chip của chế độ chỉ xem (PDR-075) ghi **"Chỉ xem"** như canvas, thay "Chế độ chỉ xem".
6. Hộp thoại bo 16px, đệm 24px.
7. Thêm CSS cho dòng lý do khóa (`app-lock-note`) và bộ lọc (`app-filter*`); gắn vào màn ở bước sau.

## Hệ quả

- Chữ toàn ứng dụng nhỏ và gọn hơn, đổi phông.
- Canvas còn cỡ lẻ (13, 13.5, 14.5, 15, 30px) và bo 10, 14px: quy về thang và lưới; `index.css` được ưu tiên. `DESIGN/03` còn ghi số cũ.
- Ô nhập 14px: Safari trên iOS tự phóng to khi focus ô chữ nhỏ hơn 16px; chưa xử lý.
