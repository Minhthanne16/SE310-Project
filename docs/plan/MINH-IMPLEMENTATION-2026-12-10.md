# Theo dõi triển khai Minh.md — 10/12/2026

## Đối chiếu PR #69 với main ngày 13/12/2026

Nhánh đã chứa main tại `31268f4`. Backend build Release đạt sau khi bổ sung `BarrierRoundRepository.GetMilestoneAsync` theo interface mới; **742/742 test pass, 0 skip** trên PostgreSQL 17 cô lập. Restore NuGet đầy đủ trên máy này bị chặn kết nối; CI sẽ xác minh restore trên GitHub. Frontend CI trước bản sửa đã pass; diff hiện tại chỉ sửa test C#. Phase 00–08 hiện **135/222, còn 87** (15/24, 15/42, 9/25, 12/22, 14/23, 18/20, 20/21, 21/25, 11/20); backlog G0–G8 hiện **50/81, còn 31**, bốn ô phê duyệt vẫn mở. Không tick thêm vì sửa test không hoàn tất tiêu chí nghiệp vụ.

## Ảnh chụp trước khi merge main ngày 13/12/2026

HEAD `ffe5b99c6f6f13c494293bdae27aba901bc38c19`, working tree có thay đổi chưa commit. Full backend `dotnet test Backend.sln --no-restore --configuration Release` trên PostgreSQL 17 cô lập: **686/686 pass, 0 skip**. Frontend: **727/727 test** (`--maxWorkers=4`), `typecheck`, `lint`, `format:check` và `build` **30/30 route** đều pass. Build cần xóa cache `.next` sinh ra từ dev và quyền tải Google Fonts. `git diff --check` pass. Phase 00–08 đếm hiện hành **121/222, còn 101** (15/24, 15/42, 9/25, 12/22, 14/23, 10/20, 14/21, 21/25, 11/20). MVP G0–G8 **41/82, còn 41**; 4 ô phê duyệt riêng đều mở. Con số 44/81 trong ảnh chụp 12/12 đếm sai G8, đã hiệu chỉnh trong MVP plan.

Acceptance HTTP trên backend thật + PostgreSQL/MinIO/Mailpit cô lập: `node tests/acceptance/profile-reset.mjs` **6/6 nhóm pass**. Đã kiểm tra profile lưu, trường cấm bị bỏ qua, ảnh PNG dưới/đúng 2 MiB, ảnh giả/quá ngưỡng, quyền đọc ảnh, upload/upload và upload/delete đồng thời, email quên mật khẩu trung tính/cooldown, token 30 phút dùng một lần, thu hồi phiên cũ sau reset. Lượt 12/12 đã kiểm browser ba vai trò đăng nhập/reload và Giáo vụ tạo Nháp→auto9→lưu→reload/Gantt; các luồng UI nhập Excel, dashboard ba vai trò theo đợt, xóa/copy/mở/kết thúc đợt chưa có nghiệm thu đầy đủ.

Sửa A12: preview import phát hiện cùng GV qua mã/email và báo lỗi theo dòng; cập nhật vai trò đơn/hàng loạt ghi audit theo target với cờ trước/sau. `RoundLecturerRoleTests` **7/7 pass**. Frontend `LecturerRoleImportDialog.test.tsx` đọc `.xlsx` thực qua parser, xác nhận preview và import cùng dữ liệu; ô chọn file chỉ nhận `.xlsx` theo parser. Trong full suite phát hiện ca gửi lại đề xuất vào nhóm cũ bị EF gắn GV hiện hữu thành `Added` (trùng `PK_Users`); đã sửa tại `GroupRepository.CreateProposalAsync`, ca riêng và full suite đều pass. Giữ AC A12 mở vì còn browser Excel/API thật và dashboard đủ ba vai trò.

Quyết định audit `Created` đã được xác nhận và triển khai theo PDR-082: bỏ qua khi tài khoản là target, chặn các audit khác liên quan tài khoản; người thực hiện audit `Created` vẫn có hoạt động quản trị. Quyết định mới 13/12 về MT13: HD/PB/HĐ tham gia đợt đều xem tab Sinh viên và danh sách trạng thái nhóm; đã đổi handler/UI, test backend HTTP + frontend targeted đạt, ghi [PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md). A11 còn chờ chốt OQ-033(a)/MT05 về độ dài và quan hệ mốc 8/9, MT06 về trần nhóm, OQ-033(e/f) về mặc định và thay đổi sau mở. Không tick checkpoint hay AC gộp khi chưa đủ điều kiện. Nội dung 12/12 bên dưới là ảnh chụp lịch sử, các trạng thái “đang sửa/chờ test” trong đó đã được thay thế bởi kết quả trên.

