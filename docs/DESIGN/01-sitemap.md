# 01 · Sitemap phân tầng

Canvas: artboard "Sitemap phân tầng" (`project/Main.dc.html`). Route là gợi ý theo Next.js App Router; đổi được nếu nhóm thống nhất khác. Tên artboard là tên file trên canvas.

```text
Tầng 0  QLKLTN
  └─ Trang chủ công khai (/) ──► Đăng nhập (/login) ──► Điều hướng theo vai trò
Tầng 1  Chung · Sinh viên · Giảng viên · Giáo vụ
Tầng 2  Màn chính (mục trong sidebar)
Tầng 3  Màn con, tab, popup, trạng thái
```

Ký hiệu tầng 3: **trang riêng** (một màn trên canvas) · *tab / khối* (nằm trong trang) · popup / ngăn kéo / trạng thái (không có URL riêng).

## Khung chung

- Mọi trang sau đăng nhập có sidebar cố định theo vai trò (rộng 256px, thu gọn được ở một số màn), thẻ tài khoản ở đáy mở menu **Xem hồ sơ / Đăng xuất**, thanh trên có **chuông thông báo** và avatar. Chi tiết ở file 02.
- Trang chủ, Hồ sơ cá nhân, Chuông thông báo, Không gian đề tài dùng chung giữa các vai trò, chỉ khác dữ liệu và quyền.
- Đăng nhập, Quên mật khẩu không có sidebar.
- Trang `/` công khai tra cứu đề tài đã hoàn tất theo [PDR-081](../decisions/PDR-081-trang-chu-cong-khai-uit-dkkltn.md); đây là điểm vào trước đăng nhập, không thuộc sidebar theo vai trò.
- **Đã dựng trong repo (frontend):** khung sidebar theo vai trò cho `/sv`, `/gv`, `/giao-vu` và `/ho-so` (`app/frontend/src/features/navigation/`). Mục menu chưa có trang thật hiển thị biến thể "Đang xây dựng" của Trang404 qua route `app/frontend/app/(protected)/<vai-trò>/[...slug]`; trang thật đặt tại `app/frontend/app/(protected)/<vai-trò>/<mục>/page.tsx` được ưu tiên. `/quen-mat-khau` (`ForgotPasswordPage`) và chuông thông báo trên thanh trên (`NotificationBell` trong `AppShell`) đã dựng. `/giao-vu/hoi-dong` và `/gv/hoi-dong` đã dựng trên API thật (P06, [PDR-063](../decisions/PDR-063-hoi-dong-va-lich-bao-ve.md)); `/giao-vu/hoi-dong` sẽ bỏ theo [PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md).

## Tầng 1 · Chung

### Đăng nhập
- Route gợi ý: `/login` (đã dựng trong repo)
- Artboard: `DangNhap`
  - Quên mật khẩu, route `/quen-mat-khau` _(trang riêng)_
  - Đặt mật khẩu mới từ liên kết _(popup / trạng thái)_
  - Liên kết hết hạn hoặc đã dùng _(popup / trạng thái)_
  - Sai email hoặc mật khẩu _(popup / trạng thái)_
  - Bắt buộc đổi mật khẩu lần đầu _(popup / trạng thái)_

### Trang chủ
- Route gợi ý: `/sv · /gv · /giao-vu`
- Artboard: `TrangChu`
  - Danh sách thẻ đợt của tôi _(tab / khối)_
  - Chi tiết đợt: việc cần làm _(tab / khối)_
  - Bảng thông báo (lọc, tìm, mở) _(tab / khối)_
  - Gantt đợt (GanttDot) _(tab / khối)_

### Hồ sơ cá nhân
- Route gợi ý: `/ho-so`
- Artboard: `HoSo · HoSo-GV · HoSo-GiaoVu`
  - Sửa ngày sinh, SĐT, email phụ, ảnh _(tab / khối)_
  - Đổi mật khẩu _(popup / trạng thái)_ (`POST /api/auth/change-password`, xem [PDR-051](../decisions/PDR-051-ho-so-anh-dai-dien-va-chuong-thong-bao.md))
  - Hoạt động đăng nhập _(tab / khối)_

### Chuông thông báo
- Route gợi ý: `(menu ở thanh trên)`
- Artboard: `ThongBaoMenu`
  - Thông báo tự động và được gửi _(tab / khối)_
  - Đánh dấu đã đọc · lọc Chưa đọc _(tab / khối)_

