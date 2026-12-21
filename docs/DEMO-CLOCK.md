# Giờ giả lập và đợt demo (chỉ máy dev)

Dùng để demo 9 mốc của đợt mà không phải chờ thời gian thật. **Không bao giờ chạy ở production.**

## Chặn production
- Chỉ bật khi `DemoClock__Enabled=true` **và** `ASPNETCORE_ENVIRONMENT=Development`; khác thì API từ chối khởi động.
- API cũng từ chối khởi động nếu bật mà chuỗi kết nối trỏ tới `neon.tech` (DB production nằm ở Neon). Vì vậy chế độ `neon` của `chay-du-an.bat` không dùng được giờ giả lập.
- Khi tắt (mặc định): không đăng ký đồng hồ giả, `/api/demo/clock` trả 404, frontend dùng giờ thật và không hiện gì.

## Cách hoạt động
- Chỉ giữ **ngày giả** (theo giờ Việt Nam), cố định: qua nửa đêm thật vẫn đúng ngày đã chọn. Giờ trong ngày chạy theo đồng hồ thật.
- Ngày giả không lưu lại: mỗi lần API khởi động là về `DemoClock__DefaultDate`, mặc định 20/12/2026.
- **Dừng dự án rồi chạy lại là đợt demo sạch như mới**: lúc khởi động, hệ thống xóa đợt demo cũ cùng đề tài, nhóm, bài nộp (cả tệp), hội đồng, điểm, thông báo của đợt rồi dựng lại. Tài khoản (kể cả mật khẩu đã đổi), mẫu phiếu đánh giá và các đợt khác giữ nguyên.
- Việc xóa chạy lúc khởi động chứ không phải lúc tắt, nên tắt máy hay đóng ngang vẫn sạch. Vì vậy khởi động lại riêng API khi đang demo cũng làm mất dữ liệu demo.
- Giờ là chung cho cả hệ thống và mọi tài khoản. `GET /api/demo/clock` ai cũng đọc được; `PUT` (đặt ngày) và `DELETE` (về giờ thật) cho mọi tài khoản đã đăng nhập (Giáo vụ, giảng viên, sinh viên) nên người demo không phải đổi tài khoản chỉ để tua giờ.
- Mỗi lần đổi ngày, 3 job nền (nhắc hạn, hết hạn giữ chỗ, chốt kết quả) chạy ngay.
- Token đăng nhập cấp và kiểm hạn theo giờ thật nên tua ngày (tới hay lùi) không làm phiên hết hạn.
- Tua lùi có thể làm dữ liệu đã tạo ở ngày sau trông lệch (mốc thời gian, thông báo); muốn demo lại từ đầu thì dừng dự án rồi chạy lại.

## Giao diện
- Mọi vai trò thấy thanh vàng "Đang chạy giờ giả lập: ngày …" dưới thanh trên, kèm nút **Chỉnh giờ**.
- Bấm **Chỉnh giờ**: chọn đợt, bấm **Tới mốc này** cho từng mốc trong 9 mốc (nhảy tới ngày bắt đầu mốc), **+1 ngày**, **Tới hạn của mốc hiện tại**, đặt ngày tùy ý, hoặc **Về giờ thật**. Sau khi đổi, trang tự tải lại. Các tab và máy khác đang mở cũng tự tải lại sau tối đa 10 giây để nhảy theo (trình duyệt hỏi máy chủ mỗi 10 giây).

## Đợt demo dựng sẵn
Cờ `SeedDemoRound=true` (cùng điều kiện dev + DB local) tạo "Đợt demo KLTN" đang diễn ra, ngày cố định:

| Mốc | Thời gian |
|---|---|
| 1. GV gửi đề tài | 20/12/2026 – 26/12/2026 |
| 2. Công bố đề tài · SV đăng ký | 27/12/2026 – 02/01/2027 |
| 3. Đề cương | 03/01 – 16/01/2027 |
| 4. Báo cáo giữa kỳ | 17/01 – 13/02/2027 |
| 5. Báo cáo cuối kỳ | 14/02 – 13/03/2027 |
| 6. Lịch phản biện | 14/03 – 27/03/2027 |
| 7. Lịch bảo vệ | 28/03 – 10/04/2027 |
| 8. Thời gian cho điểm | 14/03 – 10/04/2027 |
| 9. Chốt bản cuối · công bố | 11/04 – 17/04/2027 |

Có 4 giảng viên (`GV1001`–`GV1004`) và 10 sinh viên (`23520001`–`23520010`), mật khẩu bằng mã người dùng, cùng tài khoản mẫu của nhóm: sinh viên `22520001` và giảng viên `GV0001` (Giáo vụ `GVU0001` thấy mọi đợt nên không cần thêm).

Đề tài mẫu (giảng viên gửi ở mốc 1, chưa công bố, chưa có nhóm):

| Đề tài | Giảng viên | Lời mời giữ chỗ |
|---|---|---|
| DT-001 Hệ thống gợi ý đề tài khóa luận bằng NLP | GV1001 | `23520001` |
| DT-002 Ứng dụng quản lý thư viện số cho khoa | GV1001 | `23520003`, `23520004` (đủ nhóm 2) |
| DT-003 Nền tảng đặt lịch khám bệnh trực tuyến | GV1002 | rỗng |
| DT-004 Chatbot hỗ trợ tư vấn tuyển sinh | GV1002 | `22520001` |
| DT-005 Hệ thống chấm bài lập trình tự động | GV0001 | rỗng |
| DT-006 Phân tích cảm xúc đánh giá sản phẩm tiếng Việt | GV0001 | `23520005` |
| DT-007 Giám sát chất lượng không khí bằng IoT | GV1003 | rỗng |

Lời mời chỉ hiện với sinh viên sau khi Giáo vụ công bố đề tài. Để thử phía sinh viên: Giáo vụ công bố đề tài, chỉnh giờ tới mốc "Công bố đề tài · SV đăng ký" (27/12), rồi đăng nhập sinh viên để xác nhận hoặc từ chối. Muốn demo lại từ đầu: dừng dự án rồi chạy lại.

## Bật ở máy dev
- Docker (`compose.yaml`): bật sẵn; đặt `DEMO_CLOCK=false` trong `backend/.env` để tắt.
- `chay-du-an.bat dev`: thêm `set "DemoClock__Enabled=true"` và `set "SeedDemoRound=true"` cạnh `ASPNETCORE_ENVIRONMENT=Development`.

## Demo trên nhiều máy cùng lúc
Mọi máy dùng chung một máy chủ nên dùng chung ngày giả và dữ liệu: một người tua là các máy còn lại tự nhảy theo.
1. Một máy chạy dự án (`chay-du-an.bat dev` hoặc `docker`).
2. Mở cổng **3000** trên tường lửa Windows của máy đó (mạng Private). Chỉ cổng web cần mở: web gọi API ở cùng máy.
3. Các máy khác cùng Wi-Fi/LAN mở `http://<IP-máy-chạy>:3000` (xem IP bằng `ipconfig`). Mỗi người đăng nhập một tài khoản mẫu.
4. Với `next dev`, địa chỉ LAN mặc định cho phép là `192.168.*.*`, `10.*.*.*`, `172.*.*.*`; đổi bằng biến `ALLOWED_DEV_ORIGINS` (danh sách phân cách bằng dấu phẩy).
Cookie đăng nhập là HTTP nên chỉ dùng trong mạng tin cậy. Không mở cổng này ra internet.