## Đối chiếu hiện hành 12/12/2026 — A01–A03/A11/A12

Nguồn: đọc `D:/Downloads/Minh.md`, đối chiếu [plan gốc trong repo](hoan-thien-sau-qa-2026-12-09/01-nen-tang-va-dot.md), OQ/PDR, checklist và mã hai phía. HEAD `ffe5b99c6f6f13c494293bdae27aba901bc38c19`; working tree **đã bẩn khi nhận việc**, có sửa auth, rounds, mapping EF, users, frontend và test của các agent khác. Không pull/đổi branch, sửa code, DB hoặc commit trong lượt tài liệu này. So với QA `da441f6`: 5 commit, 35 file, +2734/-1746; PR #66/PDR-081 đã vào HEAD, trang `/` công khai và tra cứu đề tài hoàn tất thay yêu cầu redirect cũ của PDR-080, không khôi phục Products.

**Bằng chứng runtime do phiên chính cung cấp ngày 12/12:** full suite ban đầu trên PostgreSQL container cô lập **641/641 pass, 0 skip**. Các agent đang thêm test, **lượt chạy cuối còn chờ**; lượt tài liệu này không tự chạy test/backend/frontend/browser. Docker đã lên; backend đang được khởi động ở `55290`, MinIO `59000`, Mailpit `58025`, frontend `53000` theo cập nhật phiên chính. Chờ nghiệm thu trên stack đang dựng, không kết luận bị chặn hạ tầng từ audit cũ. Các số test/build trong phần lịch sử bên dưới không thay kết quả cuối của candidate mới.

