# AUDIT QLKLTN — Báo cáo tổng hợp trước production

**Ngày audit: 29/11/2026 · Quyết định đề xuất: NO-GO**

**Kết luận: NO-GO production.** Còn thiếu chức năng chấm điểm/công bố, vi phạm PDR về phân quyền và thời hạn, lỗi SQL migration đã tái hiện, nguy cơ cạnh tranh dữ liệu, cổng nghiệm thu chưa đủ. Phạm vi HEAD `fe57c8f` và working tree có các bản sửa trước audit. Lượt audit chỉ sửa checklist/tài liệu. Không ghi production, không deploy.

## Tóm tắt dành cho team

| Chỉ số | Trạng thái |
| --- | --- |
| Checklist phase | 66/196 đã tick (33,7%); 130 còn mở |
| MVP triển khai | 14/64 (21,9%) |
| Findings còn mở | 55 (33 P1, 22 P2) |
| Câu hỏi cần chốt | 12 nhóm |
| Backend / Frontend test | 492/492 PostgreSQL cô lập; 607/607 Vitest với 2 workers |
| Migration SQL idempotent | FAIL — lỗi cú pháp đã tái hiện |
| Frontend production build | Chưa đạt — lỗi tải Google Fonts |
| Browser E2E, tải thực tế, staging/production | Chưa đủ bằng chứng nghiệm thu |

**Theo dõi sau audit (30/11/2026, branch `fix/audit-2026-11-29`):** R01 đã sửa câu SQL trong migration `AddThesisFinalization` bằng dấu kết thúc lệnh; `dotnet build Backend.sln --no-restore --configuration Release` đạt. Script `dotnet-ef migrations script --idempotent` chạy hai lần trên PostgreSQL 17 cô lập với `ON_ERROR_STOP=1`, cả hai lần exit 0; bảng `__EFMigrationsHistory` có 26 migration. Container test đã dừng và tự xóa. Dòng FAIL bên trên là bằng chứng audit gốc; lỗi cú pháp R01 đã được sửa và kiểm chứng trên DB trống. Chưa thử nâng cấp DB cũ có dữ liệu và rollback nên cổng release migration vẫn mở.

**Theo dõi R28 (30/11/2026):** Đã tái hiện reset thành công khi token hết hạn trong lúc chờ khóa `Users` trên PostgreSQL 17 test. Repository lấy lại thời gian sau khóa để xét hạn; handler trả `expired` nếu token hết hạn ở thời điểm này. Test `ResetLinkExpiringWhileWaitingForAccountLockIsRejected` đỏ trước và xanh sau sửa; 60 test Auth/Reset/Concurrency và toàn bộ 493 test backend đạt trên PostgreSQL cô lập. P01-S02/G1.2 vẫn mở vì các điều kiện nghiệm thu khác chưa đủ.

**Theo dõi T01 (30/11/2026):** Bổ sung hai test PostgreSQL tại ngưỡng 5/giờ/email và 20/giờ/nguồn: mỗi test phát 10 yêu cầu đồng thời từ các `DbContext` riêng, chỉ một yêu cầu được chấp nhận và bảng có đúng 5 hoặc 20 bản ghi. `dotnet test Backend.sln --no-restore --no-build` đạt 495/495 trên PostgreSQL 17 cô lập. T01 về khóa advisory đã có bằng chứng; nghiệm thu API/UI, email delivery và các mục P01-S02/G1.2 khác vẫn mở.

**Triển khai Neon (01/12/2026):** Kiểm tra trực tiếp `neondb` branch `main` ở mốc 4/26 migration, `Products=0`, `Users=0`. Script nâng cấp 4→26 chạy đạt trên PostgreSQL 17 cô lập; EF Core nâng cấp branch Neon `audit-migration-2026-12-01` từ `main` lên 26/26, không còn pending. Tạo branch snapshot `pre-migration-2026-12-01` từ `main` trước khi áp; sau đó nâng cấp `main` bằng kết nối direct, lệnh exit 0. Kiểm tra lại `main`: 26 dòng `__EFMigrationsHistory`, mới nhất `20261129133000_TrackEvaluationAssignmentIntervals`, 0 pending; bốn bảng `Products`, `Users`, `EvaluationTemplates`, `ThesisRounds` đều có 0 dòng. Chưa kiểm thử rollback/phục hồi snapshot, chưa có dữ liệu nghiệp vụ cũ để kiểm chứng chuyển đổi dữ liệu. Các cổng release khác và NO-GO audit gốc vẫn mở.

Báo cáo tổng hợp bằng chứng hiện hành từ [audit gốc](AUDIT-2026-11-29.md), không chạy lại test trong lượt tổng hợp này. Các kết quả lịch sử trước BE-01–07 được lưu riêng tại phụ lục audit gốc và không cộng vào số liệu hiện tại. Chưa xác nhận review ngữ nghĩa toàn bộ 109 tài liệu; 4 reviewer hoàn thành, 2 reviewer không hoàn thành. Tỷ lệ checklist là tỷ lệ có bằng chứng, không phải tỷ lệ hoàn thiện sản phẩm.

## Mục lục

1. Tiến độ hiện tại
2. Kiểm chứng và BE-01–07
3. Findings theo nhóm nghiệp vụ
4. Đối chiếu PRD/PDR/DESIGN/plan/API/UI
5. Câu hỏi cần team quyết định
6. Cổng release còn thiếu
7. Thứ tự xử lý đề xuất
8. Checklist 130 đầu việc còn mở

## 1. Tiến độ hiện tại

| Phase | Đã tick / tổng | Phần còn lại chủ yếu |
| --- | ---: | --- |
| 00 | 12/18 | Câu hỏi mở, xác nhận quy tắc và CP00 |
| 01 | 5/22 | Auth/OTP/CSV E2E, reset an toàn, dọn avatar, API contract |
| 02 | 6/25 | Chín mốc, xếp loại, vai trò GV, UI/dashboard, kiểm thử biên |
| 03 | 12/22 | Deadline, công bố, lifecycle persist, reservation, nhóm động, concurrency |
| 04 | 13/23 | PDF thực, hạn chưa cấu hình, race chốt bản, storage, E2E |
| 05 | 4/20 | Mẫu tổng 10, version/snapshot/legacy, đúng vai trò, khóa theo phiếu |
| 06 | 14/21 | Vai trò hội đồng, khóa/sửa/hủy sau phiếu thật |
| 07 | 0/25 | Bốn phiếu, tính điểm, xác nhận, công bố |
| 08 | 0/20 | Thông báo, báo cáo/xuất, E2E, release |

**66/196 (33,7%) phase; 14/64 (21,9%) MVP triển khai; 14/68 (20,6%) gồm phê duyệt.** Đây là tỷ lệ checklist có bằng chứng hiện hành, không phải phần trăm sản phẩm hoàn chỉnh. Tiêu chí compound chỉ được tick khi đủ; tick hẹp có thể giữ nếu test tương ứng đã đạt. G0–G8 lần lượt 1/6, 3/9, 4/10, 3/10, 2/6, 0/4, 1/4, 0/6, 0/9. Xem từng phase và MVP plan để biết chính xác checkbox.

## 2. Kiểm chứng sau các bản sửa

| Kiểm tra | Kết quả | Giới hạn |
| --- | --- | --- |
| Backend restore locked | Thành công, cảnh báo NU1900 | Chưa truy cập advisory |
| Backend suite mặc định | 459 pass, 33 skip, 0 fail (492 tổng) | 33 ca PostgreSQL không chạy với cấu hình mặc định; lượt PostgreSQL riêng bên dưới đã chạy đủ. |
| Frontend | typecheck và lint đạt; hai lượt full Vitest 606/607, timeout xlsx.test.ts:77 (lượt mới 7104 ms so với 5000 ms); chạy riêng 10/10 đạt | Chạy npm test -- --maxWorkers=2 đạt **607/607**, 68/68 file, 62,24 giây; cấu hình mặc định vẫn timeout hai lượt |
| PostgreSQL 17 cô lập | **492 pass, 0 skip, 0 fail**, 1 phút 14 giây; exit 0, server dừng và thư mục tạm đã xóa (chunk c8507e, AUDIT_TEMP_REMOVED=True). Lượt chạy trước cũng đạt 492/492 trên DLL có sẵn. | Lượt mới chạy `dotnet test Backend.sln --no-restore -m:1 -p:BuildInParallel=false -p:UseSharedCompilation=false`, build tuần tự thành công; chưa chứng minh clean build. Lượt cũ từng lỗi MSB4018 ở manifest, một test đăng ký lại từng fail; chưa loại trừ flaky. |
| Backend API/exports chọn lọc | 33/33 đạt, 0 skip, 0 fail; exit 0 sau build tuần tự (chunk 942fab) | Filter gồm StatisticsExportTests, TopicApiTests, CouncilApiTests, Notification và ReviewerApiTests; tên filter cuối không khớp ReviewerAssignmentApiTests. Full suite PostgreSQL ở dòng trên chạy toàn bộ. |
| Migration | Lượt mới sinh SQL idempotent và chạy psql trên DB PostgreSQL 17 mới: lỗi near END tại dòng 1021, SQL_EXIT=3; has-pending-model-changes exit 0 | Lượt trước EF runtime migrate DB sạch đạt; upgrade toàn bộ và rollback chưa xác minh. Database tạm đã dừng/xóa |
| API/Browser | Lượt trước 88 OpenAPI paths, anonymous GET rounds 401; login browser timeout, GET /login? không thấy POST. Lượt tiếp theo initdb sandbox lỗi restricted token 87 (0d51ba). Lượt cô lập PostgreSQL 17.11 đã khởi tạo và mở loopback :52995 (8ac8a0/ac78cc); quá trình audit dừng DB quá sớm khi API đang khởi động, gây Npgsql connection refused 10061 (4cd821), API_READY=False, exit 1 (97946e). DB tạm đã dừng/xóa. | Lượt sửa harness khởi động DB/API/FE và chạy browser tiếp theo bị kiểm tra an toàn của nền tảng từ chối trước khi thực thi. Không có kết quả browser mới; lỗi connection refused là do harness audit, không phải lỗi ứng dụng đã được xác nhận. Chưa E2E ba role, visual QA, từng HTTP contract. |
| Tải | Lượt trước 100 session giả, 400/400 HTTP 200 | Chưa sustained, peak workload, SLA, telemetry |
| Build/tích hợp | Build mới exit 1: không tải được Google Fonts Be Vietnam Pro và JetBrains Mono tại app/layout.tsx; trước đó EPERM unlink. Docker API named pipe/config access denied | Chưa artifact production, SMTP/Redis/MinIO/TLS/backup restore |
| Tài liệu | Bốn reviewer độc lập: docs, UX, correctness, security; sitemap PNG đã xem trực quan và đối chiếu menu/route tĩnh của ba vai trò. Đã đọc lại REPORT_SPEC đầy đủ và DESIGN/03 từ đầu đến cuối theo nhiều lượt. | Chưa xác nhận đọc ngữ nghĩa toàn bộ 109 tài liệu Markdown; chưa render canvas HTML và UI thật. Không tuyên bố hoàn tất audit toàn bộ. |

### BE-01–07 từ lượt sửa trước

| ID | Trạng thái bằng chứng hiện hành |
| --- | --- |
| BE-01 | UserRepository.cs:131–149 dùng cập nhật có phạm vi; UserConcurrencyTests có regression. |
| BE-02 | AuthRequests và PasswordResetRepository có thay đổi OTP; UserConcurrencyTests có regression. |
| BE-03 | `UserRepository.cs:28–41,49–94` khóa hàng User và xét RoundParticipants; đối chiếu các FK Restrict đến User trong `ApplicationDbContext.cs:164,200–201,220,229,239,249,275,289,326–327`: đều có truy vấn tương ứng. `UserManagement.cs:379–403` kiểm tra dữ liệu và xóa/vô hiệu hóa trong transaction; `UserConcurrencyTests.cs:324–349` kiểm tra tài khoản chỉ tham gia đợt được vô hiệu hóa và tài khoản không có dữ liệu vẫn xóa được. Chưa chứng minh mọi cuộc đua với thao tác tạo tham chiếu; phạm vi lịch sử cần owner chốt ở Q2. |
| BE-04 | EvaluationTemplateRequests và EvaluationTemplateWorkflowTests:234–243,313–365 kiểm tra cấm xóa mẫu từng gán; lưu ý migration legacy. |
| BE-05 | EvaluationTemplateWorkflowTests:329–356 kiểm chứng version mới độc lập; bảo toàn phiếu thật chờ P07. |
| BE-06 | TopicProposalRequests và TopicRepository có kiểm tra GVHD trong giao dịch; ProposalConcurrencyTests:24,139. |
| BE-07 | OutlineRepository có cơ chế cạnh tranh; OutlineConcurrencyTests:15,98. |