### Trang 404
- Route gợi ý: `/404`
- Artboard: `Trang404`
  - Mục chưa làm, không tìm thấy trang _(popup / trạng thái)_

## Tầng 1 · Sinh viên

> **Cập nhật 2026-12-19 ([PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md)):** bỏ Trang chủ `/sv` và ba mục sidebar Đăng ký đề tài (`/sv/dang-ky`), Đơn đăng ký của tôi (`/sv/don-dang-ky`), Đề tài của tôi (`/sv/de-tai`). Sidebar Sinh viên chỉ còn "Đợt khóa luận" và "Không gian đề tài" (ẩn khi chưa có đề tài dùng được); logo và đăng nhập về landing `/`. Route cũ chuyển hướng (bảng ở PDR-089). Mô tả canvas cũ của các trang bỏ nằm trong file 03 (giữ làm lịch sử).

### Trang chủ (landing `/`, chế độ Sinh viên đã đăng nhập)
- Route: `/` _(trang công khai của PDR-081; Sinh viên đăng nhập thấy thêm khối làm việc)_
- Artboard: chưa có canvas
  - Khối "Khóa luận của bạn" thay hero: thẻ đợt hiện tại (tên, trạng thái, mốc đang chạy, 3 thông báo mới nhất), một nút chính theo giai đoạn, "Việc cần làm" _(tab / khối)_
  - Kho đề tài các năm giữ nguyên bên dưới _(tab / khối)_
  - Header: chuông thông báo, Hồ sơ, Đăng xuất _(tab / khối)_

### Trang đợt
- Route: `/sv/dot/{id}` _(trang riêng, không có mục sidebar riêng cho từng đợt; vào từ thẻ đợt ở landing)_
- Artboard: chưa có canvas (dựa `SV-DangKy`, `DonDangKy`, `GV-ChiTietDot`)
  - Tổng quan: tiến độ và mốc, thông báo của đợt _(tab / khối)_
  - Đề tài: lời mời giữ chỗ, danh sách đề tài để ghi danh, nút "Gửi đề xuất" _(tab / khối)_
  - Đề xuất của tôi: chờ GV duyệt · đã đăng ký · bị từ chối, hủy đơn đang chờ _(tab / khối)_
  - Thành viên: Giảng viên và Sinh viên của đợt, tìm theo tên, lọc Giảng viên theo bộ môn _(tab / khối)_
  - Chi tiết đề tài và ghi danh `/sv/dang-ky/{id}` _(trang riêng)_
  - Ghi danh (đại diện nhóm), đề xuất đề tài mới, hủy ghi danh _(popup / trạng thái)_

### Không gian đề tài
- Route: `/de-tai/{id}` _(vào từ dải "Đề tài của nhóm" ở trang đợt, nút chính ở landing hoặc mục sidebar "Không gian đề tài")_
- Artboard: `KhongGianDeTai`
  - Khung tiến độ 6 chặng _(tab / khối)_
  - Tổng quan đề tài _(tab / khối)_
  - Thông báo của nhóm _(tab / khối)_
  - Hoạt động: đề cương, giữa kỳ, cuối kỳ _(tab / khối)_
  - Nộp bài (PDF, nộp trễ) _(popup / trạng thái)_
  - Chốt bản cuối _(popup / trạng thái)_
  - Điểm số và kết quả _(tab / khối)_
  - Hủy ghi danh _(popup / trạng thái)_

## Tầng 1 · Giảng viên

> **Cập nhật 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** sidebar Giảng viên còn Trang chủ, Đề tài đang hướng dẫn, Đề xuất từ SV, Phản biện, Hội đồng. Bỏ `/gv/lich-su`, `/gv/thong-bao/gui`, `/gv/huong-dan` và trang tổng hợp `/gv/de-tai` (đích chuyển hướng liên kết cũ còn mở ở [OQ-041](../OPEN_QUESTIONS.md)(g)). Mô tả canvas cũ của các trang bỏ nằm trong file 03 (giữ làm lịch sử).

**Nhóm menu: Đề tài**

### Trang chủ
- Route gợi ý: `/gv`
- Artboard: `TrangChu`
  - Thẻ các đợt GV tham gia, bấm vào `/gv/dot/{id}` _(tab / khối)_
  - Việc cần xử lý, Bảng thông báo, Gantt _(tab / khối)_
  - Soạn thông báo _(popup / trạng thái)_