| Task / AC gốc | Kết luận hiện hành và phần phải bàn giao tiếp |
| --- | --- |
| A01 / AC1 baseline | Đã xác minh HEAD/diff và ranh giới local; không nhận là working tree sạch. Phần kiểm kê của lượt này hoàn tất. |
| A01 / AC2 checklist | Phase 121/222 so với QA 108/196 do Phase00 +6 ô, Phase01 +20 ô (tổng +26); +13 tick không phải +13 chức năng nghiệm thu. Mở lại hai ô MVP G3.4/QA-09 và G8.5/QA-03 theo code còn gap. Hiện **44/81**, còn 37; QA sau hiệu chỉnh 43/81 khác thêm một tick đặc tả G0.1 (T41–T49 tại HEAD). Không lấy kết quả QA ở checkout khác ghi đè lịch sử. |
| A01 / AC3 finding-owner | Đủ ánh xạ 16 QA ở bảng dưới; trạng thái ngoài phạm vi đọc code vẫn “chưa xác minh lại”. Chưa đóng toàn A01 vì chưa đối chiếu lại mọi R/AC thực thi của chín phase. |
| A02 / AC1–3 quyết định | PDR-082 ghi nhận bốn quyết định ngày 11/12 (hệ số 0..100, throttle, copy grading/maxGroupSize, xóa tài khoản trắng/thu hồi phiên). Chỉ áp đúng phạm vi; không đóng cả OQ-025/033. Danh sách chờ và owner bên dưới; không sửa dữ liệu/phiếu cũ. OQ-007/PDR-046 tiếp tục sau MVP. |
| A03 / AC1–3 tài liệu/contract | Một phần: đã nối bằng chứng A11/A12, checklist, OQ và các task phụ thuộc. Còn đồng bộ nguồn `SCOPE` (nhóm 1–2), `WORKFLOWS` §1.7/PDR-034 (copy chưa dẫn PDR-082), REPORT_SPEC, ma trận đầy đủ PDR-076–082 và bảng lỗi/paging/time/migration toàn sản phẩm. Hình Sitemap cũ còn menu/quyền trước PDR-079; đã mở kiểm tra, không dùng làm nguồn quyền mới. Chưa đủ AC để đóng A03. |
| A11 / AC1 vòng đời/copy/xóa | `RoundMapping.NewRound` lấy grading/maxGroupSize từ nguồn trước defaults, tạo Nháp/9 mốc không ngày/người/mẫu/dữ liệu nghiệp vụ. Có `RoundWorkflowTests.CopyKeepsAudienceAndLateTogglesButNoDatesOrPeople`, nhưng ca này chưa assert đầy đủ source grading khác defaults. `DeleteRoundHandler` chỉ kiểm Nháp; `RoundRepository.DeleteAsync` chỉ Remove/Save; mapping gán mẫu có `RoundId` string không FK tới đợt: R30 còn tại thời điểm đọc. **McClintock đang sửa R30**, cần review diff + regression PostgreSQL trước đóng. Quyền Nháp, mở ba mốc, thiếu người/cảnh báo, kết thúc theo trạng thái cuối có code và test nguồn; chưa nghiệm thu lại ba role/reload. |
| A11 / AC2 mốc/Gantt/thông báo | `RoundConfigTab` nút “Dùng ngày gợi ý” chỉ `patch(startDate)`; `suggestStart` trả start của mốc trước, không dịch cả khoảng giữ độ dài: R19 còn tại thời điểm đọc. **McClintock đang sửa**; chờ regression nhiều mốc/mốc 8/9 và browser lưu→reload→Gantt. Không còn kết luận R49 “chưa có”: `UpdateRoundMilestonesHandler`/`RoundMapping.MilestoneNotifications` so before/after, báo theo audience khi Running; nguồn test `NoticeWorkflowTests.ChangingAMilestoneOfARunningRoundNotifiesItsAudienceOnce`, `ChangingOnlyTheLateDeadlineNotifiesTheNewLateDate`. Cần kiểm thực tế đúng một lần khi đổi ngày/hạn trễ, không đổi thì không báo; test nguồn không phải lượt chạy mới. |
| A11 / AC3 mặc định | `StageProgramGradingDefaultsAsync` chỉ ghi trường điểm; `StageProgramGroupSizeAsync` chỉ ghi size; tạo mới đọc defaults, đợt đã có không tham chiếu sống. `ReminderWorkflowTests.GroupSizeDefaultIsSavedOnlyWhenAskedAndGradingDefaultKeepsIt` là bằng chứng test đã tồn tại cho R42, không gọi đây là bug còn nguyên. A09/A10 do agent khác bổ sung test; chờ lượt cuối. Trần size 10 trong `UpdateRoundValidator` còn cần quyết định MT06; PDR-082 chỉ chốt copy, không chốt trần. |
| A12 / AC1 thêm/gỡ/concurrency | `OpenAsync`, `AddParticipantsAsync`, `RemoveParticipantAsync` dùng transaction/khóa participation và recheck; `GetRemovalBlockersAsync` xét dữ liệu nhóm/đề tài/đăng ký/bài nộp/yêu cầu/lịch sử, không tự khóa chỉ vì notification. Có `RoundWorkflowTests.LinkedParticipantsCannotBeRemovedButNotificationAloneDoesNotBlock`, `AuditRecordsActorOnlyForSuccessfulChanges` và nguồn PostgreSQL `RegistrationConcurrencyTests`. Giữ các tick hẹp đã có, không suy ra A12 đủ AC từ suite tổng. |
| A12 / AC2 phân vai/import/audit | Handler kiểm ít nhất một role, thêm thường mặc định HD; preview chỉ lookup GV có sẵn và không ghi; import giữ GV không có trong file. **Còn gap:** `PreviewLecturerRolesHandler` không phát hiện hai dòng cùng user (kể cả mã + email), valid còn trùng; `SaveLecturerRolesBatchAsync` dùng `ToDictionary` cho updates hoặc thêm trùng unique index. `UpdateLecturerRolesAsync` audit có actor/target nhưng `Details=null`, batch chỉ một `LecturerRolesImported` không target/cờ trước-sau: R38 chưa đạt. Nguồn `RoundLecturerRoleTests.PreviewAndImportLecturerRoles_WorksCorrectly` chưa cover trùng/audit/preview không ghi bằng DB assertion. Chưa chạy request tái hiện; cần fix + regression, không chỉ browser import. |
| A12 / AC3 quyền/dashboard | `RoundsController.ViewerId` và `RoundMapping.CanView` lọc membership/non-Draft; FE `roundApiService` đi `/api/rounds`, các trang role có API thật. Còn nghiệm thu HTTP sai role/xuyên đợt, sau gỡ, refresh ba role và số dashboard; `RoundStudentBoard` chỉ cho HD theo giả định G2, MT13 cần duyệt role×tab. Lỗi chọn PB/HĐ do C01/C02, không đóng theo A12. |

### Quyết định còn chờ và ca nghiệm thu tiếp theo

