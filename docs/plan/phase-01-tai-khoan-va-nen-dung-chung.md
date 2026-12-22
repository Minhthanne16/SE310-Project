# Phase 01 — Tài khoản và nền dùng chung

## Bằng chứng bổ sung 13/12/2026

Trên PostgreSQL/MinIO/Mailpit cô lập, full backend **686/686 pass, 0 skip** và `tests/acceptance/profile-reset.mjs` **6/6 nhóm pass**: hồ sơ lưu/đọc lại, ảnh PNG dưới/đúng 2 MiB, ảnh giả/quá ngưỡng không thay ảnh cũ, kiểm quyền đọc ảnh, upload đồng thời, SMTP thật, cooldown/token reset 30 phút một lần và thu hồi phiên cũ. `ProfileConcurrencyTests` kiểm tra khóa user/cleanup; `UserManagementTests`/`UserManagementApiTests` kiểm tra xóa tài khoản trắng theo PDR-082 (`Created` target được bỏ qua, audit khác chặn). Frontend **727/727 test** (`--maxWorkers=4`), typecheck/lint/format/build 30 route pass. Giữ các ô nghiệm thu UI nhập Excel, ảnh ở ba vai trò, quyền tài khoản và CP01 mở vì chưa có bằng chứng luồng hoàn chỉnh; không suy từ suite tổng.

## Mục tiêu

**Tiến độ rà soát 02/12/2026:** 15/42 checkbox (27 mở), CP01 0/3. Các tick mới là tiêu chí kiểm thử độc lập có bằng chứng; các luồng tích hợp vẫn mở.

Đưa nền xác thực, quản lý người dùng, hồ sơ và khung theo vai trò từ trạng thái có sẵn/demo thành lát cắt dùng dữ liệu thật. Auth và CSV đã có API, vì vậy ưu tiên kiểm chứng và hoàn thiện khoảng trống.

**Rà soát 02/12/2026 tại HEAD `9476c1c`:** tách tiêu chí đã có test handler/API/repository khỏi nghiệm thu UI và tích hợp. Dấu tick mới dẫn test hiện hữu và kết quả audit 29–30/11 (492/495 test backend đạt trên PostgreSQL cô lập); chưa chạy lại toàn bộ ở HEAD này. Xem [audit review](AUDIT-REVIEW-2026-11-29.md) và [audit 02/12](AUDIT-2026-12-02.md).

## Step P01-S01 — Kiểm chứng đăng nhập, kích hoạt và nhập Excel/CSV đã có

**Cập nhật 2026-12-14:** [PDR-083](../decisions/PDR-083-mat-khau-truong-cap-va-doi-mat-khau-tu-nguyen.md) thay quy tắc lần đăng nhập đầu. Các bằng chứng đã ghi bên dưới phản ánh luồng cũ. Nghiệm thu luồng mới cần chứng minh Sinh viên vào thẳng bằng mật khẩu trường cấp, đổi tự nguyện cần OTP qua Gmail, và Giảng viên kích hoạt bằng lần đăng nhập thành công đầu tiên. Phần triển khai còn mở.

**Cập nhật 2026-12-15 (audit B02):** Mã nguồn đã theo PDR-083: sinh viên vào thẳng bằng mật khẩu ban đầu (tạm là mã số sinh viên, nguồn thật vẫn chờ chốt), cờ “bắt buộc đổi” của sinh viên cũ bị bỏ qua, đổi mật khẩu tự nguyện của sinh viên cần OTP qua email, giảng viên không OTP. Bằng chứng: `AuthWorkflowTests`, `AuthApiTests` (`StudentWithInitialPasswordEntersDirectlyAndChangesPasswordWithOtp`), `UserManagementTests`, `UserImportTests`, `PasswordResetTests`, `LoginPage.test.tsx`, `ChangePasswordDialog.test.tsx` (SQLite/in-memory). **Chưa tick** các mục dưới vì chưa chạy lại test đồng thời trên PostgreSQL thật và chưa kiểm UI→API trên trình duyệt.

**Cập nhật 2026-12-19:** sinh viên cũ còn cờ “bắt buộc đổi” mà đăng nhập bằng đúng MSSV bị từ chối, đường thoát là Quên mật khẩu hoặc Giáo vụ đặt lại (PDR-083). Bằng chứng: `AuthWorkflowTests.StudentWithLegacyFlagAndMssvPasswordIsRefused`, `StudentWithoutLegacyFlagMayStillUseMssvPassword`, `PasswordResetTests.LegacyStudentRefusedWithMssvRecoversThroughForgotPassword`; BE 864/864 đạt kể cả PostgreSQL. Chưa kiểm UI→API trên trình duyệt nên không đổi tick.