Bảy bản sửa có dấu vết source/test và full PostgreSQL sau build tuần tự đạt 492/492, không skip. Không khẳng định đã bao phủ mọi race; tình huống legacy, phiếu điểm thật và build sạch vẫn cần xác nhận. Các BE-01–07 liệt kê ở phần lịch sử bên dưới là phát hiện trước khi sửa.

## 3. Findings còn mở theo nhóm nghiệp vụ

Tổng 55 findings (33 P1, 22 P2). P1: blocker phát hành phần liên quan hoặc rủi ro bảo mật/toàn vẹn dữ liệu. P2: sai lệch chức năng, khả dụng hoặc vận hành cần xử lý trước nghiệm thu. R27–R50 gồm review độc lập bổ sung; findings tĩnh cần test hồi quy PostgreSQL/HTTP/UI phù hợp. Các dòng dưới giữ nguyên bằng chứng từ audit gốc.

### Tài khoản, xác thực và bảo mật

| ID | Mức | Vấn đề, tác động và bằng chứng |
| --- | --- | --- |
| R10 | P1 | Reset về mã người dùng cho GV/Giáo vụ không qua OTP theo PDR-055 có nguy cơ takeover. Cần quyết định nghiệp vụ. `UserManagement.cs:417–424`, `AuthRequests.cs:195–236`, `ResetPasswordDialog.tsx:36`. |
| R11 | P1 | Chưa thấy throttling đăng nhập ở app, kể cả BCrypt cho tài khoản không tồn tại; cần xác minh ingress. `AuthController.cs:14–22`, `AuthRequests.cs:89–107`, `Program.cs:40–50`. |
| R28 | P1 | Token reset có thể hết hạn khi chờ lock nhưng dùng now cũ; `PasswordReset.cs:190–203`, `PasswordResetRepository.cs:53–65`. P01:30,35; MVP:106 bỏ tick. **Sau audit 30/11: đã sửa; test PostgreSQL giữ khóa tài khoản đến sau hạn token đạt.** |
| R37 | P1 | Gửi mail reset bất đồng bộ chỉ ghi exception; thiếu kết quả delivery/limit, restart có thể mất yêu cầu; lỗi DisconnectAsync có thể bị ghi thành lỗi gửi. `PasswordReset.cs:97–143`, `SmtpEmailSender.cs:36–37`. |
| T01 | P1 | `PasswordResetTests.cs:140,294–296` kiểm tra đồng thời với InMemory; chưa chạy PostgreSQL advisory lock tại `PasswordResetRepository.cs:14–37` cho ngưỡng 5/giờ/email, 20/giờ/nguồn. P01:36 bỏ tick. **Sau audit 30/11: hai test PostgreSQL đồng thời đạt; 5 và 20 bản ghi đúng ngưỡng.** |
| R21 | P2 | Race upload avatar làm object mồ côi. `ProfileRequests.cs:150–174`. |
| R22 | P2 | So sánh mã người dùng/mật khẩu không thống nhất hoa thường, cần regression và xác định quy tắc: `UserManagement.cs:413`, `AuthRequests.cs:204,254`, `PasswordReset.cs:195`, `PasswordPolicy.cs:15–16`. |
| R32 | P2 | BE02 session bị thu hồi sau xác thực JWT được trả 400 thay vì 401; FE dựa 401 để xử lý phiên hết hiệu lực. `AuthRequests.cs:126–127,198–199,248–249`, `AuthController.cs:35,44,55`, `LoginPage.tsx:113,193`; PDR-002. |

### Đợt khóa luận, mốc và vai trò GV

| ID | Mức | Vấn đề, tác động và bằng chứng |
| --- | --- | --- |
| R02 | P1 | PDR-070: phân công PB/HĐ dựa IsSupervisor, từ chối GV chỉ có vai trò PB/HĐ và có thể cho GV không đúng vai trò. `ReviewerRules.cs:46`, `CouncilRules.cs:199`, `TopicRequests.cs:137–138`. Mặc định thêm GV cả ba vai trò thay vì HD tại `RoundHandlers.cs:639–641`. |
| R38 | P1 | Audit thay vai trò GV và import hàng loạt thiếu cờ quyền trước/sau, actor/đối tượng chi tiết không đủ tái dựng. `RoundRepository.cs:324–330,347–375`, PDR-070, BUSINESS_RULES:69–72. |
| R41 | P1 | Hệ số điểm: PDR-065:14 yêu cầu số nguyên không âm, tổng >0; validator và UI cho số lẻ, không cho 0, giới hạn 10. `RoundRequests.cs:324–331`, `GradingConfigSection.tsx:48–55,133–183`, `RoundGradingAndConfigTests.cs:175–177`. Regression (0,1,2,2) phải hợp lệ, (1.5,1.5,2.5,2.5) phải bị từ chối. G2.3/G7 chưa đạt. |
| R42 | P1 | Lưu mặc định điểm ghi đè cả maxGroupSize dù hộp thoại chỉ xác nhận điểm; UI nhóm thiếu tùy chọn lưu mặc định riêng theo PDR-069:11. `RoundHandlers.cs:725–736`, `RoundRepository.cs:279–284`, `GradingConfigSection.tsx:300–304`, `RoundConfigTab.tsx:158–163`. Cần test hai thao tác mặc định độc lập. |
| R43 | P1 | Sao chép đợt ưu tiên cấu hình nhóm/điểm/hạn mức GV từ nguồn. PDR-034:13–16 mô tả sao chép khung mốc; PDR-065:18 quy định dùng mặc định chương trình đích. `RoundHandlers.cs:188–198`, `CreateRoundDialog.tsx:175–195`, `RoundWorkflowTests.cs:204–231`. Chốt thứ tự ưu tiên với team trước khi sửa. |
| R48 | P1 | PDR-065/069: sửa điểm hoặc maxGroupSize đọc trạng thái Nháp rồi lưu thông thường, có thể thành công sau khi request mở đợt đã commit. `RoundHandlers.cs:283–308,711–742`, `RoundRepository.cs:55–72,96–100`. Cần regression PostgreSQL hai thứ tự lấy lock, kể cả ghi mặc định chương trình; đây là race suy ra từ source. |
| R50 | P1 | PDR-067:4 chặn chức năng phụ thuộc mốc trống. Kiểm tra phân công PB và công bố HĐ dựa trạng thái đợt, nhóm, đề cương và điều kiện lịch, không thấy guard mốc 6/7 ở `ReviewerRules.cs:29–37`, `ReviewerRequests.cs:134–177`, `CouncilRules.cs:93–145`, `CouncilRequests.cs:378–430` và các repository liên quan. Cần test mốc thiếu đầu/cuối và race sửa mốc; xác nhận phạm vi chuẩn bị Nháp so với phân công/công bố. |
| R19 | P2 | PDR-067: gợi ý dịch mốc chỉ đổi start, `RoundConfigTab.tsx:541`. |
| R44 | P2 | Giới hạn nhóm 10: PDR-069:9 nêu số nguyên ≥1, ghi chú triển khai :23 nêu 1..10. `RoundRequests.cs:311–312`, `RoundConfigTab.tsx:100–105,336`. Mâu thuẫn cần xác nhận giới hạn chính thức; chưa kết luận lỗi nếu 10 là giới hạn đã được duyệt. |
| R49 | P2 | PDR-067:5 yêu cầu thông báo khi đổi mốc. `RoundHandlers.cs:349–371`, `RoundRepository.cs:52–53` ghi audit và lưu mốc nhưng không tạo thông báo. Cần test người nhận, thay đổi thực tế và retry không trùng. |

### Đề tài, đăng ký, đề xuất và giữ chỗ

| ID | Mức | Vấn đề, tác động và bằng chứng |
| --- | --- | --- |
| R03 | P1 | PDR-048/053: GV vẫn có thể sửa/xóa sau hạn gửi, công bố sớm. `TopicRules.cs:103–120`, `RoundHandlers.cs:469–484`; xem race công bố lịch sử. |
| R04 | P1 | Quyết định đề xuất thiếu kiểm tra hạn; ghi danh/đề xuất chưa recheck deadline sau khóa giao dịch. `TopicProposalRequests.cs:293–308`, `TopicRepository.cs:80–93`, `GroupRepository.cs:89–121`. |
| R09 | P1 | PDR-064 thiếu lưu chuyển trạng thái/historic job khi đóng đăng ký, hiện chỉ suy ra query. `TopicRules.cs:62–81`, `Program.cs:14`. |
| R15 | P1 | Đường chi tiết Giáo vụ mặc định có nhánh demo nếu thiếu NEXT_PUBLIC_ROUNDS_API; route không truyền prop live. `TopicDetailPage.tsx:180,427–432`, `app/frontend/app/(protected)/giao-vu/de-tai/[id]/page.tsx:10`. PDR-053:67 và PDR-058:51 mâu thuẫn flag. |
| R16 | P2 | PDR-069: UI nhóm giới hạn một thành viên thêm, không dùng maxGroupSize từ đợt. `StudentTopicDetailPage.tsx:313,423`, `ProposalFormDialog.tsx:99,214`. |
| R17 | P2 | PDR-068: reservation chưa triển khai đầy đủ, `LecturerTopicsPage.tsx:36,98`, `OverviewRequests.cs:23`. |

### Đề cương, tài liệu và chốt bản cuối

| ID | Mức | Vấn đề, tác động và bằng chứng |
| --- | --- | --- |
| R05 | P1 | PDR-060: chốt thủ công khi còn yêu cầu sửa mở; race chốt và mở yêu cầu do kiểm tra ngoài giao dịch. `ThesisFinalizationRequests.cs:67–77`, `SubmissionRepository.cs:105–112,160–174`. |
| R06 | P1 | Race upload/chốt cuối: snapshot trước khi chờ lock có thể chọn phiên bản cũ hoặc đánh dấu thiếu bản. `SubmissionRepository.cs:35–46,143–192`. |
| R08 | P1 | PDR-067: thiếu EndDate có thể thành OnTime, nhận bài khi mốc 4–9 chưa cấu hình. `SubmissionRules.cs:108–118,130–145`. |
| R13 | P1 | Kiểm tra PDF dựa chữ ký đầu file không đủ xác nhận PDF thực. `OutlineRequests.cs:45–53`, `SubmissionRules.cs:31–36`. |
| R36 | P1 | Job chốt bản cuối thiếu last-success, số bản chờ/thất bại, timeout/duration và xử lý lỗi theo đề tài; có thể đình trệ mà không có tín hiệu. `ThesisFinalizationJob.cs:10–21`, `ThesisFinalizationRequests.cs:102–117`. |
| R27 | P2 | Upload PDF dùng MemoryStream + ToArray, download MinIO đọc toàn bộ và CopyTo đồng bộ, nguy cơ RAM/GC ở cuối hạn; `OutlineController.cs:36–49`, `SubmissionsController.cs:40–57`, `AvatarStorage.cs:26–38`. 100 file 20 MiB có thể cần khoảng 3,9 GiB chỉ cho hai bản sao; chưa đo thực tế. |

### Mẫu phiếu, version và phân công

