# PDR-088 — Mật khẩu ngẫu nhiên khi Giáo vụ tạo tay hoặc đặt lại mặc định

Ngày: 2026-12-19. Trạng thái: áp dụng. Người quyết định: người phụ trách sản phẩm. Bổ sung [PDR-083](PDR-083-mat-khau-truong-cap-va-doi-mat-khau-tu-nguyen.md).

## Bối cảnh

Tạo sinh viên bằng tay và "đặt lại về mã người dùng" đều dùng MSSV làm mật khẩu, mà MSSV ai cũng biết hoặc đoán được. Nhập từ tệp đã bắt buộc mật khẩu riêng (PDR-083).

## Quyết định

1. Tạo tay sinh viên, và đặt lại mật khẩu không nhập giá trị: backend sinh mật khẩu ngẫu nhiên 10 ký tự (bỏ ký tự dễ nhầm, luôn có chữ và số, `PasswordPolicy.Generate`).
2. Mật khẩu chỉ trả về **một lần** trong phản hồi (`UserDto.InitialPassword`) và hiện trong hộp thoại có nút Sao chép; không lưu dạng rõ, không ghi vào nhật ký hay danh sách. Giáo vụ báo lại cho người dùng.
3. Người dùng mất mật khẩu thì dùng "Quên mật khẩu" qua Gmail, hoặc Giáo vụ đặt lại.
4. Giảng viên, giáo vụ giữ quy tắc cũ: Giáo vụ nhập mật khẩu khi tạo; đặt lại mặc định cũng sinh ngẫu nhiên và vẫn buộc đổi ở lần đăng nhập kế tiếp.
5. Bỏ `HashInitialPassword` (băm mã người dùng) vì không còn dùng.

## Hệ quả

Kiểm tra bằng test: mật khẩu sinh đạt chính sách, khác MSSV, băm khớp giá trị trả về, nhật ký đặt lại chỉ ghi `mode=generated`.