**Tham chiếu:** [PDR-001](../decisions/PDR-001-vai-tro-va-quy-trinh-co-kiem-soat.md), [PDR-002](../decisions/PDR-002-xac-thuc-va-lo-trinh-ma-nguon.md), [PDR-003](../decisions/PDR-003-otp-kich-hoat-qua-email.md), [PDR-004](../decisions/PDR-004-nhap-tai-khoan-csv.md).

**Công việc:**
- [ ] Đối chiếu hợp đồng `/api/auth/*`, `/api/users/import/*` với service/type/frontend và test; kiểm tra OTP, cookie, security stamp, 401/403 và lỗi CSV theo dòng.
- [ ] Kiểm tra UI đăng nhập/nhập CSV với API thật; loại bỏ mọi nhãn hoàn tất nếu chỉ chạy dữ liệu demo.
- [ ] Ghi rõ cấu hình local/test và trạng thái migration trên từng database; không áp dụng migration lên Neon/shared chỉ để kiểm thử.

**Acceptance criteria:**
- [x] Test HTTP cookie HttpOnly, 401 khi đăng nhập sai/thiếu cookie, phân quyền và hạn chế tài khoản chờ kích hoạt. *(AuthApiTests.cs:29,61,85,104,116; audit 29/11.)*
- [x] Test handler OTP hết hạn, lần sai thứ năm, cooldown gửi lại; sinh viên cần OTP, GV/Giáo vụ legacy hoặc reset đổi mật khẩu không cần OTP theo PDR-055. *(AuthWorkflowTests.cs:111,204,222,282,297; audit 29/11.)*
- [x] Test HTTP preview CSV không tạo tài khoản và commit chỉ nhận dòng hợp lệ; kiểm tra quyền, file thiếu/sai định dạng. *(AuthApiTests.cs:240–288; audit 29/11, repository test in-memory.)*
- [ ] Ba vai trò đăng nhập đúng; tài khoản chưa kích hoạt không gọi được endpoint nghiệp vụ; OTP hết hạn/sai 5 lần/gửi lại quá sớm xử lý đúng PDR-003.
- [ ] CSV xem trước không ghi DB; nhập chỉ tạo dòng hợp lệ trong một transaction; cùng tệp nhập lại/tranh chấp email không tạo dữ liệu trùng. *(Audit 29/11: AuthApiTests.cs:244–288 kiểm tra HTTP preview không tạo tài khoản có thể đăng nhập, commit chỉ nhập dòng hợp lệ và từ chối sai quyền/file; đường commit/rollback, middleware 409 và frontend xem trước lại đã được đối chiếu tĩnh. Test UI mock cho Excel→CSV và 409 có sẵn. Chưa chứng minh Excel qua UI/API thật, hai commit hoặc commit/create cùng tranh chấp trên PostgreSQL qua HTTP.)*

**Verification:** Test API và một luồng UI→API trên database test cô lập; kiểm tra response thành công/lỗi, cookie và báo cáo CSV.

**Khoảng trống cần sửa/kiểm chứng:**
- [ ] PDR-055: tạo GV/Giáo vụ phải có mật khẩu và dùng ngay; SV dùng MSSV, bắt buộc OTP, từ chối trường/cột password do Giáo vụ cung cấp; kiểm tra Excel .xlsx → CSV cùng preview/commit, giới hạn 2 MB/2000 dòng và không trả mật khẩu trong báo cáo/audit; test UI→API thật. *(2026-12-19: phần "SV dùng MSSV" đã bị thay bằng [PDR-083](../decisions/PDR-083-mat-khau-truong-cap-va-doi-mat-khau-tu-nguyen.md) và [PDR-088](../decisions/PDR-088-mat-khau-ngau-nhien-khi-tao-tay.md); mục này giữ chưa tick cho tới khi viết lại tiêu chí theo quyết định mới.)*
- [ ] R32 (P2 theo audit 29/11): phiên bị thu hồi sau xác thực JWT phải trả 401 ở gửi OTP, đổi mật khẩu lần đầu và đổi mật khẩu thường; test HTTP tạo race xác định, không thay thông tin đăng nhập và không phát thêm OTP; kiểm tra UI về đăng nhập.
- [x] R11 (P1): xác minh rate limit đăng nhập ở ingress/app, gồm email không tồn tại; bổ sung biện pháp và test khi chưa đáp ứng. *(2026-12-19: `LoginThrottleTests` phủ khóa email 5 lần/15 phút, email không tồn tại cùng thông báo trung tính, ngưỡng IP 20 lần, HTTP 429 và đua đồng thời; `dotnet test` đầy đủ với PostgreSQL tạm 856 qua, 0 lỗi.)*