| ID | Mức | Vấn đề, tác động và bằng chứng |
| --- | --- | --- |
| R07 | P1 | PDR-035 tổng điểm tối đa tiêu chí lá phải đúng 10, backend dùng template.MaxScore và cho tới 100. `EvaluationTemplateRequests.cs:65–98,144–146`. |
| R24 | P1 | Migration legacy khóa mọi template cũ, lịch sử gán cũ không chắc chắn. `20261129051430_PreserveEvaluationTemplateVersions.cs:69`, `20261129133000_TrackEvaluationAssignmentIntervals.cs:28–41`. Cần xác định dữ liệu và chính sách giữ an toàn trước upgrade. |
| R29 | P1 | API gán mẫu chỉ kiểm tra định dạng roundId; có thể gán đợt không tồn tại/đã kết thúc và khóa mẫu vĩnh viễn. `EvaluationTemplateRequests.cs:219,505–529`, `ApplicationDbContext.cs:111–118`; DESIGN/03:587. Thiếu FK RoundId, test API dùng ID giả. |
| R30 | P1 | Xóa đợt Nháp để lại assignment và khoảng lịch sử mở; `RoundHandlers.cs:489–500`, `RoundRepository.cs:110–114`, `EvaluationTemplateRepository.cs:125–137`. MVP:129 bỏ tick. |
| R31 | P1 | Điều kiện gán/gỡ không nhất quán: UI chi tiết đợt chỉ Nháp, trang mẫu phiếu Nháp/Đang diễn ra, API không kiểm tra đợt. `TemplateAssignmentSection.tsx:44,267,293,374,474–493`, `RoundAssignmentList.tsx:41,192–200`, `EvaluationTemplateRequests.cs:505–545`; PDR-026 và DESIGN/03:587. Cần cùng quy tắc và khóa với phiếu đầu tiên. |
| R45 | P1 | Tiêu chí nháp có thể vượt numeric(5,2) khi nhập 1000; validator chỉ kiểm tra không âm và tối đa hai chữ số thập phân. `EvaluationTemplateRequests.cs:161–172`, `ApplicationDbContext.cs:97,107`, `templateValidation.ts:206–233`. Nguy cơ HTTP 500 do overflow; cần test PostgreSQL cả cha/con và nháp. |
| T02 | P1 | `EvaluationAssignmentConcurrencyTests.cs:27–86` kiểm tra assign/unassign/repeat; còn thiếu race với sửa tiêu chí, đóng, xóa/kích hoạt (`EvaluationTemplateRequests.cs:392,438,474,505`). |
| T03 | P1 | `EvaluationAssignmentConcurrencyTests.cs:97–133` fixture sau migration PreserveEvaluationTemplateVersions tự đặt IsVersionLocked và history, chưa kiểm chứng nâng cấp schema cũ thực tế tại migration :69–74. |
| R33 | P2 | Retry gán cùng mẫu sau khi mẫu đóng bị 400 dù liên kết đã tồn tại; `EvaluationTemplateRequests.cs:510–517`, PDR-028. Cần idempotency, không thêm lịch sử lần retry. |
| R34 | P2 | Danh sách mẫu tải toàn bộ assignment history và duyệt O(T × H), index lọc khoảng đang mở chưa tối ưu; `EvaluationTemplateRequests.cs:272–281,323–326`, `EvaluationTemplateRepository.cs:58–62,132–137`, `ApplicationDbContext.cs:85–91`. Cần đo execution plan/tải. |
| R35 | P2 | Refresh danh sách mẫu phiếu không chặn response cũ ghi đè mới, UI hiển thị stale sau mutation; `EvaluationTemplatePage.tsx:100–107,147–152,175–184,241–244`. Cần test Promise đảo thứ tự. |
| R46 | P2 | PDR-028:19 yêu cầu người/thời điểm đóng và lịch sử trạng thái mẫu. Command cập nhật trạng thái thiếu ActorId, entity chỉ lưu trạng thái/thời gian cập nhật mới nhất. `EvaluationTemplateRequests.cs:25,456–460`, `EvaluationTemplatesController.cs:38–39`, `EvaluationTemplate.cs:25–33`. Test đóng/mở lại nhiều actor. |
| R47 | P2 | `EvaluationTemplateRepository.cs:140–150` ánh xạ mọi PostgreSQL UniqueViolation thành trùng tên mẫu; cần phân biệt constraint cụ thể. Rủi ro hợp đồng lỗi/bảo trì, chưa tái hiện lỗi từ constraint khác. |
| T04 | P2 | `EvaluationTemplateApiTests.cs:45–100` thiếu contract HTTP sourceTemplateId khi tạo version; FE mock `EvaluationTemplatePage.test.tsx:356–370`. Cần xác nhận ID mới, GET hai bản, tiêu chí và phân công cũ. |

### Chấm điểm, xác nhận và công bố

| ID | Mức | Vấn đề, tác động và bằng chứng |
| --- | --- | --- |
| R14 | P1 | P07 thiếu phiếu thật, snapshot, tính điểm, khóa phân công và hội đồng cùng transaction, xác nhận/công bố. `ScoresTab.tsx:39,76,126`, Phase 07 toàn bộ chưa tick. |
| R18 | P2 | PDR-065: xếp loại cố định, `GradingConfigSection.tsx:280`; điểm theo hệ số cố định ở ScoresTab. |

### Giao diện, thông báo và báo cáo

| ID | Mức | Vấn đề, tác động và bằng chứng |
| --- | --- | --- |
| R20 | P2 | PDR-056/038: thông báo/trang lịch sử, gửi thông báo và kết quả còn placeholder. `menuConfig.ts:59,68,100,102`, `roundApiService.ts:172`; báo cáo phân bố điểm/export chưa thật tại `StatisticsPage.tsx:392`. |
| R23 | P2 | Tab chưa hỗ trợ phím điều hướng nhất quán, `TopicDetailPage.tsx:317`, `RoundEvaluationTab.tsx:87`, đối chiếu `WorkspaceTabs.tsx:77`. |
| R51 | P2 | DESIGN.md:9–16,143–154 quy định token và vùng bấm ≥40px. Kiểm tra tĩnh phát hiện 45 dòng chứa literal màu trong `submissions.css` (được import từ WorkspacePage và SubmissionPanel), 4 dòng trong `rounds.css`; `.rnd-btn-suggest` (`rounds.css:1318–1332`, `RoundConfigTab.tsx:539`) và `.rnd-check-label` (`rounds.css:2198–2205`, `GradingConfigSection.tsx:230`, `RoundParticipantsTab.tsx:325–355`) chỉ có min-height 32px. `AddParticipantsDialog.tsx:453` khai báo cỡ chữ inline. Cần kiểm tra computed size/focus/contrast qua browser; chưa đo kích thước thực. **Sau audit 01/12 ([PDR-072](../decisions/PDR-072-token-giao-dien-ba-lop.md), working tree chưa commit):** không còn màu viết thẳng ngoài khối token nguyên thủy (lệnh ở `DESIGN.md` không in gì); hai vùng bấm 32px đã nâng lên 40px, nút gợi ý dùng kiểu nút phụ (OQ-037 đã chốt); chưa xử lý cỡ chữ inline, chưa kiểm tra trên browser. R51 vẫn mở. |

### Migration, triển khai và vận hành

| ID | Mức | Vấn đề, tác động và bằng chứng |
| --- | --- | --- |
| R01 | P1 | SQL idempotent fail tại END do raw UPDATE thiếu dấu chấm phẩy. `20261115125448_AddThesisFinalization.cs:14`. Tái hiện lại psql với ON_ERROR_STOP=1, exit 3, dòng 1021. **Sau audit 30/11:** đã sửa dấu `;`; script chạy hai lần trên PostgreSQL 17 test, đều exit 0. Nâng cấp DB có dữ liệu và rollback vẫn chưa kiểm chứng. |
| R12 | P1 | Legacy Products mutations public. `ProductsController.cs:23–37`, PDR-002/OQ-026. Quyết định giữ/gỡ/xác thực trước release. |
| R25 | P1 | Health luôn OK, CI không chạy PostgreSQL và publish theo push main. `Program.cs:51`, `.github/workflows/ci.yml:52`, `.github/workflows/publish.yml:4–7`. Cần release gate và readiness thật. |
| R26 | P2 | N+1/tải danh sách toàn bộ: `OverviewRequests.cs:68–84,195`, `UserRepository.cs:28–30`; cần đo SQL, paging và giới hạn tải trước khi kết luận tác động. |
| R39 | P2 | API 500/503 thiếu correlation ID có thể đưa cho người báo lỗi; `GlobalExceptionMiddleware.cs:27–37`, `Program.cs:40–50`. |
| R40 | P2 | Log ghi toàn bộ dependency exception; chưa chứng minh lọc thông tin nhạy cảm trong inner exception. `AuthRequests.cs:171`, `PasswordReset.cs:143`, `GlobalExceptionMiddleware.cs:29,35`. Chưa phát hiện rò rỉ thật; cần regression log redaction. |

## 4. PRD, PDR, DESIGN, plan và frontend/backend

- DESIGN/03:562 vẫn mô tả demo, pendingResultCount=0, GV luôn xóa được và chín mốc khi mở; PDR-030/067 và RoundHandlers:149 đã khác. DESIGN/03:662 dùng hệ số và bốn cặp cố định, cần đồng bộ PDR-065/066.
- README:41 nói UI ghi danh/đề xuất chưa có trong khi route đã tồn tại; :86 mô tả live API nhưng flag R15 chưa nhất quán; :109 số test PG và CI không phản ánh cùng phạm vi; :111 mô tả GHCR manual nhưng workflow trigger push main. docs/NEON.md:59–71 thiếu hướng dẫn legacy migration.
- AGENTS.md:16 dẫn toast sang PDR-058 trong khi PDR-056 mô tả thông báo. PDR-035 là **tổng điểm tối đa tiêu chí lá đúng 10**, không phải số lượng tiêu chí. Phase07 cần cập nhật quyền Chủ tịch theo PDR-066:18,20 (có quyền sửa phiếu hội đồng khi lệch); không giữ diễn giải cũ PDR-050 chỉ xem.
- GLOSSARY và SCOPE vẫn ghi nhóm chỉ một hoặc hai SV, trái PDR-069 và DOMAIN_MODEL (giới hạn theo đợt). GLOSSARY còn nói đề cương duyệt trước khi chuyển sang thực hiện; PDR-049/057 quy định đề tài chuyển khi hết hạn đăng ký, duyệt đề cương không đổi trạng thái đề tài. Cần đồng bộ tài liệu.
- DESIGN/01:145 mô tả Chủ tịch chỉ xem, trái quyền sửa phiếu hội đồng khi lệch ở PDR-066; WORKFLOWS:41 vẫn nói nhắc cả cặp lệch, trong khi PDR-066 thông báo người có điểm bị gắn cờ (cả CT/TK nếu là phiếu hội đồng). DESIGN/01:188 còn ghi CSV; đây là màn nhập tài khoản, cần đồng bộ CSV/Excel theo PDR-055 (không phải nhập vai trò GV của PDR-070). PDR-067 mục 1 cho mốc 8 bắt đầu cùng mốc 6, mục 2 cấm mốc sau bắt đầu trước mốc trước: ghi rõ ngoại lệ mốc 8 và mốc 9 theo triển khai, cần owner xác nhận.
- Frontend có đường API thật cho nhiều module G1–G6 nhưng chưa thể xác nhận mọi method/route/DTO/status/error/nullability giữa FE–BE. Không coi route có thật là workflow hoàn chỉnh. Các checkpoint CP01–CP08 vẫn cần E2E qua UI đúng quyền, tải lại trang, dữ liệu và lỗi thật.
- DESIGN/03:468,799 mô tả Chủ tịch chỉ xem, :732 công thức hệ số cố định, :543 còn ngưỡng/cặp lệch cũ và nhắc cả cặp; phải đồng bộ quyền xử lý điểm lệch và hệ số cấu hình theo PDR-065/066 (R14/R18). Các đoạn :508,516,555,562–563 mô tả điều kiện mở đợt và demo cũ, cần đọc cùng PDR-067. Dòng 557 ghi allow_late mặc định TRUE nhưng PDR-041:17 quy định mốc 9 mặc định tắt và `RoundHandlers.cs:210,339` thực hiện mặc định đó. Dòng 602,619 còn ghi chỉ nhập CSV trong khi :622 đã cập nhật Excel/CSV theo PDR-055. Đây là sai lệch tài liệu, không cộng trùng thành lỗi code.
- Đọc lại REPORT_SPEC §1–10: §10 ghi mục 5–18 giữ PDR trước 03/11, nhưng mục 5 và 7 đã chốt theo PDR-050 và PDR-021/022/062; mục 19–22 đã chốt theo PDR-065–070. Các đoạn §5 về số SV cố định, OTP/mật khẩu, lịch tự tính, công thức và cặp lệch, xóa thông báo phải đọc cùng quyết định mới. `PHASE-00-RULE-MATRIX.md:52` mô tả Chủ tịch xem, dòng 53 đã nêu cả Chủ tịch và Thư ký sửa phiếu hội đồng khi bị gắn cờ; đồng bộ cách diễn đạt theo PDR-066 trước khi nghiệm thu P07. Q1–Q3 vẫn giữ nguyên vì cần phê duyệt từng quy tắc mở.
- Sitemap.png đã xem toàn hình: 5 mục chung, 4 SV, 8 GV, 10 Giáo vụ. `menuConfig.ts` khớp đủ 22 mục menu theo vai trò; đối chiếu `app/frontend/app/(protected)` xác nhận SV 4/4 route chính riêng, GV 6/8, Giáo vụ 8/10. GV `/gv/lich-su`, `/gv/thong-bao/gui` và Giáo vụ `/giao-vu/ket-qua`, `/giao-vu/thong-bao/gui` rơi vào catch-all `SectionPlaceholder`; đã thuộc R14/R20. Sitemap còn mô tả Chủ tịch chỉ xem, nhập CSV, đơn thiếu trạng thái Đã hủy; cập nhật theo PDR-066/055/012. Không coi có route hay menu là đủ nghiệm thu; visual QA ứng dụng và tất cả trạng thái popup chưa xác minh.