**Quyết định bổ sung người dùng xác nhận 12/12:** **bỏ qua riêng audit `Created`**, nhưng **mọi audit liên quan khác**, dù tài khoản là target hay actor, vẫn chặn xóa tài khoản trắng; các tham chiếu nghiệp vụ vẫn chặn. Câu hỏi này đã được trả lời, không còn blocker quyết định A02/A06. Darwin sở hữu triển khai, regression và cập nhật PDR-082 §4; lượt tài liệu này không sửa PDR đang do Darwin phụ trách hoặc tự coi implementation đã xong. Lịch sử trước xác nhận: đã chờ làm rõ cách hiểu “bất kỳ audit” của PDR-082; đề xuất bỏ qua Created chỉ có hiệu lực sau xác nhận này, không áp dụng cho audit loại khác.

### Evidence targeted do các agent bàn giao sau suite 641 — chưa là full rerun

Theo cập nhật trực tiếp phiên chính ngày 12/12; agent tài liệu chỉ đối chiếu nguồn, không tự chạy các lệnh này. Các tập targeted có thể chồng lấn suite ban đầu và nhau, **không cộng** 67/5/100 vào 641 để suy ra tổng candidate. Chưa nhận log/lệnh đầy đủ hoặc số skip/fail riêng ngoài mô tả “pass”; lượt suite cuối vẫn chờ.

| Phạm vi / owner | Kết quả được bàn giao và bằng chứng nguồn | Giới hạn nghiệm thu |
| --- | --- | --- |
| A09 / agent cấu hình điểm | Sửa decimal cực lớn làm tổng hệ số overflow→500: guard chỉ cộng khi từng hệ số hợp lệ, đầu vào sai trả **400**; nhóm targeted **67 pass**. Nguồn `UpdateRoundGradingValidator` trong `RoundRequests.cs` và `RoundApiTests`/`RoundGradingAndConfigTests`. | Đạt bằng chứng sửa biên overflow trong nhóm targeted; không tự đóng toàn AC công thức/UI/export hoặc CP02. |
| A10 / agent concurrency | Nhóm PostgreSQL **5 pass**, gồm deterministic save **trước mở** cùng defaults và save đọc Nháp **sau mở** bị chặn. Nguồn `RoundConfigConcurrencyTests`, thêm `GradingConfigCommittedBeforeOpenIsPreservedWithProgramDefaults` và `MaxGroupSizeCommittedBeforeOpenIsPreservedWithProgramDefaults`. | Gỡ thiếu evidence cho thứ tự config-before-open; vẫn chờ full rerun và AC/decision khác của A11/A12. |
| A05/A07 / agent auth | Atomic login có **6 test mới**, redaction có **4 ca**, nhóm auth **100 pass** theo bàn giao. Nguồn `LoginThrottleTests`, `AuthWorkflowTests`, `PasswordResetTests.SmtpFailureLogsNoResetTokenBodyOrNestedException` và ca OTP redaction. | Không suy ra toàn email/browser/import đã nghiệm thu; `Kant` đang thực hiện browser user import, chưa có kết quả để tick. Phase01 do agent A06 sở hữu. |
| A12 / Gibbs | Đang sửa duplicate alias (mã/email cùng user) và audit theo target với cờ trước/sau. | Chưa có bàn giao test/fix hoàn tất; các gap A12 AC2 phía trên là trước fix, giữ AC mở đến khi review bằng chứng. |

