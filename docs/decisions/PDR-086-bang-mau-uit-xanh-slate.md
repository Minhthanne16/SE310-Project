# PDR-086 — Bảng màu UIT xanh và nền slate

Ngày: 2026-12-17. Trạng thái: áp dụng.

## Quyết định

- Đổi lớp nguyên thủy trong `app/frontend/src/index.css` từ thang xám trung tính và nhấn lime `#d4f26a` sang thang slate (`#f8fafc` nền, `#e2e8f0` viền, `#0f172a` chữ) và xanh UIT `#0054a6` (hover `#003f7f`).
- Thêm token ngữ nghĩa `--primary`, `--primary-hover`. Nút chính (`--button-primary-bg`), liên kết và vòng focus dùng màu này thay cho `--ink`. `--accent` thành xanh trời `#7dd3fc`.
- Bo góc thẻ và bảng từ 16px xuống 12px (`--radius-card`); ô nhập và nút giữ 8px.
- Màu trạng thái (xanh lá, vàng, đỏ, tím, ngọc) giữ nguyên để chữ trên chip còn đạt tương phản WCAG AA; không dùng `#10B981`, `#F59E0B`, `#EF4444` làm màu chữ.
- Phông Inter, thang cỡ chữ và lưới 4px (PDR-074, PDR-076) không đổi.

## Lý do

Yêu cầu nhận diện UIT và phong cách sạch, hiện đại. Toàn bộ giao diện dùng token, nên đổi giá trị ở một nơi.

## Chưa làm

Chưa dựng lại bố cục từng màn hình; chưa có logo UIT chính thức (xem `DESIGN.md`).