### Đối chiếu bổ sung sau khi tiếp tục audit

- Mockup `docs/resources/Giáo vụ · Gửi thông báo (theo vai trò, lọc đợt)-html/GiaoVu-ThongBao.dc.html:242,253` nói xóa bản gửi làm người nhận mất thông báo, trực tiếp trái PDR-038. Dòng 134 dùng flash thành công, dòng 135/238 có nút 36px; `ThongBaoMenu.dc.html:31` cũng 36px, cần đồng bộ PDR-056 và DESIGN.md (vùng bấm tối thiểu 40px). Đây là lỗi tài liệu thiết kế tham chiếu, liên kết R20/G8; chưa kết luận các nút đó tồn tại trong UI thật.
- Hợp đồng chuông: `notificationService.ts:44–51` khớp tĩnh với `NotificationsController.cs:12–23` và `NotificationDtos.cs`: GET /api/notifications/me trả mảng DTO (isRead chuyển thành unread), POST /api/notifications/read nhận { ids } và trả số mục cập nhật. Backend lấy người nhận từ JWT, giới hạn GET 50 và POST 1–200 ID (NotificationRequests.cs). `NotificationApiTests.cs:33–140` đã kiểm tra HTTP JWT, từng vai trò chỉ thấy thông báo của mình, danh sách rỗng/giới hạn, ID ngoài quyền, đánh dấu đọc lặp và ID ngoài miền; suite chọn lọc và full PostgreSQL đạt. Chưa có endpoint soạn/gửi/ẩn và lịch sử gửi trong controller, do đó không đóng R20/CP08.
- Thống kê/xuất: `StatisticsController.cs` giới hạn Giáo vụ. `TopicApiTests.cs:34–105` kiểm chứng 401/403 với snapshot và cả ba route CSV, đợt rỗng, tổng nhóm đã lưu, CSV đề tài theo bộ lọc và danh sách đăng ký toàn đợt; grades.csv trả 409 cho Giáo vụ khi CP07 chưa hoàn thành. `StatisticsRequests.cs:149–166` trung hòa công thức, BOM UTF-8 và quote CSV; `StatisticsExportTests.cs:12–67` kiểm thử chuỗi nguy hiểm và danh sách/bộ lọc. Frontend `lib/csv.ts`, `lib/xlsx.ts:33` và `lib/xlsx.test.ts:14,77` có cơ chế và test Excel; `StatisticsPage.tsx:113–159` xuất Excel từ snapshot, CSV truy vấn mới, đúng mô tả phase 08. Cần xác minh sự tương đương bộ lọc với Unicode/culture và mở file thực tế qua UI. R20 vẫn mở vì phân bố điểm/bảng điểm và thông báo chưa hoàn tất; các checkbox compound CP08 giữ nguyên.
- Phản biện/hội đồng: đối chiếu `reviewerService.ts`, `councilService.ts` với controller tương ứng cho list/suggestion, gán riêng và batch, board/check/create/update/delete/publish/cancel/corrections và danh sách cá nhân GV. Route/method, request gán phản biện (`reviewerId`, `expectedReviewerId`), batch (`roundId`, `items`) và kết quả theo dòng của batch/công bố khớp ở mức tĩnh. `ReviewerAssignmentApiTests.cs:25,52,88,109` và `CouncilApiTests.cs:37,65,112` có bằng chứng HTTP và đã nằm trong full suite 492/492. Chưa xác nhận toàn bộ DTO/nullability và UI nhận lỗi từng dòng; R02/R50 và phụ thuộc phiếu thật P07 vẫn mở.
- Hợp đồng mẫu phiếu: `evaluationService.ts:55–115` và `EvaluationTemplatesController.cs:12–63` có cùng nhóm route list/create/update/status/delete và assignments. Cả hai dùng API envelope, phân quyền Giáo vụ ở controller; 201/400/404/409 được ánh xạ ở controller. Không đóng R29–R31/T04: điều kiện đợt và lịch sử gán, khóa sau phiếu đầu tiên, contract version và cạnh tranh còn thiếu bằng chứng HTTP.
- Hợp đồng Auth/Profile/Users: `authService.ts`, `passwordResetService.ts`, `AuthController.cs` khớp tĩnh route login/me, activation-code, đổi mật khẩu lần đầu/thông thường, forgot/check/reset và logout; login trả user và cookie HttpOnly, activation có 429/503/400, reset lỗi 400 kèm data.status. Logout anonymous 200 theo PDR-002. `ProfileDtos.cs` và `ProfilePage.tsx` sử dụng profile hiện hành, GET/PUT và multipart avatar, lấy user từ JWT. `UserService.ts:90–163`, `UsersController.cs:18–82` khớp nhóm CRUD, kích hoạt, reset, audit, preview/commit multipart và 409 data.field. `AuthApiTests`, `ProfileApiTests`, `UserManagementApiTests` nằm trong suite 492/492; nullability DTO Users đã được đối chiếu tĩnh ở mục kế tiếp. R21, R28, R32 vẫn mở.
- Bằng chứng HTTP nhập tài khoản: `AuthApiTests.cs:244–288` kiểm tra cấm vai trò khác gọi preview (403), preview báo 2 dòng/1 hợp lệ/0 đã nhập và tài khoản chưa đăng nhập được, commit nhập 1 dòng hợp lệ/1 dòng lỗi rồi đăng nhập yêu cầu đổi mật khẩu, từ chối file thiếu hoặc không phải CSV. Theo PDR-055, `UserImportDialog.tsx:230` chuyển Excel thành CSV trước khi gửi; `UserManagementPage.test.tsx:433–503` có test UI Excel với API mock. Chưa chứng minh Excel→UI→API→PostgreSQL thực tế hoặc hai commit cùng cạnh tranh; giữ tiêu chí compound P01-S01 mở.
- Đối chiếu sâu Users: `types/user.ts` khớp `UserManagementDtos.cs`, `UserImportDtos.cs` và mapping `UserManagement.cs:158–173,218–230` về UUID/role string, bốn trường nullable, bool, audit actorName/details nullable và ngày. `userService.ts:50–165` gửi null cho ô trống, không gửi code/role khi sửa, multipart file; `UsersController.cs` giới hạn Giáo vụ và ánh xạ 201/400/404/409. `UserImport.cs:76–136` kiểm tra lại file ở commit, lưu hàng hợp lệ cùng audit; `UserRepository.cs:115–127` rollback theo SaveChanges và ném DuplicateUserException nếu trùng đồng thời; `GlobalExceptionMiddleware.cs:21–25` trả 409; `UserImportDialog.tsx:240–254` xem trước lại, có test mock tại `UserManagementPage.test.tsx:550–568`. PDR-004:25,39 nhất quán về luồng này. Chưa thấy regression PostgreSQL cho hai commit hoặc commit/create cùng tranh chấp email/mã, nên P01-S01 chưa tick tiêu chí giao dịch và xử lý tranh chấp. Không phát hiện 500 từ đường DuplicateUserException vì đã có middleware 409.
- Hợp đồng tài liệu: `outlineService.ts`, `submissionApiService.ts`, `OutlineController.cs`, `SubmissionsController.cs` khớp tĩnh nhóm GET/list, multipart upload, download, nhận xét, yêu cầu sửa/resolve, approve, gia hạn/chốt và không đủ điều kiện. Quyền nhóm/GVHD và lỗi ngoài quyền được kiểm qua `TopicApiTests.cs:303–485`. `GlobalExceptionMiddleware.cs:27` ánh xạ StorageUnavailableException thành 503 cả với storage thực; không ghi nhận thêm lỗi 503 từ riêng đường download. Chưa kiểm chứng MinIO thật, UI nhận lỗi và mọi trường DTO; R05/R06/R08/R13/R27 vẫn mở.
- `apiRequest` chuyển `/api${path}` qua rewrite `next.config.ts` (API_INTERNAL_URL, mặc định localhost:5290), không đặt Content-Type cho FormData, no-store, giữ status/data của lỗi envelope; proxy giới hạn 21 MB tương ứng upload PDF 20 MB cộng multipart. Chưa xác minh timeout, cấu hình ingress và cookie trên deployment thực. `DESIGN.md` và `DESIGN/02` đã đọc lại đầy đủ, kiểm tra CSS bằng rg: không có cỡ 10.5/11.5/15.5/16.5/19px, có các literal và vùng bấm nêu ở R51. Kiểm tra tĩnh không thay thế visual QA.
- Plan phụ `khong-gian-de-tai.md`: A0–A11 và A13 là mốc triển khai lịch sử, A8/A9 chỉ là khung/trạng thái trống như phạm vi đã chốt. A12 được bỏ tick nghiệm thu hiện tại do R51, build/E2E chưa đạt. B1–B5 vẫn mở (R05/R06, phân quyền PB/HĐ, điểm và thông báo). `giao-vu-23-11.md` A1–A8 có đường triển khai từng phần, nhưng A1/R41–R43/R48, A2–A3/R08/R19/R49/R50, A4–A7/R02/R31/R50 và A8/R17/R20/R26 còn gap; B/C phụ thuộc reservation, dashboard và chấm điểm. Nội dung cũ A1 về hệ số >0, số thập phân và ngưỡng ≤10 cần đồng bộ PDR-065; không dùng plan cũ làm chuẩn thay PDR.
- PDR-011–035 được đọc/đối chiếu bổ sung theo nhóm: 011–013 (R04–R09/P04/P07), 014–020 (CP06, đặc biệt khóa theo phiếu điểm thật), 021–024 (R02/R14/R50), 025–028 (BE04–05/R24/R29–R31/R33/R46/T02–T04), 029–034 (R03/R09/R43/R48/R50), 035 (R07/R14/R45). PDR-032 và điều kiện chín mốc trong PDR-033/034 phải đọc cùng PDR-067; các đoạn quy định cũ cần đồng bộ. PDR-024 phần hệ quả quyền Chủ tịch chỉ xem cần đọc cùng quyền sửa lệch ở PDR-066.
- Kiểm kê hiện tại: 110 Markdown (gồm báo cáo audit), 1 PNG, 4 HTML, 6 JS. Đã đọc hai README tài nguyên; đối chiếu SHA256 xác nhận hai bộ support.js/react.js/react-dom.js và ThongBaoMenu.dc.html trùng nội dung. JS là runtime canvas/thư viện React, không phải quy tắc nghiệp vụ. Các đoạn mockup nghiệp vụ nêu trên được kiểm tra tĩnh; sitemap đã xem trực quan, còn canvas HTML chưa render và chưa có chứng cứ đọc ngữ nghĩa toàn bộ tài liệu. Hai agent còn lại chưa có kết quả truy xuất được trong lượt này; không cộng thêm kết luận từ họ.
- Đã đọc bổ sung `product/GLOSSARY.md`, `product/SCOPE.md`, `plan/REVIEW.md` và ma trận `PHASE-00-RULE-MATRIX.md`. Các ca giấy T26/T27 (dòng 71–72) còn dùng so cặp điểm và luôn cho lưu phiếu khi lệch; PDR-066 mục 1–4 yêu cầu so từng điểm với Điểm KL chưa làm tròn, phân biệt chặn phiếu của chính người lệch và cho lưu phiếu người khác. T38 (dòng 79) ghi Giáo vụ duyệt đề cương, trong khi PDR-013/057 và chính ma trận dòng 34 chỉ định GVHD. Đây là sai lệch đặc tả/ca kiểm thử, thuộc CP00/G4/G7 và Q1; chưa bổ sung lỗi code độc lập. `plan/REVIEW.md` là lịch sử trước PDR-065–071; các quy tắc cũ phải đọc cùng PDR thay thế.
- Plan hồ sơ phụ ngoài `docs/plan`: `tasks/plan.md` và `tasks/todo.md` đã đối chiếu/cập nhật riêng. `ProfileApiTests.cs:44–172,279–318` có HTTP tests 401/403, cả ba vai trò, dữ liệu ngoài quyền, validation, thu hồi phiên cũ; route `/ho-so` dùng `ProfilePage` với `profileService` mặc định (`ProfilePage.tsx:684–689`). Tick Task 2 và mục API/service thật của todo; giữ Task 3 (MinIO/R21) và Task 4 (reload browser), checkpoint build/SQL/runtime mở. Plan phụ 2/6, todo 3/5; không cộng vào tỷ lệ phase/MVP.
- Thư mục kiểm thử frontend tạm còn tồn tại; kiểm tra tiến trình chi tiết bằng Get-CimInstance bị Access denied. Get-Process vẫn thấy node/dotnet/postgres đang chạy nhưng chưa xác định tiến trình nào sở hữu thư mục này. Giữ nguyên thư mục và tiến trình để tránh làm gián đoạn công việc khác.