| Câu hỏi chính xác / nguồn | Người quyết định; task / AC bị ảnh hưởng | Trạng thái và việc tiếp theo |
| --- | --- | --- |
| OQ-033(a), MT05: độ dài chín mốc; ngoại lệ thứ tự mốc 8/9 so với PDR-067 §2 | PO/BA; A11 AC2, B09/C05/C06, P00-S04/P02-S02 | Độ dài 2/4 tuần vẫn tạm. Giữ yêu cầu đã chốt dời cả khoảng/giữ độ dài; test nhận gợi ý hoặc tự sửa, mốc trống, save/reload Gantt. Không cần quyết định mới để sửa R19. |
| MT06/R44: trần `maxGroupSize=10` hay chỉ nguyên ≥1 của PDR-069 | PO + FE/BE; A11 AC3, B03/C07/D04 | PDR-082 không chốt trần. Cần nguồn phê duyệt/biên kỹ thuật trước nghiệm thu max+1 và miền lớn; ca nhóm 1/2/3 vẫn làm được. |
| OQ-033(e/f), MT04: quyền sửa/lưu defaults; ảnh hưởng vai trò GV sau mở lên người đã ghi danh | PO + Tech lead; A11 AC3/A12 AC2–3 | PDR-082 đã chốt copy grading/size theo nguồn, không mở lại phần đó. Còn quyền defaults, vai trò sau mở; so nguồn và defaults khác nhau, giữ assignments/điểm cũ. |
| MT13, OQ-041(f/g/i): role×tab GV (đặc biệt PB/HĐ-only so với HD-only `/students/status`), trạng thái cho gửi và redirect | PO + FE/BE; A12 AC3, D05/D07/D10 | G2/P7 hiện là phương án mặc định, chưa phê duyệt. Cần positive/negative HTTP và link trực tiếp/reload từng role; không tự mở rộng quyền. |
| OQ-034(a/b/c), MT01–03: CT sửa khi không lệch? Ai xem nhận xét/điểm thành phần? Thang mẫu 10/legacy tới 100? | PO/BA; C03/C04/C07/C09/D07/D09 | Chờ từng nhánh; bảo toàn phiếu/raw score đã lưu, test legacy upgrade và quyền từng field. Không tự chuẩn hóa dữ liệu. |
| OQ-033(c), MT07: kênh email giữ chỗ, TTL/link một lần, nhắc/resend/link cũ | PO; D06/B07/B08 | Xác nhận trong app không đóng AC email; chờ quyết định + Mailpit/HTTP/token tests. |
| OQ-039(a/b/c), OQ-040(a–g), OQ-041(a–g/i), OQ-042(a–e) | PO/BA; D01/D03/D04/D05, C09/C10 | Còn người nhận/nội dung nhắc, feed/seen/cảnh báo, export names/options/file failure, tập trạng thái “xác nhận hết”, count=0/truncation/snapshot. OQ-041(h) và phần gộp xuất của (e) đã chốt, không hỏi lại; thông báo sửa mốc đã có. |
| OQ-020/025(g–j/l), OQ-035, MT15–17 | PO/BA/FE; A03/A06/A07/D10/D12 | Chỉ còn ý chưa được PDR thay thế; PDR-082 xử lý định nghĩa tài khoản trắng và thu hồi phiên, không đóng toàn OQ-025. Còn đối chiếu BCrypt, reset từng role, báo cáo, active/loading/skeleton. OQ-007 tải 100 người/SLA/RPO/RTO vẫn hậu MVP. |

**Chủ sở hữu / truy vết 16 QA:** QA-01→C01; 02→C02; 03→D02a (code vẫn thiếu filter); 04/05/07→B07a/b/c; 06→D02b; 08→A02/C03 (quyết định legacy); 09→B04 (code chưa recheck sức chứa dưới khóa); 10→B05; 11→A09; 12→A10; 13/14→B06a/b; 15→D03; 16→D01a. Ngoài QA-03/09 và các đoạn A11/A12 đã đọc, không kết luận các finding đã hết trên candidate này. A05/A09/A10 và test do agent khác xử lý, A06 sở hữu phase01; A04/hạ tầng do phiên chính, A08/avatar races do Sartre. Chờ bàn giao diff/test hiện hành của họ trước khi sửa trạng thái tổng.

**Đếm hiện hành sau đối chiếu:** Phase00 15/24 (9 mở), 01 15/42 (27), 02 9/25 (16), 03 12/22 (10), 04 14/23 (9), 05 10/20 (10), 06 14/21 (7), 07 21/25 (4), 08 11/20 (9): **121/222, 101 mở**. Không tick/bỏ tick phase hoặc CP; CP00 1/3, CP02 0/3. MVP **44/81, 37 mở**: G0 2/6, G1 3/9, G2 4/10, G3 4/10, G4 2/6, G5 1/4, G6 1/4, G7 6/6, G8 21/26; tính cả bốn ô phê duyệt là **44/85, 41 mở**. Đây là số checkbox, không là tỷ lệ nghiệm thu runtime.

### A01 — Diff chính xác 26 checkbox bổ sung so với QA

Đã đối chiếu `git diff da441f6 HEAD -- docs/plan/phase-00-chot-nghiep-vu.md docs/plan/phase-01-tai-khoan-va-nen-dung-chung.md`. Phase02–08 không đổi số ô/tick so bảng QA. Không sửa phase01 (agent A06 sở hữu); danh sách dưới mô tả **các ô có sẵn trong HEAD**, không tạo checkbox mới hay tự nghiệm thu lại test cũ.