**Bổ sung review PR #69 ngày 13/12:** thay lượt kiểm tra/ghi rời bằng giữ suất nguyên tử trước khi kiểm mật khẩu; thêm test đồng thời và dọn khóa email/IP hết hạn. Compose local/Neon thêm Nginx ghi đè `X-Forwarded-For`, API chỉ tin loopback của ingress. `LoginThrottleTests` 15/15 pass; full backend 685 pass, 59 PostgreSQL skip; `docker compose config --quiet` đạt cho cả hai Compose và `nginx -t` đạt. R11 giữ mở đến khi có HTTP qua Compose xác nhận IP thật, header giả bị bỏ qua, 429 theo hai ngưỡng; chưa có bằng chứng browser.
- [ ] PostgreSQL HTTP: nhập lại cùng file, commit đồng thời và commit/create trùng email/mã; xác nhận rollback, 409 khi xung đột và audit nguyên tử, không có tài khoản trùng.

**Dependencies:** PDR-001–004 đã chốt; không phụ thuộc OQ nghiệp vụ đợt.

## Step P01-S02 — Quản lý người dùng và khôi phục truy cập

**Tham chiếu:** [BUSINESS_RULES — Truy vết và tài khoản](../requirements/BUSINESS_RULES.md), [DESIGN — Người dùng/Quên mật khẩu](../DESIGN/03-dac-ta-man-hinh.md), [PDR-037](../decisions/PDR-037-phan-hoi-trung-tinh-khi-quen-mat-khau.md), [PDR-044](../decisions/PDR-044-gioi-han-yeu-cau-dat-lai-mat-khau.md), [PDR-045](../decisions/PDR-045-chi-tai-khoan-hoat-dong-da-kich-hoat-duoc-tu-dat-lai-mat-khau.md), R10.

**Công việc:**
- [x] Thiết kế, đối chiếu rồi triển khai API/UI danh sách, thêm/sửa, vô hiệu hóa/kích hoạt lại, xóa nếu chưa có dữ liệu, đặt lại mật khẩu; kiểm tra không xóa chính mình. *(2026-10-31: `/api/users` theo PDR-004, có test handler/API và kiểm thử UI→proxy→API trên DB local. Kiểm tra "đã có dữ liệu" mới là điểm mở rộng vì chưa có bảng nghiệp vụ tham chiếu tài khoản.)* *(Audit 29/11: RoundParticipants đã được bổ sung; reset GV/Giáo vụ cần quyết định R10.)*
- [ ] Triển khai luồng quên mật khẩu 30 phút, dùng một lần, email đúng định dạng luôn nhận phản hồi trung tính theo PDR-037; chỉ tài khoản hoạt động đã kích hoạt nhận/sử dụng liên kết theo PDR-045. Áp dụng giới hạn 60 giây, 5/giờ/email và 20/giờ/nguồn theo PDR-044 mà không làm lộ email có tài khoản. *(2026-11-07: hợp đồng tại [PDR-052](../decisions/PDR-052-hop-dong-quen-mat-khau-va-lich-su-tai-khoan.md); test handler/API cho bốn trạng thái tài khoản, ranh giới 60 giây, 5/6 theo email, 20/21 theo nguồn, đồng thời; kiểm thử UI→proxy→API trên DB local. Nguồn chỉ tin `X-Forwarded-For` từ proxy khai báo.)* *(Audit 29/11: R28 và T01. Kiểm chứng 30/11: R28 đã sửa, `ResetLinkExpiringWhileWaitingForAccountLockIsRejected` đỏ trước/xanh sau trên PostgreSQL 17; T01 có hai test PostgreSQL cho ngưỡng 5/giờ/email và 20/giờ/nguồn đồng thời; toàn bộ 495 test backend đạt. Nghiệm thu UI/API thật và email delivery vẫn mở.)*
- [ ] Ghi lịch sử thao tác quản trị, bảo vệ dữ liệu cá nhân, không lộ token/mật khẩu trong log hoặc báo cáo CSV. *(Audit 29/11: lịch sử tài khoản có code; R40 chưa đủ chứng cứ redaction toàn luồng và cần kiểm chứng audit tài khoản. R38 thuộc Phase 02.)* *(Lịch sử ở `UserAuditEntries`, gồm cả tài khoản nhập CSV; Giáo vụ xem trong ngăn Sửa qua `GET /api/users/{id}/audit`. Token chỉ lưu bản băm; email yêu cầu quên mật khẩu chỉ lưu bản băm.)*