### Phạm vi review PDR bổ sung

Reviewer Aristotle đã đọc PDR-036–071, CONTENT và OPEN_QUESTIONS, đối chiếu các phần mã được chọn. Kết quả gộp theo nguồn: 036–045 (CP01/R13/R20/R27/R28/T01), 046–054 (tải, R02–R04/R09/R14/R16/R21), 055–064 (R02/R05/R06/R08/R09/R10/R14/R15/R20/R22/R23/R27/R36/R37/R50/BE07), 065–071 (R02/R16–R19/R38/R41–R44/R48–R50, OQ-033). Đây là coverage tài liệu và review tĩnh theo vùng, không đồng nghĩa mọi yêu cầu đã có test hoặc toàn bộ tài liệu đã đọc.

## 5. Câu hỏi cần team chốt trước khi sửa theo nghiệp vụ

| Nhóm | Câu hỏi | Quyết định / người phụ trách |
| --- | --- | --- |
| Q1 OQ-020 | PDR hiện hành là chuẩn tạm thời theo OQ-020 và CONTENT.md. Team xác nhận đồng bộ REPORT_SPEC §10 theo từng quyết định đã chốt; nếu muốn thay quy tắc, chỉ rõ mục và quyết định mới. | Chờ điền |
| Q2 OQ-025(g–j) | PDR-038 đã chốt ẩn thông báo chỉ với người gửi, không đổi trạng thái đọc người nhận; PDR-055 chỉ áp OTP ban đầu cho SV; PDR-004/055 phân biệt BCrypt cost 10 cho mã ban đầu và 12 cho mật khẩu tự/Giáo vụ đặt. Xác nhận đồng bộ tài liệu cũ; câu hỏi nghiệp vụ còn lại là danh sách tham chiếu ngăn xóa tài khoản và chính sách lưu lịch sử, giữ ngoại lệ audit/token theo PDR-004/052. | Chờ điền |
| Q3 OQ-025(l) | Một đề xuất active tối đa, đổi GVHD, hoàn tác duyệt, xóa HĐ nháp, thông báo tối đa 2000 ký tự, chương trình của đợt: xác nhận từng quy tắc và edge case chưa có quyết định cuối. | Chờ điền |
| Q4 OQ-026 | Giữ hay bỏ API Products legacy và trang root; nếu giữ, quyền truy cập và giới hạn là gì? | Chờ điền |
| Q5 OQ-027 | Chốt typography/tokens còn mâu thuẫn trong tài liệu thiết kế. | Chờ điền |
| Q6 OQ-029 | Nếu lỡ mốc công bố đề tài, Giáo vụ phục hồi bằng thao tác nào, quyền và lịch sử ra sao? | Chờ điền |
| Q7 OQ-033(a,b) | Thời lượng mặc định 9 mốc; xác nhận ngoại lệ thứ tự mốc 8/9 và ranh giới cho chuẩn bị HĐ nháp so với phân công PB/công bố lịch khi thiếu mốc; workflow xử lý không đạt và các trạng thái/hành động sau đó? | Chờ điền |
| Q8 OQ-033(c,d) | Hạn token reservation, nhắc nhở, xử lý không xác nhận; danh sách bất thường và cảnh báo trên dashboard? | Chờ điền |
| Q9 OQ-033(e,f) | Ai quản lý mặc định điểm/maxGroupSize theo chương trình; lưu hai cấu hình độc lập thế nào; khi sao chép đợt ưu tiên mặc định chương trình đích hay cấu hình nguồn; có duyệt max 10 SV không; xử lý nhóm/GV đã được gán khi giảm max hoặc bỏ vai trò? | Chờ điền |
| Q10 Legacy | Có cho mở khóa mẫu Nháp cũ có bằng chứng chưa từng gán không? Lấy chứng cứ lịch sử từ đâu và ai duyệt migration? Gán mẫu cho đợt nháp/kết thúc có được phép không, khi xóa đợt nháp cần giữ lịch sử gán theo quy tắc nào? | Chờ điền |
| Q11 Security | Có thay reset về mã GV/Giáo vụ bằng secret ngẫu nhiên hoặc luồng xác nhận một lần không? Chính sách onboarding, login rate-limit và MFA? | Chờ điền |
| Q12 Release | SLA p95/p99, tải đỉnh, error budget, retention, RPO/RTO và người chịu trách nhiệm duyệt go/no-go? | Chờ điền |

OQ-031/T40 đã có quyết định ngoại lệ trong PDR-011, cần tích hợp G4/G7. Các quy tắc đã được PDR mới giải quyết rõ (ví dụ quyền Chủ tịch theo PDR-066) cần cập nhật plan theo nguồn chuẩn, không tự mở lại quyết định.

## 6. Cổng release còn thiếu

1. P1 và các sai lệch PDR được xử lý, regression test tương ứng và xác nhận câu hỏi mở.
2. Backend PostgreSQL 492/492 sau build tuần tự, FE 607/607 với 2 worker; cần build sạch và sửa/xác minh timeout theo cấu hình CI mặc định, production build tái lập được.
3. SQL idempotent chạy trên DB sạch và upgrade bản cũ có dữ liệu giả; backup/restore và rollback/forward recovery có kiểm chứng.
4. E2E toàn bộ ba role, nhóm 1/max, luồng ngoại lệ và nhiều phiên cạnh tranh; visual/accessibility từng màn quan trọng; đối chiếu toàn bộ API contract. Harness browser mới chưa hoàn tất, cần chạy lại bằng môi trường test được phép và có lifecycle DB/API/FE tách biệt; không dùng database thật.
5. SMTP, Redis, MinIO, cookie/CORS/TLS, secret, health/readiness, logs/metrics/alerts; load test dựa SLA; kiểm tra security advisory/license; môi trường staging cô lập.
6. Xác nhận đọc ngữ nghĩa toàn bộ docs/ và tài nguyên hỗ trợ, review độc lập bổ sung các khía cạnh còn thiếu, phê duyệt release.

---


## 7. Thứ tự xử lý đề xuất

Thứ tự dưới đây là đề xuất tổng hợp, chưa phải quyết định của team. Các nhóm độc lập có thể triển khai song song sau khi chốt yêu cầu.

| Bước | Phạm vi | Bằng chứng cần có trước khi đóng |
| --- | --- | --- |
| 1 | Chốt câu hỏi Q1–Q12 và cập nhật PRD/PDR/plan tương ứng | Quyết định bằng văn bản, owner, tiêu chí nghiệm thu |
| 2 | Migration, bảo mật, concurrency, CI/build | SQL idempotent chạy trên DB cô lập, regression PostgreSQL, build xanh |
| 3 | Đợt, deadline, vai trò, đề tài, nhóm, reservation | Kiểm thử quyền, chuyển trạng thái, biên thời gian và request đồng thời |
| 4 | Đề cương, tài liệu, mẫu phiếu, phân công, hội đồng | Kiểm thử version, lịch sử, storage, khóa dữ liệu và điều kiện công bố |
| 5 | Hoàn thiện phase 07–08 và các route/luồng frontend thiếu | Backend/Frontend khớp hợp đồng, browser E2E theo vai trò, visual QA |
| 6 | Nghiệm thu release | Staging, tải đỉnh/sustained, backup/restore, tích hợp, giám sát và quyết định go/no-go |

## 8. Checklist các đầu việc phase còn mở

Mỗi mục dưới đây giữ nguyên mô tả checkbox chưa tick và dẫn về dòng của plan tại thời điểm tổng hợp. Một số mục có thể đã có code một phần nhưng chưa đủ bằng chứng để tick. Không tick thêm hoặc sửa trạng thái plan trong lượt tổng hợp này.

### Phase 00 — Chốt quy tắc nghiệp vụ trước khi triển khai

[phase-00-chot-nghiep-vu.md](phase-00-chot-nghiep-vu.md) — 12/18 đã tick; 6 còn mở.


#### Step P00-S01 — Chốt vòng đời đợt, nhóm và đề tài

- [ ] Mỗi chuyển trạng thái có tiền điều kiện, kết quả, quyền, lịch sử và cách xử lý thao tác lặp/đồng thời; quy tắc gỡ người theo PDR-030 được đối chiếu với cả hai vai trò. *(Plan dòng 19.)*

#### Step P00-S02 — Chốt tài liệu, phân công và lịch

- [ ] Với mỗi ngoại lệ có người xử lý, trạng thái sau xử lý và bằng chứng lịch sử; không còn hai điều kiện công bố đối nghịch giữa yêu cầu và thiết kế. *(Plan dòng 35.)*

#### Step P00-S03 — Chốt chấm điểm, xác nhận và quyền tài khoản

- [ ] Cập nhật `OPEN_QUESTIONS.md`, `requirements/`, `decisions/` và `DESIGN/` ở các chỗ thay đổi. *(Audit 29/11: còn sai lệch PDR-065–071 trong ma trận, DESIGN và WORKFLOWS; xem báo cáo audit.)* *(Plan dòng 50.)*
- [ ] Các tình huống một SV thiếu điểm, điểm lệch đúng 2, điểm tổng ở giá trị làm tròn giữa, hủy xác nhận và nhóm không có bản cuối đều có kết quả xác định. *(Plan dòng 53.)*

#### Checkpoint CP00 — Cho phép triển khai nghiệp vụ phụ thuộc

- [ ] Quyết định được ghi bằng văn bản và có người chấp thuận. *(Plan dòng 62.)*
- [ ] Không còn mâu thuẫn chưa giải quyết trong luồng chuẩn và các ngoại lệ chặn nghiệm thu. *(Plan dòng 64.)*

### Phase 01 — Tài khoản và nền dùng chung

[phase-01-tai-khoan-va-nen-dung-chung.md](phase-01-tai-khoan-va-nen-dung-chung.md) — 5/22 đã tick; 17 còn mở.


#### Step P01-S01 — Kiểm chứng đăng nhập, kích hoạt và nhập CSV đã có

- [ ] Đối chiếu hợp đồng `/api/auth/*`, `/api/users/import/*` với service/type/frontend và test; kiểm tra OTP, cookie, security stamp, 401/403 và lỗi CSV theo dòng. *(Plan dòng 12.)*
- [ ] Kiểm tra UI đăng nhập/nhập CSV với API thật; loại bỏ mọi nhãn hoàn tất nếu chỉ chạy dữ liệu demo. *(Plan dòng 13.)*
- [ ] Ghi rõ cấu hình local/test và trạng thái migration trên từng database; không áp dụng migration lên Neon/shared chỉ để kiểm thử. *(Plan dòng 14.)*
- [ ] Ba vai trò đăng nhập đúng; tài khoản chưa kích hoạt không gọi được endpoint nghiệp vụ; OTP hết hạn/sai 5 lần/gửi lại quá sớm xử lý đúng PDR-003. *(Plan dòng 17.)*
- [ ] CSV xem trước không ghi DB; nhập chỉ tạo dòng hợp lệ trong một transaction; cùng tệp nhập lại/tranh chấp email không tạo dữ liệu trùng. *(Audit 29/11: AuthApiTests.cs:244–288 kiểm tra HTTP preview không tạo tài khoản có thể đăng nhập, commit chỉ nhập dòng hợp lệ và từ chối sai quyền/file; đường commit/rollback, middleware 409 và frontend xem trước lại đã được đối chiếu tĩnh. Test UI mock cho Excel→CSV và 409 có sẵn. Chưa chứng minh Excel qua UI/API thật, hai commit hoặc commit/create cùng tranh chấp trên PostgreSQL qua HTTP.)* *(Plan dòng 18.)*

#### Step P01-S02 — Quản lý người dùng và khôi phục truy cập