| Vị trí / loại ô mới tại HEAD | Các tiêu chí bổ sung, theo thứ tự trong file | Tick/mở mới |
| --- | --- | ---: |
| P00-S04 / 5 công việc + 1 AC | (1) Sửa T24–T28/ma trận quyền; (2) thêm ca T41–T47 cho PDR-065–071; (3) truy vết OQ/PDR và sửa T38/T48–T49; (4) PO chốt CT/nhận xét/legacy/mốc8/nhóm10/copy; (5) đồng bộ DESIGN/WORKFLOWS/REPORT_SPEC; (6) AC ma trận/nguồn/OQ/phê duyệt | 3/3 |
| P01-S01 / 3 AC độc lập | (1) HTTP cookie/401/quyền/chờ kích hoạt; (2) handler OTP/cooldown/PDR-055; (3) HTTP CSV preview/commit/quyền/file | 3/0 |
| P01-S01 / 4 gap | (1) PDR-055/password + xlsx→CSV/2MB/2000 dòng; (2) R32 HTTP race thu hồi phiên; (3) R11 rate-limit; (4) PostgreSQL HTTP import/import và import/create | 0/4 |
| P01-S02 / 4 AC độc lập | (1) PostgreSQL xóa có/không tham gia đợt; (2) HTTP reset trung tính/link một lần/thu hồi; (3) R28 hết hạn trong lúc chờ lock; (4) T01 repository giới hạn đồng thời email/nguồn | 4/0 |
| P01-S02 / 3 gap | (1) T01 HTTP đồng thời + số thư; (2) R37/R40 SMTP lỗi/log redaction; (3) OQ-025(j)/R10 tham chiếu/reset/audit/quyền | 0/3 |
| P01-S03 / 3 AC độc lập | (1) HTTP profile ba role/trường cấm; (2) HTTP avatar biên dung lượng/giả ảnh/quyền với storage giả; (3) đổi password/thu hồi token | 3/0 |
| P01-S03 / 3 gap | (1) R21 avatar race/compensation; (2) MinIO/UI thật/keyboard/toast; (3) PDR-073–075/edit mode/OQ-035 | 0/3 |
| **Tổng bổ sung** | **Phase00 +6; Phase01 +20; không thêm ô CP** | **13 tick / 13 mở = 26 ô** |

Suy ra chính xác: Phase00 **12/18 → 15/24** (+3 tick, +3 mở); Phase01 **5/22 → 15/42** (+10 tick, +10 mở); tổng **108/196 → 121/222**, số mở **88 → 101**. Đây là tách đặc tả/test độc lập và bổ sung gaps, không là nghiệm thu 13 tính năng mới.

**Hòa giải MVP theo finding:** QA trước hiệu chỉnh 45/81 (G0 1/6), sau bỏ tick QA-09/03 là 43/81; HEAD trước lượt này 46/81 vì +1 tick đặc tả G0.1 và chưa mang hai lần bỏ tick từ checkout QA về. Lượt này mở lại đúng hai ô: **G3.4 ô “GV nhập mã…” → B04/QA-09**, planner đọc sức chứa trước transaction và SaveReservationChanges không recheck dưới khóa; **G8.5 ô “Cần xử lý thêm ba loại…” → D02a/QA-03**, ReservationExpiring chỉ link tab SV, không có filter. Vì thế **46−2=44**, và **43+1=44**. Cả hai **chưa giải quyết**, không tick lại theo tổng suite xanh; cần regression đúng từng finding. Nội dung triển khai cũ trong ô được giữ để truy vết phần có sẵn.

### Browser do phiên chính bàn giao — phạm vi hẹp, còn tiếp tục

Theo cập nhật trực tiếp phiên chính ngày 12/12: ba vai trò đăng nhập qua UI `/login` tới `/sv`, `/gv`, `/giao-vu`, reload và `GET /api/auth/me` **200** đều đạt. Giáo vụ tạo Nháp qua UI tên `Nghiem thu Minh1212`, id `9d030151-c61f-4f68-bf0b-ba8587c4fbd6`; bản ghi còn sau điều hướng. Artifact hiện ở `.playwright-cli/` tạm, phiên chính sẽ giữ script. Đây là evidence do phiên chính chạy, không do agent tài liệu chạy; chưa có đường dẫn script ổn định hoặc nghiệm thu toàn bộ vòng đời/copy/xóa/Gantt/phân vai/dashboard/ngoại lệ nên chưa tick AC gộp hoặc CP02. Các browser tiếp theo và lượt suite cuối còn chờ, không đánh đồng smoke login/tạo Nháp với E2E trọn đợt.

