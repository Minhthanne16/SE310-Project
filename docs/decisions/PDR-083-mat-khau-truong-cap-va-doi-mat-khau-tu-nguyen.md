# PDR-083 — Mật khẩu trường cấp và đổi mật khẩu tự nguyện

## Trạng thái

Đã được người dùng duyệt ngày 2026-12-14. Mã nguồn đang theo luồng cũ.

Quyết định này thay thế phần dùng MSSV làm mật khẩu ban đầu và bắt buộc sinh viên đổi mật khẩu kèm OTP ở lần đăng nhập đầu trong [PDR-002](PDR-002-xac-thuc-va-lo-trinh-ma-nguon.md), [PDR-003](PDR-003-otp-kich-hoat-qua-email.md), [PDR-004](PDR-004-nhap-tai-khoan-csv.md) và [PDR-055](PDR-055-mat-khau-giang-vien-giao-vu-va-nhap-excel.md). Phần từ chối mật khẩu cấp sẵn cho sinh viên trong PDR-055 cũng được thay thế.

## Quyết định

1. Sinh viên đăng nhập bằng mật khẩu do trường cấp và vào hệ thống ngay khi đăng nhập thành công. Sinh viên có thể tiếp tục dùng mật khẩu đó.
2. Khi sinh viên chủ động đổi mật khẩu, hệ thống gửi OTP đến Gmail của sinh viên để xác nhận lần đổi.
3. Giảng viên kích hoạt tài khoản khi đăng nhập thành công lần đầu bằng mật khẩu được cấp. Lần đăng nhập này không yêu cầu OTP hay đổi mật khẩu. Giảng viên có thể tiếp tục dùng mật khẩu đó.

## Phần triển khai còn mở

- Đối chiếu luồng cấp và nhập mật khẩu sinh viên với dữ liệu của trường. Xác định cách xử lý tài khoản sinh viên cũ đang chờ đổi mật khẩu.
- Xác định địa chỉ Gmail dùng để nhận OTP và vòng đời OTP cho thao tác đổi mật khẩu tự nguyện.
- Luồng quên mật khẩu, đặt lại mật khẩu bởi Giáo vụ và chính sách của tài khoản Giáo vụ tiếp tục theo quyết định tương ứng.

Theo dõi triển khai và kiểm thử tại [P01-S01](../plan/phase-01-tai-khoan-va-nen-dung-chung.md).
