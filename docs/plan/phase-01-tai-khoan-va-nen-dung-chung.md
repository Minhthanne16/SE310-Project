# Phase 01 — Tài khoản và nền dùng chung

## Mục tiêu

Đưa nền xác thực, quản lý người dùng, hồ sơ và khung theo vai trò từ trạng thái có sẵn/demo thành lát cắt dùng dữ liệu thật. Auth và CSV đã có API, vì vậy ưu tiên kiểm chứng và hoàn thiện khoảng trống.

## Step P01-S01 — Kiểm chứng đăng nhập, kích hoạt và nhập CSV đã có

**Tham chiếu:** [PDR-001](../decisions/PDR-001-vai-tro-va-quy-trinh-co-kiem-soat.md), [PDR-002](../decisions/PDR-002-xac-thuc-va-lo-trinh-ma-nguon.md), [PDR-003](../decisions/PDR-003-otp-kich-hoat-qua-email.md), [PDR-004](../decisions/PDR-004-nhap-tai-khoan-csv.md).

**Công việc:**
- [ ] Đối chiếu hợp đồng `/api/auth/*`, `/api/users/import/*` với service/type/frontend và test; kiểm tra OTP, cookie, security stamp, 401/403 và lỗi CSV theo dòng.
- [ ] Kiểm tra UI đăng nhập/nhập CSV với API thật; loại bỏ mọi nhãn hoàn tất nếu chỉ chạy dữ liệu demo.
- [ ] Ghi rõ cấu hình local/test và trạng thái migration trên từng database; không áp dụng migration lên Neon/shared chỉ để kiểm thử.

**Acceptance criteria:**
- [ ] Ba vai trò đăng nhập đúng; tài khoản chưa kích hoạt không gọi được endpoint nghiệp vụ; OTP hết hạn/sai 5 lần/gửi lại quá sớm xử lý đúng PDR-003.
- [ ] CSV xem trước không ghi DB; nhập chỉ tạo dòng hợp lệ trong một transaction; cùng tệp nhập lại/tranh chấp email không tạo dữ liệu trùng. *(Audit 29/11: AuthApiTests.cs:244–288 kiểm tra HTTP preview không tạo tài khoản có thể đăng nhập, commit chỉ nhập dòng hợp lệ và từ chối sai quyền/file; đường commit/rollback, middleware 409 và frontend xem trước lại đã được đối chiếu tĩnh. Test UI mock cho Excel→CSV và 409 có sẵn. Chưa chứng minh Excel qua UI/API thật, hai commit hoặc commit/create cùng tranh chấp trên PostgreSQL qua HTTP.)*

**Verification:** Test API và một luồng UI→API trên database test cô lập; kiểm tra response thành công/lỗi, cookie và báo cáo CSV.

**Dependencies:** PDR-001–004 đã chốt; không phụ thuộc OQ nghiệp vụ đợt.

## Step P01-S02 — Quản lý người dùng và khôi phục truy cập

**Tham chiếu:** [BUSINESS_RULES — Truy vết và tài khoản](../requirements/BUSINESS_RULES.md), [DESIGN — Người dùng/Quên mật khẩu](../DESIGN/03-dac-ta-man-hinh.md), [PDR-037](../decisions/PDR-037-phan-hoi-trung-tinh-khi-quen-mat-khau.md), [PDR-044](../decisions/PDR-044-gioi-han-yeu-cau-dat-lai-mat-khau.md), [PDR-045](../decisions/PDR-045-chi-tai-khoan-hoat-dong-da-kich-hoat-duoc-tu-dat-lai-mat-khau.md), R10.

**Công việc:**
- [x] Thiết kế, đối chiếu rồi triển khai API/UI danh sách, thêm/sửa, vô hiệu hóa/kích hoạt lại, xóa nếu chưa có dữ liệu, đặt lại mật khẩu; kiểm tra không xóa chính mình. *(2026-10-31: `/api/users` theo PDR-004, có test handler/API và kiểm thử UI→proxy→API trên DB local. Kiểm tra "đã có dữ liệu" mới là điểm mở rộng vì chưa có bảng nghiệp vụ tham chiếu tài khoản.)* *(Audit 29/11: RoundParticipants đã được bổ sung; reset GV/Giáo vụ cần quyết định R10.)*
- [ ] Triển khai luồng quên mật khẩu 30 phút, dùng một lần, email đúng định dạng luôn nhận phản hồi trung tính theo PDR-037; chỉ tài khoản hoạt động đã kích hoạt nhận/sử dụng liên kết theo PDR-045. Áp dụng giới hạn 60 giây, 5/giờ/email và 20/giờ/nguồn theo PDR-044 mà không làm lộ email có tài khoản. *(2026-11-07: hợp đồng tại [PDR-052](../decisions/PDR-052-hop-dong-quen-mat-khau-va-lich-su-tai-khoan.md); test handler/API cho bốn trạng thái tài khoản, ranh giới 60 giây, 5/6 theo email, 20/21 theo nguồn, đồng thời; kiểm thử UI→proxy→API trên DB local. Nguồn chỉ tin `X-Forwarded-For` từ proxy khai báo.)* *(Audit 29/11: R28 và T01. Kiểm chứng 30/11: R28 đã sửa, `ResetLinkExpiringWhileWaitingForAccountLockIsRejected` đỏ trước/xanh sau trên PostgreSQL 17; T01 có hai test PostgreSQL cho ngưỡng 5/giờ/email và 20/giờ/nguồn đồng thời; toàn bộ 495 test backend đạt. Nghiệm thu UI/API thật và email delivery vẫn mở.)*
- [ ] Ghi lịch sử thao tác quản trị, bảo vệ dữ liệu cá nhân, không lộ token/mật khẩu trong log hoặc báo cáo CSV. *(Audit 29/11: lịch sử tài khoản có code; R38/R40 chưa đủ chứng cứ audit/redaction toàn luồng.)* *(Lịch sử ở `UserAuditEntries`, gồm cả tài khoản nhập CSV; Giáo vụ xem trong ngăn Sửa qua `GET /api/users/{id}/audit`. Token chỉ lưu bản băm; email yêu cầu quên mật khẩu chỉ lưu bản băm.)*