**Bổ sung browser cùng ngày:** Giáo vụ nhập ngày bắt đầu **14/12/2026**, UI tự điền chín mốc, Lưu có toast thành công; sau reload và xử lý beforeunload, assertion ô ngày đầu vẫn `14/12/2026` đạt, chuyển `tab=tien-do` và không còn trạng thái Gantt rỗng. Luồng **tạo→auto9→lưu→reload** có bằng chứng phiên chính. Chưa bao gồm nhận gợi ý khi xung đột/giữ độ dài, copy/xóa, mở/kết thúc, import và dashboard đủ ba role; không đóng toàn A11/A12 hoặc CP02.

### Diff A11 đến sau lượt đọc ban đầu — chưa có kết quả chạy cuối

Đọc lại working diff ngày 12/12 sau khi McClintock sửa: `RoundRepository.DeleteAsync` đã lấy assignments theo RoundId, remove liên kết hiện hành và đặt EndedAt cho history còn mở không `IsLegacyUncertain` trước cùng SaveChanges; `RoundConfigTab` đã patch cả start/end bằng `addDays`/`daysBetween` để giữ độ dài khoảng hợp lệ. Vì vậy các dòng R30/R19 “còn” trong bảng AC phía trên mô tả **trước bản sửa này**, không khẳng định bản sửa vẫn thiếu cleanup/giữ độ dài. Trạng thái mới: **đã có fix local, chờ bàn giao regression và lượt chạy cuối**, không tự tick theo diff. `suggestStart`/độ dài mặc định và ngoại lệ mốc8/9 vẫn cần đối chiếu quyết định OQ-033(a)/MT05; các OQ khác/A12 gaps giữ mở. Agent tài liệu không sửa hoặc chạy code của McClintock.

## Ảnh chụp lịch sử 10–11/12 — giữ nguyên để truy vết

Các nhận định hoàn tất và số test/build dưới đây là ghi nhận có sẵn trước lượt đối chiếu 12/12; trạng thái hiện hành ở trên thay cho kết luận A01–A03/A11/A12 bên dưới. Không lấy “chỉ còn browser” trong ảnh chụp này để bỏ qua gap code/AC đã xác nhận.

## Phạm vi và baseline

Nguồn yêu cầu: `D:/Downloads/Minh.md`, phần 1 A01–A12. Các phần B/C/D được dẫn chiếu để theo dõi phụ thuộc, không được coi là yêu cầu triển khai thêm toàn bộ ba phần.

- [x] Tạo nhánh `fix/minh-foundation-rounds-20261210` từ `ffe5b99c6f6f13c494293bdae27aba901bc38c19`; working tree sạch trước tác vụ.
- [x] Xác định diff `da441f6..ffe5b99`: 5 commit, 35 file, +2734/-1746 dòng. PR #66 đưa PDR-081/trang chủ công khai vào main; các commit sau QA không là bằng chứng các finding đã hết.
- [x] Chạy full backend trên container PostgreSQL 17 cô lập (`QLKLTN_TEST_POSTGRES` trỏ container tạm `postgres:17-alpine`, đã dọn sạch sau khi chạy): `dotnet test Backend.sln --configuration Release`, **641 pass, 0 skip, 0 fail / 641**, exit 0 (tăng +13 test mới cho A05/A09/A10, chạy đủ toàn bộ 44 ca PostgreSQL concurrency).
- [x] Chạy kiểm tra frontend: `npm run typecheck` (0 lỗi), `npm run lint` (0 warning, 0 error), `prettier --check` trên file sửa (đạt), `npm test` (**80/80 file, 706/706 pass**), `npm run build` (**30/30 route**, exit 0).

## Trạng thái A01–A12 (Cập nhật 11/12/2026)