### Trang đợt của Giảng viên
- Route: `/gv/dot/{id}` _(trang riêng, không có mục sidebar; vào từ thẻ đợt ở Trang chủ)_
- Artboard: chưa có canvas
  - Tab Tổng quan: mốc, Gantt, hạn gửi đề tài, số đề tài so với mức, vai trò HD/PB/HĐ _(tab / khối)_
  - Tab Đề tài của tôi: danh sách và nút Gửi đề tài (đợt gắn sẵn) _(tab / khối)_
  - Gửi / sửa đề tài kèm chọn Sinh viên giữ chỗ _(popup / trạng thái)_
  - Tab Sinh viên: ai có nhóm, chưa có nhóm, đang được giữ chỗ _(tab / khối)_
  - Tab Đề xuất từ SV _(tab / khối)_
  - Tab Thông báo: đọc, gửi cho mọi nhóm mình hướng dẫn hoặc chọn nhóm _(tab / khối)_

### Đề tài đang hướng dẫn
- Route: `/gv/dang-huong-dan` (tạm, chọn khi ghi tài liệu; không dùng lại `/gv/de-tai`)
- Artboard: chưa có canvas
  - Lọc chương trình, đợt _(tab / khối)_
  - Bảng mỗi dòng một nhóm: các chặng nộp, điểm, huy hiệu Mới, số yêu cầu chờ _(tab / khối)_
  - Side panel nhóm: tiến độ, yêu cầu mở, sự kiện mới nhất, Mở không gian đề tài, Gửi thông báo cho nhóm _(popup / trạng thái)_

### Đề xuất từ SV
- Route gợi ý: `/gv/de-xuat`
- Artboard: `GV-DeXuat`
  - Lọc đợt _(tab / khối)_
  - Chờ duyệt · Đã xử lý _(tab / khối)_
  - Chấp nhận _(popup / trạng thái)_
  - Từ chối kèm lý do _(popup / trạng thái)_

**Nhóm menu: Đánh giá**

### Phản biện
- Route gợi ý: `/gv/phan-bien`
- Artboard: `GV-PhanBien`
  - Lọc Chưa chấm _(tab / khối)_
  - Không gian đề tài (GV): chấm PB, nhận xét PB _(trang riêng)_

### Hội đồng
- Route gợi ý: `/gv/hoi-dong`
- Artboard: `GV-HoiDong`
  - Thông tin hội đồng, lịch, phòng _(tab / khối)_
  - Không gian đề tài (GV): chấm hội đồng _(trang riêng)_
  - Thư ký nhập điểm; Chủ tịch có quyền sửa phiếu hội đồng theo PDR-066 (phạm vi khi không lệch còn OQ-034(a)) _(tab / khối)_

## Tầng 1 · Giáo vụ

> **Cập nhật 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** mỗi đợt một trang `/giao-vu/dot/{id}`; bỏ `/giao-vu?dot=`, `/giao-vu/phan-bien`, `/giao-vu/hoi-dong`, `/giao-vu/ket-qua`, `/giao-vu/thong-bao/gui`. Sidebar Giáo vụ còn Trang chủ, Đợt khóa luận, Phiếu đánh giá, Người dùng, Đề tài, Thống kê. Phản biện, hội đồng, xác nhận/công bố kết quả làm trong trang đợt (tab Đánh giá, tab Đề tài).

**Nhóm menu: Quản lý**

### Trang chủ
- Route gợi ý: `/giao-vu`
- Artboard: `TrangChu`
  - Cần xử lý (mọi đợt, bấm dòng mở đúng tab của trang đợt; việc một nút làm ngay trên dòng) _(tab / khối)_
  - Mới cập nhật (khoảng 10 dòng, chỉ sự kiện dẫn tới việc của Giáo vụ) _(tab / khối)_
  - Thẻ các đợt (cả đợt Nháp), bấm vào `/giao-vu/dot/{id}` _(tab / khối)_