- [ ] Triển khai luồng quên mật khẩu 30 phút, dùng một lần, email đúng định dạng luôn nhận phản hồi trung tính theo PDR-037; chỉ tài khoản hoạt động đã kích hoạt nhận/sử dụng liên kết theo PDR-045. Áp dụng giới hạn 60 giây, 5/giờ/email và 20/giờ/nguồn theo PDR-044 mà không làm lộ email có tài khoản. *(2026-11-07: hợp đồng tại [PDR-052](../decisions/PDR-052-hop-dong-quen-mat-khau-va-lich-su-tai-khoan.md); test handler/API cho bốn trạng thái tài khoản, ranh giới 60 giây, 5/6 theo email, 20/21 theo nguồn, đồng thời; kiểm thử UI→proxy→API trên DB local. Nguồn chỉ tin `X-Forwarded-For` từ proxy khai báo.)* *(Audit 29/11: R28: token có thể hết hạn khi chờ khóa; T01 thiếu test đồng thời trên PostgreSQL.)* *(Plan dòng 30.)*
- [ ] Ghi lịch sử thao tác quản trị, bảo vệ dữ liệu cá nhân, không lộ token/mật khẩu trong log hoặc báo cáo CSV. *(Audit 29/11: lịch sử tài khoản có code; R38/R40 chưa đủ chứng cứ audit/redaction toàn luồng.)* *(Lịch sử ở `UserAuditEntries`, gồm cả tài khoản nhập CSV; Giáo vụ xem trong ngăn Sửa qua `GET /api/users/{id}/audit`. Token chỉ lưu bản băm; email yêu cầu quên mật khẩu chỉ lưu bản băm.)* *(Plan dòng 31.)*
- [ ] Giáo vụ xử lý được tài khoản từ UI qua API thật; mã và vai trò không đổi; tài khoản có tham chiếu chỉ bị vô hiệu hóa; token cũ hết hiệu lực. *(Plan dòng 34.)*
- [ ] Email có/không có tài khoản cho cùng mã trạng thái, cấu trúc và nội dung phản hồi; email sai định dạng được báo lỗi định dạng; liên kết reset hết hạn/đã dùng bị từ chối; sau reset phiên cũ hết hiệu lực. *(Audit 29/11: R28: chưa chặn hết hạn trong lúc chờ khóa.)* *(Plan dòng 35.)*
- [ ] Yêu cầu bị giới hạn vẫn nhận phản hồi trung tính và không gửi thêm thư; kiểm thử ranh giới 60 giây, lần 5/6 theo email, lần 20/21 theo nguồn và thao tác đồng thời. *(Audit 29/11: PasswordResetTests.cs:140,294–296 chạy InMemory; chưa kiểm thử advisory lock PostgreSQL tại ngưỡng đồng thời.)* *(Plan dòng 36.)*

#### Step P01-S03 — Hồ sơ, khung trang và nền thông báo

- [ ] SV/GV/Giáo vụ chỉ xem/sửa đúng trường được quyết định; tải lại trang vẫn giữ dữ liệu; đổi mật khẩu thu hồi token cũ. *(Plan dòng 53.)*
- [ ] Tự sửa họ tên thành công ở cả ba vai trò; người dùng thường sửa tên tài khoản khác bị chặn; Giáo vụ sửa tài khoản khác có lịch sử, đề tài/phiếu điểm vẫn liên kết đúng người. *(Plan dòng 54.)*
- [ ] Ảnh hợp lệ dưới/đúng ngưỡng 2 MB được nhận; ảnh sai định dạng, giả ảnh hoặc vượt ngưỡng bị từ chối với lỗi rõ và không thay ảnh cũ. *(Plan dòng 55.)*
- [ ] Người không có quyền không vào được dữ liệu người khác dù gọi API trực tiếp; giao diện dùng bàn phím và báo lỗi rõ. *(Plan dòng 56.)*

#### Checkpoint CP01 — Nền tài khoản dùng được

- [ ] Auth/CSV hiện có được kiểm chứng; các thao tác tài khoản/hồ sơ cần cho một đợt hoạt động trên dữ liệu thật. *(Plan dòng 64.)*
- [ ] Quyền backend, nhật ký và trường hợp dữ liệu thiếu được test. *(Plan dòng 65.)*
- [ ] PDR-036/037/043/044 được đối chiếu với quyền và giới hạn thật trước khi nghiệm thu. *(Plan dòng 66.)*

### Phase 02 — Đợt khóa luận, mốc và người tham gia

[phase-02-dot-khoa-luan.md](phase-02-dot-khoa-luan.md) — 6/25 đã tick; 19 còn mở.


#### Step P02-S01 — Mô hình đợt và vòng đời

- [ ] Đối chiếu hợp đồng API với UI hiện có; triển khai backend, migration và frontend cho danh sách/chi tiết/tạo/mở/kết thúc/xóa. *(Plan dòng 13.)*
- [ ] Sao chép đợt chỉ tạo Nháp mới với khung chín mốc/cờ “Cho nộp trễ”, không mang ngày, hạn trễ, người hoặc dữ liệu nghiệp vụ theo PDR-034; mở đợt phải có ba mốc đầu và hạn trễ của các mốc bật nộp trễ hợp lệ theo PDR-067/041 (PDR-067 thay PDR-032) nhưng thiếu người chỉ cảnh báo theo PDR-033; kết thúc đợt theo PDR-031. *(Plan dòng 14.)*
- [ ] Nháp chỉ Giáo vụ thấy; mở đợt chuyển khả năng nhìn thấy theo quyền; xóa chỉ áp dụng với Nháp đủ điều kiện. *(Plan dòng 17.)*
- [ ] Sau tải lại trang, dữ liệu đợt vẫn còn và trạng thái đồng nhất ở ba vai trò. *(Plan dòng 18.)*
- [ ] Không mở đợt thiếu một trong ba mốc đầu, mốc thiếu đầu/cuối hoặc sai thứ tự; lỗi chỉ rõ mốc để sửa. Mốc 4–9 được để trống khi mở (PDR-067). *(Plan dòng 20.)*
- [ ] Đợt đủ mốc nhưng thiếu SV, GV hoặc cả hai vẫn mở được sau cảnh báo rõ vai trò thiếu; không tự tạo người, thao tác sau mở vẫn kiểm tra người tham gia. *(Plan dòng 21.)*
- [ ] Đợt sao chép ở trạng thái Nháp, không có ngày/giờ/hạn trễ, người, mẫu phiếu, đề tài, điểm hoặc lịch sử từ nguồn; lưu được tham chiếu đợt nguồn và không mở được trước khi nhập đủ mốc/hạn trễ hợp lệ. *(Plan dòng 22.)*

#### Step P02-S02 — Cấu hình chín mốc và chính sách thời gian

- [ ] Ba mốc đầu bắt buộc trước khi mở đợt theo PDR-067 (thay PDR-032), tự điền các mốc từ ngày bắt đầu và gợi ý ngày khi sửa gây xung đột; chốt ý nghĩa từng mốc và phân biệt mốc nhắc với mốc khóa thao tác. *(Plan dòng 33.)*
- [ ] Lưu cấu hình theo đợt và cung cấp UI Gantt cho từng vai trò; kiểm tra ngày sai thứ tự và khoảng trống. *(Plan dòng 34.)*
- [ ] Bật “Cho nộp trễ” chỉ khi có hạn trễ riêng sau hạn thường của từng mốc Đề cương/Giữa kỳ/Cuối kỳ; hiện hạn cho nhóm liên quan, ghi lịch sử khi đổi theo PDR-041. *(Plan dòng 35.)*
- [ ] Cấu hình không hợp lệ bị từ chối với lỗi chỉ rõ mốc; thay đổi hợp lệ hiện đúng trên Gantt sau tải lại. *(Plan dòng 38.)*
- [ ] Đợt Nháp thiếu hoặc sai một trong ba mốc đầu không mở được; đủ ba mốc đầu hợp lệ thì không bị chặn bởi điều kiện mốc. Cấu hình điểm, số Sinh viên tối đa và vai trò Giảng viên của đợt làm theo PDR-065/069/070 (xem G2.3). *(Plan dòng 39.)*
- [ ] Thời gian cho điểm chỉ nhắc, không tự khóa phiếu chấm theo DESIGN; nộp đúng hạn/trong khoảng trễ/sau hạn trễ cho kết quả đúng PDR-041, hạn bổ sung riêng PDR-011 chỉ áp dụng đúng nhóm. *(Plan dòng 40.)*

#### Step P02-S03 — Danh sách người tham gia

- [ ] Cập nhật các trang chủ theo vai trò để lấy đúng đợt và việc cần làm từ backend. *(Plan dòng 52.)*
- [ ] Ghi lịch sử mở/kết thúc/thay người, bảo toàn tham chiếu khi đợt đã có đề tài. *(Plan dòng 53.)*
- [ ] Sinh viên không được ghi danh vào đề tài của đợt mình không tham gia; người bị gỡ không còn quyền thao tác dữ liệu đợt. *(Plan dòng 56.)*

#### Checkpoint CP02 — Một đợt vận hành được

- [ ] Giáo vụ tạo và mở đợt với cấu hình hợp lệ; SV/GV thấy đúng phần của mình trên dữ liệu thật. *(Plan dòng 67.)*
- [ ] Không còn dữ liệu ngày “hôm nay” cố định hoặc kho demo là nguồn chính cho các màn đợt. *(Plan dòng 68.)*
- [ ] Quy tắc sao chép/gỡ theo PDR-030/034 và hạn trễ từng mốc theo PDR-041 có bằng chứng kiểm thử. *(Plan dòng 69.)*

### Phase 03 — Đề tài, ghi danh và đề xuất

[phase-03-de-tai-va-dang-ky.md](phase-03-de-tai-va-dang-ky.md) — 12/22 đã tick; 10 còn mở.


#### Step P03-S01 — Đề tài của giảng viên và công bố danh sách

- [ ] Chặn thay đổi bị cấm sau công bố; mức tối thiểu/tối đa chỉ cảnh báo theo BUSINESS_RULES. *(Audit 29/11: TopicRules chưa khóa đầy đủ sau hạn/công bố theo PDR-048/053. )* *(Plan dòng 14.)*
- [ ] Trước/sau công bố cho phép đúng thao tác; danh sách SV chỉ hiện khi đã công bố; cảnh báo vượt mức không cản lưu. *(Audit 29/11: RoundHandlers cho công bố sớm và TopicRules chưa áp đủ hạn. )* *(Plan dòng 17.)*
- [ ] Theo quyết định 2026-11-18: GV chỉ thêm/sửa/xóa đến hết hạn mốc GV gửi, chặn cả ba thao tác từ khi hết hạn kể cả chưa công bố; công bố thủ công chỉ sau hạn GV gửi và trước hạn đăng ký, sau công bố GV chỉ xem (PDR-048/053, OQ-025(c)). *(Plan dòng 19.)*

#### Step P03-S02 — Ghi danh nhóm vào đề tài công bố

- [ ] Xác thực thành viên thuộc đợt, chưa có nhóm, từ 1 đến số tối đa của đợt (PDR-069), có một đại diện; chỉ người được phép gửi yêu cầu. *(Audit 29/11: PDR-069: frontend giới hạn cứng một thành viên bổ sung. )* *(Plan dòng 34.)*
- [ ] OQ-025(d): đề tài có nhóm đăng ký hợp lệ giữ `Đã đăng ký` trước hạn dù đã nộp/duyệt đề cương; hết hạn tự lưu `Đang thực hiện` kèm lịch sử ngay cả khi chưa nộp hoặc chưa duyệt đề cương (PDR-049/064). *(Plan dòng 43.)*

#### Step P03-S03 — Đề xuất, duyệt/từ chối và hủy

- [ ] Triển khai tạo/sửa/hủy theo quyết định; chỉ GVHD được nêu trong đề xuất chấp nhận/từ chối, từ chối bắt buộc lý do. *(Audit 29/11: TopicProposalRequests chưa kiểm tra hạn quyết định; cần test race sau khi khóa. )* *(Plan dòng 59.)*
- [ ] Đề xuất được chấp nhận chuyển `Đã đăng ký` đúng một lần; từ chối giữ lý do và lịch sử; người khác không duyệt được. *(Audit 29/11: Full PostgreSQL 492/492 sau build tuần tự đã đạt, gồm ProposalConcurrencyTests; còn R04 về hạn quyết định và recheck thời hạn sau lock, cần regression riêng.)* *(Plan dòng 63.)*