**Acceptance criteria:**
- [ ] Giáo vụ xử lý được tài khoản từ UI qua API thật; mã và vai trò không đổi; tài khoản có tham chiếu chỉ bị vô hiệu hóa; token cũ hết hiệu lực.
- [ ] Email có/không có tài khoản cho cùng mã trạng thái, cấu trúc và nội dung phản hồi; email sai định dạng được báo lỗi định dạng; liên kết reset hết hạn/đã dùng bị từ chối; sau reset phiên cũ hết hiệu lực. *(Kiểm chứng 30/11: R28 đã chặn token hết hạn trong lúc chờ khóa với test PostgreSQL; nghiệm thu toàn luồng và UI vẫn thiếu.)*
- [ ] Yêu cầu bị giới hạn vẫn nhận phản hồi trung tính và không gửi thêm thư; kiểm thử ranh giới 60 giây, lần 5/6 theo email, lần 20/21 theo nguồn và thao tác đồng thời. *(Audit 29/11: thiếu test PostgreSQL. Kiểm chứng 30/11: `ConcurrentResetRequestsCannotExceedFifthRequestForOneEmail` và `ConcurrentResetRequestsCannotExceedTwentiethRequestForOneSource` đạt trên PostgreSQL 17, mỗi test 10 request đồng thời, chỉ một request được ghi ở ngưỡng. Còn thiếu kiểm chứng phản hồi HTTP/email thực trong cùng tình huống.)*
- [x] Email không có tài khoản, tài khoản vô hiệu hóa hoặc chưa kích hoạt không phát sinh thư nhưng phản hồi như tài khoản hợp lệ; liên kết đã phát không dùng được nếu tài khoản bị vô hiệu hóa sau đó.

**Verification:** Test quyền, xóa có/không tham chiếu, đặt lại và đăng nhập lại; kiểm tra lỗi 401/403 và dữ liệu trả về.

**Dependencies:** `P01-S01`; PDR-037/044/045 đã chốt phản hồi, giới hạn yêu cầu và điều kiện nhận liên kết.

## Step P01-S03 — Hồ sơ, khung trang và nền thông báo

**Tham chiếu:** [DESIGN — Hồ sơ/Trang chủ/Chuông](../DESIGN/03-dac-ta-man-hinh.md), [ROLES](../product/ROLES.md), [PDR-036](../decisions/PDR-036-chu-tai-khoan-va-giao-vu-sua-ho-ten.md), [PDR-043](../decisions/PDR-043-gioi-han-anh-dai-dien.md).

**Công việc:**
- [x] Cho cả ba vai trò tự sửa họ tên theo PDR-036; Giáo vụ sửa được họ tên tài khoản khác, mọi thay đổi có lịch sử. Triển khai đọc/sửa hồ sơ và đổi mật khẩu thường, kiểm tra backend từng trường. *(2026-11-06: hợp đồng tại [PDR-051](../decisions/PDR-051-ho-so-anh-dai-dien-va-chuong-thong-bao.md).)*
- [x] Hoàn thiện app shell, điều hướng theo phiên, trạng thái loading/error/empty; dựng điểm gắn chuông/thông báo dùng lại ở Phase 08. *(2026-11-06: chuông dùng `/api/notifications`, hiện có sự kiện Mở đợt; phần còn lại ở P08-S01.)*
- [x] Triển khai ảnh đại diện JPG/PNG/WebP tối đa 2 MB theo PDR-043; bỏ dữ liệu hồ sơ demo và stub 501.

**Acceptance criteria:**
- [ ] SV/GV/Giáo vụ chỉ xem/sửa đúng trường được quyết định; tải lại trang vẫn giữ dữ liệu; đổi mật khẩu thu hồi token cũ.
- [ ] Tự sửa họ tên thành công ở cả ba vai trò; người dùng thường sửa tên tài khoản khác bị chặn; Giáo vụ sửa tài khoản khác có lịch sử, đề tài/phiếu điểm vẫn liên kết đúng người.
- [ ] Ảnh hợp lệ dưới/đúng ngưỡng 2 MB được nhận; ảnh sai định dạng, giả ảnh hoặc vượt ngưỡng bị từ chối với lỗi rõ và không thay ảnh cũ.
- [ ] Người không có quyền không vào được dữ liệu người khác dù gọi API trực tiếp; giao diện dùng bàn phím và báo lỗi rõ.

**Verification:** Test service/component và request thật cho ba vai trò; thử nhập trường cấm, dữ liệu thiếu và ảnh lỗi.

**Dependencies:** `P01-S01`, PDR-036/043.

## Checkpoint CP01 — Nền tài khoản dùng được

- [ ] Auth/CSV hiện có được kiểm chứng; các thao tác tài khoản/hồ sơ cần cho một đợt hoạt động trên dữ liệu thật.
- [ ] Quyền backend, nhật ký và trường hợp dữ liệu thiếu được test.
- [ ] PDR-036/037/043/044 được đối chiếu với quyền và giới hạn thật trước khi nghiệm thu.