### Đợt khóa luận
- Route gợi ý: `/giao-vu/dot`
- Artboard: `GiaoVu-DanhSachDot`
  - Tạo đợt · Sao chép từ đợt cũ _(popup / trạng thái)_
  - Mở đợt (gửi thông báo) _(popup / trạng thái)_
  - Chi tiết đợt `/giao-vu/dot/{id}` (trang duy nhất của đợt) _(trang riêng)_
  - Tab Tiến độ (Gantt) _(tab / khối)_
  - Tab Thông báo: danh sách thông báo của đợt, soạn gửi toàn đợt _(tab / khối)_
  - Xuất hồ sơ đợt (popup tick chọn sheet và thư mục PDF, đề xuất tạm; .zip, hoặc .xlsx khi chỉ chọn sheet: Excel bốn sheet + bản khóa luận cuối); hai trạng thái: không khóa (đã xác nhận hết đề tài) và khóa (còn N đề tài chưa xác nhận: ô Điểm chi tiết và PDF mờ, kèm liên kết sang tab Đề tài lọc "Chưa xác nhận"; API trả 409; quyết định 2026-12-06 14:41, giả định tạm OQ-042) _(popup / trạng thái)_
  - Tab Cấu hình mốc, Cho nộp trễ _(tab / khối)_
  - Tab Giảng viên · Sinh viên (nhập tệp xlsx/csv, hiện email và trạng thái tài khoản) _(tab / khối)_
  - Tab Đề tài (`?tab=de-tai`), chip giai đoạn của đợt _(tab / khối)_
  - Đóng & công bố danh sách đề tài (không hoàn tác) _(popup / trạng thái)_
  - ~~Xuất danh sách (Excel hai danh sách)~~ bỏ 2026-12-06, gộp vào Xuất hồ sơ đợt (PDR-079) _(popup / trạng thái)_
  - Xóa đợt Nháp _(popup / trạng thái)_

### Phiếu đánh giá
- Route gợi ý: `/giao-vu/phieu-danh-gia`
- Artboard: `GiaoVu-PhieuDanhGia`
  - Tạo / sửa mẫu phiếu _(popup / trạng thái)_
  - Gán mẫu cho HD, PB, hội đồng theo đợt _(tab / khối)_

### Người dùng
- Route gợi ý: `/giao-vu/nguoi-dung`
- Artboard: `GiaoVu-NguoiDung`
  - Thêm / sửa theo vai trò _(popup / trạng thái)_
  - Nhập Excel/CSV (kiểm tra, bỏ dòng lỗi theo PDR-055) _(popup / trạng thái)_
  - Đặt lại mật khẩu _(popup / trạng thái)_
  - Xóa · vô hiệu hóa _(popup / trạng thái)_

### Đề tài
- Route gợi ý: `/giao-vu/de-tai`
- Artboard: `GiaoVu-DeTai`
  - Lọc đợt, GVHD, trạng thái _(tab / khối)_
  - Chi tiết đề tài _(trang riêng)_
  - Tab Tổng quan · Báo cáo · Điểm · Lịch sử _(tab / khối)_
  - Dòng trạng thái công bố, liên kết sang Chi tiết đợt tab Đề tài _(khối)_

**Nhóm menu: Đánh giá**

### Thống kê
- Route gợi ý: `/giao-vu/thong-ke`
- Artboard: `GiaoVu-ThongKe`
  - Đề tài theo trạng thái, 6 chặng _(tab / khối)_
  - Số đề tài từng GV _(tab / khối)_
  - Phân bố điểm _(tab / khối)_
  - Dòng chỉ dẫn "Xuất ở trang đợt › Xuất hồ sơ đợt" (2026-12-06: bỏ nút xuất bảng điểm, PDR-079) _(tab / khối)_

> **Đã triển khai 2026-12-07 (PDR-079 P1–P9, nhánh `phuc`):** route Giáo vụ `/giao-vu`, `/giao-vu/dot/{id}` (tab Thông báo, nút Xuất hồ sơ đợt), route cũ `/giao-vu?dot=`, `/giao-vu/phan-bien`, `/giao-vu/hoi-dong`, `/giao-vu/ket-qua`, `/giao-vu/thong-bao/gui` chuyển hướng; Giảng viên `/gv/dot/{id}` (năm tab), `/gv/dang-huong-dan`, route cũ `/gv?dot=`, `/gv/de-tai`, `/gv/huong-dan`, `/gv/lich-su` chuyển hướng, `/gv/thong-bao/gui` về `/gv`. Sidebar hai vai trò theo canvas TrangChu.
