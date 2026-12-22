# 03 · Đặc tả từng màn

Mỗi mục: route gợi ý, trạng thái cần dựng (lấy từ prop trên canvas, mỗi giá trị là một case nên dựng và kiểm thử), hành vi, quy tắc nghiệp vụ đã chốt. Mọi dữ liệu trên canvas là dữ liệu mẫu.

Quy ước chung: chuỗi trạng thái chính của đề tài gồm Chờ GV duyệt, Đã đăng ký, Bị từ chối; không có Chờ Khoa duyệt hoặc WITHDRAWN. Riêng **đề xuất** bị nhóm hủy khi còn Chờ GV duyệt được giữ với trạng thái Đã hủy trong lịch sử theo PDR-012. Quyền kiểm tra ở backend.

> Từ 2026-12-01 ([PDR-075](../decisions/PDR-075-che-do-chi-xem-va-chinh-sua.md)): các mục sửa dữ liệu (cấu hình đợt, cấu hình điểm, vai trò giảng viên, phân công phản biện) mở ở chế độ chỉ xem, bấm **Chỉnh sửa** mới nhập được. Khi mô tả bên dưới hoặc canvas cho sửa ngay, quy tắc này được ưu tiên.

## Mục lục

- [Đăng nhập](#đăng-nhập) (DangNhap)
- [Quên mật khẩu](#quên-mật-khẩu) (QuenMatKhau)
- [Trang chủ](#trang-chủ) (TrangChu)
- [Gantt tiến độ đợt (thành phần)](#gantt-tiến-độ-đợt-thành-phần) (GanttDot)
- [Menu thông báo (chuông)](#menu-thông-báo-chuông) (ThongBaoMenu)
- [Hồ sơ cá nhân](#hồ-sơ-cá-nhân) (HoSo)
- [Trang 404](#trang-404) (Trang404)
- [Tìm đề tài (đăng ký)](#tìm-đề-tài-đăng-ký) (SV-DangKy)
- [Tìm đề tài (chưa mở đăng ký)](#tìm-đề-tài-chưa-mở-đăng-ký) (SV-DangKy-ChuaMo)
- [Chi tiết đề tài và ghi danh](#chi-tiết-đề-tài-và-ghi-danh) (SV-ChiTietDeTai)
- [Đề xuất đề tài (overlay)](#đề-xuất-đề-tài-overlay) (DeXuatModal)
- [Đơn đăng ký của tôi](#đơn-đăng-ký-của-tôi) (DonDangKy)
- [Không gian đề tài (sinh viên)](#không-gian-đề-tài-sinh-viên) (KhongGianDeTai)
- [Đề tài của tôi](#đề-tài-của-tôi) (GV-DeTai)
- [Đề xuất từ sinh viên](#đề-xuất-từ-sinh-viên) (GV-DeXuat)
- [Lịch sử đề tài](#lịch-sử-đề-tài) (GV-LichSuDeTai)
- [Nhóm hướng dẫn](#nhóm-hướng-dẫn) (GV-HuongDan)
- [Đề tài phản biện](#đề-tài-phản-biện) (GV-PhanBien)
- [Hội đồng bảo vệ (giảng viên)](#hội-đồng-bảo-vệ-giảng-viên) (GV-HoiDong)
- [Gửi thông báo (giảng viên)](#gửi-thông-báo-giảng-viên) (GV-ThongBao)
- [Danh sách đợt khóa luận](#danh-sách-đợt-khóa-luận) (GiaoVu-DanhSachDot)
- [Chi tiết đợt khóa luận](#chi-tiết-đợt-khóa-luận) (GiaoVu-DotKhoaLuan)
- [Mẫu phiếu đánh giá](#mẫu-phiếu-đánh-giá) (GiaoVu-PhieuDanhGia)
- [Quản lý người dùng](#quản-lý-người-dùng) (GiaoVu-NguoiDung)
- [Quản lý đề tài](#quản-lý-đề-tài) (GiaoVu-DeTai)
- [Chi tiết đề tài (giáo vụ)](#chi-tiết-đề-tài-giáo-vụ) (GiaoVu-ChiTietDeTai)
- [Giảng viên phản biện](#giảng-viên-phản-biện) (GiaoVu-PhanBien)
- [Hội đồng bảo vệ](#hội-đồng-bảo-vệ) (GiaoVu-HoiDong)
- [Kết quả](#kết-quả) (GiaoVu-KetQua)
- [Thống kê](#thống-kê) (GiaoVu-ThongKe)
- [Gửi thông báo (giáo vụ)](#gửi-thông-báo-giáo-vụ) (GiaoVu-ThongBao)
- [Không gian đề tài (góc nhìn giảng viên)](#không-gian-đề-tài-góc-nhìn-giảng-viên) (KhongGianDeTai-GV)

## Đăng nhập
- **Vai trò:** Chung
- **Route gợi ý:** `/login (đã dựng)`
- **Artboard:** `project/DangNhap.dc.html`
- **Mục đích:** Vào hệ thống bằng email và mật khẩu.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Đăng nhập"): Đăng nhập · Sai email hoặc mật khẩu · Đổi mật khẩu lần đầu

**Hành vi**

- Sai email hoặc mật khẩu: một dòng lỗi chung, không nói ô nào sai.
- Lần đăng nhập đầu: bắt buộc đổi mật khẩu trước khi vào hệ thống.
- Màn đổi mật khẩu lần đầu tự gửi mã xác thực 6 chữ số tới email của tài khoản; có ô "Mã xác thực" và nút "Gửi lại mã" đếm ngược 60 giây. Nút đổi mật khẩu chỉ bật khi mật khẩu đạt quy tắc và mã đủ 6 số. *(Bổ sung theo PDR-003, chưa có trên canvas.)*
- Liên kết "Quên mật khẩu" sang màn riêng.

**Quy tắc nghiệp vụ**

- Mật khẩu mới theo `passwordRules` đã có trong repo.
- Mã xác thực có hiệu lực 10 phút, dùng một lần, sai 5 lần thì bị hủy (xem [PDR-003](../decisions/PDR-003-otp-kich-hoat-qua-email.md)).
- Ghi chú triển khai frontend: panel trái chỉ hiện tên khoa (chưa có "Đợt hiện tại" vì chưa có API và đây là trang công khai). Giữ bước mã OTP khi đổi mật khẩu lần đầu (PDR-003) và lỗi theo từng ô, khác artboard.
- Ghi chú (2026-11-07, [PDR-055](../decisions/PDR-055-mat-khau-giang-vien-giao-vu-va-nhap-excel.md)): bước mã xác thực chỉ hiện với sinh viên; giảng viên, giáo vụ phải đổi mật khẩu lần đầu (ví dụ sau khi Giáo vụ đặt lại về mã) chỉ nhập mật khẩu mới.

## Quên mật khẩu
- **Vai trò:** Chung
- **Route gợi ý:** `/quen-mat-khau`
- **Artboard:** `project/QuenMatKhau.dc.html`
- **Mục đích:** Nhập email để nhận liên kết đặt lại, rồi đặt mật khẩu mới từ liên kết.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Nhập email"): Nhập email · Email không tồn tại *(chỉ có trên canvas, không triển khai theo PDR-037)* · Đã gửi liên kết · Đặt mật khẩu mới · Liên kết hết hạn · Liên kết đã được dùng · Đã đổi mật khẩu

**Hành vi**

- Email đúng định dạng: luôn hiện cùng thông báo “Nếu email thuộc hệ thống, bạn sẽ nhận liên kết đặt lại mật khẩu”, kể cả khi không có tài khoản; chỉ gửi thư khi có tài khoản đủ điều kiện. Email sai định dạng được báo lỗi định dạng.
- Sau khi gửi yêu cầu: hướng dẫn kiểm tra hộp thư mà không xác nhận tài khoản có tồn tại.
- Liên kết hết hạn và liên kết đã được dùng là hai trạng thái riêng, đều có cách xin liên kết mới.

**Quy tắc nghiệp vụ**

- Liên kết có hiệu lực 30 phút, dùng một lần.
- Chỉ gửi liên kết cho tài khoản đang hoạt động và đã kích hoạt; tài khoản vô hiệu hóa/chưa kích hoạt cũng thấy phản hồi trung tính và được hướng dẫn liên hệ Giáo vụ theo [PDR-045](../decisions/PDR-045-chi-tai-khoan-hoat-dong-da-kich-hoat-duoc-tu-dat-lai-mat-khau.md).
- Phản hồi màn hình và API không phân biệt email có/không có tài khoản theo [PDR-037](../decisions/PDR-037-phan-hoi-trung-tinh-khi-quen-mat-khau.md); giới hạn 60 giây, 5/giờ/email và 20/giờ/nguồn theo [PDR-044](../decisions/PDR-044-gioi-han-yeu-cau-dat-lai-mat-khau.md) vẫn dùng phản hồi trung tính khi bị giới hạn.
- Không dùng được email: giáo vụ đặt lại mật khẩu (xem Người dùng).
- Ghi chú triển khai (2026-11-07): dùng API thật theo [PDR-052](../decisions/PDR-052-hop-dong-quen-mat-khau-va-lich-su-tai-khoan.md). Liên kết dạng `/quen-mat-khau#token=…`; trang đọc token rồi xóa khỏi thanh địa chỉ. Có đủ các màn Nhập email · Đã gửi liên kết (nút gửi lại đếm 60 giây) · Đặt mật khẩu mới · Liên kết hết hạn · Liên kết đã được dùng · Đã đổi mật khẩu; thêm màn "Liên kết không còn hiệu lực" cho token sai hoặc tài khoản đã thay đổi sau khi phát. Màn nhập email luôn có ghi chú liên hệ Giáo vụ khi không nhận được thư (PDR-045), giống nhau cho mọi email.

## Trang chủ

> **Cập nhật 2026-12-19 ([PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md)):** Sinh viên không còn Trang chủ `/sv`; thẻ đợt, việc cần làm và thông báo mới nhất nằm ở khối "Khóa luận của bạn" của landing `/`. Xem mục "Thay đổi 2026-12-19" cuối file.

> **Cập nhật 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** Trang chủ Giáo vụ và Giảng viên đổi cấu trúc; xem mục "Thay đổi 2026-12-06" cuối file. Thẻ đợt mở thẳng trang đợt (`/giao-vu/dot/{id}`, `/gv/dot/{id}`), không còn `?dot=`.

- **Vai trò:** Chung (3 vai trò)
- **Route gợi ý:** `/sv · /gv · /giao-vu (một component, nhận vai trò từ phiên đăng nhập)`
- **Artboard:** `project/TrangChu.dc.html`
- **Mục đích:** Điểm vào sau đăng nhập: các đợt khóa luận của người dùng và việc cần làm.

**Trạng thái và prop trên canvas**

- `viewAs` (mặc định "Giảng viên"): Sinh viên · Giảng viên · Giáo vụ
- `view` (mặc định "Danh sách đợt"): Danh sách đợt · Chi tiết đợt

**Hành vi**

- Mở ra danh sách thẻ đợt người dùng được phân công. Bấm thẻ mới vào chi tiết đợt (việc cần làm, Bảng thông báo, Gantt). "← Tất cả đợt" quay về danh sách.
- Bảng thông báo: lọc theo nguồn (Tất cả, Từ giáo vụ, Tôi đã gửi), tìm theo tiêu đề hoặc người gửi, bấm để mở, "Xem thêm"; giảng viên và giáo vụ có "Soạn thông báo".
- Gantt đợt có nút thao tác theo vai trò.

**Quy tắc nghiệp vụ**

- SV thấy các đợt mình được thêm vào; GV thấy các đợt có tên mình; giáo vụ thấy cả đợt Nháp.
- Đợt Nháp chỉ giáo vụ thấy, GV và SV thấy sau khi giáo vụ mở đợt.
- Bảng thông báo không có trả lời, không có số người đã xem.
- Đây là bản thử nghiệm của danh sách thẻ đợt, chưa chốt hẳn.
- Ghi chú triển khai frontend (`/giao-vu`, `/gv`, `/sv`): Trang chủ của cả ba vai trò đã dựng, hiển thị các đợt theo quyền (chỉ Giáo vụ thấy Nháp), xem chi tiết với việc cần xử lý/nhắc hạn, Bảng thông báo và Gantt; đợt đang xem giữ trong `?dot=id`. Trang dùng API thật (`GET /api/rounds`); kho trong bộ nhớ chỉ phục vụ test (`roundDemoService.ts`). Backend chưa có API thông báo của đợt (Phase 08) nên Bảng thông báo để trống, không hiện dữ liệu mẫu.
- Cập nhật giao diện theo artboard TrangChu: thẻ đợt bấm được, thanh tiến độ, lưới "Việc sắp đến hạn", Bảng thông báo có avatar/chip nguồn và "Xem thêm". Bộ lọc Bảng thông báo giữ theo docs (Tất cả / Từ giáo vụ / Tôi đã gửi). Chưa có sidebar thu gọn chỉ còn biểu tượng và chip đếm "Đề xuất từ SV".

## Gantt tiến độ đợt (thành phần)
- **Vai trò:** Chung
- **Route gợi ý:** `(thành phần dùng trong Trang chủ và chi tiết đợt)`
- **Artboard:** `project/GanttDot.dc.html`
- **Mục đích:** Biểu đồ tuần của một đợt với 9 mốc.

**Trạng thái và prop trên canvas**

- `viewAs` (mặc định "Giáo vụ"): Giáo vụ · Giảng viên · Sinh viên
- `period` (mặc định "Văn bằng 1 · HK1 2026–2027"): Văn bằng 1 · HK1 2026–2027 · Văn bằng 2 · HK1 2026–2027 · Thạc sĩ · Đợt 1/2026
- `readOnly` (mặc định False)
- `periodLabel` (mặc định None)

**Hành vi**

- Cột tuần hiện tại tô màu nhấn; trạng thái mốc: Đã qua, Đang diễn ra, Sắp tới.
- Nút thao tác: SV và GV chỉ ở mục đang diễn ra; giáo vụ ở mọi mục.
- Props: viewAs, period, readOnly, periodLabel.

**Quy tắc nghiệp vụ**

- 9 mốc: GV gửi đề tài, Công bố đề tài · SV đăng ký, Đề cương, Báo cáo giữa kỳ, Báo cáo cuối kỳ, Lịch phản biện, Lịch bảo vệ, Thời gian cho điểm, Chốt bản cuối · công bố.
- Thời gian cho điểm chỉ để nhắc, không khóa phiếu chấm.
- Ghi chú triển khai frontend: `RoundGantt` (`app/frontend/src/features/rounds/components/RoundGantt.tsx`) dùng chung ba vai trò. Giáo vụ có nút Cấu hình ở mọi mốc, còn SV/GV có liên kết thao tác ở mốc đang diễn ra và có màn hình tương ứng; tuần 1 tính từ thứ Hai của tuần chứa mốc sớm nhất. Ngày hiện tại dùng giờ Việt Nam (UTC+7), đồng nhất với backend.

## Menu thông báo (chuông)
- **Vai trò:** Chung
- **Route gợi ý:** `(thành phần ở thanh trên)`
- **Artboard:** `project/ThongBaoMenu.dc.html`
- **Mục đích:** Thông báo tự động của hệ thống và thông báo được gửi tới người dùng.

**Trạng thái và prop trên canvas**

- `audience` (mặc định "sv"): sv · gv · giaovu

**Hành vi**

- Đánh dấu đã đọc, lọc Chưa đọc.
- Thông báo bài mới trên Bảng thông báo cũng hiện ở chuông.

**Quy tắc nghiệp vụ**

- Prop `audience`: sv, gv, giaovu (nội dung khác nhau theo vai trò).
- Ghi chú triển khai: chuông hiện ở thanh trên của cả ba vai trò, dùng API thật `GET /api/notifications/me`, `POST /api/notifications/read` theo [PDR-051](../decisions/PDR-051-ho-so-anh-dai-dien-va-chuong-thong-bao.md). Cập nhật 2026-12-01 (P08-S01): thông báo phát sinh khi mở đợt, đổi ngày mốc của đợt đang diễn ra (theo "Thông báo cho" của mốc), ghi danh, xét đề xuất, đề cương/bài nộp, phân công phản biện, lịch hội đồng, lệch điểm, công bố kết quả và khi Giáo vụ/giảng viên gửi thủ công (kind `post`, mở thẳng tab Thông báo của đề tài khi bài gửi tới nhóm).

## Hồ sơ cá nhân
- **Vai trò:** Chung (3 file theo vai trò)
- **Route gợi ý:** `/ho-so`
- **Artboard:** `project/HoSo.dc.html`
- **Mục đích:** Xem và sửa thông tin cá nhân, đổi mật khẩu.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Xem hồ sơ"): Xem hồ sơ · Sửa hồ sơ · Sai số điện thoại, email phụ · Ảnh sai định dạng · Ảnh quá lớn
- `pwForm` (mặc định "Đóng"): Đóng · Mở · Sai mật khẩu hiện tại · Mật khẩu mới trùng mật khẩu hiện tại
- `viewAs` (mặc định "Sinh viên"): Sinh viên · Giảng viên · Giáo vụ

**Hành vi**

- Chủ tài khoản được sửa họ tên, ngày sinh, SĐT, email phụ, ảnh đại diện; mã, email, vai trò, đơn vị chỉ xem tại hồ sơ. Giáo vụ cũng sửa họ tên tài khoản khác ở màn quản lý người dùng; thay đổi có lịch sử theo [PDR-036](../decisions/PDR-036-chu-tai-khoan-va-giao-vu-sua-ho-ten.md).
- Đổi mật khẩu mở trong popup (nút "Đổi mật khẩu"); lỗi: sai mật khẩu hiện tại, mật khẩu mới trùng mật khẩu hiện tại.
- Lỗi ảnh: sai định dạng, quá lớn. Lỗi SĐT hoặc email phụ.
- Hoạt động đăng nhập.

**Quy tắc nghiệp vụ**

- Ba file HoSo, HoSo-GV, HoSo-GiaoVu cùng mã, chỉ khác vai trò mặc định; dựng thành một màn nhận vai trò từ phiên đăng nhập.
- Ghi chú triển khai (`/ho-so`): dùng API thật theo [PDR-051](../decisions/PDR-051-ho-so-anh-dai-dien-va-chuong-thong-bao.md); họ tên tự sửa được theo PDR-036, giới hạn ảnh theo PDR-043. Hoạt động đăng nhập hiện chỉ có lần gần nhất.
- Cập nhật giao diện theo artboard HoSo/HoSo-GV/HoSo-GiaoVu: một component cho cả ba vai trò; thông báo lưu hồ sơ và đổi mật khẩu hiện bằng toast ([PDR-056](../decisions/PDR-056-thong-bao-thao-tac-bang-toast.md)), còn lỗi theo ô và lỗi lưu giữ trong trang; lỗi ảnh (sai định dạng, quá 2 MB) chặn lưu; cột phải chỉ có phần dữ liệu hiện có (hoạt động đăng nhập, quyền hạn của Giáo vụ). Chưa có card "Khóa luận" (SV), "Đợt" (GV), dòng Khoa/Đơn vị và "Lần đầu đăng nhập" vì chưa có dữ liệu/API.

## Trang 404
- **Vai trò:** Chung
- **Route gợi ý:** `app/not-found.tsx`
- **Artboard:** `project/Trang404.dc.html`
- **Mục đích:** Hai biến thể: "Đang xây dựng" (mục chưa làm) và "Không tìm thấy".

**Trạng thái và prop trên canvas**

- `variant` (mặc định "Đang xây dựng"): Đang xây dựng · Không tìm thấy
- Ghi chú triển khai frontend: bố cục cả trang theo artboard (chữ 404, ô biểu tượng, nhãn, tiêu đề, hai nút). Nút "Về trang chủ" của `not-found` dẫn về trang đăng nhập vì trang này không biết vai trò.

## Tìm đề tài (đăng ký)

> **Cập nhật 2026-12-19 ([PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md)):** màn này thành tab "Đề tài" của trang đợt `/sv/dot/{id}` (không còn mục sidebar `/sv/dang-ky`); nút "Gửi đề xuất" thay ghi chú dẫn sang Đơn đăng ký. Chi tiết đề tài vẫn ở `/sv/dang-ky/{id}`.
- **Vai trò:** Sinh viên
- **Route gợi ý:** `/sv/dang-ky`
- **Artboard:** `project/SV-DangKy.dc.html`
- **Mục đích:** Xem danh sách đề tài đã công bố, tìm kiếm, vào chi tiết, đề xuất đề tài mới.

**Trạng thái và prop trên canvas**

- `registration` (mặc định "Đang mở"): Đang mở · Chưa có đợt đăng ký · Chưa có danh sách đề tài
- `view` (mặc định "Chưa có nhóm"): Chưa có nhóm · Đã có nhóm và đề tài · Đề xuất chờ GV duyệt
- `startCollapsed` (mặc định False)

**Hành vi**

- Sidebar thu gọn được.
- Ba tình trạng đợt đăng ký (prop `registration`): Đang mở, Chưa có đợt đăng ký, Chưa có danh sách đề tài.
- Ba tình trạng của sinh viên (prop `view`): Chưa có nhóm, Đã có nhóm và đề tài, Đề xuất chờ GV duyệt.

**Quy tắc nghiệp vụ**

- Đợt đã mở nhưng giáo vụ chưa công bố danh sách: KHÔNG cho Đề xuất (xem SV-DangKy-ChuaMo).
- Đã có nhóm gắn đề tài hoặc đề xuất đang chờ: khóa Ghi danh và Đề xuất. Riêng nhóm vừa hủy đề xuất vẫn được giữ nguyên và có thể Đề xuất lại bằng chính nhóm đó nếu đợt còn mở và không có đơn khác đang hoạt động (PDR-012).
- Đề xuất đã hủy không còn là đơn đang chờ; nếu đợt còn mở đăng ký và không có đơn/đề tài khác đang hoạt động, nhóm được đề xuất lại ngay với cùng thành viên và đại diện theo PDR-012.

## Tìm đề tài (chưa mở đăng ký)
- **Vai trò:** Sinh viên
- **Route gợi ý:** `/sv/dang-ky (cùng route, khác trạng thái)`
- **Artboard:** `project/SV-DangKy-ChuaMo.dc.html`
- **Mục đích:** Cùng màn với SV-DangKy nhưng mặc định ở tình trạng chưa mở đăng ký; tách file để xem trạng thái này trên canvas.

**Trạng thái và prop trên canvas**

- `registration` (mặc định "Chưa có đợt đăng ký"): Đang mở · Chưa có đợt đăng ký · Chưa có danh sách đề tài
- `view` (mặc định "Chưa có nhóm"): Chưa có nhóm · Đã có nhóm và đề tài · Đề xuất chờ GV duyệt
- `startCollapsed` (mặc định False)

**Hành vi**

- Dựng thành một màn, chọn trạng thái theo dữ liệu đợt.

**Quy tắc nghiệp vụ**

- Chưa công bố danh sách thì không Đề xuất.
- Ghi chú triển khai (2026-11-07, `/sv/dang-ky`): dùng `GET /api/topics/published` ([PDR-053](../decisions/PDR-053-de-tai-giang-vien-va-cong-bo-danh-sach.md)); dựng ba tình trạng đợt (chưa có đợt, chưa có danh sách, danh sách). Bảng có tìm kiếm, mỗi dòng mở xem mô tả/yêu cầu. Từ 2026-11-08 có dòng "Nhóm của bạn" và nút "Chi tiết" mở màn ghi danh (P03-S02). Đề xuất (P03-S03) làm ở `/sv/don-dang-ky`; từ 2026-11-11 trang này có ghi chú dẫn sang "Đơn đăng ký của tôi" thay cho câu "đang được xây dựng".

## Chi tiết đề tài và ghi danh
- **Vai trò:** Sinh viên
- **Route gợi ý:** `/sv/dang-ky/[id]`
- **Artboard:** `project/SV-ChiTietDeTai.dc.html`
- **Mục đích:** Xem đề tài, ghi danh (đại diện nhóm), hủy ghi danh.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Chưa đăng ký"): Chưa đăng ký · Đề tài đã có nhóm · Nhóm bạn đã ghi danh · Xác nhận hủy ghi danh · Bạn đã có nhóm · Đề xuất chờ GV duyệt · Lỗi: đề tài vừa có nhóm nhận · Lỗi: MSSV không hợp lệ · Lỗi: đợt đã đóng

**Hành vi**

- Ghi danh: nhập thành viên bằng MSSV (kiểm tra hợp lệ).
- Hủy ghi danh có hộp xác nhận với hai nút "Giữ ghi danh" và "Hủy ghi danh"; chỉ đại diện nhóm thao tác được (thành viên khác thấy ghi chú "Chỉ đại diện nhóm hủy được") khi đợt còn mở đăng ký và nhóm chưa nộp đề cương. Hộp xác nhận nói rõ hủy cho cả nhóm; sau hủy giữ nguyên nhóm/đại diện và lịch sử theo [PDR-047](../decisions/PDR-047-huy-ghi-danh-de-tai-cong-bo.md).
- Hiện trạng thái đề tài và mức tối đa của GV; ẩn Ghi danh khi đề tài đã có nhóm. Đề tài còn lời mời giữ chỗ hiệu lực (`reserved`) thì hiện chip "Đang giữ chỗ", ẩn Ghi danh và hiện ghi chú kèm liên kết "Xem lời mời giữ chỗ" tới `/sv/don-dang-ky` (QA-13, 2026-12-14).

**Quy tắc nghiệp vụ**

- Lỗi cần có: đề tài vừa có nhóm khác nhận, MSSV không hợp lệ, đợt đã đóng.

> **Cập nhật 2026-12-19 ([PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md) mục 5):** đề tài nhóm đang giữ không mở màn này nữa mà chuyển sang Không gian đề tài `/de-tai/{id}` (kể cả ngay sau khi ghi danh); thẻ "Nhóm bạn đã ghi danh đề tài này", nút Hủy ghi danh và mục "Lịch sử ghi danh của nhóm" bỏ khỏi màn này. Lịch sử ghi danh nằm ở tab Tổng quan của Không gian đề tài; hủy ghi danh ở đầu Không gian đề tài.

- Ghi chú triển khai (2026-11-07): backend ghi danh/hủy/tình trạng nhóm đã có theo [PDR-054](../decisions/PDR-054-ghi-danh-nhom-de-tai-cong-bo.md) (người bấm ghi danh là đại diện; thành viên thứ hai nhập mã vào nhóm ngay và nhận thông báo; nhóm cũ chỉ đại diện ghi danh lại). Màn `/sv/dang-ky/[id]` đã dựng ngày 2026-11-08 với đủ các trạng thái trên, thêm hộp "Xác nhận ghi danh", "Ghi danh bằng nhóm này" cho đại diện nhóm cũ và mục "Lịch sử ghi danh của nhóm" (chi tiết tại [PDR-054 · Giao diện sinh viên](../decisions/PDR-054-ghi-danh-nhom-de-tai-cong-bo.md#giao-diện-sinh-viên-2026-11-08)). Chưa hiện mức tối đa của GV vì API sinh viên không trả mức đề tài (PDR-053).

## Đề xuất đề tài (overlay)

> **Cập nhật 2026-12-21 ([PDR-092](../decisions/PDR-092-nhap-de-tai-excel-va-de-xuat-nhieu-giang-vien.md)):** ô chọn GV hướng dẫn thành ô tìm theo tên (gợi ý dạng `tpc-suggest`, chọn thành chip như ô chọn Sinh viên giữ chỗ; GV đã từ chối bị khóa khi sửa). Bảng đề xuất của nhóm gọn lại: tên đề tài mở Không gian đề tài, cột Trạng thái là "Chờ GV nhận" (x/y GV chưa trả lời) hoặc "GV đã nhận" (tên GVHD). Giảng viên được mời và Lịch sử xử lý nằm ở tab Tổng quan của Không gian đề tài.
- **Vai trò:** Sinh viên
- **Route gợi ý:** `(popup mở từ Tìm đề tài)`
- **Artboard:** `project/DeXuatModal.dc.html`
- **Mục đích:** Sinh viên đề xuất đề tài và chọn giảng viên hướng dẫn; có chế độ sửa đơn.

**Trạng thái và prop trên canvas**

- `open` (mặc định True)
- `mode` (mặc định "Tạo mới"): Tạo mới · Sửa đơn
- `view` (mặc định "Mặc định"): Mặc định · Lỗi: MSSV không tồn tại · Lỗi: MSSV không thuộc đợt · Lỗi: MSSV đã có nhóm
- `presetGv` (mặc định None)
- `initialTitle` (mặc định None)
- `initialDesc` (mặc định None)
- `initialGv` (mặc định None)
- `initialMember` (mặc định None)

**Hành vi**

- Lỗi MSSV thành viên: không tồn tại, không thuộc đợt, đã có nhóm.
- Chọn GV đã đủ mức vẫn được, kèm cảnh báo.
- Props: mode (Tạo mới / Sửa đơn), presetGv, initialTitle, onSave, onClose.

**Quy tắc nghiệp vụ**

- Chỉ mở được khi đợt đã công bố danh sách đề tài.

## Đơn đăng ký của tôi

> **Cập nhật 2026-12-19 ([PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md)):** màn này thành tab "Đề xuất của tôi" của trang đợt; lời mời giữ chỗ chuyển lên tab "Đề tài". Route `/sv/don-dang-ky` chuyển hướng.
- **Vai trò:** Sinh viên
- **Route gợi ý:** `/sv/don-dang-ky`
- **Artboard:** `project/DonDangKy.dc.html`
- **Mục đích:** Danh sách ghi danh và đề xuất trong đợt.

**Trạng thái và prop trên canvas**

- `scenario` (mặc định "Chờ GV duyệt"): Chờ GV duyệt · Sửa đơn · Đã đăng ký · GV từ chối

**Hành vi**

- Bốn kịch bản (prop `scenario`): Chờ GV duyệt, Sửa đơn, Đã đăng ký, GV từ chối (nhóm thấy lý do).
- Hủy đơn đang chờ: bất kỳ thành viên nào của nhóm hủy cho cả nhóm; đơn rời danh sách đang hoạt động, vẫn tra cứu được trong lịch sử với trạng thái Đã hủy; chỉ hủy khi còn Chờ GV duyệt (PDR-012).
- Sau khi hủy, nút Đề xuất có thể bật lại ngay khi đợt vẫn mở và các thành viên không có đăng ký/đề xuất khác đang hoạt động (PDR-012).

**Quy tắc nghiệp vụ**

- Danh sách đang hoạt động: Chờ GV duyệt, Đã đăng ký, Bị từ chối. Đề xuất Đã hủy chỉ hiện ở lịch sử; không có Chờ Khoa duyệt (PDR-012).
- Đề xuất Bị từ chối vẫn hiện trong danh sách nhưng không chặn: đại diện được gửi đề xuất mới hoặc ghi danh đề tài khác khi đợt còn mở ([PDR-093](../decisions/PDR-093-de-xuat-bi-tu-choi-khong-chan-nhom.md)).

## Không gian đề tài (sinh viên)

> **Cập nhật 2026-12-19 ([PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md)):** Sinh viên vào bằng nút chính ở landing, dải "Đề tài của nhóm" ở trang đợt hoặc mục sidebar "Không gian đề tài"; liên kết quay lại về trang đợt `/sv/dot/{id}`. Route `/sv/de-tai` chuyển hướng tới `/de-tai/{id}`. Hủy ghi danh vẫn ở đây; sau khi hủy về tab Đề tài của đợt.
- **Vai trò:** Sinh viên (dùng chung với giảng viên)
- **Route gợi ý:** `/de-tai/[id]`
- **Artboard:** `project/KhongGianDeTai.dc.html`
- **Mục đích:** Nơi nhóm làm việc: nộp đề cương, giữa kỳ, cuối kỳ, xem điểm và kết quả.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Mặc định"): Mặc định · Mới ghi danh · Xác nhận hủy ghi danh · Chưa có đề tài · Lỗi file không phải PDF · Lỗi file quá 20 MB · Tự chốt bản cuối · Giữa kỳ hết hạn · Giữa kỳ cho nộp trễ · Chi tiết phiếu
- `phase` (mặc định "Sau bảo vệ"): Đề cương · Khóa luận · Sau bảo vệ
- `tab` (mặc định "Hoạt động"): Tổng quan đề tài · Thông báo · Hoạt động · Điểm số
- `gvRole` (mặc định "Chủ tịch hội đồng"): Hướng dẫn · Phản biện · Thư ký hội đồng · Chủ tịch hội đồng
- `defenseScheduled` (mặc định False)
- `resultPublished` (mặc định False)
- `groupSize` (mặc định "2 sinh viên"): 2 sinh viên · 1 sinh viên (canvas chỉ có hai giá trị; số tối đa thật theo cấu hình đợt, [PDR-069](../decisions/PDR-069-so-sinh-vien-toi-da-moi-nhom.md))
- `progressOpen` (mặc định True)
- `viewAs` (mặc định "Sinh viên"): Sinh viên · Giảng viên

**Hành vi**

- Khung tiến độ 6 chặng (Đăng ký, Đề cương, Giữa kỳ, Cuối kỳ, Đánh giá, Kết quả), thu gọn được.
- Bốn tab: Tổng quan đề tài, Thông báo (GVHD và giáo vụ gửi nhóm), Hoạt động, Điểm số.
- Nộp đề cương, báo cáo giữa/cuối kỳ và bản khóa luận chỉ bằng PDF theo [PDR-039](../decisions/PDR-039-chi-nhan-pdf-cho-ban-nop-hoc-thuat.md), tối đa 20 MB mỗi tệp theo [PDR-040](../decisions/PDR-040-gioi-han-pdf-hai-muoi-megabyte.md); lỗi không phải PDF hoặc quá 20 MB.
- Nộp báo cáo cuối kỳ nhiều lần, mỗi bản kèm ghi chú thay đổi bắt buộc; không xóa bản đã nộp.
- Chốt bản cuối có popup xác nhận.
- Props quan trọng: phase (Đề cương / Khóa luận / Sau bảo vệ), tab, groupSize (1 hoặc 2 SV, điểm chấm riêng từng SV), defenseScheduled, resultPublished.

**Quy tắc nghiệp vụ**

- Nộp sau hạn thường chỉ được nhận và gắn nhãn `Nộp trễ` khi Giáo vụ đã bật “Cho nộp trễ” và đặt hạn trễ riêng còn hiệu lực cho mốc đó theo [PDR-041](../decisions/PDR-041-han-nop-tre-rieng-tung-moc.md).
- Hết hạn nộp bản cuối thì tự chốt khi có bản đủ điều kiện; nếu không có bản thì xử lý ngoại lệ theo PDR-011. Mốc Giữa kỳ khóa sau hạn thường khi tắt nộp trễ, hoặc sau hạn trễ riêng khi bật.
- Với hạn bổ sung riêng do Giáo vụ cấp theo PDR-011, nhóm có thể tự chốt bản đã nộp; nếu hết hạn bổ sung mà có bản nhưng chưa chốt, hệ thống chốt bản mới nhất và ghi lịch sử. Không có bản thì không tự chốt.
- Bổ sung P04-S03 (2026-11-15): `Bản khóa luận` là loại tệp riêng `Thesis`, dùng mốc 9 “Chốt bản cuối · công bố”; `Báo cáo cuối kỳ` dùng mốc 5. Mốc 9 có công tắc/hạn trễ riêng, mặc định tắt. Trạng thái “Đã chốt Bản n” nằm ở nhóm Bản khóa luận; sau hạn mà không có bản vẫn chờ Giáo vụ, không công bố chỉ vì hết hạn ([PDR-059](../decisions/PDR-059-chot-ban-khoa-luan-cuoi.md)).
- **Thay 2026-12-20 ([PDR-090](../decisions/PDR-090-chot-ban-cuoi-trong-bao-cao-cuoi-ky.md)):** không còn nhóm Bản khóa luận. Khối Báo cáo cuối kỳ của thành viên nhóm có ghi chú "Nộp xong bản báo cáo cuối kỳ cuối cùng thì bấm Chốt bản cuối…" và một nút "Chốt bản cuối" trên phiên bản mới nhất (hộp xác nhận cùng tên); chốt xong hiện chip "Đã chốt bản cuối" và nhãn "Bản cuối" ở phiên bản đó. Hạn bổ sung, chờ ngoại lệ và "Không đủ điều kiện công bố" hiện ở khối Báo cáo cuối kỳ.
- Ở tab Cấu hình đợt, dòng mốc 9 ghi rõ hạn trễ này dành cho Bản khóa luận và hạn bổ sung riêng của nhóm được ưu tiên; công tắc/hạn trễ của mốc 5 tiếp tục độc lập.
- Hạn bổ sung riêng cho nhóm được ưu tiên kể cả khi đợt tắt “Cho nộp trễ”; các nhóm không được cấp hạn riêng vẫn theo cấu hình chung (PDR-011).
- Mỗi nhóm/đề tài chỉ được cấp hạn bổ sung một lần cho ngoại lệ không có bản nộp; Giáo vụ không thể cấp lần thứ hai sau khi hạn đầu đã hết (PDR-011).
- Chốt bản cuối sau bảo vệ.
- Mọi phiên bản đã nộp tiếp tục được giữ sau khi kết thúc đợt, không tự xóa khi có bản mới hoặc kết quả đã công bố theo [PDR-042](../decisions/PDR-042-giu-moi-phien-ban-tai-lieu-khong-tu-xoa.md).
- Sinh viên chỉ thấy điểm sau khi giáo vụ công bố kết quả.
- Ghi chú triển khai (2026-12-01, P07-S03): thẻ Kết quả của tab Điểm số đọc `GET /api/topics/{id}/results` (Giáo vụ, giảng viên chấm của đề tài và sinh viên thuộc nhóm đọc được; sinh viên khác và giảng viên khác nhận 404; sinh viên chỉ thấy dòng của mình, sau khi công bố). Chưa công bố thì không có dòng điểm; đã công bố thì hiện điểm HD, PB, CTHĐ, TKHĐ, Điểm khóa luận và xếp loại của chính Sinh viên đó (việc Sinh viên thấy bốn điểm thành phần là tạm, chờ người dùng xác nhận: [OQ-039](../OPEN_QUESTIONS.md)c). Mục lịch sử loại `Điểm` (điểm số, lý do hủy xác nhận, nhắc lệch) không bao giờ trả cho Sinh viên ở chi tiết đề tài lẫn danh sách đề xuất của tôi.
- Có nút Hủy ghi danh cho mỗi thành viên khi còn mở đăng ký và chưa nộp đề cương; hủy xong nhóm vẫn tồn tại để ghi danh lại theo PDR-047.
- Ghi chú triển khai (2026-11-16, [PDR-061](../decisions/PDR-061-khong-gian-de-tai-khung-va-tab.md), cập nhật theo [PDR-060](../decisions/PDR-060-nhan-xet-va-yeu-cau-chinh-sua-giua-ky-cuoi-ky.md)): `/de-tai/[id]` dùng chung cho nhóm (`member`), GVHD (`supervisor`) và Giáo vụ (`staff`, chỉ xem); `/sv/de-tai` mở không gian của nhóm trong đợt Đang diễn ra (`embedded=true`). Màn hình bao gồm: khung tiến độ 6 chặng (thu gọn/mở rộng, tính toán từ dữ liệu API); 4 tab Tổng quan đề tài, Thông báo (trạng thái trống khi chưa có dữ liệu nhóm), Hoạt động (chặng Đề cương, Báo cáo giữa kỳ và Báo cáo cuối kỳ/khóa luận theo PDR-057/058/060, với nhận xét và checklist yêu cầu chỉnh sửa ở cả 3 chặng), Điểm số (phù hợp vai trò người xem); cột thông tin bên phải (aside) cho GVHD, nhóm, GV phản biện và Hội đồng; nút Hủy ghi danh cho thành viên nhóm khi đủ điều kiện (PDR-047). Chốt bản cuối thuộc P04-S03; phản biện và hội đồng mở rộng ở Phase 05–06. Từ 2026-12-19 ([PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md) mục 5) tab Tổng quan đề tài có thêm "Lịch sử ghi danh của nhóm" (chỉ thành viên nhóm); trong tab Hoạt động, Đề cương và hai Báo cáo nằm thẳng trong accordion, không còn khung và tiêu đề lặp bên trong.

## Đề tài của tôi

> **Cập nhật 2026-12-21 ([PDR-092](../decisions/PDR-092-nhap-de-tai-excel-va-de-xuat-nhieu-giang-vien.md)):** thêm nút "Nhập từ Excel" cạnh "Thêm đề tài": tải tệp mẫu, tải tệp lên, xem trước từng dòng (MSSV không có trong đợt và lỗi nội dung báo theo dòng, dòng lỗi bỏ qua), rồi "Gửi N đề tài". Đề xuất SV còn chờ hoặc bị từ chối không hiện ở bảng này.

> **Cập nhật 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** mục sidebar này bỏ. Phần gửi, sửa, xóa đề tài chuyển vào tab "Đề tài của tôi" của `/gv/dot/{id}`; form gửi đề tài thêm ô chọn Sinh viên. Xem cuối file.

- **Vai trò:** Giảng viên
- **Route gợi ý:** `/gv/de-tai`
- **Artboard:** `project/GV-DeTai.dc.html`
- **Mục đích:** Gửi đề tài vào đợt, sửa, xóa.

**Trạng thái và prop trên canvas**

- `phase` (mặc định "Đã công bố danh sách"): Đang gửi đề tài · Đã công bố danh sách
- `formOpen` (mặc định False)

**Hành vi**

- Ô lọc Đợt ở thanh trên.
- Form thêm/sửa điền sẵn Yêu cầu và Lĩnh vực; thông báo thành công sau khi gửi.
- Xóa đề tài có xác nhận.
- Props: phase (Đang gửi đề tài / Đã công bố danh sách), formOpen.

**Quy tắc nghiệp vụ**

- Từ ngày bắt đầu đến hết 23:59 ngày kết thúc mốc "GV gửi đề tài": GV được thêm, sửa, xóa đề tài khi chưa công bố. Hết mốc thì khóa tất cả thao tác, kể cả chưa công bố.
- Sau khi Giáo vụ công bố danh sách: toàn bộ đề tài GV chỉ xem, không thêm, sửa hoặc xóa, kể cả đề tài chưa có nhóm (PDR-048/053, OQ-025(c)).
- Số đề tài của GV = đề tài GV gửi + đề xuất SV đã chấp nhận; mức tối thiểu và tối đa của đợt chỉ cảnh báo, không chặn (giáo vụ thấy cờ "GV vượt mức").
- Ghi chú triển khai (2026-11-07, `/gv/de-tai`; quy tắc khóa cập nhật 2026-11-18): dùng API thật `/api/topics/mine`, `POST|PUT|DELETE /api/topics` theo [PDR-053](../decisions/PDR-053-de-tai-giang-vien-va-cong-bo-danh-sach.md). Ô lọc Đợt chọn đợt GV tham gia (mặc định đợt Đang diễn ra). Form là hộp thoại: Tên đề tài, Lĩnh vực (gợi ý sẵn, nhập tự do), Mô tả, Yêu cầu; form và các nút thêm/sửa/xóa khóa khi hết mốc GV gửi hoặc đã công bố. Gửi được từ ngày bắt đầu đến hết ngày cuối mốc "GV gửi đề tài"; dòng giai đoạn và dải cảnh báo mức đề tài hiện trên bảng. Chưa có: lịch sử đề tài của GV (màn Lịch sử đề tài).

## Đề xuất từ sinh viên

> **Cập nhật 2026-12-21 ([PDR-092](../decisions/PDR-092-nhap-de-tai-excel-va-de-xuat-nhieu-giang-vien.md)):** một đề xuất có thể gửi tới nhiều GV; mỗi GV chỉ thấy lời mời của mình. Tab "Chờ GV duyệt" gồm lời mời còn chờ; GV chấp nhận trước thì hướng dẫn, lời mời khác tự hủy (dòng "Lời mời đã hủy" ở tab Đã xử lý). Lý do từ chối không bắt buộc.
- **Vai trò:** Giảng viên
- **Route gợi ý:** `/gv/de-xuat`
- **Artboard:** `project/GV-DeXuat.dc.html`
- **Mục đích:** Duyệt các đề xuất sinh viên gửi cho mình.

**Trạng thái và prop trên canvas**

- `currentGroups` (mặc định 4)

**Hành vi**

- Ô lọc Đợt ở thanh trên (cùng bộ lọc với Đề tài của tôi).
- Hai tab: Chờ GV duyệt, Đã xử lý; chọn một đề xuất xem chi tiết và nhóm đề xuất.
- Chấp nhận: đề tài chuyển sang Đã đăng ký ngay. Từ chối: bắt buộc nhập lý do (bản canvas chưa có dòng lỗi khi bỏ trống).
- Cảnh báo khi đạt mức tối đa (prop currentGroups).

**Quy tắc nghiệp vụ**

- Chấp nhận thì tính vào số đề tài của GV.

## Lịch sử đề tài

> **Cập nhật 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** màn bỏ (trang trống), không dựng.

- **Vai trò:** Giảng viên
- **Route gợi ý:** `/gv/lich-su`
- **Artboard:** `project/GV-LichSuDeTai.dc.html`
- **Mục đích:** Đề tài qua các đợt, kèm dòng thời gian xử lý.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Tất cả đợt"): Tất cả đợt · Lọc Đã hoàn tất · Chưa có đề tài

**Hành vi**

- Lọc đợt, trạng thái; chọn đề tài xem dòng thời gian (người, thời điểm, nội dung).
- Ba trạng thái: Tất cả đợt, Lọc Đã hoàn tất, Chưa có đề tài.

## Nhóm hướng dẫn

> **Cập nhật 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** thay bằng trang "Đề tài đang hướng dẫn" (`/gv/dang-huong-dan`); xem cuối file. Quy tắc mở Không gian đề tài, yêu cầu chỉnh sửa giữ nguyên.

- **Vai trò:** Giảng viên
- **Route gợi ý:** `/gv/huong-dan`
- **Artboard:** `project/GV-HuongDan.dc.html`
- **Mục đích:** Danh sách nhóm mình hướng dẫn.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Có nhóm"): Có nhóm · Chưa có nhóm

**Hành vi**

- Lọc Tất cả, Cần xử lý; bảng có cột Khóa luận (Chưa nộp, Đã nộp n phiên bản, Chốt bản cuối) và Việc cần làm.
- "Mở" vào Không gian đề tài (góc nhìn giảng viên): GVHD tạo/kiểm tra và xác nhận hoàn tất từng yêu cầu chỉnh sửa; chỉ duyệt đề cương khi mọi yêu cầu đã hoàn tất, rồi nhận xét/chấm điểm hướng dẫn (PDR-013).
- Trạng thái trống: Chưa có nhóm.
- Ghi chú triển khai (2026-11-12): dùng `/api/topics/mine` có thêm `outline` (số phiên bản, yêu cầu mở, đang chờ GVHD). Bảng có cột Mã, Đề tài, Nhóm, Đề cương, Việc cần làm và nút "Mở" (vào `/de-tai/[id]`); lọc "Cần xử lý" là nhóm có phiên bản đề cương đang chờ GVHD. Cột Khóa luận thêm khi có P04-S02/S03.

## Đề tài phản biện
- **Vai trò:** Giảng viên
- **Route gợi ý:** `/gv/phan-bien`
- **Artboard:** `project/GV-PhanBien.dc.html`
- **Mục đích:** Đề tài giáo vụ phân công mình phản biện.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Có đề tài"): Có đề tài · Chưa được phân công

**Hành vi**

- Lọc Tất cả, Chưa chấm; nút "Mở · cho điểm" vào Không gian đề tài: xem đề cương, bản nộp, nhập phiếu chấm phản biện; nhận xét phản biện không bắt buộc, lưu riêng.
- Trạng thái trống: Chưa được phân công.
- Ghi chú triển khai (2026-11-17; không có artboard `GV-PhanBien` trong repo; API `GET /api/reviewer-assignments/mine`): chọn đợt khi GV phản biện ở nhiều đợt; bảng Mã, Đề tài, Nhóm, GVHD, Ngày phân công, Trạng thái (Chưa chấm, Chưa đủ điều kiện chấm kèm lý do như "Nhóm chưa nộp báo cáo cuối kỳ", Đã chấm từ P07) và nút "Mở" vào `/de-tai/[id]` ở chế độ chỉ xem (vai trò `reviewer`). Nút "Mở · cho điểm" và phiếu chấm thuộc P07. Cập nhật 2026-12-01 (P07-S01, [PDR-072](../decisions/PDR-072-phieu-diem-theo-sinh-vien.md)): trạng thái `Đã chấm` khi mọi Sinh viên của nhóm có phiếu phản biện; phiếu nhập trong tab Điểm số của Không gian đề tài.

**Quy tắc nghiệp vụ**

- GV phản biện chỉ xem tài liệu và cho điểm, không duyệt đề cương hay sửa đề tài; sửa được điểm đến khi giáo vụ xác nhận kết quả.
- GVHD và hội đồng xem được nhận xét phản biện.

## Hội đồng bảo vệ (giảng viên)
- **Vai trò:** Giảng viên
- **Route gợi ý:** `/gv/hoi-dong`
- **Artboard:** `project/GV-HoiDong.dc.html`
- **Mục đích:** Xem hội đồng mình tham gia và chấm điểm.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Thư ký"): Thư ký · Chủ tịch · Chưa thuộc hội đồng

**Hành vi**

- Ba góc nhìn (prop `view`): Thư ký, Chủ tịch, Chưa thuộc hội đồng.
- Thông tin hội đồng: vai trò, chủ tịch, lịch, phòng; đề tài theo giờ bảo vệ.

**Quy tắc nghiệp vụ**

- Hội đồng hai người: Chủ tịch và Thư ký. Thư ký nhập điểm cho cả hai; Chủ tịch có quyền sửa phiếu hội đồng theo [PDR-066](../decisions/PDR-066-lech-diem-so-voi-diem-khoa-luan.md), phạm vi khi không lệch còn OQ-034(a). Không có bước xác nhận/trả lại (PDR-050).
- Không có thao tác trả lại điểm CTHĐ và không có việc chờ Chủ tịch xác nhận (PDR-050); thời hạn cho điểm áp dụng theo mốc của đợt.
- Cảnh báo khi một điểm lệch từ ngưỡng của đợt trở lên so với điểm khóa luận có hệ số, theo [PDR-066](../decisions/PDR-066-lech-diem-so-voi-diem-khoa-luan.md) (thay PDR-007; canvas hiện còn theo bốn cặp chéo, cần cập nhật).
- Ghi chú triển khai lịch sử (2026-11-17, [PDR-063](../decisions/PDR-063-hoi-dong-va-lich-bao-ve.md)): màn dùng `GET /api/councils/mine`, chỉ hiện hội đồng đã công bố hoặc đã hủy (kèm lý do) và đính chính. Cột "Điểm hội đồng" hiện "Chưa nhập điểm" / "Thư ký chưa nhập" cho tới khi có phiếu ở P07. Bộ lọc theo điểm được triển khai cùng P07, chưa hiện trong P06 vì API chưa có trạng thái điểm từng lượt. Nút "Mở" dẫn tới Không gian đề tài, tại thời điểm đó Chủ tịch/Thư ký chỉ xem (`viewerRole = council`); quyền nhập/sửa phiếu hiện hành theo P07 và PDR-066, còn OQ-034(a).

## Gửi thông báo (giảng viên)

> **Cập nhật 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** trang riêng bỏ; gửi thông báo nằm ở tab Thông báo của `/gv/dot/{id}` và nút "Gửi thông báo cho nhóm" ở side panel. Quy tắc PDR-038 giữ nguyên.

- **Vai trò:** Giảng viên
- **Route gợi ý:** `/gv/thong-bao/gui`
- **Artboard:** `project/GV-ThongBao.dc.html`
- **Mục đích:** Gửi thông báo cho một, nhiều hoặc tất cả nhóm hướng dẫn.

**Trạng thái và prop trên canvas**

- `viewAs` (mặc định "Giảng viên"): Giảng viên · Giáo vụ
- `view` (mặc định "Soạn mới"): Soạn mới · Gửi cho một nhóm · Thiếu thông tin · Đã gửi · Xác nhận xóa

**Hành vi**

- Lỗi thiếu tiêu đề hoặc nội dung; Hủy; danh sách đã gửi; xác nhận “Ẩn khỏi danh sách đã gửi của bạn”. Thao tác “Xóa” trên canvas chỉ ẩn ở phía người gửi, không thu hồi ở phía người nhận.
- Preset "Gửi cho một nhóm" (vào từ Không gian đề tài, cần truyền id nhóm khi dựng thật).

**Quy tắc nghiệp vụ**

- Đăng lên Bảng thông báo, tab Thông báo của đề tài và chuông.
- Xóa khỏi danh sách đã gửi chỉ tác động tới người gửi; người nhận vẫn xem được và lịch sử gửi được giữ theo [PDR-038](../decisions/PDR-038-an-thong-bao-da-gui-chi-voi-nguoi-gui.md).
- Ghi chú triển khai (2026-12-01, P08-S01): `/gv/thong-bao/gui` chọn đợt đang diễn ra rồi chọn một, nhiều hoặc "Tất cả nhóm hướng dẫn" (chỉ nhóm mình hướng dẫn, máy chủ chặn nhóm khác). Lỗi thiếu tiêu đề/nội dung/nhóm hiện tại chỗ; gửi xong toast. "Tôi đã gửi" của đợt nêu phạm vi và số người nhận; "Ẩn" hỏi xác nhận "Ẩn khỏi danh sách đã gửi của bạn?" và nói rõ không thu hồi. Preset "Gửi cho một nhóm" từ Không gian đề tài chưa dựng. "Tôi đã gửi" hiện 20 bài mới nhất, nút "Tải thêm (n bài cũ hơn)" tải tiếp để ẩn được bài cũ (review PR #56).

## Danh sách đợt khóa luận
- **Vai trò:** Giáo vụ
- **Route gợi ý:** `/giao-vu/dot`
- **Artboard:** `project/GiaoVu-DanhSachDot.dc.html`
- **Mục đích:** Quản lý mọi đợt; lọc và mở chi tiết.

**Trạng thái và prop trên canvas**

- `status` (mặc định "Đang diễn ra"): Đang diễn ra · Nháp · Đã kết thúc · Tất cả
- `dialog` (mặc định "Không"): Không · Tạo đợt mới · Sao chép từ đợt cũ · Tạo đợt mới · thiếu thông tin · Tạo đợt mới · trùng tên đợt · Xóa đợt · xác nhận · Đã xóa đợt

**Hành vi**

- Lọc trạng thái (mặc định Đang diễn ra) và chương trình (Văn bằng 1, Văn bằng 2, Thạc sĩ); phân trang.
- Tạo đợt mới (lỗi thiếu thông tin, trùng tên đợt), Sao chép từ đợt cũ, Mở đợt (hộp xác nhận, gửi thông báo; chặn khi chín mốc chưa đủ ngày hợp lệ, cảnh báo thiếu giảng viên/sinh viên nhưng vẫn cho mở), Xóa đợt.
- Bấm một đợt mở chi tiết đợt.

**Quy tắc nghiệp vụ**

- Chỉ xóa được đợt Nháp.
- Đợt Nháp ẩn với GV và SV.
- Tên chương trình thạc sĩ ghi "Thạc sĩ · Đợt 1/2026".
- Ghi chú triển khai frontend (`/giao-vu/dot`): từ 2026-11-11 luôn dùng API thật, đã bỏ cờ `NEXT_PUBLIC_ROUNDS_API`. "Sao chép từ đợt cũ" chỉ sao chép khung 9 mốc (Thông báo cho, Cho nộp trễ), không sao chép ngày, giảng viên và sinh viên (xem [PDR-034](../decisions/PDR-034-sao-chep-khung-cau-hinh-dot.md)). Hộp "Mở đợt" liệt kê từng mốc thiếu hoặc sai ngày (vai trò `alert`), khóa nút xác nhận và dẫn tới tab Cấu hình (xem [PDR-032](../decisions/PDR-032-du-chin-moc-hop-le-truoc-khi-mo-dot.md)); thiếu giảng viên/sinh viên chỉ cảnh báo (PDR-033). Dữ liệu đợt lưu vào PostgreSQL qua `frontend/src/features/rounds/services/roundApiService.ts`: `GET /api/rounds?status=&program=&search=`, `POST /api/rounds`, `DELETE /api/rounds/{id}`, `POST /api/rounds/{id}/open`; `npm run dev` cần backend đang chạy, còn test dùng kho trong bộ nhớ truyền qua prop. `GET /api/rounds` và `GET /api/rounds/{id}` mở cho cả ba vai trò: Giáo vụ thấy mọi đợt, Giảng viên/Sinh viên chỉ thấy đợt đã mở mà mình có tên (đợt khác trả 404); các thao tác ghi chỉ Giáo vụ.
- Cập nhật giao diện theo artboard: bỏ ô tìm kiếm; bộ lọc trạng thái dạng dải nút có số đếm kèm lọc Chương trình; mỗi đợt là một hàng (Đợt, Trạng thái, Tiến độ, Giảng viên, Sinh viên, Cần xử lý); 6 đợt/trang; "Sao chép từ đợt cũ" mở hộp thoại với đợt đã kết thúc gần nhất chọn sẵn; tên đợt lưu dạng "Chương trình · Tên đợt". Chưa có ô "Ngày bắt đầu tuần 1" vì service không nhận ngày.

## Chi tiết đợt khóa luận

> **Cập nhật 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** đây là trang duy nhất của đợt cho Giáo vụ; thêm tab Thông báo và nút "Xuất hồ sơ đợt"; phân công phản biện, hội đồng, xác nhận/công bố kết quả chỉ làm tại đây. Xem cuối file.

- **Vai trò:** Giáo vụ
- **Route gợi ý:** `/giao-vu/dot/[id]`
- **Artboard:** `project/GiaoVu-DotKhoaLuan.dc.html`
- **Mục đích:** Một đợt: tiến độ, cấu hình mốc, người tham gia.

**Trạng thái và prop trên canvas**

- `period` (mặc định "ths"): vb1 · vb2 · ths · vb1o
- `tab` (mặc định "Tiến độ"): Tiến độ · Cấu hình · Giảng viên · Sinh viên · Đề tài · Đánh giá
- `dialog` (mặc định "Không"): Không · Thêm sinh viên · chọn · Thêm sinh viên · nhập mã · Thêm sinh viên · kết quả kiểm tra · Thêm giảng viên · chọn · Đã thêm · Gỡ khỏi đợt · Kết thúc đợt · Kết thúc đợt · còn đề tài chưa công bố · Xóa đợt · xác nhận · Đã xóa đợt
- `config` (mặc định "Hợp lệ"): Hợp lệ · Có mốc sai thứ tự

**Hành vi**

- Sáu tab: Tiến độ (Gantt), Cấu hình, Giảng viên, Sinh viên, Đề tài, Đánh giá. Prop `period` đổi giữa bốn đợt mẫu.
- **Chip "Giai đoạn: …"** cạnh chip trạng thái, chỉ với đợt Đang diễn ra, suy ra từ ngày và việc công bố: *GV gửi đề tài* (chưa công bố, chưa hết hạn mốc "GV gửi đề tài") → *Chờ công bố danh sách* (chưa công bố, đã hết hạn GV gửi) → *SV đăng ký* (đã công bố, mốc đăng ký chưa kết thúc) → *Thực hiện* → *Sẵn sàng kết thúc* (có đề tài và không còn đề tài chờ kết quả). Giảng viên gửi được đề tài từ **ngày bắt đầu** mốc "GV gửi đề tài".
- Tab Tiến độ: khi đợt Đang diễn ra, chưa công bố và đã hết hạn GV gửi đề tài hiện khung "Việc cần làm: đã hết hạn giảng viên gửi đề tài. Xem lại danh sách rồi đóng và công bố để sinh viên đăng ký." với nút "Xem và công bố" chuyển sang tab Đề tài; việc này cũng nằm trong "Cần xử lý" của danh sách đợt và Trang chủ (đích: tab Đề tài). Nút "Đề tài của đợt" ở đầu trang chuyển sang tab Đề tài (không rời trang).
- Tab Đề tài: giáo vụ xem đề tài của đợt ngay tại đây (tìm theo mã, tên đề tài, giảng viên; lọc theo trạng thái kèm số đề tài; cột Đề tài, GV hướng dẫn, GV phản biện, Hội đồng, Khóa luận, Trạng thái); nút "Mở trang Đề tài" mở trang đó với đợt đang xem. **"Đóng & công bố danh sách" và "Xuất danh sách" (Excel) làm ngay tại tab này** (người dùng chốt 2026-11-03, chuyển từ trang Đề tài; xem [PDR-048](../decisions/PDR-048-cong-bo-de-tai-o-chi-tiet-dot.md)). Phân công phản biện và hội đồng vẫn làm ở trang riêng.
  - **Cập nhật 2026-12-06:** nút "Xuất danh sách" (Excel) ở tab này **bỏ**; mọi chức năng xuất gộp vào nút "Xuất hồ sơ đợt" ở đầu trang đợt (xem mục Trang đợt của Giáo vụ bên dưới). Tab Đề tài không còn nút xuất nào.
  - **Dải trạng thái** phía trên bảng, theo giai đoạn: *Giảng viên đang gửi đề tài* (xám, đến 23:59 ngày kết thúc mốc "GV gửi đề tài"; chưa thể công bố); *Đã hết hạn giảng viên gửi đề tài* (vàng, đã khóa thao tác GV, chờ Giáo vụ công bố); *Chưa công bố và hạn đăng ký đã qua* (đỏ, có nút "Mở tab Cấu hình"); *Đã công bố danh sách đề tài* (xanh, vừa công bố: SV đã nhận thông báo, đăng ký được đến 23:59 ngày kết thúc mốc đăng ký); *Đã công bố danh sách ngày dd/MM/yyyy* (xanh, công bố từ trước: đăng ký đã tự đóng, đề tài chưa có nhóm chuyển `Không có nhóm`). Chỉ hiện với đợt Đang diễn ra.
  - **Nút công bố** chỉ hiện với đợt Đang diễn ra (ẩn với Nháp, Đã kết thúc); tắt khi chưa hết hạn GV gửi đề tài, chưa có đề tài, đã công bố ("Đã công bố danh sách") hoặc đã hết hạn đăng ký.
  - **Popup công bố:** nêu số đề tài sẽ hiện cho sinh viên, không hoàn tác được; *Sinh viên còn n ngày để đăng ký, đến 23:59 ngày dd/MM/yyyy* (n tính cả hôm nay, theo mốc "Công bố đề tài · SV đăng ký"); cảnh báo giảng viên chưa đạt số đề tài tối thiểu (không chặn). **Chặn** khi chưa hết hạn GV gửi đề tài (nêu ngày khóa thao tác GV) hoặc khi ngày kết thúc mốc đăng ký đã qua (còn 0 ngày): giải thích và nút "Mở tab Cấu hình" để điều chỉnh mốc nếu cần; nút xác nhận bị khóa.
  - *(Bỏ 2026-12-06 theo PDR-079, giữ để đối chiếu code hiện có; thay bằng popup "Xuất hồ sơ đợt".)* **Popup xuất Excel:** chọn một trong hai danh sách rồi "Tải tệp .xlsx": *Danh sách đề tài* (Mã, Tên đề tài, Lĩnh vực, GV hướng dẫn, Nhóm, Nguồn, Trạng thái, Tiến độ khóa luận; theo bộ lọc đang chọn của bảng) và *Danh sách đăng ký* (mỗi sinh viên của đợt một dòng: MSSV, Họ tên, Lớp, Mã đề tài, Tên đề tài, GV hướng dẫn, Trạng thái đăng ký: Đã đăng ký / Chờ GV duyệt / Bị từ chối / Chưa có đề tài; không phụ thuộc bộ lọc). Tên tệp có tên đợt (ví dụ `danh-sach-de-tai-van-bang-1-hk1-2026-2027.xlsx`). Ô bắt đầu bằng `=`, `+`, `-`, `@` được chặn công thức. Tải xong hiện toast thành công.
  - **Kết quả ngay trong tab Đề tài** (người dùng duyệt canvas 2026-11-03, [PDR-049](../decisions/PDR-049-vong-doi-ket-qua-theo-nhom-de-tai.md)): cột Trạng thái dùng vòng đời mới (`Đang thực hiện`, `Đang cho điểm`, `Đã cho điểm`, `Có lệch điểm`, `Đã xác nhận`, `Đã hoàn tất`, `Không có nhóm`…); không còn cột Kết quả riêng. Khi đợt đã có đề tài ở trạng thái chấm điểm, bảng có cột chọn (checkbox từng dòng và chọn tất cả) và cột Thao tác với nút "Chi tiết"/"Thu gọn".
  - **Mở rộng inline** dưới dòng: lưới điểm từng sinh viên (HD, PB, CT, TK, Điểm KL; ô thiếu là "—", điểm lệch do backend tính tô đỏ), danh sách người chấm, hộp "Cờ lệch điểm" liệt kê điểm thành phần lệch so với Điểm KL chưa làm tròn theo ngưỡng của đợt (PDR-065/066), tình trạng báo cáo cuối kỳ và liên kết sang Chi tiết đề tài. Theo trạng thái: `Đã cho điểm` có nút "Xác nhận kết quả"; `Có lệch điểm` khóa nút xác nhận kèm lý do và có "Gửi thông báo" (chỉ gửi người có điểm lệch; nếu lệch hội đồng gửi cả CT/TK, không gửi SV); `Đã xác nhận` có "Hủy xác nhận" (lý do bắt buộc, cả nhóm về `Đã cho điểm`) và "Công bố kết quả" (chỉ khi có Thesis đã chốt hoặc hết hạn hiệu lực và có ít nhất một Thesis, PDR-011/059; hỏi xác nhận trước khi công bố); `Đã hoàn tất` chỉ xem.
  - **Thanh thao tác theo lô** khi chọn ≥ 1 đề tài: "Xác nhận (n)", "Công bố (n)", "Gửi nhắc lệch điểm (n)", "Bỏ chọn"; mỗi nút đếm số đề tài hợp lệ trong lựa chọn. Chạy xong hiện **báo cáo theo từng đề tài** (thành công / bị bỏ qua kèm lý do).
  - **Sau hạn đăng ký**, đề xuất `Bị từ chối` không hiện trong bảng và bộ lọc; ghi chú dưới bảng cho biết số đề xuất đã gỡ và vẫn xem được trong lịch sử đề tài. Tác vụ đóng hạn lưu đề tài `Đã đăng ký` thành `Đang thực hiện`; đề xuất `Chờ GV duyệt` tự chuyển `Đã hủy` và rời danh sách chờ, tất cả kèm lịch sử theo [PDR-064](../decisions/PDR-064-dong-dang-ky-va-luu-trang-thai-het-han.md).
  - Ghi chú triển khai frontend (2026-11-03): tab Đề tài đã dựng cột chọn, thanh thao tác theo lô, báo cáo theo từng đề tài và phần mở rộng inline theo canvas (`RoundTopicsTab.tsx`, `TopicResultPanel.tsx`). Chỉ chạy trên kho demo trong bộ nhớ (`topicService`, mất khi tải lại trang): `TopicService` thêm `confirmResults`, `unconfirmResult`, `publishResults`, `remindDeviations`; trạng thái chấm điểm suy ra từ phiếu bằng `gradingStatus` (`topicUtils.ts`) và được kiểm tra lại ở phía service khi xác nhận/công bố; việc gửi nhắc lệch điểm chỉ ghi lịch sử đề tài, chưa tạo thông báo thật. "Hạn chốt bản cuối" tạm hiểu là hết ngày kết thúc mốc "Chốt bản cuối · công bố" (xem `finalLockClosed`). Sau hạn đăng ký, `Đã đăng ký`/`Chờ GV duyệt` còn lưu trong dữ liệu mẫu chỉ được hiển thị là `Đang thực hiện` (hành vi mô phỏng cũ, chưa đáp ứng PDR-064). Dữ liệu mẫu VB1 có đủ các trạng thái chấm điểm dù mốc "Thời gian cho điểm" chưa tới (chỉ để minh họa). Endpoint đề xuất, chưa triển khai: `POST /api/topics/results/confirm`, `POST /api/topics/results/publish` (body `{ topicIds }`, trả kết quả từng đề tài), `POST /api/topics/{id}/results/unconfirm` (body `{ reason }`), `POST /api/topics/results/remind`; backend phải tính lại trạng thái từ phiếu điểm, không tin trạng thái do giao diện gửi.
  - Ghi chú triển khai (2026-12-01, P07-S03): `TopicService` của màn này gọi API thật `POST /api/topics/results/confirm`, `POST /api/topics/results/publish`, `POST /api/topics/results/remind` (body `{ topicIds, message? }`, trả kết quả từng đề tài) và `POST /api/topics/{id}/results/unconfirm` (body `{ reason }`); danh sách `/api/topics?roundId=` trả thêm `scores` từng sinh viên (điểm bốn vai trò, Điểm KL, điểm lệch kèm độ lệch do máy chủ tính theo hệ số/ngưỡng của đợt). Ô lệch và hộp "Cờ lệch điểm" theo PDR-066 (so với Điểm KL), không còn bốn cặp chéo; "Gửi thông báo" gửi người có điểm lệch, lệch hội đồng gửi cả Chủ tịch và Thư ký. Tiêu đề cột HD/PB/CT/TK ghi hệ số thực của đợt; lời nhắc soạn sẵn nêu ngưỡng lệch hiện hành của đợt và cách so với Điểm KL có hệ số, chưa làm tròn (review PR #55). Ghi chú kho demo (2026-11-03) ở trên chỉ còn đúng cho test.
- Tab Đánh giá: bốn mục con (Cấu hình điểm, Mẫu phiếu, Phản biện, Hội đồng) làm ngay trong đợt; mục nhúng không có ô chọn đợt. Đợt Nháp ở Phản biện, Hội đồng chỉ hiện ghi chú chưa có đề tài.
- **Bố cục theo canvas duyệt 2026-12-01** (thay các mô tả cũ hơn trong mục này khi khác nhau):
  - *Cấu hình:* một khối "Thông tin đợt" (Chương trình, Tên đợt, Ngày bắt đầu tuần 1; "Số đề tài mỗi giảng viên nhận hướng dẫn"; "Số sinh viên tối đa mỗi nhóm") với một chế độ sửa và một lần lưu (`PUT /api/rounds/{id}`); khối "Mốc thời gian" canh đỉnh từng hàng, ô hạn nộp trễ dưới công tắc.
  - *Mục bị khóa:* chip "Chỉ xem", nút Chỉnh sửa tắt, lý do ngay dưới tiêu đề.
  - *Giảng viên, Sinh viên:* có trạng thái đang tải và lỗi (nút Thử lại); lọc vai trò giảng viên bằng nút Bộ lọc; nút "Nhập theo mã / Excel" ở tab Sinh viên.
  - *Đề tài:* cột Hội đồng lấy `council` của `GET /api/topics?roundId=` (gồm hội đồng Nháp); thanh lô "Xác nhận kết quả (n)", "Công bố kết quả (n)" (hỏi bằng hộp thoại), "Nhắc lệch điểm (n)"; hộp Kết thúc đợt dẫn về tab Đề tài.
  - *Cấu hình điểm:* một khối gồm Hệ số điểm (kèm công thức), Ngưỡng lệch điểm (kèm ví dụ), Xếp loại. Bảng Xếp loại có cột Xếp loại, Mức điểm, Ghi chú; cận dưới của Xuất sắc, Giỏi, Khá, Trung bình (đạt) là ô nhập theo cùng chế độ xem/sửa của khối, lỗi hiện dưới ô và khóa nút Lưu; hàng Không đạt không có ô nhập ([PDR-065](../decisions/PDR-065-cau-hinh-diem-theo-dot.md)).
  - *Mẫu phiếu:* ba thẻ theo vai trò, "Xem và sửa" mở ngăn kéo. Đổi mẫu được ở đợt Nháp và Đang diễn ra cho tới phiếu điểm đầu tiên của vai trò (PDR-026; máy chủ trả 409 kèm lý do); đợt đã kết thúc chỉ xem.
    Từ 2026-12-01 máy chủ cũng từ chối gán và gỡ mẫu của đợt `Đã kết thúc` (`PUT`/`DELETE /api/evaluation-templates/assignments/{roundId}/{role}` trả 409 "Đợt đã kết thúc nên không gán hoặc gỡ mẫu phiếu được.").
  - *Phản biện:* thẻ số liệu; số đề tài phản biện của từng giảng viên; lọc Chưa thông báo / Đã thông báo / Tất cả; cột Đề tài · Nhóm, Hướng dẫn, Điều kiện, Phản biện, Trạng thái; khung "Chưa đủ điều kiện phân công" ẩn/hiện được. Điều kiện phân công vẫn là đề cương đã duyệt (PDR-021), không theo câu "đủ 3 điều kiện" của canvas.
  - *Hội đồng:* thẻ số liệu; khối "Danh sách hội đồng" có nút Tạo hội đồng, Công bố lịch bảo vệ; đề tài chưa xếp nằm trong ngăn kéo chi tiết (khi chưa có hội đồng thì hiện trên trang).
  - *Nhắc hạn và số liệu (2026-12-01, [PDR-077](../decisions/PDR-077-nhac-han-va-nhac-thu-cong-trong-dot.md)):* đã có cột "Nhắc trước hạn", ô lưu mặc định số sinh viên mỗi nhóm, cột "Đề tài nhận / mức", cột Đề tài / Đăng ký / Trạng thái đề tài của sinh viên, hai nút nhắc và khối "Theo giảng viên · số đề tài đã gửi". Khác canvas: kết quả nhắc báo bằng toast (PDR-056) rồi khóa nút; "Nhắc sinh viên chưa có đề tài" gửi ngay, không mở màn soạn; nút lưu mốc là "Lưu cấu hình mốc" và chân biểu đồ chỉ nói nhắc trước hạn vì chưa có thông báo mở mốc, hết hạn (thông báo đổi mốc của P08-S01 đã có, tách khỏi nhắc trước hạn; OQ-040).
- Khi đợt đã mở (không còn Nháp), "Thông tin đợt" và "Số đề tài mỗi giảng viên nhận hướng dẫn" chỉ xem, có ghi chú; giáo vụ chỉ tiếp tục cập nhật các mốc thời gian (người dùng chốt 2026-11-02). Nút "Kết thúc đợt" ở đầu trang là nút chính (nền đen).
- Cấu hình: 9 mốc, kiểm tra thứ tự mốc (trạng thái "Có mốc sai thứ tự"); cột "Thông báo cho" chọn được; công tắc "Cho nộp trễ" và hạn trễ riêng cho từng mốc Đề cương, Giữa kỳ, Cuối kỳ và Chốt bản cuối theo PDR-041/059.
- Thêm giảng viên và sinh viên (chọn trong danh sách hoặc dán **mã hoặc email**, không phân biệt hoa thường, có bước kiểm tra; cùng một người nhập bằng mã rồi email chỉ tính một lần; có nút "Chọn tệp Excel/CSV" đọc cột đầu tiên của tệp .xlsx/.csv, tự bỏ dòng tiêu đề), gỡ khỏi đợt, Kết thúc đợt, Xóa đợt. Danh sách người tham gia hiện email dưới tên và cột trạng thái tài khoản (Đang hoạt động, Chưa đăng nhập, Vô hiệu hóa).

**Quy tắc nghiệp vụ**

- Một Sinh viên chỉ thuộc một đợt `Đang diễn ra`; thêm vào đợt đang diễn ra hoặc mở đợt Nháp có người trùng phải bị chặn và chỉ rõ người/đợt xung đột (xem [PDR-029](../decisions/PDR-029-mot-sinh-vien-mot-dot-dang-dien-ra.md)).
- Mở đợt chỉ khi đủ chín mốc với thời gian đầu/cuối và thứ tự hợp lệ; thiếu hoặc sai mốc phải CHẶN, hiển thị mốc/lỗi để Giáo vụ sửa (xem [PDR-032](../decisions/PDR-032-du-chin-moc-hop-le-truoc-khi-mo-dot.md)).
- Nếu đã đủ mốc nhưng danh sách Sinh viên/Giảng viên còn trống, cảnh báo vai trò thiếu và vẫn cho Giáo vụ mở đợt; người tham gia có thể được thêm sau (xem [PDR-033](../decisions/PDR-033-mo-dot-duoc-khi-chua-co-nguoi-tham-gia.md)).
- CSDL: `period_milestones.allow_late` mặc định TRUE.
- Công bố danh sách đề tài: Giáo vụ chỉ được công bố thủ công **sau khi hết hạn "GV gửi đề tài"**, khi đợt Đang diễn ra, có ít nhất 1 đề tài, chưa công bố và mốc "Công bố đề tài · SV đăng ký" chưa kết thúc; không có công bố sớm, không hoàn tác. GV chỉ xem sau công bố, Sinh viên bắt đầu đăng ký (PDR-048/053, OQ-025(c)).
- Đăng ký tự đóng cuối ngày kết thúc mốc "Công bố đề tài · SV đăng ký"; đề tài đã công bố mà chưa có nhóm khi đó chuyển `Không có nhóm`.
- **Kết thúc đợt bị chặn** khi còn đề tài chưa ở trạng thái kết thúc: `Đã hoàn tất`, `Không đủ điều kiện công bố` và `Không có nhóm` được chấp nhận, đề xuất `Bị từ chối` cũng không tính (PDR-031, PDR-048). Hộp xác nhận khóa nút và hiện "Còn n đề tài chưa công bố kết quả. Đề tài Không có nhóm không tính. Xác nhận và công bố hết ở tab Đề tài rồi mới kết thúc được đợt."; backend/dịch vụ demo từ chối kết thúc với cùng nội dung.
- SV có dữ liệu chỉ không gỡ được khỏi đợt (không có trạng thái "Ngừng tham gia").
- Ghi chú triển khai frontend (`/giao-vu/dot/[id]`): chạy trên kho demo, endpoint đã có `POST /api/rounds/{id}/finish`, `PUT /api/rounds/{id}/milestones`, `POST|DELETE /api/rounds/{id}/lecturers|students`, `POST /api/rounds/{id}/{lecturers|students}/check` (mã **hoặc email**; kết quả trả `code` đúng như nhập; `participant` có thêm `email`, `accountStatus`), và `POST /api/rounds/{id}/topics/publish` (chỉ Giáo vụ; trả `RoundDto` có `topicsPublishedAt` ISO; 404 không có đợt; 409 khi không Đang diễn ra, đã công bố hoặc mốc đăng ký đã kết thúc trước hôm nay giờ Việt Nam). `RoundDto.topicsPublishedAt` (null nếu chưa công bố) thay vai trò "đã công bố danh sách" của `topicSummary.unpublishedCount`, còn `topicSummary.pendingResultCount` (số đề tài chưa ở trạng thái kết thúc; backend hiện luôn 0 vì chưa có mô-đun đề tài, và khi có mô-đun đó phải bổ sung kiểm tra "có ít nhất 1 đề tài" khi công bố và chặn kết thúc đợt khi > 0) thay phần "kết quả chưa công bố". "Cho nộp trễ" lưu `allow_late` kèm hạn trễ riêng `lateEndDate` của từng mốc (2026-11-12, PDR-041, [PDR-058](../decisions/PDR-058-nop-bao-cao-giua-ky-cuoi-ky.md)): ô "Hạn nộp trễ" hiện dưới công tắc khi bật, phải sau ngày kết thúc mốc; mở đợt và lưu cấu hình của đợt Đang diễn ra bị chặn khi mốc bật nộp trễ mà chưa có hạn trễ. Kiểm tra thứ tự mốc: mỗi mốc bắt đầu ≤ kết thúc và ngày bắt đầu không giảm theo thứ tự 9 mốc. Khóa gỡ "có dữ liệu" tính theo từng đợt và chỉ áp dụng cho sinh viên (đúng như quy tắc trên); giảng viên gỡ được khỏi đợt, và sao chép từ đợt cũ không mang theo khóa. Thêm sinh viên vào đợt Nháp không kiểm tra đợt khác; quy tắc "một đợt đang diễn ra" kiểm khi thêm vào đợt đang diễn ra và khi mở đợt (không mở được nếu sinh viên đang ở đợt đang diễn ra khác). Mở đợt bị chặn khi còn mốc thiếu hoặc sai ngày (PDR-032; demo và API cùng trả lỗi liệt kê từng mốc), còn thiếu người chỉ cảnh báo (PDR-033). Sao chép từ đợt cũ không mang theo giảng viên (PDR-034). Với API thật (`NEXT_PUBLIC_ROUNDS_API=true`) frontend gọi: `GET /api/rounds/{id}`, `PUT /api/rounds/{id}` (thông tin đợt, chỉ khi Nháp), `PUT /api/rounds/{id}/milestones`, `POST /api/rounds/{id}/open|finish`, `GET /api/rounds/people/lecturers|students`, `GET /api/rounds/{id}/lecturers|students/candidates`, `POST /api/rounds/{id}/lecturers|students/check`, `POST|DELETE /api/rounds/{id}/lecturers|students[/{userId}]`; lỗi 404 thành "Không tìm thấy đợt", lỗi 409 thành lỗi quy tắc hoặc trùng tên đợt. Thông báo của đợt và công bố đề tài vẫn chạy trên kho demo vì backend chưa có. Tab Giảng viên/Sinh viên và cấu hình chỉ xem được khi đợt đã kết thúc.
- Cập nhật giao diện theo artboard: breadcrumb + chip trạng thái, tab `role=tab` có điều hướng phím mũi tên và số đếm; đợt đã kết thúc ẩn nút thêm/gỡ và hiện dải "chỉ xem"; đợt Nháp xóa bằng thanh xác nhận ngay trên trang rồi về danh sách. Tab Đề tài và Đánh giá (2026-11-02) lấy dữ liệu từ kho demo đề tài và API gán mẫu phiếu; số đề tài mỗi giảng viên (tối thiểu/tối đa) lưu theo từng đợt, sửa được khi đợt còn Nháp với nút "Lưu số đề tài" (số nguyên 0–50, tối thiểu ≤ tối đa; 0 = chưa đặt mức, chưa cảnh báo; đợt mới mặc định 0, sao chép đợt thì lấy mức của đợt nguồn; người dùng chốt 2026-11-02, thay cho bản chỉ xem trước đó). Màn Đề tài cảnh báo theo mức của đợt; "Thông tin đợt" (Chương trình, Tên đợt) sửa được khi đợt còn Nháp với nút "Lưu thông tin đợt" (kiểm tra bắt buộc và trùng tên như khi tạo), sang trạng thái khác thì khóa kèm ghi chú; "Ngày bắt đầu tuần 1" chỉ xem vì suy ra từ các mốc. Chưa có: cột nhắc trước hạn, tải Excel, nhắc sinh viên chưa có đề tài (chưa có dữ liệu/API). Nghiệp vụ giữ theo docs khi khác artboard: kết thúc đợt chỉ cảnh báo đề tài chưa công bố (PDR-031, vì đề tài chưa có trong backend), giảng viên luôn gỡ được (PDR-030 cần dữ liệu đề tài mới chặn được).

## Mẫu phiếu đánh giá
- **Vai trò:** Giáo vụ
- **Route gợi ý:** `/giao-vu/phieu-danh-gia`
- **Artboard:** `project/GiaoVu-PhieuDanhGia.dc.html`
- **Mục đích:** Tạo mẫu phiếu chấm và gán cho vai trò trong đợt.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Mẫu đang dùng"): Mẫu đang dùng · Mẫu đã đóng · Mẫu nháp · Xác nhận xóa · Xóa mẫu đang gán · Đang sửa · có nút Hủy · Trùng tên mẫu · Trùng tên tiêu chí · Xác nhận xóa tiêu chí

**Hành vi**

- Tiêu chí chung gồm hạng mục con; có mẫu cho HD, PB và hội đồng. Chủ tịch/Thư ký dùng chung cấu trúc mẫu hội đồng, nhưng tạo hai phiếu và hai điểm riêng cho từng Sinh viên theo [PDR-024](../decisions/PDR-024-mau-hoi-dong-chung-phieu-diem-rieng.md).
- Mỗi tiêu chí chấm cấp cuối có điểm tối đa; tổng các điểm tối đa phải đúng 10 trước khi mẫu được dùng. Điểm phiếu tính bằng tổng điểm cấp cuối, tiêu chí cha chỉ nhóm, không cho nhập tổng độc lập theo [PDR-035](../decisions/PDR-035-cong-diem-tieu-chi-cap-cuoi.md).
- Trạng thái mẫu: đang dùng, đã đóng, nháp. Mẫu Nháp chưa gán sửa trực tiếp; mẫu đã gán chỉ cho tạo phiên bản mới, hiển thị lịch sử phiên bản theo [PDR-025](../decisions/PDR-025-phien-ban-hoa-mau-phieu-da-gan.md). Lỗi: trùng tên mẫu, trùng tên tiêu chí; hỏi lại khi xóa mẫu và khi xóa tiêu chí; nút Hủy khi sửa; có ô mô tả.
- Trong từng đợt, khi đã có phiếu điểm đầu tiên dùng một loại mẫu HD/PB/Hội đồng, khóa thao tác chuyển sang phiên bản mẫu khác của cùng loại; hiển thị phiên bản đang dùng và lý do khóa theo [PDR-026](../decisions/PDR-026-khoa-phien-ban-mau-trong-dot-sau-diem.md).
- Chỉ cho xóa mẫu Nháp chưa từng gán; mẫu đã từng gán không hiện thao tác xóa có hiệu lực, kể cả chưa có phiếu, và có thể Đóng để ngừng gán mới theo [PDR-027](../decisions/PDR-027-chi-xoa-mau-nhap-chua-gan.md). Khi từ chối xóa phải hiện lý do. Đợt đang dùng mẫu đã đóng vẫn chấm tiếp bằng bản đã gán theo [PDR-028](../decisions/PDR-028-dong-mau-khong-chan-dot-dang-dung.md).

**Quy tắc nghiệp vụ**

- Phiếu chấm luôn mở, điểm chấm riêng từng sinh viên (cột Điểm SV1, SV2).
- Ghi chú triển khai (`/giao-vu/phieu-danh-gia`, API `api/evaluation-templates`, chỉ Giáo vụ). **Bố cục theo yêu cầu của người dùng 2026-10-31, khác artboard** (artboard để khối gán, danh sách thẻ và trình sửa chung một trang): trang chia hai mục.
  - **Mục trên — Gán mẫu theo đợt khóa luận:** bảng mỗi đợt một hàng, ba cột vai trò (HD, PB, Hội đồng) hiện tên mẫu đang gán hoặc "Chưa gán", kèm "n/3 vai trò đã gán". "Gán mẫu" mở panel bên phải chọn mẫu cho từng vai trò (chọn là gán ngay, "Chưa chọn mẫu" là gỡ); **đợt đã kết thúc không hiện trong danh sách; đợt nháp và đang diễn ra hiện và gán được** (người dùng chốt 2026-10-31); phần này chỉ lọc ở giao diện vì backend chưa có mô-đun Đợt. Chỉ mẫu đủ điều kiện gán được.
  - **Mục dưới — Danh sách mẫu phiếu:** bảng (tên, số tiêu chí, trạng thái, đang gán cho, cập nhật) với thao tác nhanh Xem chi tiết, Chỉnh sửa mẫu chưa khóa, Tạo phiên bản mới từ mẫu đã khóa và Xóa mẫu Nháp chưa từng gán. Bấm tên mẫu mở panel bên phải ở chế độ xem; "Tạo mẫu phiếu" mở panel tạo mới. Panel đóng được bằng nút X, Escape, bấm nền; đang sửa dở thì hỏi bỏ thay đổi.
  - **Trạng thái:** tổng điểm các tiêu chí chung chưa đủ 10 hoặc hạng mục con chưa khớp → lưu là **Nháp** (khung cảnh báo vàng); đủ điều kiện → **Đủ điều kiện sử dụng**; đã gán cho vai trò chấm của một đợt → **Đang được sử dụng**; mẫu Đóng ngăn gán mới. Thang điểm cố định 10, không cần thiết lập. Mẫu mới bắt đầu từ điểm 0 (lưu là Nháp), tên mặc định "Mẫu phiếu mới" tự thêm số "(2)" để không trùng. Sau lần gán đầu tiên, cấu trúc mẫu bị khóa vĩnh viễn kể cả sau gỡ gán; chỉnh sửa bằng phiên bản mới.
  - **Backend:** trạng thái lưu là `Draft`, `Active` hoặc `Closed`. Nháp cho điểm ≥ 0 và không cần khớp tổng; `Active` bắt buộc điểm > 0, có tiêu chí và hạng mục, tổng khớp. Chuyển Draft ⇄ Active khi chưa từng gán và chưa khóa; Closed không về Draft. Mẫu có `description` cho từng tiêu chí (≤ 500 ký tự). `isVersionLocked` biểu thị phiên bản đã được bảo vệ, `sourceTemplateId` liên kết phiên bản nguồn; lịch sử gán được giữ khi gỡ hoặc đổi mẫu.
  - Quy tắc dữ liệu: tên mẫu duy nhất (không phân biệt hoa thường/khoảng trắng); không trùng tên tiêu chí trong mẫu, tên hạng mục trong tiêu chí; điểm tối đa hai chữ số thập phân. Có phần xem trước cột Điểm SV1/SV2.
  - Xóa mẫu: chỉ Nháp chưa từng gán và chưa bị khóa; các trường hợp khác trả 409, kể cả request cũ có `removeAssignments=true`. Migration bảo vệ mọi mẫu có trước thời điểm nâng cấp vì dữ liệu cũ không lưu đủ lịch sử gán; có thể tạo phiên bản mới từ các mẫu này.
  - Khi triển khai migration theo dõi khoảng gán, giữ nguyên mọi khóa phiên bản đã có. API mẫu phiếu bổ sung `assignmentHistory` (id, roundId, role, assignedAt, endedAt, isLegacyUncertain); `assignments` và GET /assignments vẫn chỉ chứa gán hiện tại. Gán lại cùng mẫu là thao tác không tạo lịch sử mới; thay mẫu và gỡ gán ghi thời điểm kết thúc. PostgreSQL khóa giao dịch theo (RoundId, Role) trước, rồi khóa các mẫu liên quan theo thứ tự ID.
  - Lịch sử cũ dạng sự kiện không đủ dữ liệu xác định khoảng thời gian: chỉ sự kiện mới nhất khớp mỗi gán hiện tại được tiếp tục như khoảng đang mở (thời điểm bắt đầu cũ có thể chỉ là lần gán lại cuối); các sự kiện còn lại giữ nguyên với `isLegacyUncertain=true` và `endedAt=null`, không được coi là gán đang hoạt động. Không suy diễn thời điểm kết thúc hoặc mở khóa mẫu thiếu lịch sử. Ngăn kéo hiển thị riêng gán hiện tại, lịch sử và ghi chú về dữ liệu cũ.
  - Chưa làm: nút "Tải phiếu PDF" và "Tạo bản sao" của artboard.
  - Tạm thời: backend chưa có mô-đun Đợt nên mã đợt lưu dạng chuỗi (từ kho demo của màn Đợt), chưa là khóa ngoại. Chưa có phiếu điểm (thuộc không gian đề tài) nên chưa chặn sửa/đổi/xóa mẫu đã có điểm. Khi thang phiếu khác 10, điểm được quy về thang 10 (`ThesisScore.ToScale10`) trước khi vào công thức điểm khóa luận.

## Quản lý người dùng
- **Vai trò:** Giáo vụ
- **Route gợi ý:** `/giao-vu/nguoi-dung`
- **Artboard:** `project/GiaoVu-NguoiDung.dc.html`
- **Mục đích:** Thêm, sửa, nhập Excel/CSV, đặt lại mật khẩu, xóa.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Danh sách"): Danh sách · Thêm thủ công · Thêm · thiếu thông tin · Thêm · trùng mã · Thêm · trùng email · Sửa · trùng email · Nhập CSV · chọn file · Nhập CSV · sai định dạng · Nhập CSV · xem trước · Đã nhập CSV · Sửa · đặt lại mật khẩu · Sửa · xóa (chưa có dữ liệu) · Sửa · xóa (đã có dữ liệu) · Sửa · tài khoản của bạn · Sửa · kích hoạt lại

**Hành vi**

- Lọc vai trò, trạng thái, tìm kiếm.
- Form dạng ngăn kéo theo vai trò: SV có lớp; GV có bộ môn, học hàm. Lỗi: thiếu thông tin, trùng mã, trùng email.
- Nhập Excel/CSV hai bước (chọn tệp, xem trước), cột: user_code, full_name, email, role, date_of_birth, class_name, department, academic_title, password (bắt buộc với GV/Giáo vụ, SV phải để trống). Excel được chuyển CSV UTF-8 ở trình duyệt, cùng API preview/commit, tối đa 2 MB và 2000 dòng; bỏ dòng lỗi, tải báo cáo lỗi không chứa mật khẩu. Xem PDR-004 và [PDR-055](../decisions/PDR-055-mat-khau-giang-vien-giao-vu-va-nhap-excel.md).
- Đặt lại mật khẩu: về mã người dùng hoặc nhập mật khẩu mới.

**Quy tắc nghiệp vụ**

- Xóa: chưa có dữ liệu thì xóa; có dữ liệu thì vô hiệu hóa (và có nút kích hoạt lại).
- Người dùng vẫn tự đổi mật khẩu ở Hồ sơ.
- Ghi chú giao diện (theo artboard): trạng thái chờ đổi mật khẩu hiển thị là "Chưa đăng nhập"; nhập tệp tự kiểm tra khi chọn tệp rồi hiện bước 2/2, đóng hộp thoại khi nhập xong; thông báo thao tác hiện bằng toast ([PDR-056](../decisions/PDR-056-thong-bao-thao-tac-bang-toast.md)), kết quả nhập có dòng lỗi kèm nút tải báo cáo ngay trong toast; có "Lưu và thêm tiếp"; Giáo vụ không tự xóa/vô hiệu hóa mình. Không báo "đã gửi thông báo cho người dùng" khi chưa xác nhận việc gửi. PDR-004 chỉ quy định CSV ở phiên bản cũ; theo PDR-055, giao diện nhận Excel/CSV và chuyển Excel sang CSV cho API.
- Ghi chú triển khai frontend (`/giao-vu/nguoi-dung`): mọi thao tác dùng API thật `/api/users` (hợp đồng tại [PDR-004](../decisions/PDR-004-nhap-tai-khoan-csv.md#hợp-đồng-api-quản-lý-tài-khoản)); không còn kho demo. Danh sách tải một lần, lọc/tìm/phân trang ở client. Lỗi trùng mã/email đến từ phản hồi 409 của máy chủ. Backend tự chặn Giáo vụ xóa hoặc vô hiệu hóa chính mình; nút trên giao diện chỉ là lớp ngoài. Đặt lại mật khẩu làm phiên đang mở của người đó hết hiệu lực và bắt đổi mật khẩu kèm OTP ở lần đăng nhập kế tiếp.
- Lịch sử thao tác (2026-11-07, chưa có artboard): mục "Lịch sử thao tác" thu gọn trong ngăn Sửa, chỉ tải khi mở; hiện tên thao tác, người thực hiện, thời điểm và giá trị trước/sau từng trường. Tài khoản tạo bằng nhập CSV ghi "Tạo tài khoản bằng nhập CSV" (xem [PDR-052](../decisions/PDR-052-hop-dong-quen-mat-khau-va-lich-su-tai-khoan.md)).
- Mật khẩu và nhập Excel (2026-11-07, [PDR-055](../decisions/PDR-055-mat-khau-giang-vien-giao-vu-va-nhap-excel.md)): khi thêm giảng viên/giáo vụ, form có ô Mật khẩu bắt buộc (tài khoản dùng ngay, không OTP); sinh viên không có ô này. Nút "Nhập Excel/CSV" mở hộp thoại cho chọn định dạng Excel (.xlsx) hoặc CSV (.csv) trước khi chọn tệp; danh sách cột có thêm `password` (GV, Giáo vụ).

## Quản lý đề tài
- **Vai trò:** Giáo vụ
- **Route gợi ý:** `/giao-vu/de-tai`
- **Artboard:** `project/GiaoVu-DeTai.dc.html`
- **Mục đích:** Danh sách đề tài của một đợt kèm bộ lọc. Tiêu đề trang là "Đề tài". **Đóng & công bố danh sách và xuất Excel đã chuyển sang Chi tiết đợt, tab Đề tài** (người dùng chốt 2026-11-03, [PDR-048](../decisions/PDR-048-cong-bo-de-tai-o-chi-tiet-dot.md)).

**Trạng thái và prop trên canvas**

- `view` (mặc định "Đã hết hạn gửi đề tài"): Đã hết hạn gửi đề tài · Chưa hết hạn gửi đề tài · Lọc không có kết quả · Chưa có đề tài · Xuất khi danh sách trống. Các trạng thái công bố/xuất trên artboard này nay thuộc artboard `GiaoVu-DotKhoaLuan` (tab Đề tài); trang `/giao-vu/de-tai` triển khai không còn nút, popup, banner công bố/xuất.

**Hành vi**

- Lọc đợt, GVHD, trạng thái (gồm `Không đủ điều kiện công bố`, `Không có nhóm`); phân trang. Dòng giới thiệu nói công bố làm ở Chi tiết đợt, tab Đề tài, còn xuất làm ở nút "Xuất hồ sơ đợt"; khi chọn một đợt hiện một dòng ngắn về tình trạng công bố ("đã công bố cho sinh viên ngày …" hoặc "chưa công bố") kèm liên kết "Mở tab Đề tài của đợt" tới `/giao-vu/dot/{id}?tab=de-tai`. Trang này không có nút xuất. Chưa làm chế độ xem "mọi đợt".
- Cột Khóa luận thay cột tiến độ; cờ cam "GV vượt mức".

**Quy tắc nghiệp vụ**

- Công bố xong thì GV không thêm hoặc xóa đề tài.
- Trạng thái đề tài thêm hai giá trị: `Không đủ điều kiện công bố` (kết thúc riêng, PDR-011) và `Không có nhóm` (đề tài đã công bố nhưng hết hạn đăng ký mà chưa có nhóm; kết thúc, không chặn kết thúc đợt).

- Ghi chú triển khai (2026-11-07; từ 2026-11-11 không còn cờ `NEXT_PUBLIC_ROUNDS_API`, luôn dùng API): màn này, Chi tiết đề tài và tab Đề tài của Chi tiết đợt dùng `GET /api/topics?roundId=` và `GET /api/topics/{id}` ([PDR-053](../decisions/PDR-053-de-tai-giang-vien-va-cong-bo-danh-sach.md)); nhóm, phản biện, hội đồng, bài nộp, điểm còn trống tới các phase sau; lịch sử có thêm nhóm "Nội dung". Ghi chú cũ dưới đây mô tả kho demo.
- Ghi chú triển khai frontend (`/giao-vu/de-tai`): chạy trên kho demo trong bộ nhớ (`app/frontend/src/features/topics/`, mất khi tải lại trang; "hôm nay" cố định ở 2026-10-26), chờ endpoint đề xuất `GET /api/topics?roundId=…`, `GET /api/topics/{id}`. Việc công bố nay lưu ở `Round.topicsPublishedAt` (xem Chi tiết đợt); `TopicService` không còn `publish`, `exportCsv`, giai đoạn đề tài hay `canPublish`. Số đề tài của GV = đề tài GV gửi + đề xuất SV đã chấp nhận (không tính Chờ GV duyệt, Bị từ chối). **Mức tối thiểu và tối đa đề tài mỗi GV lấy theo từng đợt (Cấu hình), chỉ để cảnh báo, không chặn.** Bảng 6 cột (Đề tài, GV hướng dẫn, GV phản biện, Hội đồng, Khóa luận, Trạng thái), 8 dòng/trang, tìm kiếm cả tên/mã sinh viên và giảng viên.

## Chi tiết đề tài (giáo vụ)
- **Vai trò:** Giáo vụ
- **Route gợi ý:** `/giao-vu/de-tai/[id]`
- **Artboard:** `project/GiaoVu-ChiTietDeTai.dc.html`
- **Mục đích:** Xem toàn bộ một đề tài.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Tổng quan"): Tổng quan · Báo cáo · Điểm · Lịch sử · Lịch sử · lọc Điểm · Lịch sử trống

**Hành vi**

- Bốn tab: Tổng quan, Báo cáo (các phiên bản), Điểm, Lịch sử.
- Tab Lịch sử: lọc trạng thái, nhóm, bài nộp, phân công, điểm; có trạng thái trống.

- Ghi chú triển khai frontend (`/giao-vu/de-tai/[id]`): chỉ xem; tab giữ trong `?tab=` (tong-quan, bao-cao, diem, lich-su). Tab Điểm hiện điểm từng phiếu (CTHĐ, TKHĐ, CBHD, CBPB) và điểm khóa luận theo cấu hình hệ số của đợt (PDR-065), làm tròn hai chữ số khi đủ bốn phiếu, nếu không hiện "Chưa đủ điểm". Cờ lệch theo PDR-066 so sánh từng điểm thành phần với điểm khóa luận chưa làm tròn, từ ngưỡng của đợt trở lên. Backend tính và trả về cờ cho giao diện và bản xuất; giao diện hiển thị chip cảnh báo, ô điểm đỏ và danh sách điểm lệch. Kho demo ngày 2026-11-02 dùng công thức cố định 1:1:2:2 và bốn cặp chéo PDR-007; đây là ghi chú lịch sử, đã được PDR-065/066 thay thế. Lịch sử mới nhất trước; đề tài chưa phát sinh sự kiện cần truy vết có lịch sử trống.
- Cập nhật giao diện theo artboard: tab đổi tên thành "Báo cáo và phiên bản", tiến độ 6 chặng, báo cáo nhóm theo Đề cương/Giữa kỳ/Cuối kỳ/Bản khóa luận. Đã bổ sung: nhóm sinh viên hiện mã · lớp; "Phân công và lịch bảo vệ" có Hướng dẫn, Phản biện, Hội đồng (đã/chưa công bố), Chủ tịch, Thư ký, Bảo vệ (thứ, ngày, giờ), Phòng và thứ tự (đề tài chưa xếp lịch hiện "Chưa phân công"/"Chưa xếp lịch"); tab Báo cáo và phiên bản có chip trạng thái từng nhóm (Đề cương "Đã duyệt dd/MM" hoặc "Chờ duyệt", Giữa kỳ/Cuối kỳ "N phiên bản", Bản khóa luận "Đã chốt Bản k" hoặc "N phiên bản · chưa chốt bản cuối"), nhãn "Lần n" (Đề cương) / "Bản n" đánh số trong từng loại, ghi chú thay đổi, tên tệp, nhãn Mới nhất / Nộp trễ. Với API thật, tệp tải qua backend theo quyền; kho demo vẫn khóa nút Tải. Chip "chốt bản cuối" hiện ở nhóm Bản khóa luận theo PDR-059; chip nhóm Giữa kỳ hiện "N phiên bản" thay cho "Đã nhận xét dd/MM" của artboard (chưa có dữ liệu nhận xét).

## Giảng viên phản biện

> **Cập nhật 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** màn riêng bỏ khỏi sidebar Giáo vụ (thay quyết định 2026-11-23 giữ làm trang chỉ xem); chỉ còn trong tab Đánh giá của trang đợt.

- **Vai trò:** Giáo vụ
- **Route gợi ý:** `/giao-vu/phan-bien`
- **Artboard:** `project/GiaoVu-PhanBien.dc.html`
- **Mục đích:** Phân công GV phản biện cho từng đề tài.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Chưa phân công"): Chưa phân công · Đã tự gợi ý · Đã lưu · GV phản biện đã nhập điểm

**Hành vi**

- Chọn GVPB từng dòng (khóa GVHD, hiện số đề tài đang nhận) hoặc gán hàng loạt; "Tự gợi ý" (bỏ GV đã đạt mức tối đa đề tài của đợt, ưu tiên cùng lĩnh vực rồi ít đề tài phản biện; chỉ điền sẵn bản nháp, Giáo vụ xác nhận bằng "Lưu và gửi thông báo" mới lưu; xem [PDR-062](../decisions/PDR-062-phan-cong-phan-bien-mot-gvpb-moi-de-tai.md)); thanh tải từng GV.
- "Lưu và gửi thông báo".

**Quy tắc nghiệp vụ**

- Chỉ phân công đề tài có đề cương đã được GVHD duyệt; không chờ báo cáo giữa kỳ/cuối kỳ để giao phản biện (xem [PDR-021](../decisions/PDR-021-phan-cong-phan-bien-sau-duyet-de-cuong.md)). Đề tài chưa duyệt đề cương nằm ở khung "Chưa đủ điều kiện" với lý do. Phản biện đã được phân công chỉ được nhập điểm sau khi nhóm nộp báo cáo cuối kỳ; không chờ báo cáo giữa kỳ hoặc chốt bản cuối (xem [PDR-022](../decisions/PDR-022-dieu-kien-nhap-diem-phan-bien.md)).
- Điều kiện đủ để phân công phản biện cố ý theo PDR-021 (chỉ cần đề cương đã duyệt), không theo chữ trên canvas Claude Design (artboard nêu "đủ 3 điều kiện"); khi hai bên lệch, giữ PDR-021.
- GVPB không trùng GVHD. Mỗi đề tài một GVPB; đổi người gửi kèm GVPB đang thấy, lệch thì báo "Phân công vừa thay đổi, tải lại" (PDR-062). Vượt mức tối đa đề tài của đợt chỉ cảnh báo.
- Từ phiếu phản biện đầu tiên của đề tài, ô thay Giảng viên phản biện bị khóa và backend chặn thay người; trước phiếu được đổi có lịch sử/thông báo, hiển thị lý do khóa theo [PDR-023](../decisions/PDR-023-khoa-thay-giang-vien-phan-bien-sau-phieu.md).

- Ghi chú triển khai (2026-11-17; không có artboard `GiaoVu-PhanBien` trong repo nên bám đặc tả này và `DESIGN.md`; API `/api/reviewer-assignments`, [PDR-062](../decisions/PDR-062-phan-cong-phan-bien-mot-gvpb-moi-de-tai.md)): chọn đợt ở đầu trang, giữ trong `?dot=`. Thanh công cụ có "Tự gợi ý" (hộp xác nhận, chỉ điền sẵn, dòng được điền có chip "Gợi ý") và "Lưu và gửi thông báo" (hộp xác nhận, ghi cả lô; dòng lỗi báo tại chỗ `role="alert"` và giữ nháp, kết quả chung bằng toast). Bảng: Mã, Đề tài, Lĩnh vực, GVHD, Nhóm, Điều kiện (chip: Đủ điều kiện, Chưa duyệt đề cương, Đề tài không có nhóm, Đề tài đã kết thúc, Đã khóa · có phiếu phản biện), GV phản biện (ô chọn kèm "đang PB n/tối đa"; GVHD của đề tài bị khóa với nhãn "(GVHD)"; dòng khóa tắt ô chọn và nêu lý do). Chọn nhiều dòng rồi "Gán hàng loạt" cũng chỉ điền nháp. Khung "Chưa đủ điều kiện" liệt kê đề tài kèm lý do; bảng "Tải của giảng viên" ở cột phải có chữ "Vượt mức" và banner cảnh báo khi bản nháp vượt `Tối đa đề tài mỗi GV` của đợt (chỉ cảnh báo). Chưa có trạng thái "GVPB đã nhập điểm" riêng vì phiếu thuộc P07; hiện chỉ có chip khóa khi `ReviewerFirstScoredAt` đã đặt.

## Hội đồng bảo vệ

> **Cập nhật 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** màn riêng bỏ khỏi sidebar Giáo vụ (thay quyết định 2026-11-23 giữ làm trang chỉ xem); chỉ còn trong tab Đánh giá của trang đợt.

- **Vai trò:** Giáo vụ
- **Route gợi ý:** `/giao-vu/hoi-dong`
- **Artboard:** `project/GiaoVu-HoiDong.dc.html`
- **Mục đích:** Lập hội đồng, xếp lịch, công bố.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Không cảnh báo"): Có cảnh báo · Không cảnh báo · Đang sửa · chọn ngày · Hội đồng mới (chưa có đề tài) · Xác nhận xóa · Đã công bố

**Hành vi**

- Danh sách hội đồng; chi tiết mặc định chỉ xem, nút Sửa mở chế độ sửa (thành viên, ngày, giờ bắt đầu/kết thúc từng đề tài, phòng, thêm/bớt/xếp đề tài) với Hủy/Lưu; Tạo hội đồng mở thẳng chế độ sửa. Quyền sửa sau công bố và đính chính theo PDR-018.
- Ô Ngày bảo vệ mở lịch tháng (tô khoảng thời gian bảo vệ của đợt, chấm ngày đã có hội đồng khác).
- Kho đề tài chưa xếp; công bố lịch; xóa hội đồng Nháp có xác nhận. Lịch đã công bố có thao tác Hủy riêng theo PDR-019, không xóa vật lý.

**Quy tắc nghiệp vụ**

- Hội đồng hai người (chủ tịch, thư ký).
- Mỗi đề tài chỉ thuộc một hội đồng và một lượt bảo vệ có hiệu lực; khi đổi lịch phải cập nhật lượt có hiệu lực và giữ lịch sử, không hiện hai lịch đồng thời cho Sinh viên/Giảng viên (xem [PDR-016](../decisions/PDR-016-mot-luot-bao-ve-co-hieu-luc-moi-de-tai.md)).
- Giáo vụ nhập giờ bắt đầu/kết thúc cho từng lượt; giờ kết thúc phải sau giờ bắt đầu; không áp thời lượng cố định (xem [PDR-017](../decisions/PDR-017-thoi-gian-tung-luot-bao-ve.md)).
- Lịch đã công bố được Giáo vụ sửa giờ/phòng/hội đồng trước khi có điểm hội đồng, bắt buộc lý do/lịch sử, kiểm tra lại xung đột và thông báo người bị ảnh hưởng. Khi đã có điểm, khóa sửa trực tiếp giờ/phòng; có thể ghi đính chính có lý do, giữ lịch gốc (xem [PDR-018](../decisions/PDR-018-sua-lich-da-cong-bo-va-dinh-chinh.md)).
- GVHD ngồi hội đồng chấm đề tài của mình: CHẶN. Hai hội đồng cùng phòng với thời gian chồng lấn: CHẶN lưu/công bố lịch theo [PDR-014](../decisions/PDR-014-chan-trung-phong-bao-ve.md). Một Giảng viên thuộc hai hội đồng chồng lấn giờ: CHẶN lưu/công bố theo [PDR-015](../decisions/PDR-015-chan-trung-lich-giang-vien-hoi-dong.md). Hủy lịch đã công bố theo [PDR-019](../decisions/PDR-019-huy-lich-bao-ve-da-cong-bo.md); thay Chủ tịch/Thư ký sau khi hội đồng có điểm bị chặn theo [PDR-020](../decisions/PDR-020-khoa-thay-thanh-vien-hoi-dong-sau-diem.md).
- Chỉ xóa được hội đồng Nháp; hội đồng đã công bố khóa nút Xóa. Giáo vụ được hủy lịch đã công bố trước điểm hội đồng, bắt buộc lý do/lịch sử/thông báo; sau điểm khóa Hủy thông thường (PDR-019). Không công bố khi đang sửa.
- Tên hội đồng do giáo vụ tự đặt.
- Ghi chú triển khai (2026-11-17, [PDR-063](../decisions/PDR-063-hoi-dong-va-lich-bao-ve.md)): theo PDR-014/015, trùng phòng và trùng giảng viên là **lỗi chặn lưu** (không phải cảnh báo như canvas); màn sửa xem trước xung đột qua `POST /api/councils/check`. Giờ lưu theo từng lượt (PDR-017); "Giờ bắt đầu + Phút mỗi đề tài" của canvas thành công cụ "Điền giờ tự động" chỉ điền sẵn. Mỗi hội đồng một ngày, một phòng. Ô ngày dùng bộ chọn ngày của trình duyệt kèm gợi ý khoảng mốc 7 thay cho lịch tháng tự dựng. Kho chỉ cho thêm đề tài đã duyệt đề cương; đề tài chưa đủ điều kiện hiện kèm lý do. Lịch đã công bố có "Hủy lịch" (lý do bắt buộc); sau khi có phiếu điểm chỉ có "Ghi đính chính". GVPB được ngồi hội đồng chấm cùng đề tài (OQ-032).

## Kết quả

> **Cập nhật 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** màn riêng bỏ; xác nhận, công bố kết quả làm ở trang đợt (tab Đề tài, mở rộng dòng đề tài; tab Đánh giá).

- **Vai trò:** Giáo vụ
- **Route gợi ý:** `/giao-vu/ket-qua`
- **Artboard:** `project/GiaoVu-KetQua.dc.html`
- **Mục đích:** Xác nhận điểm, công bố, xuất bảng điểm.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Chờ xác nhận"): Chờ xác nhận · Xem chi tiết điểm · Popup xác nhận · Chờ công bố · Popup công bố · Hủy xác nhận · Chưa đủ điểm · Xuất bảng điểm

**Hành vi**

- Các tab theo trạng thái đề tài (2026-11-03, PDR-049): Đã cho điểm, Có lệch điểm, Đã xác nhận, Đã hoàn tất, Đang cho điểm. Xem điểm bằng **mở rộng inline** "Chi tiết/Thu gọn" giống tab Đề tài của Chi tiết đợt; đề tài Có lệch điểm không xác nhận được và có "Gửi thông báo" cho người có điểm lệch, nếu lệch hội đồng thì gửi cả CT/TK (PDR-066); xác nhận, hủy xác nhận, công bố theo cả nhóm đề tài, từng đề tài hoặc theo lô; xuất bảng điểm Excel theo đợt.
- “Hủy xác nhận” là thao tác **Giáo vụ mở lại kết quả trước công bố** để sửa điểm: phải ghi lý do và lưu lịch sử; sau khi sửa phải xác nhận lại. Không mở lại bằng thao tác thông thường sau công bố (xem [PDR-005](../decisions/PDR-005-mo-lai-ket-qua-truoc-cong-bo.md)).

**Quy tắc nghiệp vụ**

- Điểm KLTN = (CT + TK + HD×2 + PB×2) / 6.
- Điểm tổng làm tròn số học lên hai chữ số tại mốc giữa, ví dụ `7.125 → 7.13` (xem [PDR-008](../decisions/PDR-008-lam-tron-diem-tong.md)).
- Nếu đến hạn mà nhóm chưa nộp bất kỳ bản khóa luận nào, kết quả chờ xử lý ngoại lệ và không tự động công bố hoặc đánh không đạt. Giáo vụ có thể mở hạn nộp bổ sung riêng cho nhóm, đặt hạn và ghi lý do/lịch sử theo [PDR-011](../decisions/PDR-011-tham-quyen-xu-ly-nhom-chua-nop-ban-khoa-luan.md). Nếu hết hạn bổ sung vẫn không nộp, Giáo vụ có thể kết thúc đề tài ở trạng thái riêng `Không đủ điều kiện công bố` kèm lý do; không hiển thị như điểm không đạt hoặc `Đã hoàn tất`.
- Đề tài đã kết thúc `Không đủ điều kiện công bố` không có nút mở lại/nộp/chấm tiếp thông thường; cách xử lý sai sót đặc biệt cần quyết định riêng theo PDR-011.
- Với nhóm có bản trong hạn bổ sung, nhóm tự chốt hoặc hệ thống chốt bản mới nhất khi hết hạn bổ sung; bản cuối đó được xét cùng các điều kiện xác nhận/công bố khác theo PDR-011.
- Giáo vụ xác nhận/công bố **theo cả nhóm đề tài**; công bố là đề tài Đã hoàn tất, không có bước "Đóng khóa luận" riêng (xem [PDR-049](../decisions/PDR-049-vong-doi-ket-qua-theo-nhom-de-tai.md), thay PDR-009).
- Với thao tác theo lô, xử lý các đề tài hợp lệ và hiển thị báo cáo từng đề tài thành công/bị bỏ qua kèm lý do; không báo toàn bộ thành công khi có đề tài bị bỏ qua (PDR-049, thay PDR-010).

## Thống kê
- **Vai trò:** Giáo vụ
- **Route gợi ý:** `/giao-vu/thong-ke`
- **Artboard:** `project/GiaoVu-ThongKe.dc.html`
- **Mục đích:** Số liệu một đợt.

**Trạng thái và prop trên canvas**

- `view` (mặc định "Văn bằng 1 (có dữ liệu)"): Văn bằng 1 (có dữ liệu) · Văn bằng 2 (đầu đợt) · Thạc sĩ (chưa có dữ liệu)

**Hành vi**

- Chọn đợt; đề tài theo trạng thái và theo 6 chặng; số đề tài từng GV so với mức tối thiểu, tối đa; phân bố điểm.
- Ba trạng thái: có dữ liệu, đầu đợt, chưa có dữ liệu.
- Ghi chú triển khai (2026-12-02, [PDR-078](../decisions/PDR-078-bang-diem-va-phan-bo-diem.md)): "Phân bố điểm khóa luận" đếm sinh viên của đề tài Đã xác nhận/Đã hoàn tất theo năm mức xếp loại của đợt (thanh ngang như khối trạng thái, thay cho cột của canvas), kèm dòng "Đơn vị: sinh viên. Trung bình …, cao nhất …, thấp nhất …". Chưa có đề tài được xác nhận thì hiện ghi chú `role="note"`. Hai nút "Excel bảng điểm" và "CSV bảng điểm" xuất mỗi sinh viên một dòng, 17 cột theo PDR-078; nút bị vô hiệu khi bảng điểm rỗng.
- **Cập nhật 2026-12-06:** nút xuất bảng điểm (CSV/Excel) **bỏ** khỏi màn này; thay bằng dòng chỉ dẫn dạng liên kết "Xuất ở trang đợt › Xuất hồ sơ đợt" ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md) mục 4). Phân bố điểm giữ nguyên.

## Gửi thông báo (giáo vụ)

> **Cập nhật 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)):** trang riêng bỏ; Giáo vụ soạn thông báo ở tab Thông báo của trang đợt, gửi toàn đợt.

- **Vai trò:** Giáo vụ
- **Route gợi ý:** `/giao-vu/thong-bao/gui`
- **Artboard:** `project/GiaoVu-ThongBao.dc.html`
- **Mục đích:** Gửi cho tất cả SV, tất cả GV hoặc tất cả người dùng, lọc theo đợt.

**Trạng thái và prop trên canvas**

- `viewAs` (mặc định "Giáo vụ"): Giảng viên · Giáo vụ
- `view` (mặc định "Soạn mới"): Soạn mới · Gửi cho một nhóm · Thiếu thông tin · Đã gửi · Xác nhận xóa

**Hành vi**

- Cùng bố cục với GV-ThongBao; lỗi thiếu tiêu đề hoặc nội dung; danh sách đã gửi; xác nhận “Ẩn khỏi danh sách đã gửi của bạn”.
- Ghi chú triển khai (2026-12-01, P08-S01): `/giao-vu/thong-bao/gui` chọn đợt đang diễn ra và phạm vi Tất cả sinh viên / Tất cả giảng viên / Tất cả người dùng của đợt (`POST /api/notifications/posts`, gửi lặp cùng mã không tạo bản trùng). Bảng thông báo ở Trang chủ đọc `GET /api/notifications/posts` với bộ lọc Tất cả / Từ giáo vụ / Tôi đã gửi.

**Quy tắc nghiệp vụ**

- Đăng lên Bảng thông báo, tab Thông báo của đề tài và chuông.
- Xóa khỏi danh sách đã gửi chỉ tác động tới người gửi; người nhận vẫn xem được và lịch sử gửi được giữ theo [PDR-038](../decisions/PDR-038-an-thong-bao-da-gui-chi-voi-nguoi-gui.md).

## Không gian đề tài (góc nhìn giảng viên)
- **Vai trò:** Giảng viên
- **Route gợi ý:** `/de-tai/[id] (cùng route với bản sinh viên)`
- **Artboard:** `project/KhongGianDeTai-GV.dc.html`
- **Mục đích:** Cùng màn với KhongGianDeTai; khác quyền theo vai trò của người xem.

**Trạng thái và prop trên canvas**

- `phase` (mặc định "Khóa luận"): Đề cương · Khóa luận · Sau bảo vệ
- `tab` (mặc định "Điểm số"): Tổng quan đề tài · Thông báo · Hoạt động · Điểm số
- `gvRole` (mặc định "Hướng dẫn"): Hướng dẫn · Phản biện · Thư ký hội đồng · Chủ tịch hội đồng
- `defenseScheduled` (mặc định True)
- `resultPublished` (mặc định False)
- `groupSize` (mặc định "2 sinh viên"): 2 sinh viên · 1 sinh viên (canvas chỉ có hai giá trị; số tối đa thật theo cấu hình đợt, [PDR-069](../decisions/PDR-069-so-sinh-vien-toi-da-moi-nhom.md))
- `progressOpen` (mặc định True)
- `view` (mặc định "Mặc định"): Mặc định · Thiếu điểm hạng mục · Kết quả đã xác nhận
- `viewAs` (mặc định "Giảng viên"): Sinh viên · Giảng viên

**Hành vi**

- Prop `gvRole`: Hướng dẫn, Phản biện, Thư ký hội đồng, Chủ tịch hội đồng; duyệt đề cương theo danh sách yêu cầu; nhận xét giữa kỳ có nút lưu.
- Nhóm nộp một phiên bản đề cương mới cho cả lần sửa, liên kết các yêu cầu đang mở; GVHD đóng từng yêu cầu riêng và chỉ duyệt khi không còn yêu cầu mở. Hạn nộp lại theo mốc Đề cương chung, không theo hạn riêng từng yêu cầu (xem [PDR-013](../decisions/PDR-013-yeu-cau-chinh-sua-de-cuong.md)).
- Ghi chú triển khai (2026-11-12, [PDR-057](../decisions/PDR-057-de-cuong-va-yeu-cau-chinh-sua.md), cập nhật 2026-11-16 theo [PDR-061](../decisions/PDR-061-khong-gian-de-tai-khung-va-tab.md)): GVHD tạo yêu cầu (cần đã có phiên bản), "Xác nhận hoàn tất" từng yêu cầu sau khi nhóm đã nộp lại phiên bản liên kết với nó (trước đó nút khóa kèm "Chờ nhóm nộp lại phiên bản mới."), nhận xét/sửa nhận xét từng phiên bản, duyệt phiên bản mới nhất qua hộp xác nhận ("Chưa duyệt" / "Duyệt Lần n"); nút duyệt khóa kèm lý do khi còn yêu cầu mở. Duyệt không đổi trạng thái đề tài (PDR-049). Khung tiến độ, tab và aside tuân theo PDR-061. GV phản biện/hội đồng chưa có quyền xem ở màn này (thuộc Phase 05–06).
- Chấm điểm: lỗi bỏ trống hạng mục; trạng thái "kết quả đã xác nhận, không sửa được".
- Với `gvRole` Chủ tịch hội đồng, hiện điểm CTHĐ và TKHĐ Thư ký đã nhập; có quyền sửa phiếu theo PDR-066. Hiện thực đang giới hạn sửa khi lệch; OQ-034(a) chờ xác nhận quyền sửa khi không lệch.
- Tab Điểm số: GV thấy điểm đã lưu của các vai trò khác.
- Ghi chú triển khai (2026-12-01, P07-S01, [PDR-072](../decisions/PDR-072-phieu-diem-theo-sinh-vien.md)):
  - Tab Điểm số dùng `GET /api/topics/{id}/score-sheets` và có ba thẻ: Chấm điểm hướng dẫn, Chấm điểm phản biện, Điểm hội đồng. Thẻ Điểm hội đồng có công tắc "Phiếu chủ tịch / Phiếu thư ký".
  - Mỗi thẻ là bảng "Tiêu chí chung · hạng mục con" × "Tối đa" × một cột cho từng Sinh viên. Ô nhập đặt ở hạng mục cấp cuối, tổng tiêu chí và tổng phiếu tự cộng.
  - Bấm "Lưu điểm" (hoặc "Lưu phiếu chủ tịch" / "Lưu phiếu thư ký") thì lưu từng Sinh viên có thay đổi. Thiếu hạng mục thì hiện khối "Chưa lưu được điểm. Còn n hạng mục bỏ trống" và tô đỏ ô trống. Kết quả lưu báo bằng toast.
  - Quyền nhập lấy từ `canSave` của API, không lấy từ `viewerRole`, vì một GV có thể vừa phản biện vừa ngồi hội đồng. Lý do chưa nhập được (ví dụ "Nhóm chưa nộp báo cáo cuối kỳ") hiện bằng banner `role="note"`.
  - Đã xác nhận thì hiện "Giáo vụ đã xác nhận kết quả; phiếu không sửa được." và bỏ ô nhập.
  - Mỗi phiếu có dòng "người chấm · người nhập · thời điểm · mẫu" và lịch sử sửa mở rộng được. Thẻ cuối hiện bốn điểm thành phần từng Sinh viên kèm chip "Lệch" theo PDR-066.
  - Chưa làm: nhận xét kèm phiếu, "Tải phiếu PDF".
  - Cập nhật P07-S02 (2026-12-01): khi phiếu đang nhập đủ hạng mục và cùng ba điểm đã lưu cho thấy điểm của chính phiếu này lệch so với Điểm KL (hệ số, ngưỡng của đợt lấy từ `grading` của API), thẻ hiện khối `role="alert"` "Điểm đang nhập lệch so với điểm khóa luận, chưa lưu được" kèm điểm lệch và ngưỡng, không gửi lưu; máy chủ cũng trả 409 với cùng điều kiện. Điểm người khác lệch thì vẫn lưu, gắn chip "Lệch" và báo người có điểm lệch.
  - Cập nhật P07-S03 (2026-12-01): Sinh viên chỉ thấy khối "Điểm của bạn" (bốn điểm thành phần, Điểm khóa luận, xếp loại) khi đề tài Đã hoàn tất, đọc `GET /api/topics/{id}/results`; máy chủ chỉ trả dòng của chính sinh viên.

**Quy tắc nghiệp vụ**

- KhongGianDeTai-GV và KhongGianDeTai cùng mã trên canvas; dựng thành một màn, quyền lấy từ vai trò của người xem.
- Sinh viên chỉ thấy điểm sau khi công bố.

## Thay đổi 2026-11-23 chưa có canvas

Các quyết định [PDR-065](../decisions/PDR-065-cau-hinh-diem-theo-dot.md)–[PDR-071](../decisions/PDR-071-trang-chu-giao-vu-va-giang-vien.md) chưa có canvas tương ứng; khi canvas và quyết định khác nhau, theo quyết định (CONTENT.md). Màn cần dựng hoặc sửa:

- **Chi tiết đợt, tab Đánh giá** (Giáo vụ): thêm cấu hình điểm (bốn hệ số kèm công thức xem trước, ngưỡng lệch, cận xếp loại sửa được, hỏi lưu mặc định theo chương trình, khóa khi mở đợt), phân công phản biện, lập hội đồng, nhập vai trò hàng loạt bằng `.xlsx`.
- **Chi tiết đợt, tab Giảng viên:** ba ô Hướng dẫn, Phản biện, Hội đồng cho từng Giảng viên.
- **Chi tiết đợt, tab Cấu hình:** nhập ngày bắt đầu để tự điền chín mốc, cảnh báo và gợi ý ngày khi sửa mốc gây xung đột, mốc 4–9 được để trống; số Sinh viên tối đa mỗi nhóm.
- **Phiếu chấm:** cảnh báo lệch trước khi lưu, chặn lưu khi điểm đang nhập bị lệch.
- **Gửi đề tài của Giảng viên:** ô mã Sinh viên giữ chỗ kèm họ tên (2026-12-06: thay bằng ô chọn Sinh viên của đợt, PDR-079); màn xác nhận giữ chỗ của Sinh viên và email xác nhận.
- **Menu Giảng viên phản biện, Hội đồng bảo vệ** (Giáo vụ): chuyển thành trang chỉ xem qua nhiều đợt, có nút mở tab Đánh giá của đợt. *(2026-12-06: bỏ cả hai mục theo PDR-079.)*
- **Trang chủ Giáo vụ:** khối "Cần xử lý" và thẻ đợt có trạng thái, số liệu nhanh (2026-12-06: cấu trúc mới theo PDR-079, xem mục dưới). **Trang chủ Giảng viên:** đợt đang tham gia, việc cần làm có hạn, thay đổi mới nhất, lịch hội đồng, thông báo từ Giáo vụ.

## Thay đổi 2026-12-06 chưa có canvas

Theo [PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md). Khi canvas và quyết định khác nhau, theo quyết định. Lưu ý canvas: ngày `dd/mm/yyyy` mọi nơi; không đóng khung lồng nhau (empty state, danh sách, khối con trong card không thêm viền riêng); combobox/select đủ `padding-right`, chevron canh giữa dọc và cách mép phải đều; danh sách gọn, chi tiết/sửa mở trong pop-up, expand card hoặc side panel; dùng chung component giữa trang lẻ và tab.

### Trang chủ Giáo vụ (`/giao-vu`)

- **Cần xử lý:** bất thường của mọi đợt: bảy loại của PDR-071 và ba loại mới (nộp trễ, lệch điểm, giữ chỗ sắp hết hạn). Mỗi dòng ghi đợt, số lượng. Bấm dòng mở `/giao-vu/dot/{id}` đúng tab, đã lọc sẵn. Việc chỉ một nút (Gửi nhắc Giảng viên dưới mức tối thiểu, nhắc Sinh viên chưa có nhóm) có nút làm ngay trên dòng, báo kết quả bằng toast (PDR-056).
- **Mới cập nhật:** khoảng 10 dòng, chỉ sự kiện dẫn tới việc của Giáo vụ (Giảng viên gửi xong đề tài, nhóm hủy đăng ký, hội đồng nhập đủ điểm, đề xuất bị từ chối…); không phải dòng thời gian mọi sự kiện. Bấm dòng mở đúng chỗ trong trang đợt. Danh sách sự kiện chính xác: OQ-041.
- **Thẻ đợt:** trạng thái đợt, mốc đang chạy, số liệu nhanh (số đề tài, Sinh viên có nhóm, đã phân công phản biện, đã có điểm, có lệch); "đã có điểm" và "có lệch" là số thật. Bấm thẻ vào `/giao-vu/dot/{id}`. Bỏ `/giao-vu?dot=`.
- Ghi chú triển khai (2026-12-06, P3): mỗi dòng Cần xử lý có chip loại, tên đợt, câu mô tả là liên kết tới trang đợt đã lọc, nút "Xử lý"; dòng Sinh viên chưa có nhóm có "Gửi nhắc SV", dòng GV dưới tối thiểu có "Nhắc GV" (PDR-077: thành công toast số người đã nhắc, bị từ chối toast lý do, dòng giữ nguyên, nút khóa khi đang gửi). Nộp trễ mở `?tab=de-tai&loc=nop-tre`, lệch điểm mở `?tab=de-tai&loc=lech-diem`; tab Đề tài hiện chip "Bộ lọc đang áp" kèm số và nút "Bỏ lọc". "Giữ chỗ sắp hết hạn" chưa có dữ liệu (P9c).
- Ghi chú triển khai (2026-12-06, P4): khối "Mới cập nhật" dưới Cần xử lý: tiêu đề kèm câu giải thích như canvas, mỗi dòng là liên kết (chip loại, câu sự kiện, tên đợt, ngày giờ `dd/mm/yyyy HH:mm`), hiện 5 dòng đầu và nút "Xem thêm N cập nhật"/"Thu gọn"; rỗng thì một dòng "Không có cập nhật nào trong 7 ngày qua." Loại và thời hạn theo OQ-041(a) phương án tạm.

### Trang chủ Giảng viên (`/gv`)

- Bốn khối theo [PDR-071](../decisions/PDR-071-trang-chu-giao-vu-va-giang-vien.md), dữ liệu từ `GET /api/lecturer/home`, rồi bảng thông báo của từng đợt và thẻ đợt (mở `/gv/dot/{id}`):
  - **Đợt đang tham gia:** chip vai trò HD, PB, HĐ theo cờ của đợt, số đề tài hướng dẫn so với mức tối thiểu/tối đa.
  - **Việc cần làm:** đề cương chờ duyệt, đề xuất chờ trả lời, thiếu đề tài so với mức tối thiểu, phiếu chấm chưa nhập, điểm của mình bị lệch. Mỗi dòng có chip loại, chip vai trò, hạn `dd/mm/yyyy` (hoặc "Quá hạn", "Không có hạn") và nút "Xử lý". Hạn gần nhất lên trước, việc không có hạn xuống cuối.
  - **Thay đổi mới nhất:** sự kiện của đề tài mình hướng dẫn chưa xem và việc mình vừa được phân công phản biện, trong 7 ngày, tối đa 10 dòng.
  - **Lịch hội đồng sắp tới:** hội đồng mình là Chủ tịch hoặc Thư ký, từ hôm nay trở đi, kèm nút mở phiếu chấm.
- Phương án tạm, chờ xác nhận: chưa có ngưỡng "sắp hết hạn" nên việc đang chờ nào cũng hiện kèm hạn của mốc, không lọc theo ngưỡng ([OQ-033](../OPEN_QUESTIONS.md) (d)); loại sự kiện và cửa sổ 7 ngày của "Thay đổi mới nhất" theo [OQ-041](../OPEN_QUESTIONS.md) (a). Việc xếp vào hội đồng chưa có mốc thời gian nên chưa vào "Thay đổi mới nhất".

### Trang đợt của Giáo vụ (`/giao-vu/dot/{id}`): tab Thông báo và Xuất hồ sơ đợt

- **Tab Thông báo:** danh sách thông báo của đợt (tiêu đề, người gửi, ngày) và ô soạn (tiêu đề, nội dung). Gửi cho toàn bộ đợt (mọi Sinh viên và Giảng viên của đợt), không chọn nhóm hay cá nhân; nói rõ phạm vi và số người nhận ngay trên ô soạn. Thiếu tiêu đề hoặc nội dung báo tại ô; gửi xong toast. "Ẩn khỏi danh sách đã gửi của bạn" theo PDR-038.
- **Nút "Xuất hồ sơ đợt"** ở đầu trang, bấm được ở mọi trạng thái đợt. Phần điểm và báo cáo cuối kỳ chỉ xuất khi đã xác nhận hết đề tài của đợt (cập nhật 2026-12-06 14:41, thay ý "Excel ghi rõ Điểm chưa công bố"). Khi chọn tất cả (mặc định), tải về `.zip` gồm một Excel bốn sheet (Đề tài; Điểm chi tiết; Hội đồng; Giảng viên) và thư mục tệp, mỗi đề tài một thư mục con chỉ chứa bản khóa luận cuối đã chốt (PDF). Cột từng sheet theo PDR-079. Gộp và thay các tệp CSV lẻ (`topics.csv`, `registrations.csv`, `grades.csv`). Nút "Xuất danh sách" ở tab Đề tài (PDR-048) và nút xuất bảng điểm ở Thống kê (PDR-078) **bỏ** (phần gộp của OQ-041(e) đã chốt 2026-12-06). Định dạng số, ngày theo PDR-078 (dấu chấm thập phân theo quyết định 2026-12-06 15:06, `dd/MM/yyyy`; xem DESIGN 02).
  - **Popup "Xuất hồ sơ đợt" (đề xuất tạm, chưa có trong quyết định của người dùng):** các ô tick *Sheet Đề tài*, *Sheet Điểm chi tiết*, *Sheet Hội đồng*, *Sheet Giảng viên*, *Thư mục PDF bản khóa luận cuối*; mặc định tick tất cả; phải chọn ít nhất một mục (không chọn thì nút Xuất bị khóa); chỉ chọn sheet mà không chọn PDF thì tải thẳng `ho-so-dot-{ten-dot}.xlsx`, có chọn PDF thì tải `ho-so-dot-{ten-dot}.zip`. Tên tệp hiển thị theo lựa chọn ngay trong popup. **Ô tick khóa (2026-12-06 14:41, đóng OQ-041(h)):** khi đợt còn đề tài chưa xác nhận (không tính "Không có nhóm", "Không đủ điều kiện công bố", giả định tạm OQ-042) thì ô *Sheet Điểm chi tiết* và *Thư mục PDF bản khóa luận cuối* **mờ, không tick được**, có dòng lý do "Còn N đề tài chưa xác nhận kết quả" và liên kết "Xem N đề tài chưa xác nhận" mở tab Đề tài đã lọc sẵn; ô tick của các mục này tự bỏ chọn. Các ô còn lại (Đề tài phần không điểm, Hội đồng, Giảng viên) vẫn chọn được; không chọn mục nào thì nút Xuất khóa. Khi đã xác nhận hết, popup như mô tả trên (không khóa). Backend chặn thật: API trả 409 kèm số và danh sách đề tài chưa xác nhận. Liên kết mở tab Đề tài với bộ lọc gộp **"Chưa xác nhận"** (kèm số), gồm mọi đề tài chưa Đã xác nhận/Đã hoàn tất, trừ "Không có nhóm" và "Không đủ điều kiện công bố" (giả định tạm OQ-042); số N ở popup và ở bộ lọc phải bằng nhau.
- Bỏ các mục sidebar "Giảng viên phản biện", "Hội đồng bảo vệ", "Kết quả", "Gửi thông báo" của Giáo vụ; công việc của chúng ở tab Đánh giá và tab Đề tài.
- Ghi chú triển khai (2026-12-06, P5): tab thứ bảy `thong-bao` sau tab Đánh giá, component `notices/components/NoticePanel.tsx` (`mode="staff"`): tiêu đề "Soạn thông báo cho đợt", chip "Gửi cho toàn bộ đợt · N giảng viên, M sinh viên", ô Tiêu đề, Nội dung, dòng giải thích "loa chung", nút Hủy và Gửi thông báo; đợt Nháp/Kết thúc khóa ô soạn và hiện lý do (`role="note"`). Danh sách bên dưới "Thông báo của đợt (N)" có bộ lọc Tất cả / Tôi đã gửi (`app-segmented`): Tất cả gọi `GET /api/notifications/posts?roundId&source=all` (Giáo vụ nhận mọi bài của đợt, kể cả bài giảng viên gửi nhóm; mỗi dòng tiêu đề, người gửi, nguồn, ngày `dd/mm/yyyy HH:mm`); Tôi đã gửi gọi `source=mine` (phạm vi, số người nhận, nút Ẩn, Tải thêm). Bấm dòng mở/thu gọn nội dung. Gửi: `POST /api/notifications/posts` với `audience: "all"`, `id` sinh một lần cho mỗi lần soạn. `/giao-vu/thong-bao/gui?dot={id}` chuyển tới `?tab=thong-bao`.

### Trang đợt của Giảng viên (`/gv/dot/{id}`)

Năm tab, đợt gắn sẵn cho mọi thao tác trong trang:

1. **Tổng quan:** mốc và Gantt của đợt, hạn gửi đề tài, số đề tài của mình so với mức tối thiểu–tối đa, vai trò của mình (HD/PB/HĐ).
2. **Đề tài của tôi:** đề tài mình trong đợt, nút "Gửi đề tài". Quy tắc khóa theo mốc và công bố giữ như màn "Đề tài của tôi" cũ (PDR-048/053).
3. **Sinh viên:** danh sách Sinh viên của đợt, mỗi dòng ghi *Chưa có nhóm*, *Đã có nhóm* hoặc *Đang được giữ chỗ* (kèm đề tài giữ chỗ).
4. **Đề xuất từ SV:** đề xuất của đợt gửi tới mình; thao tác chấp nhận/từ chối như `/gv/de-xuat`.
5. **Thông báo:** đọc thông báo của đợt; gửi thông báo cho tất cả nhóm mình hướng dẫn trong đợt hoặc chọn một vài nhóm (máy chủ chặn nhóm không thuộc mình).

**Form gửi đề tài:** ngoài Tên, Lĩnh vực, Mô tả, Yêu cầu có ô chọn Sinh viên: tìm theo mã hoặc tên, chỉ gợi ý Sinh viên của đợt, chọn nhiều đến số Sinh viên tối đa mỗi nhóm của đợt. Mỗi dòng gợi ý có chip trạng thái: *Chưa có nhóm* (chọn được); *Đang được giữ chỗ ở đề tài khác* (chọn được, cảnh báo); *Đã có nhóm* (mờ, không chọn được). Sinh viên được chọn vẫn phải xác nhận giữ chỗ (PDR-068 mục 2–5).

### Đề tài đang hướng dẫn (`/gv/dang-huong-dan`)

- Gom mọi đợt và chương trình Giảng viên đang tham gia; lọc theo chương trình và đợt.
- Bảng, mỗi dòng một nhóm/đề tài: chương trình, đợt, đề tài, thành viên, bốn chặng nộp (đề cương, giữa kỳ, cuối kỳ, bản cuối) mỗi chặng một chip có chữ *Đã nộp* / *Trễ* / *Chưa nộp* (có màu) kèm ngày `dd/mm/yyyy`, điểm. Huy hiệu **Mới** (số sự kiện chưa xem: nộp bản mới, nộp lại theo yêu cầu, gửi đề xuất) và số yêu cầu chỉnh sửa đang mở ("2 yêu cầu chờ").
- Bấm dòng mở **side panel** bên phải: tiến độ các chặng, yêu cầu chỉnh sửa đang mở, khoảng 5 sự kiện mới nhất, nút "Mở không gian đề tài" và "Gửi thông báo cho nhóm" (mở ô soạn gửi nhóm đó). Định nghĩa "chưa xem" và lúc đánh dấu đã xem còn mở ở OQ-041(b).
- Việc thật (duyệt đề cương, đóng yêu cầu, chấm điểm) làm ở Không gian đề tài. Không có nút Sinh viên tự tick hoàn thành yêu cầu.
- Trạng thái: đang tải, lỗi (nút Thử lại), chưa có nhóm nào (empty state không thêm khung).

### Sidebar sau thay đổi

- Giáo vụ: Trang chủ, Đợt khóa luận, Phiếu đánh giá, Người dùng, Đề tài, Thống kê.
- Giảng viên: Trang chủ, Đề tài đang hướng dẫn, Đề xuất từ SV, Phản biện, Hội đồng.

## Thay đổi 2026-12-19 chưa có canvas

Theo [PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md). Khi canvas và quyết định khác nhau, theo quyết định. Các điểm tạm ở [OQ-045](../OPEN_QUESTIONS.md).

### Landing `/` khi Sinh viên đã đăng nhập

- Header: giữ liên kết Kho đề tài, Về UIT, Liên hệ; thay nút Đăng nhập bằng chuông thông báo, liên kết "Hồ sơ" (`/ho-so`) và nút "Đăng xuất" (lỗi báo bằng toast). Giảng viên và Giáo vụ thấy nút "Vào trang làm việc" (về `/gv`, `/giao-vu`) thay Đăng nhập và vẫn thấy hero.
- Khối "Khóa luận của bạn" thay hero, `h1` cùng tên:
  - Thẻ đợt hiện tại (đợt Đang diễn ra; không có thì đợt Đã kết thúc muộn nhất): tên, chip trạng thái, mốc đang chạy kèm ngày, ba thông báo mới nhất (tiêu đề và ngày `dd/mm/yyyy`) và liên kết "Xem tất cả thông báo" tới `?tab=tong-quan`.
  - **Một nút chính** theo giai đoạn, ưu tiên từ trên xuống: Xác nhận lời mời (có lời mời giữ chỗ chờ xác nhận, kèm "Hạn xác nhận dd/mm/yyyy"), Xem điểm (kết quả đã công bố), Vào không gian đề tài, Xem đề xuất (đề xuất đang chờ GV duyệt), Đăng ký đề tài (đăng ký đang mở và chưa có đề tài), Mở trang đợt. Đề xuất bị từ chối không tính là có đề tài.
  - "Việc cần làm" (ngưỡng 7 ngày, OQ-045(b)): lời mời giữ chỗ còn hạn, hạn đăng ký khi chưa có đề tài, mốc nộp sắp hết hạn mà chưa có bản nộp, yêu cầu chỉnh sửa đang mở, lịch bảo vệ đã công bố. Mỗi dòng là liên kết cao tối thiểu 44px có chip loại và hạn; sắp theo hạn gần nhất. Rỗng: "Không có việc nào sắp đến hạn trong 7 ngày tới."
  - "Các đợt khác": liên kết gọn khi Sinh viên thuộc nhiều đợt.
  - Không có đợt: trạng thái trống "Bạn chưa thuộc đợt khóa luận nào đã mở. Liên hệ Giáo vụ Khoa."
  - Mỗi phần tải độc lập; lỗi một phần hiện tại chỗ (`role="alert"`), lỗi tải đợt có nút Thử lại.
- Kho đề tài các năm giữ nguyên bên dưới (không đổi API, không có tệp báo cáo cuối, OQ-045(d)).

### Trang đợt của Sinh viên (`/sv/dot/{id}`)

- Khung như trang đợt của Giảng viên: breadcrumb "Trang chủ / tên đợt", `h1` kèm chip trạng thái, bốn tab `role="tab"` (mũi tên, Home, End). Mọi lần chọn tab ghi `?tab=` (`tong-quan`, `de-tai`, `de-xuat`, `thanh-vien`). Tab mặc định: Đề tài khi đăng ký đang mở, ngược lại Tổng quan.
- Khi nhóm có đề tài dùng được: dải `role="note"` "Đề tài của nhóm: mã · tên" kèm nút "Mở không gian đề tài".
- **Tổng quan:** Gantt chỉ đọc (nút "Mở" ở mốc đăng ký dẫn tab Đề tài; mốc đề cương, giữa kỳ, cuối kỳ, chốt bản cuối dẫn `/de-tai/{id}?tab=hoat-dong` khi có đề tài) và "Thông báo của đợt" (không có bộ lọc "Tôi đã gửi").
- **Đề tài:** lời mời giữ chỗ ở trên cùng (xác nhận/từ chối), danh sách đề tài công bố để vào chi tiết và ghi danh, nút "Gửi đề xuất" mở tab Đề xuất với hộp thoại tạo; không mở được thì báo lý do bằng toast.
- **Đề xuất của tôi:** như màn Đơn đăng ký cũ, không có lời mời giữ chỗ.
- **Thành viên:** ô tìm theo tên hoặc mã (không phân biệt dấu), nhóm lựa chọn "Giảng viên (n)" và "Sinh viên (n)". Giảng viên: tên kèm học hàm, mã, bộ môn, vai trò Hướng dẫn, Phản biện, Hội đồng (chip có chữ), lọc theo bộ môn bằng bộ lọc chung. Sinh viên: tên, mã, lớp. Không email, số điện thoại hay trạng thái nhóm (OQ-045(c)).
- Đợt không tồn tại hoặc Sinh viên không tham gia: trạng thái "Không tìm thấy đợt", nút "← Về trang chủ".

### Sidebar sinh viên sau thay đổi

- "Đợt khóa luận" (tới đợt hiện tại; sáng cả ở danh sách và chi tiết đề tài của đợt), "Không gian đề tài" (khi có đề tài dùng được). Chưa thuộc đợt nào: sidebar không có mục (OQ-045(h)).

