# PDR-083 — Mật khẩu trường cấp và đổi mật khẩu tự nguyện

## Trạng thái

Đã được người dùng duyệt ngày 2026-12-14. Mã nguồn triển khai ngày 2026-12-15 (audit B02, nhánh `fix/audit-b02-b08-account-and-extension`); xem mục “Triển khai ngày 2026-12-15”.

Quyết định này thay thế phần dùng MSSV làm mật khẩu ban đầu và bắt buộc sinh viên đổi mật khẩu kèm OTP ở lần đăng nhập đầu trong [PDR-002](PDR-002-xac-thuc-va-lo-trinh-ma-nguon.md), [PDR-003](PDR-003-otp-kich-hoat-qua-email.md), [PDR-004](PDR-004-nhap-tai-khoan-csv.md) và [PDR-055](PDR-055-mat-khau-giang-vien-giao-vu-va-nhap-excel.md). Phần từ chối mật khẩu cấp sẵn cho sinh viên trong PDR-055 cũng được thay thế.

## Quyết định

1. Sinh viên đăng nhập bằng mật khẩu do trường cấp và vào hệ thống ngay khi đăng nhập thành công. Sinh viên có thể tiếp tục dùng mật khẩu đó.
2. Khi sinh viên chủ động đổi mật khẩu, hệ thống gửi OTP đến Gmail của sinh viên để xác nhận lần đổi.
3. Giảng viên kích hoạt tài khoản khi đăng nhập thành công lần đầu bằng mật khẩu được cấp. Lần đăng nhập này không yêu cầu OTP hay đổi mật khẩu. Giảng viên có thể tiếp tục dùng mật khẩu đó.

## Triển khai ngày 2026-12-15

- **Mật khẩu ban đầu của sinh viên do Giáo vụ đặt sẵn trong tệp import** (quyết định 2026-12-17): tệp gồm mã số sinh viên, tài khoản và mật khẩu của từng sinh viên; dòng thiếu mật khẩu bị từ chối, không dùng mã số sinh viên làm dự phòng. Mật khẩu theo cùng quy tắc với giảng viên và Giáo vụ (tối thiểu độ dài, có chữ và số, khác mã người dùng). Tạo thủ công từng sinh viên vẫn băm mã số sinh viên (chưa đổi, chờ quyết định).
- **Gmail nhận OTP** là địa chỉ email Giáo vụ nhập khi tạo thủ công hoặc nhập tệp, đúng trường email đang dùng để đăng nhập, quên mật khẩu; không thêm trường mới. Thông số OTP (hiệu lực 10 phút, gửi lại sau 60 giây, tối đa 5 lần sai) dùng nguyên của [PDR-003](PDR-003-otp-kich-hoat-qua-email.md).
- **Sinh viên không bao giờ bị bắt đổi mật khẩu.** Tạo mới, nhập tệp và Giáo vụ đặt lại không còn đặt cờ “bắt buộc đổi” cho sinh viên; tài khoản sinh viên cũ đang mang cờ này được bỏ qua khi đăng nhập, cấp token, quên mật khẩu và hiển thị (`User.PasswordChangeRequired`), không sửa dữ liệu cũ, không migration. Ngoại lệ (2026-12-19): sinh viên cũ còn cờ này mà đăng nhập bằng đúng MSSV (mật khẩu ban đầu kiểu cũ, công khai) bị từ chối, kèm hướng dẫn dùng Quên mật khẩu hoặc nhờ Giáo vụ đặt lại (`LoginHandler.LegacyInitialPasswordMessage`). Mật khẩu mới không được trùng mã nên chặn này hết tác dụng ngay khi họ đặt lại. Tài khoản mẫu phát triển (không mang cờ) không bị ảnh hưởng.
- **Đổi mật khẩu tự nguyện của sinh viên** ở Hồ sơ gồm hai bước: `POST /api/auth/activation-code` gửi OTP tới email tài khoản, rồi `POST /api/auth/change-password` nhận thêm `activationCode`. Chỉ đổi khi OTP đúng, còn hạn, chưa dùng. Giảng viên và Giáo vụ đổi như cũ, không OTP.
- **Giảng viên, Giáo vụ** được Giáo vụ đặt lại mật khẩu vẫn phải đổi ở lần đăng nhập kế tiếp (`change-initial-password`, không OTP).
- **Giáo vụ đầu tiên** tạo từ `Bootstrap__*` không bị bắt đổi mật khẩu (người dùng chốt 2026-12-20). Việc bắt đổi sau khi được đặt lại ở trên giữ nguyên.
- Sinh viên không có email: không gửi OTP, trả lỗi rõ. (Email là trường bắt buộc nên chỉ là chốt chặn phòng dữ liệu hỏng.)
- **Còn mở:** nguồn mật khẩu thật do trường cấp; chạy lại test đồng thời trên PostgreSQL thật; kiểm tra UI→API thật trên trình duyệt.

## Phần triển khai còn mở

- Đối chiếu luồng cấp và nhập mật khẩu sinh viên với dữ liệu của trường. Tài khoản sinh viên cũ đang chờ đổi mật khẩu: đã xử lý 2026-12-19 bằng chặn đăng nhập bằng MSSV (xem trên); sinh viên cũ không có email chỉ còn cách nhờ Giáo vụ đặt lại.
- Xác định địa chỉ Gmail dùng để nhận OTP và vòng đời OTP cho thao tác đổi mật khẩu tự nguyện.
- Luồng quên mật khẩu, đặt lại mật khẩu bởi Giáo vụ và chính sách của tài khoản Giáo vụ tiếp tục theo quyết định tương ứng.

Theo dõi triển khai và kiểm thử tại [P01-S01](../plan/phase-01-tai-khoan-va-nen-dung-chung.md).