#### Checkpoint CP03 — Đăng ký xong không cần bảng tính

- [ ] Một nhóm 1 SV và một nhóm 2 SV đi hết luồng ghi danh hoặc đề xuất; lỗi cạnh tranh được xử lý nhất quán. *(Plan dòng 76.)*
- [ ] Giáo vụ/GV/SV thấy cùng trạng thái và lịch sử tương ứng với quyền. *(Plan dòng 77.)*
- [ ] PDR-012 và R12 đã được xử lý trong tài liệu và test. *(Plan dòng 78.)*

### Phase 04 — Đề cương, bài nộp và bản khóa luận cuối

[phase-04-de-cuong-va-tai-lieu.md](phase-04-de-cuong-va-tai-lieu.md) — 13/23 đã tick; 10 còn mở.


#### Step P04-S02 — Báo cáo giữa kỳ/cuối kỳ và lưu trữ

- [ ] Kết nối cấu hình mốc của đợt với nhận/từ chối nộp, nhãn nộp trễ và lỗi file. *(Audit 29/11: SubmissionRules chưa xử lý mốc chưa cấu hình theo PDR-067. )* *(Plan dòng 40.)*
- [ ] Tệp không phải PDF, giả PDF, quá 20 MB hoặc vượt quyền bị từ chối; PDF hợp lệ có thể tải lại, mọi phiên bản cũ còn nguyên sau khi đợt kết thúc. *(Plan dòng 43.)*
- [ ] Trước, đúng và sau hạn cho kết quả theo quyết định; thao tác thất bại không để bản ghi/tệp mồ côi. *(Plan dòng 44.)*

#### Step P04-S03 — Chốt bản cuối và ngoại lệ không có bản nộp

- [ ] Giữ PDR-011: không có bản nào lúc hết hạn → chờ ngoại lệ; Giáo vụ cấp hạn bổ sung riêng **một lần** ưu tiên cấu hình nộp trễ chung; nhóm tự chốt hoặc hệ thống chốt bản mới nhất khi hết hạn; nếu vẫn không có bản, Giáo vụ kết thúc đề tài ở trạng thái riêng `Không đủ điều kiện công bố` có lý do, không tự đánh không đạt và không mở lại bằng thao tác thường. *(Audit 29/11: PDR-060 còn race với yêu cầu sửa báo cáo cuối kỳ và chốt bản. )* *(Plan dòng 57.)*
- [ ] Triển khai chốt thủ công/tự động theo quyết định; idempotent để job chạy lặp không tạo nhiều bản cuối. *(Audit 29/11: SubmissionRepository có race giữa upload và chốt, cần test PostgreSQL. )* *(Plan dòng 58.)*
- [ ] Nếu nhóm đã nộp trong hạn bổ sung nhưng chưa tự chốt, hệ thống chốt đúng bản mới nhất khi hết hạn; job chạy lại không đổi bản cuối hoặc nhân đôi lịch sử. *(Audit 29/11: Có nguy cơ chọn bản cũ nếu job chờ giao dịch upload. )* *(Plan dòng 64.)*
- [ ] Khi hết hạn bổ sung mà vẫn không có bản, hệ thống không tự kết thúc; chỉ Giáo vụ được ghi quyết định “Không đủ điều kiện công bố”, có lý do và lịch sử, không xuất thành điểm không đạt. *(Audit 29/11: Có nguy cơ xác định thiếu bản trong lúc upload đang commit. )* *(Plan dòng 65.)*
- [ ] Điều kiện công bố được Phase 07 dùng đúng, không tự coi hết hạn là có bản cuối nếu quyết định không cho. *(Audit 29/11: phần chốt bản cuối đã có, tích hợp công bố kết quả chờ P07.)* *(Plan dòng 69.)*

#### Checkpoint CP04 — Tài liệu có thể truy vết

- [ ] Đề cương duyệt/chỉnh sửa, báo cáo nhiều phiên bản và bản cuối hoạt động trên dữ liệu thật. *(Plan dòng 77.)*
- [ ] PDR-011/013/039–042 được đối chiếu; quyền tải và lỗi tệp có bằng chứng kiểm thử. *(Plan dòng 78.)*

### Phase 05 — Mẫu phiếu đánh giá và phân công phản biện

[phase-05-phieu-va-phan-bien.md](phase-05-phieu-va-phan-bien.md) — 4/20 đã tick; 16 còn mở.


#### Step P05-S01 — Mẫu phiếu và tiêu chí

- [ ] Dùng mẫu HD, PB và mẫu hội đồng chung cho Chủ tịch/Thư ký theo PDR-024; đặt điểm tối đa ở tiêu chí cấp cuối sao cho tổng đúng 10 và tính điểm phiếu bằng tổng điểm cấp cuối theo PDR-035. *(Plan dòng 12.)*
- [ ] Mẫu Nháp chưa gán được sửa trực tiếp; từ khi đã gán phải tạo phiên bản mới và giữ bản cũ theo PDR-025. Khóa chuyển phiên bản đang dùng của từng loại mẫu trong đợt từ phiếu đầu tiên theo PDR-026. Chỉ xóa Nháp chưa từng gán theo PDR-027; Đóng ngăn gán mới nhưng đợt cũ vẫn chấm theo PDR-028. *(Plan dòng 13.)*
- [ ] Triển khai form, validation trùng tên/thiếu tiêu chí và bản chụp mẫu gắn phiếu để giữ lịch sử. *(Plan dòng 14.)*
- [ ] HD/PB dùng đúng mẫu của mình; Chủ tịch/Thư ký dùng cùng phiên bản mẫu hội đồng nhưng có hai phiếu điểm độc lập cho mỗi Sinh viên. Phiếu cũ giữ được tên/điểm tiêu chí dù mẫu mới thay đổi. *(Plan dòng 17.)*
- [ ] Không sửa trực tiếp tiêu chí của phiên bản mẫu đã gán; tạo phiên bản mới không tự sửa phiếu cũ hoặc tự đổi mẫu đang dùng của đợt. *(Audit 29/11: đã khóa sửa tiêu chí và tạo version mới độc lập; EvaluationTemplateWorkflowTests:329–356. Bảo toàn phiếu cũ chờ P07.)* *(Plan dòng 18.)*
- [ ] Sau phiếu đầu tiên của một loại mẫu, các phiếu còn lại trong đợt dùng đúng phiên bản đã khóa; loại mẫu khác chưa có phiếu vẫn có thể chọn phiên bản mới có lịch sử. *(Plan dòng 19.)*
- [ ] Mẫu đã Đóng không gán được cho đợt mới; các đợt đã gán trước khi Đóng vẫn lưu phiếu còn thiếu bằng đúng phiên bản và không đổi phiếu cũ. *(Plan dòng 21.)*
- [ ] Mẫu có tổng tối đa khác 10 không được đưa vào dùng; tiêu chí cha không bị cộng hai lần, điểm phiếu khớp tổng điểm cấp cuối. *(Plan dòng 22.)*
- [ ] Không xóa/sửa mẫu đang được phiếu điểm tham chiếu theo quy tắc đã chốt. *(Plan dòng 23.)*

#### Step P05-S02 — Phân công phản biện

- [ ] Giao phản biện từ khi đề cương đã duyệt theo PDR-021, không chờ hai báo cáo; chỉ mở **nhập điểm** sau khi có báo cáo cuối kỳ theo PDR-022, hiển thị lý do chưa đủ điều kiện. *(Đã làm và test: phân công, lý do chưa đủ điều kiện, `ReviewerRules.ScoreBlocker` và cờ `canScore` ở `/api/reviewer-assignments/mine`. Còn lại: chặn lưu phiếu thật, thuộc P07-S01.)* *(Plan dòng 34.)*
- [ ] Cho đổi Giảng viên phản biện trước phiếu có lịch sử/thông báo; kiểm tra mốc phản biện đã cấu hình (PDR-067/R50); từ phiếu đầu tiên khóa thay người theo PDR-023, kể cả khi chỉ một Sinh viên đã có phiếu (khóa dựa trên `ReviewerFirstScoredAt`; P07 đặt dấu này cùng transaction với phiếu đầu tiên). *(Plan dòng 37.)*
- [ ] Đã phân công nhưng chưa có báo cáo cuối kỳ thì không lưu được phiếu phản biện; thiếu báo cáo giữa kỳ hoặc chưa chốt bản cuối không tự khóa nhập điểm nếu báo cáo cuối kỳ đã nộp. *(Quy tắc và cờ `canScore` đã có test; chặn lưu phiếu thật chờ P07-S01.)* *(Plan dòng 41.)*
- [ ] Gán trùng, gán GVHD và thay sau điểm được xử lý theo quy tắc; thao tác hàng loạt báo rõ dòng thành công/thất bại. *(Audit 29/11: cơ chế khóa theo cờ đã test; chưa có phiếu thật và vai trò PDR-070 còn sai.)* *(Plan dòng 42.)*
- [ ] Đổi người sau phiếu đầu tiên bị từ chối; điểm đã nhập giữ nguyên người chấm; đổi trước phiếu lưu lịch sử và thông báo người bị ảnh hưởng. *(Đã test từ chối khi `ReviewerFirstScoredAt` đã đặt, đổi trước phiếu có lịch sử và thông báo cả hai GV, đua với dấu khóa trên PostgreSQL; "điểm giữ nguyên người chấm" cần phiếu thật ở P07.)* *(Plan dòng 43.)*

#### Checkpoint CP05 — Phản biện sẵn sàng chấm

- [ ] Có mẫu có hiệu lực, phân công hợp lệ và danh sách GV phản biện lấy dữ liệu thật. *(Plan dòng 51.)*
- [ ] Mẫu/phiếu có lịch sử phiên bản; điều kiện phân công không mâu thuẫn với WORKFLOWS. *(Plan dòng 52.)*

### Phase 06 — Hội đồng và lịch bảo vệ

[phase-06-hoi-dong-va-lich-bao-ve.md](phase-06-hoi-dong-va-lich-bao-ve.md) — 14/21 đã tick; 7 còn mở.


#### Step P06-S01 — Hội đồng và thành viên

- [ ] Cho thay thành viên trước điểm có lịch sử/kiểm tra xung đột; khóa thay Chủ tịch/Thư ký từ khi hội đồng có bất kỳ phiếu điểm nào theo PDR-020. *(Audit 29/11: cơ chế khóa theo cờ đã có; cần kiểm chứng tích hợp với phiếu thật P07.)* *(Plan dòng 14.)*
- [ ] Thay thành viên sau điểm bị từ chối cả khi một Sinh viên đã có phiếu và người khác chưa có; phiếu đã nhập giữ nguyên người chấm. *(Audit 29/11: cơ chế khóa theo cờ đã có; cần kiểm chứng tích hợp với phiếu thật P07.)* *(Plan dòng 18.)*

#### Step P06-S02 — Lịch và kiểm tra xung đột

- [ ] Khi đã có điểm, khóa sửa trực tiếp giờ/phòng; cho ghi đính chính có lý do, giữ lịch gốc và hiển thị đính chính theo PDR-018. *(Audit 29/11: cơ chế khóa theo cờ đã có; cần kiểm chứng tích hợp với phiếu thật P07.)* *(Plan dòng 34.)*
- [ ] Cho Giáo vụ hủy lịch đã công bố trước điểm hội đồng, bắt buộc lý do/lịch sử/thông báo; khóa hủy thông thường sau điểm, giữ lịch đã hủy trong lịch sử theo PDR-019. *(Audit 29/11: cơ chế khóa theo cờ đã có; cần kiểm chứng tích hợp với phiếu thật P07.)* *(Plan dòng 35.)*
- [ ] Mốc bảo vệ trống chặn công bố lịch theo PDR-067/R50; sau sửa trước điểm, SV/GV thấy cùng lịch mới và có dấu vết thay đổi/thông báo; sau điểm, lịch gốc không bị ghi đè và đính chính có thể tra cứu. *(Audit 29/11: cơ chế khóa theo cờ đã có; cần kiểm chứng tích hợp với phiếu thật P07.)* *(Plan dòng 41.)*
- [ ] Lịch hủy trước điểm không còn hiệu lực nhưng tra cứu được; người bị ảnh hưởng được thông báo; thao tác hủy sau điểm bị từ chối và không xóa vật lý hội đồng/lịch đã công bố. *(Audit 29/11: cơ chế khóa theo cờ đã có; cần kiểm chứng tích hợp với phiếu thật P07.)* *(Plan dòng 42.)*