**Acceptance criteria:**
- [x] Test PostgreSQL bảo vệ tài khoản có tham gia đợt và cho xóa tài khoản chưa có dữ liệu. *(UserConcurrencyTests.cs:415,433; audit 29/11.)*
- [x] Test HTTP email tồn tại/không tồn tại nhận cùng phản hồi, sai định dạng trả lỗi, link một lần và thu hồi phiên cũ. *(PasswordResetApiTests.cs:24,41,52; audit 29/11.)*
- [x] R28: token hết hạn trong khi chờ lock bị từ chối. *(UserConcurrencyTests.ResetLinkExpiringWhileWaitingForAccountLockIsRejected; PostgreSQL 30/11 đỏ trước/xanh sau.)*
- [x] T01: repository khóa đồng thời đúng ngưỡng 5/giờ/email và 20/giờ/nguồn. *(UserConcurrencyTests.ConcurrentResetRequestsCannotExceedFifthRequestForOneEmail / ConcurrentResetRequestsCannotExceedTwentiethRequestForOneSource; 495/495 test 30/11.)*
- [ ] Giáo vụ xử lý được tài khoản từ UI qua API thật; mã và vai trò không đổi; tài khoản có tham chiếu chỉ bị vô hiệu hóa; token cũ hết hiệu lực.
- [ ] Email có/không có tài khoản cho cùng mã trạng thái, cấu trúc và nội dung phản hồi; email sai định dạng được báo lỗi định dạng; liên kết reset hết hạn/đã dùng bị từ chối; sau reset phiên cũ hết hiệu lực. *(Kiểm chứng 30/11: R28 đã chặn token hết hạn trong lúc chờ khóa với test PostgreSQL; nghiệm thu toàn luồng và UI vẫn thiếu.)*
- [ ] Yêu cầu bị giới hạn vẫn nhận phản hồi trung tính và không gửi thêm thư; kiểm thử ranh giới 60 giây, lần 5/6 theo email, lần 20/21 theo nguồn và thao tác đồng thời. *(Audit 29/11: thiếu test PostgreSQL. Kiểm chứng 30/11: `ConcurrentResetRequestsCannotExceedFifthRequestForOneEmail` và `ConcurrentResetRequestsCannotExceedTwentiethRequestForOneSource` đạt trên PostgreSQL 17, mỗi test 10 request đồng thời, chỉ một request được ghi ở ngưỡng. Còn thiếu kiểm chứng phản hồi HTTP/email thực trong cùng tình huống.)*
- [x] Email không có tài khoản, tài khoản vô hiệu hóa hoặc chưa kích hoạt không phát sinh thư nhưng phản hồi như tài khoản hợp lệ; liên kết đã phát không dùng được nếu tài khoản bị vô hiệu hóa sau đó.

**Verification:** Test quyền, xóa có/không tham chiếu, đặt lại và đăng nhập lại; kiểm tra lỗi 401/403 và dữ liệu trả về.

**Khoảng trống cần sửa/kiểm chứng:**
- [ ] T01: test HTTP đồng thời với email sender ghi nhận số thư; phản hồi trung tính, không gửi vượt ngưỡng. Kiểm thử biên 60 giây và 5/6, 20/21 qua API.
- [ ] R37/R40: test SMTP lỗi có kiểm soát và capturing logger; không lộ OTP, mật khẩu, reset token hoặc dữ liệu nhạy cảm từ exception lồng nhau; xác minh hành vi khi gửi thư thất bại theo PDR-052.
- [ ] OQ-025(j), R10: xác nhận đầy đủ phạm vi dữ liệu tham chiếu khi xóa và quyết định luồng reset GV/Giáo vụ (hiện PDR-055 cho đổi mật khẩu không OTP); kiểm tra audit trước/sau và quyền xem. Không tự đổi quy tắc đang hiệu lực.

**Dependencies:** `P01-S01`; PDR-037/044/045 đã chốt phản hồi, giới hạn yêu cầu và điều kiện nhận liên kết.