| Task | Trạng thái | Kết quả & Việc còn thiếu |
| --- | --- | --- |
| A01 | Hoàn tất phần baseline | Đã chốt baseline/diff `da441f6..ffe5b99` và nhánh `fix/minh-foundation-rounds-20261210`. |
| A02 | Đã chốt 4 mục chặn A | Đã chốt trực tiếp 2026-12-11 và ghi tại [PDR-082](../decisions/PDR-082-chot-quyet-dinh-nen-tang-va-dot-khoa-luan.md): hệ số nguyên `0..100` tổng > 0 (A09), rate-limit login `5/15p/email` & `20/15p/IP` → `429` (A05), sao chép đợt giữ khung 9 mốc + cờ nộp trễ + cấu hình điểm + `maxGroupSize` (A11), chỉ xóa tài khoản "trắng" không có tham chiếu/audit & thu hồi phiên ngay khi vô hiệu hóa/reset (A06). Các OQ của phần B/C/D giữ nguyên ngoài phạm vi nhánh này. |
| A03 | Một phần | Đã đồng bộ PDR-082 và contract A05/A06/A09/A10/A11; còn rà soát tài liệu tổng thể cho phần B/C/D. |
| A04 | Đạt phần PostgreSQL cô lập | Docker 29.9.3 hoạt động; đã dựng container `postgres:17-alpine` cô lập chạy đủ **641/641 backend tests (0 skip, 0 fail)** kể cả 44 ca PostgreSQL concurrency, rồi dọn sạch container. Chưa dựng full stack browser + MinIO + Mailpit cho E2E 3 vai trò. |
| A05 | Đã sửa & test API/Handler | Đã triển khai `ILoginThrottle`/`InMemoryLoginThrottle` (`5/15p/email`, `20/15p/IP` → HTTP `429` trung tính kể cả email không tồn tại) trong `LoginHandler` & `AuthController`; thêm 4 test trong `LoginThrottleTests` (pass). Còn nghiệm thu browser 3 vai trò. |
| A06 | Đã siết kiểm tra tham chiếu | Đã bổ sung kiểm tra `TopicReservations`, `NotificationPosts`, `TopicHistoryEntries`, `RoundAuditEntries`, `UserAuditEntries.ActorUserId` vào `UserRepository.GetUserIdsWithDataAsync` và xác nhận `SecurityStamp` xoay khi vô hiệu hóa/reset mật khẩu. Còn nghiệm thu browser import `.xlsx`. |
| A07 | Đạt suite PostgreSQL | Toàn bộ test reset/rate-limit/R28/T01 trên PostgreSQL đều pass trong lượt 641/641. Còn nghiệm thu browser với Mailpit thật. |
| A08 | Chưa nghiệm thu storage/browser | Suite hiện có pass (641/641 BE, 706/706 FE); còn kiểm thử MinIO thật và browser 3 vai trò. |
| A09 | **Hoàn tất (BE + FE + Test)** | Đã sửa `UpdateRoundGradingValidator` (`0..100` nguyên, tổng > 0), thêm `.ValueGeneratedNever()` cho 4 cột hệ số trong `ApplicationDbContext.cs` để giữ hệ số `0` khi insert, đồng bộ `GradingConfigSection.tsx` (`min=0, max=100, step=1`, kiểm `Number.isInteger` + tổng > 0), cập nhật và bổ sung 6 ca `RoundGradingAndConfigTests` (pass 641/641 BE, 706/706 FE, build production 30/30). |
| A10 | **Hoàn tất (BE + PostgreSQL barrier tests)** | Đã thêm `IRoundRepository.SaveDraftConfigAsync` + `StageProgramGradingDefaultsAsync` dùng chung `pg_advisory_xact_lock(73100029)` và recheck `Status == Draft` trong transaction cho cả `UpdateRoundHandler` và `UpdateRoundGradingHandler`. Đã chứng minh bằng 3 ca PostgreSQL barrier/parallel trong `RoundConfigConcurrencyTests` (pass, kiểm trực tiếp DB không ghi một phần vào `ThesisRounds` hay `ProgramRoundDefaults`). |
| A11 | Đã chốt & xác minh sao chép | Đã chốt PDR-082 mục 3 và xác minh `RoundMapping.NewRound` sao chép đúng khung 9 mốc + cờ nộp trễ + cấu hình điểm + `maxGroupSize` (không mang ngày/người/dữ liệu nghiệp vụ). Còn nghiệm thu browser reload Gantt. |
| A12 | Đạt suite PostgreSQL | Các ca concurrency mở đợt/thêm SV và phân vai GV pass trong 641/641 BE và 706/706 FE. Còn nghiệm thu browser import phân vai và dashboard 3 vai trò. |

## Tiến độ và bằng chứng lịch sử

Phase 00–08 hiện ghi 121/222, còn 101: 15/24, 15/42, 9/25, 12/22, 14/23, 10/20, 14/21, 21/25, 11/20. Chênh lệch 108/196 trong QA do khác baseline/checklist, không phải 13 chức năng đã được nghiệm thu trong tác vụ này. MVP 43/81 trong QA và 46/81 trong workspace còn cần hòa giải G3.4/G8.5 theo A01. Giữ nguyên trạng thái chưa tick ở CP00–CP02 cho đến khi hoàn tất nghiệm thu browser 3 vai trò trên stack thật (PostgreSQL + MinIO + Mailpit).

Chưa tự commit/push theo quy tắc `AGENTS.md`.