#### Checkpoint CP06 — Lịch bảo vệ có thể sử dụng

- [ ] Hội đồng, đề tài, người và phòng không vi phạm bất biến đã chốt. *(Ràng buộc database và test đồng thời PostgreSQL đạt 2026-11-17.)* *(Audit 29/11: CouncilRules.MemberProblem dùng IsSupervisor thay vì IsCommittee, trái PDR-070.)* *(Plan dòng 66.)*

### Phase 07 — Chấm điểm, xác nhận và công bố kết quả

[phase-07-cham-diem-va-ket-qua.md](phase-07-cham-diem-va-ket-qua.md) — 0/25 đã tick; 25 còn mở.


#### Step P07-S01 — Nhập phiếu theo phân công

- [ ] Thiết kế phiếu theo SV, vai trò chấm, người nhập và phiên bản mẫu; Thư ký nhập điểm CTHĐ và TKHĐ theo PDR-050 (thay PDR-006) và PDR-024 cho hai phiếu hội đồng độc lập cùng mẫu. *(Plan dòng 12.)*
- [ ] Khi lưu phiếu PB đầu tiên, đặt `ThesisTopic.ReviewerFirstScoredAt` bằng một câu UPDATE có điều kiện `ReviewerId = @me` trong cùng transaction với phiếu (dấu khóa PDR-023; xem [PDR-062](../decisions/PDR-062-phan-cong-phan-bien-mot-gvpb-moi-de-tai.md)); dùng `ReviewerRules.ScoreBlocker` cho điều kiện PDR-022. *(Plan dòng 13.)*
- [ ] Triển khai nhập/sửa điểm HD, PB, CTHĐ, TKHĐ theo quyền ngữ cảnh; chỉ cho nhập điểm PB sau báo cáo cuối kỳ theo PDR-022, khóa thay PB từ phiếu đầu tiên theo PDR-023; tính tổng điểm cấp cuối theo PDR-035. *(Plan dòng 14.)*
- [ ] Khóa sửa khi đã xác nhận theo quyết định; ghi mọi lần thay đổi điểm. *(Plan dòng 15.)*
- [ ] Một nhóm 2 SV có thể có điểm khác nhau; thiếu hạng mục không lưu phiếu hoàn tất; người không được phân công không nhập điểm. *(Plan dòng 18.)*
- [ ] Phiếu phản biện bị chặn nếu chưa có báo cáo cuối kỳ; vẫn nhập được nếu thiếu báo cáo giữa kỳ hoặc chưa chốt bản cuối, khi các điều kiện khác hợp lệ. *(Plan dòng 19.)*
- [ ] Trên mỗi phiếu biết rõ ai chấm, ai nhập, thời điểm và bản mẫu dùng để chấm. *(Plan dòng 20.)*
- [ ] Với mỗi Sinh viên, phiếu CTHĐ và TKHĐ có thể có điểm khác nhau, tham chiếu cùng phiên bản mẫu hội đồng và không được gộp thành một phiếu. *(Plan dòng 21.)*
- [ ] Điểm phiếu bằng tổng điểm các tiêu chí cấp cuối đã chấm, trong khoảng 0–10; thiếu tiêu chí hoặc vượt mức làm phiếu chưa hợp lệ, tiêu chí cha không cộng trùng. *(Plan dòng 22.)*
- [ ] Thư ký nhập và sửa điểm CTHĐ, TKHĐ cho tới khi Giáo vụ xác nhận kết quả; Chủ tịch không có thao tác xác nhận hay trả lại; được sửa phiếu hội đồng khi có lệch điểm theo PDR-066 (cập nhật PDR-050). *(Plan dòng 23.)*

#### Step P07-S02 — Tính điểm và cảnh báo

- [ ] Hiện thực điểm khóa luận theo hệ số cấu hình của đợt (mặc định 1 : 1 : 2 : 2), làm tròn số học lên hai chữ số theo PDR-008 và xếp loại theo PDR-065. *(Plan dòng 34.)*
- [ ] Hiện thực xét lệch theo PDR-066: so từng điểm với điểm khóa luận có hệ số, ngưỡng theo đợt; cảnh báo trước khi lưu, chặn lưu khi điểm đang nhập lệch, lưu-gắn cờ-thông báo khi điểm người khác lệch; Giáo vụ không xác nhận được khi còn lệch. *(Plan dòng 35.)*
- [ ] Tổng hợp trạng thái từng SV và đề tài khi một thành viên thiếu phiếu. *(Plan dòng 36.)*
- [ ] Chỉ tính điểm tổng khi đủ bốn giá trị mỗi SV; cùng đầu vào cho cùng kết quả ở API/UI/xuất dữ liệu. *(Plan dòng 39.)*
- [ ] Mốc lệch ngay dưới và đúng bằng ngưỡng, hệ số khác mặc định, điểm đang nhập lệch so với điểm người khác lệch, cùng các giá trị làm tròn giữa và biên xếp loại được test bằng ví dụ đã chốt. *(Plan dòng 40.)*

#### Step P07-S03 — Xác nhận, công bố và xem kết quả

- [ ] Áp dụng PDR-049 cho xác nhận/công bố **cả đề tài** khi mọi SV đủ bốn phiếu và không lệch điểm; lô báo cáo **từng đề tài**; giữ PDR-011 về Giáo vụ xử lý nhóm chưa có bản nào; áp dụng PDR-005 cho mở lại trước công bố. *(Plan dòng 51.)*
- [ ] Triển khai xác nhận/công bố từng đề tài và theo lô: chỉ xử lý đề tài đủ điều kiện, báo lý do từng đề tài bị bỏ qua; khóa sửa điểm cả nhóm khi đã xác nhận, cho Giáo vụ mở lại trước công bố với lý do/lịch sử, xác nhận lại rồi mới công bố. *(Plan dòng 52.)*
- [ ] Cập nhật trạng thái `Đã cho điểm`/`Đã hoàn tất` đúng quy tắc; chỉ SV liên quan thấy điểm sau công bố. *(Plan dòng 53.)*
- [ ] Không thể công bố đề tài chưa xác nhận hoặc trường hợp bản cuối không đủ điều kiện; lô hỗn hợp xử lý đề tài hợp lệ và trả báo cáo từng đề tài bị bỏ qua với lý do rõ. *(Plan dòng 56.)*
- [ ] Một SV thiếu phiếu chặn xác nhận/công bố **toàn bộ đề tài**; sau khi cả đề tài công bố, mỗi SV chỉ xem điểm của mình; Giáo vụ thấy lý do bị chặn. *(Plan dòng 57.)*
- [ ] Mở lại trước công bố ghi lý do và không xóa dấu vết điểm/xác nhận cũ; mở lại sau công bố bị từ chối. *(Plan dòng 58.)*
- [ ] Nhóm được Giáo vụ kết thúc `Không đủ điều kiện công bố` vì không nộp bản nào sau hạn bổ sung không xuất hiện như điểm không đạt, kết quả đã công bố hoặc đề tài `Đã hoàn tất`; lý do quyết định tra cứu được theo quyền. *(Plan dòng 59.)*

#### Checkpoint CP07 — Kết quả đúng và có thể giải thích

- [ ] Một đề tài 1 SV và một đề tài 2 SV đi hết luồng chấm → xác nhận → công bố. *(Plan dòng 67.)*
- [ ] Công thức, cảnh báo, quyền xem/sửa và lịch sử có test với dữ liệu thực tế. *(Plan dòng 68.)*
- [ ] R01–R04/R09 đã chốt; không còn hai điều kiện công bố khác nhau giữa tài liệu và hệ thống. *(Plan dòng 69.)*

### Phase 08 — Thông báo, báo cáo và hoàn thiện luồng xuyên suốt

[phase-08-thong-bao-bao-cao-va-hoan-thien.md](phase-08-thong-bao-bao-cao-va-hoan-thien.md) — 0/20 đã tick; 20 còn mở.


#### Step P08-S01 — Thông báo và lịch sử nghiệp vụ

- [ ] Chốt ai gửi/nhận và phạm vi nhóm/đợt; áp dụng PDR-038 cho thao tác ẩn thông báo đã gửi, tách bảng thông báo và trạng thái đọc của từng người nhận. *(Plan dòng 12.)*
- [ ] Triển khai thông báo thủ công và sự kiện nghiệp vụ quan trọng, gồm sửa mốc đợt (PDR-067/R49); đảm bảo gửi/lưu không tạo bản trùng khi thao tác lặp. *(Plan dòng 13.)*
- [ ] Cung cấp chuông, danh sách, đánh dấu đã đọc; lịch sử đề tài lọc theo nhóm, bài nộp, phân công, điểm. *(Plan dòng 14.)*
- [ ] SV chỉ thấy thông báo đúng đợt/nhóm; GV chỉ gửi cho nhóm mình hướng dẫn; Giáo vụ gửi đúng phạm vi đã chọn. *(Plan dòng 17.)*
- [ ] Ẩn thông báo đã gửi làm mục đó biến mất khỏi “Tôi đã gửi” của chính người gửi, nhưng người nhận vẫn xem được từ các nơi được phép, trạng thái đã đọc và lịch sử gửi không đổi; người khác không ẩn hộ được. *(Plan dòng 18.)*
- [ ] Mốc đăng ký, duyệt, phân công, đổi điểm, xác nhận và công bố có lịch sử đọc được với người/thời điểm/nội dung. *(Plan dòng 19.)*

#### Step P08-S02 — Thống kê và xuất dữ liệu

- [ ] Xác định mẫu xuất danh sách đề tài/bảng điểm, cột, phạm vi quyền và thời điểm dữ liệu; không suy từ file canvas. *(Plan dòng 30.)*
- [ ] Triển khai thống kê trạng thái đề tài, 6 chặng, tải GV, phân bố điểm từ dữ liệu bền vững. *(Plan dòng 31.)*
- [ ] Xuất file an toàn (giá trị văn bản không được thực thi như công thức), giữ nhất quán với lọc/đợt và quyền công bố. *(Plan dòng 32.)*
- [ ] Số liệu tổng khớp danh sách chi tiết; đợt rỗng/đầu đợt hiển thị rõ; bảng điểm xuất khớp kết quả đã xác nhận/công bố theo quyền. *(Plan dòng 35.)*
- [ ] Người không có quyền không tải được file qua API trực tiếp; dữ liệu CSV/Excel có nội dung bắt đầu `=`, `+`, `-`, `@` không chạy thành công thức. *(Plan dòng 36.)*

#### Step P08-S03 — Kiểm thử xuyên suốt và chuẩn bị vận hành

- [ ] Chạy kịch bản một đợt từ tạo tài khoản đến công bố cho nhóm 1/2 SV và các ngoại lệ đã chốt; kiểm tra vai trò trực tiếp ở backend. *(Plan dòng 54.)*
- [ ] Kiểm tra dữ liệu và quyền qua luồng UI→API→DB trên môi trường test; xác nhận bài nộp, điểm và lịch sử còn đúng sau khởi động lại ứng dụng. *(Plan dòng 55.)*
- [ ] Kiểm tra CI, build, migration SQL, cấu hình email/storage/DB, secret và hướng dẫn vận hành; loại kho demo khỏi các luồng đã nghiệm thu. *(Plan dòng 56.)*
- [ ] Rà lại `docs/CONTENT.md`, `OPEN_QUESTIONS.md`, quyết định và màn hình để không còn khác hệ thống đã giao. *(Plan dòng 57.)*
- [ ] Một đợt có thể theo dõi từ ghi danh đến công bố mà bảng tính không là nguồn dữ liệu chính; lịch sử giải thích được các thay đổi trọng yếu. *(Plan dòng 60.)*
- [ ] Tất cả tiêu chí chức năng đã chốt có bằng chứng kiểm thử; tài liệu vận hành nêu đúng môi trường, cấu hình cần thiết và giới hạn còn lại. *(Plan dòng 61.)*

#### Checkpoint CP08 — Hoàn thiện sản phẩm mục tiêu

- [ ] Ba vai trò thực hiện được phần việc của mình trong một đợt trọn vẹn. *(Plan dòng 69.)*
- [ ] Không còn màn nghiệp vụ nghiệm thu chỉ dùng dữ liệu giả, stub hoặc trạng thái “Đang xây dựng”. *(Plan dòng 70.)*
- [ ] Các câu hỏi mở ảnh hưởng sản phẩm đã có quyết định và test; giới hạn còn lại được ghi rõ, không trình bày như đã hoàn thành. *(Plan dòng 71.)*