## Step P01-S03 — Hồ sơ, khung trang và nền thông báo

**Tham chiếu:** [DESIGN — Hồ sơ/Trang chủ/Chuông](../DESIGN/03-dac-ta-man-hinh.md), [ROLES](../product/ROLES.md), [PDR-036](../decisions/PDR-036-chu-tai-khoan-va-giao-vu-sua-ho-ten.md), [PDR-043](../decisions/PDR-043-gioi-han-anh-dai-dien.md).

**Công việc:**
- [x] Cho cả ba vai trò tự sửa họ tên theo PDR-036; Giáo vụ sửa được họ tên tài khoản khác, mọi thay đổi có lịch sử. Triển khai đọc/sửa hồ sơ và đổi mật khẩu thường, kiểm tra backend từng trường. *(2026-11-06: hợp đồng tại [PDR-051](../decisions/PDR-051-ho-so-anh-dai-dien-va-chuong-thong-bao.md).)*
- [x] Hoàn thiện app shell, điều hướng theo phiên, trạng thái loading/error/empty; dựng điểm gắn chuông/thông báo dùng lại ở Phase 08. *(2026-11-06: chuông dùng `/api/notifications`, hiện có sự kiện Mở đợt; phần còn lại ở P08-S01.)*
- [x] Triển khai ảnh đại diện JPG/PNG/WebP tối đa 2 MB theo PDR-043; bỏ dữ liệu hồ sơ demo và stub 501.

**Acceptance criteria:**
- [x] Test HTTP cả ba vai trò tự sửa hồ sơ và đọc lại dữ liệu; trường cấm bị bỏ qua. *(ProfileApiTests.cs:68,98; audit 29/11.)*
- [x] Test HTTP ảnh hợp lệ, đúng ngưỡng 2 MB, vượt một byte, ảnh giả giữ nguyên ảnh cũ và quyền xem ảnh. *(ProfileApiTests.cs:179,204,216,269; audit 29/11, storage giả lập.)*
- [x] Test đổi mật khẩu thu hồi token cũ, giữ phiên hiện tại. *(ProfileApiTests.cs:279; audit 29/11.)*
- [ ] SV/GV/Giáo vụ chỉ xem/sửa đúng trường được quyết định; tải lại trang vẫn giữ dữ liệu; đổi mật khẩu thu hồi token cũ.
- [ ] Tự sửa họ tên thành công ở cả ba vai trò; người dùng thường sửa tên tài khoản khác bị chặn; Giáo vụ sửa tài khoản khác có lịch sử, đề tài/phiếu điểm vẫn liên kết đúng người.
- [ ] Ảnh hợp lệ dưới/đúng ngưỡng 2 MB được nhận; ảnh sai định dạng, giả ảnh hoặc vượt ngưỡng bị từ chối với lỗi rõ và không thay ảnh cũ.
- [ ] Người không có quyền không vào được dữ liệu người khác dù gọi API trực tiếp; giao diện dùng bàn phím và báo lỗi rõ.

**Verification:** Test service/component và request thật cho ba vai trò; thử nhập trường cấm, dữ liệu thiếu và ảnh lỗi.

**Khoảng trống cần sửa/kiểm chứng:**
- [ ] R21 (P2): test và sửa race upload/upload, upload/delete trên PostgreSQL với storage đồng bộ hóa; ảnh được tham chiếu phải tải được, không còn object mồ côi; kiểm tra dọn object mới khi DB ghi thất bại và khi storage lỗi.
- [ ] Nghiệm thu MinIO thật qua backend và UI (không lộ key/URL bí mật), trạng thái loading/error/empty, bàn phím và toast theo PDR-051/056.
- [ ] Kiểm chứng PDR-073–075 ở quản trị tài khoản/hồ sơ: token, lưới 4px, chỉ xem → Chỉnh sửa/Hủy/Lưu và cảnh báo rời khi sửa dở; OQ-035 về active/loading/skeleton vẫn mở.

**Dependencies:** `P01-S01`, PDR-036/043.

## Checkpoint CP01 — Nền tài khoản dùng được

- [ ] Auth/CSV hiện có được kiểm chứng; các thao tác tài khoản/hồ sơ cần cho một đợt hoạt động trên dữ liệu thật.
- [ ] Quyền backend, nhật ký và trường hợp dữ liệu thiếu được test.
- [ ] PDR-036/037/043/044 được đối chiếu với quyền và giới hạn thật trước khi nghiệm thu.
