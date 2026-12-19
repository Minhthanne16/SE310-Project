# Triển khai QLKLTN

Hướng dẫn đưa hệ thống lên máy chủ thật. Cơ sở dữ liệu dùng Neon theo [NEON.md](NEON.md); mọi secret đặt trong biến môi trường của máy chủ, không commit.

## 1. Thành phần

| Thành phần | Nguồn | Ghi chú |
| --- | --- | --- |
| `api` (ASP.NET Core, cổng 8080) | ảnh `ghcr.io/<repo>/backend:<sha>` do `publish.yml` đẩy khi merge vào `main` | chạy job nền chốt khóa luận, nhắc mốc, hết hạn giữ chỗ |
| `web` (Next.js standalone, cổng 3000) | ảnh `.../frontend:<sha>` | proxy `/api/*` tới `http://api:8080`, nên service API phải tên **`api`** |
| `ingress` (nginx) | `app/login-ingress.conf` | dùng chung network với `api`; giới hạn tải lên 21 MB; ghi đè `X-Forwarded-For` |
| PostgreSQL | Neon (pooled cho API, direct cho migration) | |
| Lưu trữ tệp | S3 tương thích (MinIO hoặc dịch vụ S3) | biến `Storage__*` |
| SMTP | Gmail App Password hoặc SMTP khác | bắt buộc để gửi OTP và liên kết đặt lại mật khẩu |

Đặt HTTPS (reverse proxy hoặc nền tảng) phía trước `ingress`: cookie đăng nhập luôn `Secure` ngoài môi trường Development nên chạy bằng HTTP thì không đăng nhập được.

## 2. Biến môi trường bắt buộc cho `api`

| Biến | Giá trị |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` (tắt OpenAPI/Scalar, bật cookie Secure) |
| `ConnectionStrings__DefaultConnection` | chuỗi Npgsql tới Neon, `SSL Mode=VerifyFull` |
| `Authentication__Jwt__SigningKey` | chuỗi ngẫu nhiên từ 32 byte; đổi khóa là đăng xuất mọi người |
| `FrontendOrigin` | URL công khai của web, ví dụ `https://qlkltn.truong.edu.vn` |
| `ForwardedHeaders__TrustedProxies` | IP của proxy tin cậy (`127.0.0.1` khi dùng nginx dùng chung network) |
| `Email__Host`, `Email__Port`, `Email__UseStartTls`, `Email__Username`, `Email__Password`, `Email__From` | SMTP thật |
| `Storage__Endpoint`, `Storage__AccessKey`, `Storage__SecretKey`, `Storage__Bucket` | kho tệp |
| `InitializeDatabase` | `true` ở lần chạy đầu hoặc khi có migration mới, sau đó có thể `false` |
| `SeedDevelopmentUsers` | **luôn `false`** (API từ chối khởi động nếu bật ngoài Development) |

Không đặt `Email__LocalDomainHost` ở production.

## 3. Tạo Giáo vụ đầu tiên

Database mới chưa có tài khoản nào. Lần chạy đầu đặt thêm:

```text
Bootstrap__StaffEmail=giaovu@truong.edu.vn
Bootstrap__StaffCode=GVU0001
Bootstrap__StaffFullName=Họ và tên Giáo vụ
Bootstrap__StaffPassword=<mật khẩu tạm 8-64 ký tự, có chữ và số, khác mã>
```

API tạo đúng một Giáo vụ nếu chưa có ai, buộc đổi mật khẩu ở lần đăng nhập đầu. Khởi động lại không tạo thêm. Sau khi đăng nhập và đổi mật khẩu, **xóa bốn biến này**. Các tài khoản còn lại do Giáo vụ tạo hoặc nhập tệp trong màn Người dùng.

## 4. Danh sách kiểm tra trước khi mở cho người dùng

- [ ] CI xanh trên `main` (backend, frontend, quét secret) và ảnh GHCR của đúng commit đã đẩy xong.
- [ ] `dotnet test` đầy đủ với PostgreSQL: `app/scripts/test-ghi-danh.ps1 -All` (dựng PostgreSQL tạm, không đụng dữ liệu thật).
- [ ] Neon: branch sao lưu trước khi chạy migration mới (xem NEON.md); `InitializeDatabase=true` chỉ trên đúng branch.
- [ ] Đăng nhập Giáo vụ đầu tiên, đổi mật khẩu, tạo thử một giảng viên và một sinh viên, kiểm tra thư tới hộp thật (OTP/đặt lại mật khẩu).
- [ ] Tải lên và tải xuống một tệp PDF (kiểm tra `Storage__*` và giới hạn 20 MB).
- [ ] `GET /health` trả 200; kho lưu trữ công khai `GET /api/topics/archive` giới hạn 60 lượt/phút/IP.
- [ ] Đã xóa biến `Bootstrap__*`; `SeedDevelopmentUsers=false`.

## 5. Quay lui

Triển khai ảnh theo `sha` nên quay lui là chạy lại ảnh `sha` cũ. Migration đã áp dụng không tự lùi: khôi phục từ branch Neon sao lưu trước khi migrate.
