# Plan code: Trang đợt là trung tâm, luồng Giảng viên và Giáo vụ (PDR-079, 06/12)

**Người đọc:** agent/dev viết code (Gemini, Sonnet). Plan tự đủ ngữ cảnh; đọc hết mục 0 và 1 trước khi sửa file.
**Lập ngày:** 2026-12-06 trên repo local, nhánh hiện tại `phuc`. `git status` báo sửa ở 8 file `app/` (Thống kê, `ScoreWorkflowTests.cs`, `TopicApiTests.cs`) nhưng `git diff --ignore-cr-at-eol` rỗng: chỉ khác CRLF, đừng commit chúng. Thay đổi thật chưa commit nằm ở `docs/` (PDR-079 và các PDR, DESIGN, OPEN_QUESTIONS, MVP-COMPLETION-PLAN, phase-07/08 do đợt ghi tài liệu 06/12): **nhờ người dùng commit phần docs trước khi tạo nhánh**; không tự stash/ghi đè/commit hộ. `git switch -c` mang theo thay đổi chưa commit sang nhánh mới, nên mỗi commit chỉ `git add` file của gói. Nhánh làm việc đề xuất `feat/dot-gv-giao-vu` (hoặc một nhánh nhỏ mỗi gói, ví dụ `feat/dot-gv-giao-vu-p6-xuat`); CLAUDE.md ghi nhánh của Phúc là `phuc-ui`, tính năng lớn làm trên `feat/*`.
**Bắt đầu từ đâu:** đọc mục 0 → P0 → P1 và P2 (song song được) → P3 → P5 → P6a. Mỗi gói mở đầu bằng việc đọc file ở mục 2 tương ứng; số dòng `~` là xấp xỉ tại ngày lập.
**Nguồn:** [PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md), OQ-041/OQ-042 ở [OPEN_QUESTIONS](../OPEN_QUESTIONS.md), checkbox G8.5 ở [MVP-COMPLETION-PLAN](MVP-COMPLETION-PLAN.md), [DESIGN/01](../DESIGN/01-sitemap.md), [DESIGN/02](../DESIGN/02-thiet-ke-dung-chung.md), [DESIGN/03](../DESIGN/03-dac-ta-man-hinh.md), PDR-038/048/064/068/070/071/077/078. Mẫu định dạng: [giao-vu-23-11.md](giao-vu-23-11.md).

## Mục lục

0. Luật chơi và quy trình · 1. Phạm vi · 2. Hiện trạng code (có / thiếu) · 3. Thứ tự và phụ thuộc gói · 4. Các gói P0–P10 · 5. Điều kiện cần người dùng xác nhận · 6. Rủi ro, race, idempotency · 7. Hoàn tất gói

---

## 0. Luật chơi và quy trình

1. Đọc `AGENTS.md`, `docs/CONTENT.md`, `docs/OPEN_QUESTIONS.md` (OQ-041, OQ-042), `docs/DESIGN.md`, PDR-079 và PDR của gói đang làm. Thứ tự ưu tiên khi lệch nguồn: PDR mới hơn > `docs/requirements/` > `DESIGN/03` > canvas (canvas chỉ quyết định cách trình bày).
2. **Đọc canvas trước khi code giao diện** (quy tắc repo): https://claude.ai/artifact/J23aEMjV4mBv6DZ2mB8HWr, bản `1796545722-4fcc`, đọc bằng Artifact tool (`action: "read"`, `path: "project/<Tên>.dc.html"`), không WebFetch, không sửa canvas; artboard `TrangChu` (vai Giáo vụ và Giảng viên, có tweak "cuối đợt"), `GiaoVu-DotKhoaLuan`, `GV-ChiTietDot`, `GV-DeTai`, `GuiDeTaiForm`. Không mở được canvas thì dùng mô tả PDR-079 và `DESIGN/03`, ghi rõ vào PR là chưa đối chiếu canvas. Spec gốc: `/mnt/project-files/outputs/user-journey-06-12/spec.md` (chỉ có trong container, nội dung đã nằm trong PDR-079).
3. **Không đoán endpoint.** Trước khi code mỗi phía, mở controller/DTO/service tương ứng ở mục 2 và ghi lại method, URL, body, mã trạng thái. Đổi hợp đồng thì sửa cả hai phía trong cùng PR, có test (AGENTS.md "Quy tắc bắt buộc khi sửa API").
4. Response thành công `{ success, message, data, errors? }`; `apiRequest<T>` ném lỗi khi HTTP lỗi. Endpoint mới phải có `[Authorize]` hoặc `[Authorize(Roles = AppRoles.…)]`; 401/403 trả `ApiResponse`. Kết quả nghiệp vụ dùng `TopicResult`/`TopicResultStatus` (`Topics/TopicRequests.cs` ~23: Ok, Created, Invalid=400, NotFound=404, Forbidden=403, Conflict=409, Unavailable=503) như các handler hiện có. Lưu ý `TopicResult.Fail`/`ApiResponse.Fail` **không mang `data`** (chỉ `message`, `errors`).
5. CSS: không hex/rgb mới, không `style={{}}` cho màu/cỡ chữ/bo góc; dùng `var(--…)` và lớp `app-*`, `rnd-*`. Vùng bấm ≥ 40px. Toast cho kết quả thao tác, banner `role="note"` cho lý do khóa, lỗi form giữ tại chỗ (PDR-056/058). Chế độ chỉ xem trước, sửa sau (PDR-075: `useEditMode`, `ReadOnlyChip`, `EditActions`). Không khung lồng khung, chevron select không lệch, ngày `dd/mm/yyyy`.
6. Mỗi chức năng xuất hiện ở hai nơi thì dùng chung một component (khác nhau bằng prop), danh sách gọn, chi tiết mở side panel/popup (quy tắc 23/11).
7. Migration: chỉ tạo, từ `app/backend`: `dotnet tool restore` rồi `dotnet tool run dotnet-ef migrations add <Ten> --project src/Backend.Infrastructure --startup-project src/Backend.API --output-dir Data/Migrations`; đọc SQL (`migrations script`) trước khi commit. **Không** `database update`, không seed/restore trên Neon, không sửa migration đã có. Chạy API với `InitializeDatabase=true` sẽ tự `MigrateAsync` (`Program.cs` ~54): chỉ bật khi trỏ PostgreSQL local (`app/compose.yaml`). Migration mới nhất hiện có: `AddTopicReservations` (P9) sau `20261206173822_AddTopicSeenMarkers` (P8); trước đó `20261201141410_AddMilestoneReminders` (thư mục `src/Backend.Infrastructure/Data/Migrations`). Gói có migration (P8, P9a) làm **tuần tự**: nhánh sau rebase rồi tạo lại migration của mình để snapshot không xung đột.
8. Lệnh kiểm tra. Backend (từ `app/backend`): `dotnet restore Backend.sln --locked-mode`, `dotnet build -c Release` (CI build Release), `dotnet test Backend.sln --no-restore`. Test đồng thời dùng `[PostgresFact]` (mẫu `Features/Topics/RegistrationConcurrencyTests.cs`), chỉ chạy khi đặt biến `QLKLTN_TEST_POSTGRES` trỏ PostgreSQL **local**, không trỏ Neon. Frontend (từ `app/frontend`): `npm ci`, `npm run typecheck`, `npm run lint`, `npm test`, `npm run build`, `npm run format:check` (lỗi thì `npx prettier --write <file>`). Sửa giao diện thì chạy thêm các lệnh kiểm tra cuối `docs/DESIGN.md`. Thêm gói NuGet: mỗi project có `packages.lock.json` riêng (API, Application, Domain, Infrastructure, Tests); sau `dotnet add` chạy `dotnet restore Backend.sln --force-evaluate` rồi kiểm lại bằng `--locked-mode`, commit mọi lock file bị đổi.
9. File repo dùng CRLF: giữ kiểu xuống dòng của file đang sửa; không commit file chỉ đổi CRLF (`git diff --ignore-cr-at-eol`). Không push `main`, không commit lên nhánh sai, không tạo patch/bundle. Commit theo gói: `feat(backend): …`, `feat(frontend): …`, `docs: …`.
10. Gặp điều plan và docs đều không nói: dừng, hỏi người dùng, ghi vào mục 5 của file này (không tự đặt quy tắc nghiệp vụ). Các OQ còn mở có "phương án mặc định" ở mục 5: dùng được để làm tiếp nhưng ghi `// OQ-041(x): tạm` ngay tại code.
11. Cùng PR của gói: tick checkbox G8.5 tương ứng trong `MVP-COMPLETION-PLAN.md` (chỉ tick khi đủ bằng chứng test, theo AGENTS.md), thêm ghi chú "Đã triển khai (ngày, nhánh)" cuối PDR liên quan, cập nhật `DESIGN/01`, `DESIGN/03` nếu route/màn hình đổi.

---

## 1. Phạm vi (PDR-079)

**Trong phạm vi**
- Giáo vụ: một trang duy nhất cho mỗi đợt `/giao-vu/dot/{id}` (bỏ `/giao-vu?dot=`); Trang chủ là lối vào gồm Cần xử lý (thêm nộp trễ, lệch điểm, giữ chỗ sắp hết hạn; nút nhắc ngay trên dòng), Mới cập nhật (~10 dòng), thẻ đợt có số thật; tab Thông báo trong trang đợt (gửi toàn đợt, ẩn phía người gửi PDR-038); nút "Xuất hồ sơ đợt" (popup chọn mục, xlsx 4 sheet, zip PDF bản cuối, khóa điểm/PDF tới khi xác nhận hết, 409); gộp và bỏ các nút xuất cũ; bỏ 4 mục sidebar (Giảng viên phản biện, Hội đồng bảo vệ, Kết quả, Gửi thông báo) cùng route.
- Giảng viên: `/gv/dot/{id}` năm tab; `/gv/dang-huong-dan` (gom mọi đợt, chặng nộp có màu, huy hiệu Mới, số yêu cầu chỉnh sửa mở, side panel); form gửi đề tài có ô chọn Sinh viên và giữ chỗ (PDR-068 mục 2–5); sidebar còn Trang chủ, Đề tài đang hướng dẫn, Đề xuất từ SV, Phản biện, Hội đồng; giữ nguyên luồng RevisionRequest.
- Định dạng: dấu chấm thập phân cho điểm/số ở FE, BE, Excel; ngày `dd/mm/yyyy`.

**Ngoài phạm vi**
Giáo vụ gửi thông báo cho cá nhân/nhóm nhỏ; Sinh viên tự tick hoàn thành yêu cầu chỉnh sửa; dòng thời gian mọi sự kiện; thống kê đầy đủ ở Trang chủ; phía Sinh viên (vòng sau, trừ phần xác nhận giữ chỗ tối thiểu ở P9b); đưa đề cương, báo cáo giữa kỳ vào zip; thay đổi luồng chấm điểm, hội đồng, phản biện (chỉ đổi chỗ đặt giao diện).

---

## 2. Hiện trạng code liên quan

Đường dẫn gốc: `app/backend/src/…` (BE) và `app/frontend/…` (FE).

| Hạng mục | Có | Thiếu / cần đổi |
| --- | --- | --- |
| Route Giáo vụ | `app/(protected)/giao-vu/`: `page.tsx` (→ `RoundHomePage`), `dot/page.tsx`, `dot/[id]/page.tsx` (→ `RoundDetailPage`), `phan-bien/`, `hoi-dong/`, `thong-bao/gui/`, `de-tai/`, `thong-ke/`, `phieu-danh-gia/`, `nguoi-dung/`, `[...slug]` (placeholder; `ket-qua` chỉ rơi vào đây, không có trang thật) | Bỏ `phan-bien`, `hoi-dong`, `thong-bao/gui`, `ket-qua`, `?dot=`; thêm chuyển hướng |
| Route Giảng viên | `app/(protected)/gv/`: `page.tsx` (→ `RoundHomePage`), `de-tai/` (`LecturerTopicsPage`), `huong-dan/` (`SupervisionPage`), `de-xuat/`, `phan-bien/`, `hoi-dong/`, `thong-bao/gui/` (`SendNoticePage`), `[...slug]` (`lich-su` chỉ là placeholder) | Thêm `dot/[id]`, `dang-huong-dan`; bỏ `de-tai`, `huong-dan`, `lich-su`, `thong-bao/gui` |
| Sidebar | `src/features/navigation/menuConfig.ts` (`ROLE_MENUS`: Lecturer 2 nhóm 8 mục; AcademicAffairs 2 nhóm 10 mục kể cả `/giao-vu/ket-qua` không có trang) | Đổi menu hai vai trò; `findNavItem`/test menu |
| Trang chủ | `rounds/components/RoundHomePage.tsx` (626 dòng, dùng chung 3 vai trò; đợt đang xem đọc bằng `useUrlParam('dot')` ~309, cả ba vai trò; `AttentionList` export ~155, `KIND_LABELS` ~141; `RoundCard` ~208 **không export**, nhận `onOpen`; `manageHref` ~49 đã trỏ `/giao-vu/dot/{id}`; link cũ ~118–121 `/gv/de-tai`, `/gv/huong-dan`, ~531–533 `/…/thong-bao/gui`), `NoticeBoard.tsx` (`composeHref='/giao-vu/thong-bao/gui'`); `roundService.getOverview()` (`roundApiService.ts` ~177) | Khối Mới cập nhật, nút nhắc trên dòng; GV thẻ đợt → `/gv/dot/{id}`; tách phần Giáo vụ ra khỏi `?dot=` |
| Overview BE | `GET /api/statistics/overview` (`StatisticsController`, AA): `OverviewStatisticsDto { Rounds[], Alerts[] }`; `AttentionAlertKinds` (`Statistics/OverviewRequests.cs` ~13) có 8 hằng (7 loại của PDR-071 + `LateSubmissions` khai báo nhưng chưa có đoạn tính; TODO `ReservationExpiring`, `ScoreDeviation`); `RoundOverviewDto.TopicsScored/TopicsWithDeviation` luôn `null` (~112); handler gọi `ListRoundTopicsQuery` mỗi đợt (~84) | Tính `LateSubmissions`, thêm `ScoreDeviation`, `ReservationExpiring`; số thật; trường `Action` cho dòng; nguồn "Mới cập nhật" |
| Nhắc thủ công (PDR-077) | `POST /api/rounds/{id}/reminders/unassigned-students` và `/lecturers-below-min` (AA; 404/409; `ReminderResultDto { sent, alreadyRemindedToday }`); FE `roundService.remindUnassignedStudents/remindLecturersBelowMin` | Chỉ cần gắn nút vào dòng cảnh báo |
| Thông báo | `NotificationsController`: `POST /api/notifications/posts` (AA + Lecturer; `SendNoticeDto { id, roundId, audience?, topicIds?, title, body }`; gửi lặp cùng `id` của chính người gửi trả 200 kèm bài cũ, `id` của người khác 409; 404 đợt Nháp, 409 đợt Kết thúc, 403 nhóm không thuộc GV, 409 không có người nhận), `GET posts?roundId&source&search&limit&offset`, `POST posts/{id}/hide`, `GET /api/topics/{id}/notices`, `GET me`, `POST read`. FE: `notices/services/noticeService.ts`, `SendNoticePage.tsx` (400 dòng, trang riêng), `rounds/components/NoticeBoard.tsx`, `workspace/components/tabs/NoticeTab.tsx` | API đã đủ cho Giáo vụ (audience `all`) và GV (topicIds). Thiếu: tab trong trang đợt, tách `SendNoticePage` thành panel dùng chung, bỏ trang riêng |
| Trang đợt Giáo vụ | `RoundDetailPage.tsx` (490 dòng): sáu tab `tien-do|cau-hinh|giang-vien|sinh-vien|de-tai|danh-gia` qua `useUrlParam('tab')`, kiểu `RoundTab` ở `src/types/round.ts`; `RoundEvaluationTab` (4 mục con `muc=`, nhúng `ReviewerPanel`, `CouncilPanel`, `CouncilDrawer`), `RoundEvaluationTab` đọc `muc` ∈ `cau-hinh-diem|mau-phieu|phan-bien|hoi-dong`; `RoundTopicsTab` (846 dòng; bộ lọc trạng thái là `useState` cục bộ ~112, giá trị là nhãn tiếng Việt, **chưa có tham số URL lọc**; nút "Xuất danh sách" ~498 → `topics/components/ExportTopicsDialog.tsx` + `topics/topicExport.ts`; `TopicResultPanel` xác nhận/công bố) | Thêm tab `thong-bao`, nút Xuất hồ sơ đợt, tham số URL lọc (P3); bỏ `ExportTopicsDialog`/`topicExport` |
| Xuất hiện có | BE: `StatisticsController` `GET /api/statistics/{roundId}/topics.csv|registrations.csv|grades.csv` (AA); lớp tĩnh `StatisticsExport` nằm trong `Statistics/StatisticsRequests.cs` ~202 (`Escape` ~267 đã chặn `=+-@`/tab/xuống dòng nhưng gộp với quote CSV); FE: `StatisticsPage.tsx` (`downloadCsv` ~150, nút ~189–216, ~501), `lib/xlsx.ts` (`exceljs` ^4.4.0; còn dùng cho các dialog nhập người dùng, **không xóa**), `lib/csv.ts` | **BE chưa có thư viện Excel** (csproj: MediatR, FluentValidation, AutoMapper, EF/Npgsql, Minio, MailKit, StackExchange.Redis…; không ClosedXML/OpenXml). Zip dùng `System.IO.Compression` có sẵn. Chưa có API xuất hồ sơ đợt |
| Lưu file PDF | `IDocumentStorage` (`SaveAsync`, `ReadAsync(objectKey) → byte[]?`, `DeleteAsync`) trong `Application/Common/Storage`; impl MinIO ở `Infrastructure/Integrations/Storage`; `TopicSubmission` (Kind Outline/Midterm/Final/Thesis, `ObjectKey`, `FileName`, `Late`, `ReviewedAt`); `ThesisTopic.FinalThesisSubmissionId`/`FinalThesisLockedAt` = bản cuối đã chốt; tải: `GET /api/submissions/{id}/file` | Dựng zip: đọc `FinalThesisSubmissionId` → `ReadAsync` |
| Điểm/xác nhận | `ResultsController`: `GET /api/topics/{id}/results`, `POST results/confirm|publish|remind`, `POST {id}/results/unconfirm`; enum `TopicStatus` (lưu dạng chuỗi trong DB): `NotRegistered, PendingApproval, Registered, Rejected, InProgress, Grading, Graded, Deviation, Confirmed, Completed, Ineligible, NoGroup, Cancelled`; **trạng thái hiệu lực** = `TopicRules.Effective(topic, round, today)` (`Topics/TopicRules.cs` ~73; `ResultContext.Effective` ở `ScoreRequests.cs`), `ResultRules.Format` chỉ là định dạng, `GetRoundStatisticsQuery` → `RoundStatisticsDto { Items, Loads, Students, Grades, GradeDistribution }`, `GradeRowDto` | Đếm "đã có điểm/lệch" thật; điều kiện "xác nhận hết" cho xuất |
| Đề tài GV | `TopicsController`: `GET mine?roundId`, `POST /topics` (`TopicInputDto { roundId, title, field, description, requirements }`), `PUT/DELETE {id}`, `GET proposals?roundId`, `POST proposals/{id}/accept|reject`; `ThesisGroup`, `GroupMember`, `TopicRegistration`; `RegisterTopicHandler` (`Topics/TopicRegistrationRequests.cs` ~56) đã dùng `round.MaxGroupSize` (PDR-069; hằng `ThesisGroup.MaxMembers = 2` còn sót). **Mô hình ghi danh hiện tại: cả nhóm (đại diện + mã thành viên) nhận trọn đề tài; `topic.GroupId != null` là hết chỗ; không có đường "vào nhóm có sẵn"**; `GroupMember` duy nhất `(RoundId, StudentId)`. FE `LecturerTopicsPage.tsx` (form tạo/sửa là component nội bộ `TopicForm` ~106–255), `LecturerProposalsPage.tsx`, `ProposalFormDialog.tsx`, `topicApiService.ts` (`lecturerTopicService.listRounds/listMine/create/update/remove`) | **Chưa có giữ chỗ** (không entity/endpoint); form chưa có ô Sinh viên; không có API "danh sách Sinh viên của đợt" cho GV (`GET /rounds/people/{kind}` và `{id}/{kind}/candidates` chỉ AA) |
| Vai trò GV trong đợt | `RoundDto.LecturerRoles[]` (`IsSupervisor/IsReviewer/IsCommittee`), `RoundsController` `GET /api/rounds`, `GET /{id}` mở cho cả 3 vai trò (GV/SV chỉ thấy đợt mình tham gia, lọc bằng `ViewerId`); `PUT {id}/lecturers/{userId}/roles` | Dùng cho tab Tổng quan GV |
| Yêu cầu chỉnh sửa | `OutlineController` (`/api/topics/{id}/outline`: `GET`, `POST submissions`, `PUT submissions/{sid}/comment`, `POST requests`, `POST requests/{rid}/resolve`, `POST approve`), `SubmissionsController` (`/api/topics/{id}/submissions`, `…/requests`, `…/requests/{rid}/resolve`, thesis lock/extension/ineligible); entity `RevisionRequest` (`ResolvedAt`), `OutlineSummary(Versions, OpenRequests, AwaitingReview)` | Giữ nguyên. Thiếu API tổng hợp xuyên đợt (số yêu cầu mở, chặng nộp, Mới) |
| Lịch sử/sự kiện | `TopicHistoryEntry { TopicId, ActorUserId?, Category, Action, Detail? }` + `CreatedAt` từ `BaseEntity` (khai báo cuối `Domain/Entities/Topics/ThesisTopic.cs`); hằng `TopicHistoryCategories` (Trạng thái, Nội dung, Nhóm, Bài nộp, Phân công, Lịch bảo vệ, Điểm); `Action` là chuỗi tự do, chưa có hằng; danh sách hành động thực ghi ở P4; `RoundAuditEntry`; FE `workspace/components/tabs/ActivityTab.tsx` | Chưa có bộ đếm "chưa xem" theo GV; chưa có nguồn riêng cho Mới cập nhật (dùng lại `TopicHistoryEntry`, xem P4) |
| Job nền | `ThesisFinalizationJob` (chốt bản khóa luận), `MilestoneReminderJob` (5 phút/lần), đăng ký ở `Program.cs` | **Đã kiểm 06/12: không có** job "đóng đăng ký" (PDR-064 mục 4); `Program.cs` chỉ đăng ký hai job trên. Đóng đăng ký đang tính lười khi đọc: `TopicRules.RegistrationClosed/RegistrationOpen/Effective` (~63–80). P9c theo cùng cách (tính lười) + job riêng cho giữ chỗ |
| Định dạng số | FE dấu phẩy ở: `topics/topicUtils.ts` (`formatScore` ~206, `formatComponentScore` ~239), `statistics/statisticsData.ts` (`formatScore` ~105), `rounds/components/TopicResultPanel.tsx` (`num`, ~51), `evaluations/templateValidation.ts` (`formatInput` ~81, `toLocaleString('vi-VN')` ~122), `scores/scoreSheet.ts` (`Intl.NumberFormat('vi-VN')` ~21, `formatScore` ~23), `reviewers/components/ReviewerPanel.tsx` (~458), `profile/profileValidation.ts` (~19, MB), `submissions/submissionUtils.ts` (~29, MB); `users/components/UserManagementPage.tsx` ~313–331 dùng `toLocaleString('vi-VN')` cho số đếm (phân tách nghìn bằng dấu chấm, dễ đọc nhầm thành số lẻ). Có **ba** hàm `formatScore` khác nhau. BE: `Scores/ResultRules.Format` (thay `.` bằng `,`), `Evaluations/ScoreRules.Format` (`vi-VN`), `Evaluations/EvaluationTemplateRequests.cs` (`Format`, ~132), `StatisticsExport.Score` | Đổi sang chấm (danh sách cuối cùng do lệnh grep ở P2) |
| Test | BE `app/backend/tests/Backend.Tests/Features/{Councils,Evaluations,Notifications,Reviewers,Rounds,Scores,Statistics,Submissions,Topics,…}` và `Api/`; test đồng thời `[PostgresFact]` (`*ConcurrencyTests.cs`); FE vitest `*.test.ts(x)` cạnh file (ví dụ `RoundHomePage.test.tsx`, `RoundDetailPage.test.tsx`, `RoundTopicsTab.test.tsx`, `StatisticsPage.test.tsx`, `SendNoticePage.test.tsx`, `SupervisionPage.test.tsx`, `LecturerTopicsPage.test.tsx`, `xlsx.test.ts`) | Cập nhật test theo từng gói |

---

## 3. Thứ tự và phụ thuộc

| Gói | Nội dung | Độ lớn | Phụ thuộc | Ghi chú |
| --- | --- | --- | --- | --- |
| P0 | Chuẩn bị nhánh, đọc canvas, kiểm tra working tree | S | không | |
| P1 | Điều hướng Giáo vụ: gộp trang đợt, bỏ `?dot=`, sidebar, chuyển hướng | M | P0 | cần OQ-041(g) |
| P2 | Dấu chấm thập phân và `dd/mm/yyyy` (FE, BE, test) | M | P0 | độc lập, nên xong trước P6 |
| P3 | Trang chủ Giáo vụ: Cần xử lý (+3 loại, nút nhắc), thẻ đợt số thật | M | P1 | `ReservationExpiring` làm ở P9c |
| P4 | Trang chủ Giáo vụ: Mới cập nhật | M | P3 | cần OQ-041(a) |
| P5 | Tab Thông báo trong trang đợt (panel dùng chung, bỏ trang riêng) | M | P1 | |
| P6 | Xuất hồ sơ đợt (P6a backend, P6b frontend) | L | P2 (định dạng số), P3 (tham số URL lọc của tab Đề tài) | cần OQ-041(d)(e), OQ-042 |
| P7 | Trang đợt Giảng viên `/gv/dot/{id}` + API Sinh viên của đợt | L | P5 | |
| P8 | Đề tài đang hướng dẫn, side panel, huy hiệu Mới, sidebar GV | L | P5, P7 (route đích) | cần OQ-041(b) |
| P9 | Giữ chỗ: P9a entity và API gửi đề tài kèm SV; P9b SV xác nhận/từ chối; P9c hết hạn + cảnh báo; P9d form chọn SV | L (lớn nhất) | P9a sau P8 nếu cùng thời gian (migration tuần tự); P9b sau P9a; P9c sau P9b, P3; P9d sau P7, P9a | cần câu G1 ở mục 5 (mô hình nhóm khi xác nhận) trước P9b; OQ-033(c) cho email |
| P10 | Dọn demo/stub, route cũ, docs, checkbox | S | tất cả | |

Có thể song song: P2 với P1/P3; P5 với P3/P4; P7 với P6. P9a có thể bắt đầu sớm ở backend khi P7 chưa xong. P9 cũng đóng các checkbox G3.4 (PDR-068) trong `MVP-COMPLETION-PLAN.md`.

---

## 4. Các gói việc

### P0. Chuẩn bị (S)

1. Tạo nhánh từ `phuc`; `git status` ghi lại file đang sửa dở (không đụng). Chạy baseline: `dotnet test` và `npm test`, ghi số lỗi có sẵn.
2. Đọc canvas (mục 0.2). Ghi vào PR các điểm canvas khác PDR.
3. Xác nhận với người dùng các OQ chặn gói (mục 5) hoặc ghi rõ đang dùng phương án mặc định.

### P1. Điều hướng Giáo vụ (M)

**Mục tiêu:** `/giao-vu/dot/{id}` là trang duy nhất của đợt; Trang chủ chỉ là lối vào; sidebar còn Trang chủ, Đợt khóa luận, Phiếu đánh giá, Người dùng, Đề tài, Thống kê.

**File sửa:**
- `src/features/navigation/menuConfig.ts`: nhóm `AcademicAffairs` bỏ 4 mục (`/giao-vu/phan-bien`, `/giao-vu/hoi-dong`, `/giao-vu/ket-qua`, `/giao-vu/thong-bao/gui`); gộp thành một nhóm "Quản lý" 6 mục (đổi thứ tự theo canvas). Dọn import icon không còn dùng (`UserCheck`, `Award`, `Send`...). Sửa test menu nếu có (`grep -rn ROLE_MENUS src`).
- `app/(protected)/giao-vu/page.tsx` + `rounds/components/RoundHomePage.tsx`: nhánh Giáo vụ không còn đọc `?dot=` (`useUrlParam('dot')` ~309, khối `selected` và `manageHref(selected.id…)` ~420–550). Thẻ đợt (`RoundCard` ~208, hiện gọi `onOpen` để đặt `?dot=`) dùng `<Link href="/giao-vu/dot/{id}">` với vai trò Giáo vụ. Khối "đợt đang chọn" (Gantt, mốc, link thao tác) chuyển thành phần của tab Tiến độ ở `RoundDetailPage` (đã có `RoundGantt`); phần còn thừa xóa. Nhánh Giảng viên và Sinh viên của `RoundHomePage` giữ nguyên ở gói này (GV đổi ở P7). Khuyến nghị tách `GiaoVuHomePage.tsx` khỏi `RoundHomePage` để hai vai trò không dính nhau; `AttentionList` đã export, `RoundCard` cần thêm `export`.
- Chuyển hướng (đề xuất, OQ-041(g)). Mặc định: `redirects()` trong `next.config.ts` (hiện chỉ có `rewrites()`), dùng `has: [{ type: 'query', key: 'dot' }]` cho bản có `dot`; khai báo danh sách ở một hàm thuần (ví dụ `src/features/navigation/legacyRedirects.ts`) để vitest kiểm được. `/giao-vu/ket-qua` hiện **không có page** (rơi vào `[...slug]`), nên phải chuyển hướng ở `next.config.ts`. Nếu làm ở `page.tsx`: Next 16 `searchParams` là Promise, phải `await`.

| Route cũ | Chuyển tới |
| --- | --- |
| `/giao-vu?dot={id}` | `/giao-vu/dot/{id}` |
| `/giao-vu/phan-bien?dot={id}` | `/giao-vu/dot/{id}?tab=danh-gia&muc=phan-bien` |
| `/giao-vu/hoi-dong?dot={id}` | `/giao-vu/dot/{id}?tab=danh-gia&muc=hoi-dong` |
| `/giao-vu/ket-qua?dot={id}` | `/giao-vu/dot/{id}?tab=de-tai` |
| `/giao-vu/thong-bao/gui?dot={id}` | `/giao-vu/dot/{id}?tab=thong-bao` (sau P5; trước P5 tới `/giao-vu`) |
| Bốn route trên khi không có `dot` | `/giao-vu` |

- Xóa `app/(protected)/giao-vu/phan-bien/page.tsx`, `hoi-dong/page.tsx` (vỏ chỉ xem) và đưa `ReviewerAssignmentPage.tsx`, `CouncilBoardPage.tsx` + test về trạng thái không còn route: kiểm `grep` xem còn dùng ở đâu; `ReviewerPanel`, `CouncilPanel`, `CouncilDrawer` **giữ** vì `RoundEvaluationTab` nhúng. Nhánh `router.replace(?dot=)` trong `ReviewerPanel.tsx` (~151) và `CouncilPanel.tsx` (~159) chỉ phục vụ trang lẻ: bỏ khi không còn dùng. `RoundTopicsTab.tsx` (~481) và `TopicDetailPage.tsx` link `/giao-vu/de-tai?dot=`: là trang "Đề tài" còn trong sidebar, **giữ**.
- `RoundListPage.tsx` ("Đợt khóa luận") đã link `/giao-vu/dot/{id}` (~254, ~319): không cần sửa.
- Link nội bộ tới route bị bỏ (grep 06/12): `NoticeBoard.tsx` ~31 `composeHref`, `RoundHomePage.tsx` ~531, `roundUtils.ts` ~311 (chuỗi nhắc "trang Kết quả (/giao-vu/ket-qua)"), `TopicDetailPage.tsx` ~310 và `TopicListPage.tsx` ~239 (link `/giao-vu/ket-qua`) → đổi sang `/giao-vu/dot/{id}?tab=de-tai` hoặc tab Thông báo (sau P5).
- Chưa xóa `giao-vu/thong-bao/gui` ở P1 nếu P5 chưa xong: chỉ ẩn khỏi sidebar, P5 xóa.

**Test:** `RoundHomePage.test.tsx`/test mới cho Giáo vụ (bấm thẻ đi đúng href, không còn `?dot=`); test chuyển hướng; test menu theo vai trò (Giáo vụ 6 mục). **Xong khi:** typecheck/lint/test/build xanh; không còn link nội bộ tới 4 route đã bỏ (`grep -rn "giao-vu/phan-bien\|giao-vu/hoi-dong\|giao-vu/ket-qua\|giao-vu/thong-bao/gui\|giao-vu?dot" src app`, trừ bảng chuyển hướng); tick checkbox G8.5 dòng 1 và dòng "bỏ … khỏi sidebar" (phần Giáo vụ).

### P2. Định dạng số (dấu chấm) và ngày (M)

**Quy tắc (DESIGN/02, 06/12 15:06):** điểm và số lẻ hiển thị `7.13`, `9.00` ở màn hình, bảng, thống kê và tệp xuất; không đổi dấu phẩy là phân tách nghìn (nếu có). Ngày `dd/mm/yyyy`, giờ Việt Nam `dd/mm/yyyy HH:mm`.
1. Chạy grep để có danh sách đầy đủ: `grep -rnE "replace\('\.', ','\)|vi-VN|toLocale|NumberFormat" app/frontend/src` và `grep -rnE "Replace\('\.', ','\)|vi-VN|\"0\.##\"|CultureInfo" app/backend/src --include=*.cs`.
2. FE sửa (đã biết): `topics/topicUtils.ts` (hai hàm ghi điểm, bỏ `.replace('.', ',')`), `statistics/statisticsData.ts`, `rounds/components/TopicResultPanel.tsx` (`num`), `evaluations/templateValidation.ts` (`formatInput`, dòng `toLocaleString('vi-VN', …)`), `scores/scoreSheet.ts` (`Intl.NumberFormat('vi-VN')` → `en-US` với `useGrouping: false` hoặc hàm chung), `reviewers/components/ReviewerPanel.tsx` (trung bình). Gom ba hàm `formatScore` hiện có (`topicUtils`, `scoreSheet`, `statisticsData`) và các `num`/`formatInput` về `src/lib/number.ts` (mới): `formatScore(v)` cho điểm tổng luôn hai chữ số (`9.00`, DESIGN/02), `formatDecimal(v, maxDigits)` cho điểm thành phần/số khác (tối đa hai chữ số); không `toLocaleString`. Số đếm (ví dụ `UserManagementPage`) không dùng phân tách nghìn kiểu `vi-VN`. Kích thước tệp MB (`profileValidation`, `submissionUtils`) cũng đổi sang dấu chấm. Chấp nhận nhập liệu: ô nhập điểm/hệ số nên nhận cả `7,5` lẫn `7.5` (chuẩn hóa khi parse), hiển thị lại bằng dấu chấm. Đã có `src/lib/date.ts` (`formatDateOrDash`, `isoToDisplayDate`) và `roundUtils.formatDate`: tìm chỗ còn ngày `toLocaleDateString('vi-VN')` hiển thị `d/M/yyyy` (ví dụ `ReviewerPanel` ~884, `EvaluationTemplatePage` ~54, `TemplateDrawer` ~326) và đổi sang hàm chung.
3. BE sửa: `Scores/ResultRules.Format` (~96, bỏ `.Replace('.', ',')`), `Evaluations/ScoreRules.Format` (~102, `Vi` → `CultureInfo.InvariantCulture`), `Evaluations/EvaluationTemplateRequests.cs` `Format` (~132); `StatisticsExport.Score` đi theo `ResultRules.Format`. Điểm tổng ở tệp xuất ghi `0.00` (khớp FE). Kiểm các thông báo lỗi có nhúng số (ví dụ `ScoreFollowUps.cs` ~28 "ngưỡng …") để không còn dấu phẩy.
4. Cập nhật test chứa chuỗi cũ: `topicUtils.test.ts`, `statisticsData.test.ts`, `StatisticsPage.test.tsx`, `TopicResultPanel.test.tsx`, `scoreSheet.test.ts`, test template, các test BE kiểm chuỗi (`grep -rn "\"[0-9],[0-9]" app/backend/tests app/frontend/src`).
5. Docs (bắt buộc, vì PDR-078 còn mâu thuẫn DESIGN/02): PDR-078 mục 3 ghi "dấu phẩy thập phân (`8,33`)" và ghi chú cập nhật 06/12 cuối file lại nói "cách ghi số … ở mục 3 vẫn áp dụng cho tệp xuất mới". Sửa mục 3 thành dấu chấm (`8.33`) kèm "(đổi 2026-12-06 15:06 theo DESIGN/02)" và ghi rõ trong ghi chú rằng tệp xuất dùng dấu chấm. PDR-008 đã có ghi chú dấu chấm, không sửa. `docs/requirements/BUSINESS_RULES.md`, `docs/REPORT_SPEC.md` nếu còn ví dụ dấu phẩy. PDR-078 đang có thay đổi docs chưa commit: sửa sau khi người dùng commit.
**Xong khi:** grep không còn `replace('.', ',')` cho điểm; test cập nhật xanh; tick checkbox định dạng số.

### P3. Trang chủ Giáo vụ: Cần xử lý và thẻ đợt (M)

**Hợp đồng hiện có:** `GET /api/statistics/overview` (AA) → `OverviewStatisticsDto { rounds: RoundOverviewDto[], alerts: AttentionAlertDto[] }` (`kind, roundId, roundName, count, target, message`). FE kiểu `AttentionAlert`, `AttentionAlertKind`, `RoundOverview` ở `src/types/round.ts` (~408–430); service `roundService.getOverview()`.

**Backend (`Backend.Application/Statistics/OverviewRequests.cs`, test ở `tests/…/Features/Statistics`):**
1. Thêm hằng `ScoreDeviation`, `ReservationExpiring` vào `AttentionAlertKinds`; tính `LateSubmissions` (hằng đã có nhưng chưa có đoạn tính). Hằng ngưỡng `ReservationExpiringDays` cạnh `UpcomingThresholdDays` (`// OQ-041(c): tạm`).
2. `LateSubmissions` (mặc định OQ-041(c)): đếm đề tài của đợt Running có bản `TopicSubmission.Late == true` mà **bản mới nhất của chặng đó chưa có `ReviewedAt`** (GV nhận xét/duyệt thì dòng tự hết). Target `/giao-vu/dot/{id}?tab=de-tai&loc=nop-tre`.
3. `ScoreDeviation`: đếm đề tài có trạng thái hiệu lực `Deviation` (dùng `TopicRules.Effective(topic, round, today)`, đừng đọc cột `Status` thô). Target `/giao-vu/dot/{id}?tab=de-tai&loc=lech-diem`.
4. `RoundOverviewDto.TopicsScored` = số đề tài có trạng thái hiệu lực ∈ {`Graded`, `Deviation`, `Confirmed`, `Completed`} (đủ bốn điểm); `TopicsWithDeviation` = số `Deviation`. Hết `null`. Tránh N+1 mới: handler đang gọi `ListRoundTopicsQuery` mỗi đợt; nếu truy vấn trạng thái hiệu lực nặng thì viết một truy vấn gộp theo `RoundId` ở repository.
5. Thêm `Action` (chuỗi, nullable) vào `AttentionAlertDto`: `"RemindStudents"` (→ `POST /api/rounds/{id}/reminders/unassigned-students`) cho `StudentsWithoutGroup`, `"RemindLecturers"` (→ `…/reminders/lecturers-below-min`) cho `LecturerBelowMin`, còn lại `null`. Không thêm endpoint nhắc mới.
6. `ReservationExpiring`: **để TODO có test ở P9c** (cần bảng giữ chỗ).
**Frontend:**
1. Kiểu `AttentionAlertKind` thêm `ScoreDeviation`, `ReservationExpiring`; `AttentionAlert.action?`; `RoundOverview` giữ `number | null` nhưng BE trả số.
2. `AttentionList` (trong `RoundHomePage.tsx`, dòng ~152–200): nhãn tiếng Việt cho ba loại mới; thêm nút một chạm khi `action` có: gọi `roundService.remindUnassignedStudents(roundId)` / `remindLecturersBelowMin(roundId)`; thành công `toast.success("Đã nhắc N …")`; 409 hiện toast lý do ("đã nhắc hôm nay", "ngoài hạn", "không còn ai để nhắc") và không đóng dòng; nút disable khi đang gửi (chống bấm đôi). Bấm tên dòng đi `target`.
3. Thẻ đợt: ô "đã có điểm", "có lệch" hiển thị số; chỉ còn "—" khi API không trả.
4. `RoundTopicsTab`: thêm tham số URL `loc` (đọc bằng `useUrlParam('loc')`, lọc sẵn khi mở): `nop-tre`, `lech-diem`, `chua-xac-nhan` (dùng ở P6b), và `topic={id}` mở sẵn dòng đề tài (dùng ở P4). Không thay bộ lọc trạng thái hiện có; `loc` lạ thì bỏ qua.
**Test:** BE: mỗi loại mới có test dữ liệu mẫu (đợt Running vs Nháp, bản nộp trễ đã/chưa nhận xét, `Deviation`, `TopicsScored` đúng); FE: dòng + nút nhắc (thành công, 409), thẻ đợt có số, `RoundTopicsTab` lọc theo `loc`. **Xong khi:** hai checkbox Trang chủ trong G8.5 (phần Cần xử lý, ngoại trừ giữ chỗ) đạt.

### P4. Trang chủ Giáo vụ: "Mới cập nhật" (M)

**Nguồn dữ liệu (phương án rẻ nhất, OQ-041(a) mặc định): không thêm bảng.** Dùng `TopicHistoryEntry` (`CreatedAt`, `Category`, `Action`, `Detail`) + `ThesisTopic`; tính "còn việc" lúc truy vấn nên dòng đã xử lý tự biến mất. Bốn loại sự kiện (mở rộng sau được):
| Loại | Điều kiện nguồn | Biến mất khi |
| --- | --- | --- |
| `LecturerSubmitted` ("GV A đã gửi N đề tài") | bản ghi tạo đề tài của GV trong 7 ngày, gom theo (GV, đợt, ngày) | quá 7 ngày |
| `RegistrationCancelled` | lịch sử hủy đăng ký/nhóm (Category `Nhóm`) | quá 7 ngày |
| `ScoresComplete` ("hội đồng nhập đủ điểm") | đề tài đang ở trạng thái hiệu lực `Graded` | đề tài thành `Confirmed` |
| `ProposalRejected` | đề xuất `Rejected` trong 7 ngày | quá 7 ngày |
1. **Kết quả grep 06/12** (`grep -rn "TopicMapping.History(" app/backend/src/Backend.Application`): đủ nguồn cho bốn loại, **không cần ghi lịch sử mới**:
   - `"Gửi đề tài"` (Trạng thái, `Topics/TopicRequests.cs` ~208) → `LecturerSubmitted`; `"Hủy ghi danh"` (Nhóm, `TopicRegistrationRequests.cs` ~184) → `RegistrationCancelled`; `"Từ chối đề xuất"` (Trạng thái, `TopicProposalRequests.cs` ~291) → `ProposalRejected`; `ScoresComplete` lấy từ trạng thái hiệu lực `Graded`, không từ lịch sử.
   - Hành động khác đang ghi: Sửa đề tài; Công bố danh sách đề tài; Gửi/Sửa/Hủy/Chấp nhận đề xuất; Ghi danh; Nộp đề cương, `Nộp {chặng}`; Nhận xét/Yêu cầu chỉnh sửa/Xác nhận hoàn tất yêu cầu chỉnh sửa; Duyệt đề cương; Cấp hạn bổ sung, Chốt bản khóa luận cuối (cả "Hệ thống chốt…"); Không đủ điều kiện công bố; Phân công/Đổi phản biện; Bắt đầu cho điểm; Nhập/Sửa điểm; Gắn cờ lệch điểm; Xác nhận/Hủy xác nhận/Công bố kết quả; Nhắc lệch điểm; các hành động Lịch bảo vệ (`CouncilRequests.cs` ~144). Xóa đề tài không ghi lịch sử.
   - `Action` là chuỗi tiếng Việt tự do: tạo `TopicHistoryActions` (hằng, giữ nguyên giá trị chuỗi để không cần sửa dữ liệu cũ), thay chuỗi ở các handler trên và dùng hằng khi truy vấn.
2. Thêm `Feed: OverviewFeedItemDto[]` vào `OverviewStatisticsDto`: `{ kind, roundId, roundName, topicId?, text, at (ISO UTC), target }`; sắp `at` giảm dần, lấy tối đa 10, mọi đợt Running. `target` ví dụ `/giao-vu/dot/{id}?tab=de-tai&topic={topicId}` (tham số `topic` thêm ở P3). Không thêm endpoint (một lần gọi `getOverview`). Nếu truy vấn chậm đáng kể, tách `GET /api/statistics/overview/feed`; ghi quyết định vào PR.
3. FE: khối `RecentUpdates` (danh sách gọn, không khung lồng; dòng có biểu tượng, nội dung, ngày giờ `dd/mm/yyyy HH:mm`); bấm dòng mở `target`; rỗng thì ghi một dòng, không vẽ khung rỗng.
**Test:** BE (mỗi loại xuất hiện/biến mất đúng điều kiện, tối đa 10, chỉ AA gọi được); FE (render, link). **Xong khi:** checkbox "Mới cập nhật" đạt.

### P5. Tab Thông báo trong trang đợt (M)

**Hợp đồng đã có, không đổi:** `POST /api/notifications/posts` (xem mục 2). Giáo vụ gửi `audience: "all"` (mọi Sinh viên và Giảng viên của đợt, đúng "loa phường"; không chọn nhóm/cá nhân, bỏ ô chọn audience ở UI, BE vẫn giữ `students|lecturers|all`). Giảng viên gửi `topicIds` (nhóm mình hướng dẫn; BE trả 403 "Chỉ gửi được cho nhóm bạn hướng dẫn trong đợt này"). Ẩn phía người gửi: `POST posts/{id}/hide` (PDR-038), người nhận vẫn thấy. `id` sinh một lần cho mỗi lần soạn: gửi lặp cùng `id` của chính mình trả 200 kèm bài cũ (không gửi thêm); `id` đã thuộc người khác → 409.
**Frontend:**
1. Tách `notices/components/SendNoticePage.tsx` thành `NoticePanel.tsx` (mới) với props `roundId`, `mode: 'staff' | 'lecturer'`, `service?`; phần soạn (tiêu đề, nội dung, chọn nhóm khi `lecturer`) và phần "Tôi đã gửi / Nhận được" dùng `noticeService.list/send/hide`. `SendNoticePage` bị xóa cùng test (chuyển test sang `NoticePanel.test.tsx`; không xóa ca kiểm thử, chỉ chuyển).
2. `types/round.ts` thêm `'thong-bao'` vào `RoundTab`; `RoundDetailPage.tsx` thêm tab (mảng `TAB_IDS`, `tabs`, nhánh render, vị trí theo canvas) với `<NoticePanel mode="staff" roundId={…}/>`. Đợt Nháp: ô soạn khóa + banner `role="note"`; đợt Kết thúc: khóa (BE 409), khớp OQ-041(f) mặc định.
3. Xóa route `giao-vu/thong-bao/gui/page.tsx`; thêm chuyển hướng ở P1 trỏ về tab này. Sidebar đã bỏ ở P1.
4. `NoticeBoard.tsx` (bảng thông báo ở Trang chủ) giữ nguyên.
**Backend:** chỉ test bổ sung nếu thiếu: Giáo vụ gửi `all` cho đợt có cả SV và GV; GV gửi nhóm không thuộc mình → 403; GV chưa tham gia đợt không đọc được `GET posts`; Draft 404; Finished 409; gửi lặp cùng `id` trả 200 và không tạo bản thứ hai.
**Xong khi:** checkbox "tab Thông báo" (phần Giáo vụ) đạt; còn phần GV ở P7.

### P6. Xuất hồ sơ đợt (L)

Tách hai nửa, làm P6a trước.

#### P6a. Backend

**Endpoint (đề xuất):** `GET /api/rounds/{id:guid}/export?sections=topics,scores,councils,lecturers,files` trong `RoundsController`, `[Authorize(Roles = AppRoles.AcademicAffairs)]`. Lý do đặt ở `RoundsController`: nút ở trang đợt; các route CSV cũ ở `StatisticsController` bị xóa. Điều kiện:
- `sections` bắt buộc, giá trị thuộc 5 mã trên, không trùng; rỗng/sai → 400.
- Đợt không tồn tại → 404; chưa đăng nhập 401; Giảng viên/Sinh viên 403 (kể cả gọi trực tiếp).
- **409 Conflict** khi `sections` chứa `scores` hoặc `files` mà còn đề tài "chưa xác nhận hết". Thân `ApiResponse<ExportBlockedDto>` có `success: false`, `message` ("Còn N đề tài chưa xác nhận.") và `data: { unconfirmedCount, topics: [{ id, code, title, status }] }` (mặc định OQ-042(e): tối đa 50 mã kèm tổng). Vì `Fail` hiện không mang `data`, thêm overload `ApiResponse<T>.Fail(message, data)` (hoặc dựng thẳng trong controller) và có test hình dạng thân 409. Chỉ các mục không điểm (`councils`, `lecturers`, `topics` phần không điểm) vẫn trả 200.
- Thành công trả **tệp** (`File(...)`/ghi stream), ngoại lệ có chủ đích với quy ước bọc `ApiResponse`; lỗi vẫn là `ApiResponse` JSON. Nếu không có `files` → `ho-so-dot-{slug-ten-dot}.xlsx` (`application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`); có `files` → `ho-so-dot-{slug}.zip` chứa `ho-so-dot.xlsx` (nếu có sheet nào được chọn) và `tep/{ma-de-tai}/{ten-tep}.pdf` (`Content-Disposition` an toàn, tên slug bỏ dấu giống `slugify` ở FE `lib/xlsx.ts`).
- "Xác nhận hết" (phương án mặc định, chờ OQ-042(a)(b)): các đề tài thuộc đợt, trừ `NoGroup`, `Ineligible` (OQ-042(a)) và `Cancelled`, `Rejected`, `NotRegistered`, `PendingApproval` (không có nhóm/điểm, OQ-042(b)), đều phải ở trạng thái hiệu lực (`TopicRules.Effective`) `Confirmed` hoặc `Completed`; đề tài `Registered|InProgress|Grading|Graded|Deviation` là "chưa xác nhận". Đợt không có đề tài nào đã xác nhận thì `scores/files` trả 409 với `unconfirmedCount = 0` và message riêng (OQ-042(c) mặc định: chặn, tránh tệp rỗng). Đặt luật này ở **một** hàm tĩnh (`Application/Rounds/ExportRules.UnconfirmedTopics(...)`, ghi `// OQ-042: tạm`) để backend, test và (qua DTO) FE cùng dùng.
- Sheet Đề tài: cột điểm KL và xếp loại **chỉ có khi đủ xác nhận** (nhưng không cần chọn `scores`); chưa đủ thì bỏ các cột này, không ghi rỗng.
**Excel:** BE chưa có thư viện xlsx (đã kiểm mọi `.csproj` và `packages.lock.json` 06/12: không ClosedXML/OpenXml/EPPlus/NPOI). Đề xuất thêm `ClosedXML` (MIT; kéo theo `DocumentFormat.OpenXml` và vài gói phụ thuộc, kiểm giấy phép từng gói) vào `Backend.Infrastructure` sau một interface `IRoundExportWriter` ở `Application` (Application không tham chiếu thư viện); cập nhật lock file theo mục 0.8 (Infrastructure, API, Tests đều đổi); nếu người dùng không muốn thêm gói, phương án dự phòng là tự ghi OpenXML tối thiểu bằng `System.IO.Compression` (tốn công hơn). Ghi quyết định vào PR. Zip dùng `System.IO.Compression.ZipArchive` ghi thẳng vào `Response.Body` (không gom cả zip trong RAM), đọc từng PDF qua `IDocumentStorage.ReadAsync(objectKey)` (mỗi lần một tệp).
**Dữ liệu từng sheet:** dùng lại `GetRoundStatisticsQuery` (`Items`, `Loads`, `Students`, `Grades` / `GradeRowDto`) và truy vấn hội đồng (`Application/Councils`), `RoundDto.LecturerRoles` + `ReviewerAssignments`; cột đúng PDR-079 mục 4 (Đề tài: mã, tên, thành viên SV1..SVn theo `MaxGroupSize`, GVHD, GVPB, hội đồng, trạng thái, tên tệp bản cuối, điểm KL + xếp loại từng SV; Điểm chi tiết: mã đề tài, mã+tên SV, HD, PB, CT, TK, KL, xếp loại, đã công bố; Hội đồng: tên, Chủ tịch, Thư ký, ngày, giờ, phòng, số đề tài, mã đề tài; Giảng viên: mã, tên, tick HD/PB/HĐ, số đề tài HD, số PB, hội đồng tham gia). Bản cuối = `ThesisTopic.FinalThesisSubmissionId` → `TopicSubmission` (đề tài chưa có bản cuối: không tạo thư mục, ô tên tệp trống; OQ-041(d) mặc định). Tệp đọc không được (`ReadAsync` null) thì bỏ qua, ghi vào `tep/_khong-doc-duoc.txt`, không làm hỏng cả gói.
**An toàn:**
- Chặn công thức ở **mọi** ô chuỗi trong Excel: bắt đầu bằng `=`, `+`, `-`, `@` (kể cả sau khoảng trắng, tab, xuống dòng) thêm `'` phía trước và ghi kiểu chuỗi (PDR-048/078). `StatisticsExport.Escape` đã có đúng điều kiện này nhưng gộp với quote CSV và bị xóa cùng CSV: tách phần chặn thành `ExcelCell.Safe(string)` có test (`=SUM(1)`, `+1`, `-1`, `@x`, `\t=1`, ` =1`, tên có dấu).
- Tên tệp trong zip: bỏ ký tự đường dẫn, `..`, ký tự điều khiển, cắt độ dài, đệm số nếu trùng (chống zip slip); mã đề tài `DT-001` làm thư mục.
- Điểm ghi **dạng chuỗi dấu chấm** `7.13` (phương án mặc định, chờ câu G3 mục 5: ô số thực sẽ hiện dấu phẩy trên Excel cài tiếng Việt nhưng cộng/sắp xếp được). Ngày `dd/MM/yyyy`, giờ `dd/MM/yyyy HH:mm` giờ Việt Nam, ghi dạng chuỗi.
- Ghi `RoundAuditEntry` (hành động "Xuất hồ sơ đợt", người xuất, các mục); không ghi nội dung.
**Xóa:** `topics.csv`, `registrations.csv`, `grades.csv` ở `StatisticsController` và `StatisticsExport` (giữ `GradeRowDto`, `Filter` nếu còn dùng); test của chúng chuyển thành test mới.
**Test BE (`Features/Rounds/RoundExportTests.cs` mới):** đủ xác nhận → xlsx/zip đúng sheet, đúng cột; còn chưa xác nhận → 409 cho `scores`/`files`, 200 cho `councils|lecturers|topics`, sheet Đề tài không có cột điểm; `NoGroup/Ineligible` không chặn; gọi API trực tiếp vẫn bị chặn; 400 khi `sections` rỗng/sai; 401/403/404; zip chỉ chứa `tep/{ma}/…pdf` bản cuối, không chứa đề cương/giữa kỳ; chặn công thức; tên tệp độc hại.

#### P6b. Frontend

1. Service: `roundService.exportDossier(roundId, sections)` trả `Blob` + tên tệp; **không** dùng `apiRequest` cho phần thân nhị phân, nhưng phải đọc lỗi JSON khi 409/400 (xem cách `StatisticsPage.downloadCsv` ~150 đang tải bằng fetch và dựng lỗi). 409 → ném lỗi có `unconfirmedCount`, `topics`.
2. `ExportDossierDialog.tsx` (mới, `rounds/components/`): ô tick Sheet Đề tài, Sheet Điểm chi tiết, Sheet Hội đồng, Sheet Giảng viên, Thư mục PDF; mặc định tất cả; "Điểm chi tiết" và "PDF" mờ khi `unconfirmedCount > 0` kèm lý do ("N đề tài chưa xác nhận") và link sang `/giao-vu/dot/{id}?tab=de-tai&loc=chua-xac-nhan` (tham số thêm ở P3; bộ lọc dùng cùng luật với `ExportRules`); nút Xuất khóa khi không chọn mục nào; tên tệp theo lựa chọn (chỉ sheet → `.xlsx`). Số đề tài chưa xác nhận lấy từ dữ liệu đợt đã có ở `RoundDetailPage` (cùng quy tắc `ExportRules` ở BE: khai báo hằng/hàm tương đương và có test chéo) hoặc gọi thử không có `scores/files`; nếu 409 vẫn xảy ra (dữ liệu cũ) hiện lại lý do trong popup, không đóng. Dùng `useDialogFocus`, `role="dialog"`, toast khi tải xong.
3. `RoundDetailPage.tsx`: nút "Xuất hồ sơ đợt" ở đầu trang (mặc định hiện ở mọi trạng thái đợt; đối chiếu canvas `GiaoVu-DotKhoaLuan`).
4. Bỏ "Xuất danh sách" khỏi `RoundTopicsTab.tsx` (~498) cùng `ExportTopicsDialog.tsx`, `topicExport.ts` (+ test); bỏ hai nút xuất bảng điểm khỏi `StatisticsPage.tsx` (handler ~189–216, nút ~501) và thay bằng dòng chỉ dẫn "Xuất ở trang đợt › Xuất hồ sơ đợt"; xóa hàm tải CSV, `buildGradeCsv`-kiểu trong `statisticsData.ts` nếu không còn dùng. Giữ phân bố điểm.
**Test FE:** popup (mặc định, khóa/mở theo số chưa xác nhận, khóa nút, gọi đúng `sections`, 409 hiện lại lý do), `RoundTopicsTab` không còn nút cũ, `StatisticsPage` còn dòng chỉ dẫn. **Xong khi:** các checkbox "Xuất hồ sơ đợt", "chặn điểm khi chưa xác nhận hết" và "Bỏ nút xuất cũ" đạt.

### P7. Trang đợt của Giảng viên `/gv/dot/{id}` (L)

**Quyền:** GV chỉ thấy đợt mình tham gia (`GET /api/rounds/{id}` đã lọc bằng `ViewerId`, trả 404 khi không tham gia). Vai trò của mình lấy từ `RoundDto.lecturerRoles` (HD/PB/HĐ).
**Backend (mới):**
- `GET /api/rounds/{id:guid}/students/status?search=&limit=&offset=` trong `RoundsController`, `[Authorize(Roles = AppRoles.Lecturer)]`, chỉ GV có vai trò Hướng dẫn của đợt (phương án mặc định, câu G2 mục 5; khác → 403; đợt không tồn tại/không tham gia → 404). Không trùng route GET hiện có (`{id}/{kind}/candidates` cần đoạn cuối `candidates`). Response `ApiResponse<RoundStudentBoardDto { maxGroupSize, items: [{ id, code, name, unit, state, topicCode? }] }>`, `state ∈ NoGroup | Reserved | InGroup`. `Reserved` chỉ khác rỗng sau P9a (trước đó luôn không có). Với `InGroup` chỉ lộ "Đã có nhóm" và mã đề tài của **chính GV** nếu là nhóm của họ; nhóm của GV khác không lộ tên đề tài/GV (mặc định bảo vệ riêng tư, hỏi lại nếu canvas muốn khác). Sắp theo mã SV, phân trang.
- Test: GV HD thấy đúng SV của đợt; GV không có vai trò HD hoặc không thuộc đợt bị chặn; Giáo vụ/SV 403; tìm theo mã/tên không phân biệt hoa thường/dấu; số lượng khớp `RoundDto.studentIds`.
**Frontend:** `app/(protected)/gv/dot/[id]/page.tsx` (mẫu như `giao-vu/dot/[id]/page.tsx`), `src/features/rounds/components/LecturerRoundPage.tsx` với năm tab dùng `useUrlParam('tab')` (cùng kiểu `RoundDetailPage`: tablist, phím mũi tên):
1. *Tổng quan:* `RoundGantt` (chỉ đọc) + mốc, hạn gửi đề tài, "số đề tài của tôi / min–max" (`GET /topics/mine?roundId` → `LecturerTopicList`, `RoundDto.lecturerLoadMin/Max`), chip vai trò HD/PB/HĐ. Đã có kiểu `LecturerTopicList` (`types/topic.ts` ~288); dùng lại `RoundStatusPill`, `ProgramChip` trong `RoundChips.tsx`.
2. *Đề tài của tôi:* danh sách đề tài trong đợt (bảng của `LecturerTopicsPage` tách thành component nhận `roundId` cố định) + nút "Gửi đề tài" (đợt gắn sẵn, không còn select đợt). Tách form tạo/sửa (component nội bộ `TopicForm` trong `LecturerTopicsPage.tsx`, ~106–255) thành `topics/components/TopicFormDialog.tsx` dùng chung; P9d thêm ô Sinh viên vào đây.
3. *Sinh viên:* bảng từ API mới (mã, tên, đơn vị, trạng thái: chip Chưa có nhóm / Đang được giữ chỗ / Đã có nhóm), tìm kiếm, phân trang.
4. *Đề xuất từ SV:* nhúng `LecturerProposalsPage` với prop `roundId` cố định (hiện tự chọn đợt bằng `useState` ~154); giữ API `GET /topics/proposals?roundId`, `accept`, `reject`.
5. *Thông báo:* `<NoticePanel mode="lecturer" roundId>` (P5): đọc thông báo đợt và gửi cho tất cả nhóm mình hướng dẫn hoặc chọn một vài nhóm.
- `RoundHomePage` nhánh Giảng viên: thẻ đợt/khối đợt đi `/gv/dot/{id}` (thay `?dot=`). Thông báo do backend sinh cho GV đang trỏ `/gv?dot={roundId}` (`Rounds/ReminderRequests.cs` ~80) hoặc `/gv` (`RoundHandlers.cs` ~63, ~95; `NotificationPostRequests.cs` ~167): đổi phần GV sang `/gv/dot/{roundId}`; giữ `/gv?dot=` chạy được (chuyển hướng) cho thông báo cũ. Trang chủ GV còn popup "Soạn thông báo"? OQ-041(i): mặc định bỏ.
- Route `/gv/de-tai`, `/gv/huong-dan` **chưa xóa** ở P7 (P8 xóa).
**Test FE:** chuyển tab giữ `?tab=`; tab Tổng quan (số đề tài, vai trò); tab Sinh viên (3 trạng thái); GV không tham gia đợt thấy trạng thái lỗi 404 của `StatusState`. **Xong khi:** checkbox "Giảng viên: trang `/gv/dot/{id}`" đạt (phần API Sinh viên + thông báo nhóm).

### P8. Đề tài đang hướng dẫn, side panel, huy hiệu Mới (L)

**Backend (mới), ở `TopicsController`, `[Authorize(Roles = AppRoles.Lecturer)]`:**
1. `GET /api/topics/supervised?program=&roundId=` → `ApiResponse<SupervisedTopicsDto { items: [...], programs: string[], rounds: [{id,name,program}] }>`. Mỗi item: `topicId, code, title, roundId, roundName, program, members[{id,code,name}], stages[{ kind: Outline|Midterm|Final|Thesis, state: Submitted|Late|NotSubmitted|NotOpen, submittedAt?, dueDate? }], score? (Điểm KL khi đã xác nhận/công bố theo quyền hiện có ở `GET /topics/{id}/results`), unseenCount, openRequestCount`. Chỉ đề tài `SupervisorId == GV đang đăng nhập`, mọi đợt Running và Finished mà GV từng hướng dẫn (lọc được). `state`: dựa `TopicSubmission` (`Late`, `CreatedAt`) + mốc đợt (`RoundMilestone` với `MilestoneKey.Outline/Midterm/Final/Finalize` ứng với `SubmissionKind.Outline/Midterm/Final/Thesis`; `AllowLate`, `LateEndDate`; xem `Submissions/SubmissionRules.cs`, đừng tự viết luật hạn). `openRequestCount` = `RevisionRequest` có `ResolvedAt == null` của đề tài (mọi `Kind`).
2. `GET /api/topics/{id:guid}/supervision` (side panel): tiến độ chặng, danh sách yêu cầu chỉnh sửa mở, 5 sự kiện mới nhất (`TopicHistoryEntry` Category `Bài nộp`/`Nhóm`/… của đề tài), liên kết. 404 khi không phải đề tài của GV.
3. `POST /api/topics/{id:guid}/seen` → đánh dấu đã xem (OQ-041(b) mặc định: mỗi đề tài chỉ có một GVHD nên "theo GV" = "theo đề tài"; đánh dấu khi **mở side panel hoặc mở không gian đề tài**, không có nút riêng). Bảng mới `TopicSeenMarkers (TopicId, UserId, SeenAt)`, khóa chính (TopicId, UserId), migration `AddTopicSeenMarkers` (chỉ tạo). `unseenCount` = số `TopicHistoryEntry` thuộc nhóm sự kiện {nộp bản mới, nộp lại theo yêu cầu, gửi đề xuất} có `CreatedAt > SeenAt` và `ActorUserId != GV`. Upsert idempotent và đơn điệu (`SeenAt = max(cũ, mới)`); hai tab mở cùng lúc không lỗi (bắt vi phạm khóa rồi cập nhật).
4. Không ghi "đã xem" trong `GetTopicHandler` (là truy vấn GET): FE gọi `POST seen` khi GV là GVHD mở side panel hoặc `/de-tai/{id}` (`WorkspacePage.tsx`); lỗi `seen` không chặn trang.
**Frontend:**
- `app/(protected)/gv/dang-huong-dan/page.tsx`, `src/features/outline/components/SupervisedTopicsPage.tsx` (thay `SupervisionPage.tsx`; tái dùng `DataTable`, `supervisionRow`/chip từ file cũ nếu hợp). Lọc chương trình + đợt (`useUrlParam`), bảng: chương trình, đợt, đề tài, thành viên, bốn chặng (chip màu + ngày `dd/mm/yyyy`: đã nộp/trễ/chưa nộp), điểm, huy hiệu "Mới" (số) và "N yêu cầu chờ". Bấm dòng mở `SupervisionSidePanel.tsx` (drawer phải; dùng `CouncilDrawer`/`TemplateDrawer` làm mẫu, hoặc thành phần drawer dùng chung nếu đã tách) gồm tiến độ, yêu cầu mở, 5 sự kiện, nút "Mở không gian đề tài" (`/de-tai/{id}`) và "Gửi thông báo cho nhóm" (mở popup nhỏ dùng `NoticePanel` với nhóm gắn sẵn). Không có nút duyệt/đóng yêu cầu/chấm ở panel (việc thật ở không gian đề tài; giữ RevisionRequest nguyên).
- `menuConfig.ts` Lecturer: một nhóm gồm Trang chủ `/gv`, Đề tài đang hướng dẫn `/gv/dang-huong-dan`, Đề xuất từ SV `/gv/de-xuat`, Phản biện `/gv/phan-bien`, Hội đồng `/gv/hoi-dong`.
- Chuyển hướng: `/gv/de-tai`, `/gv/huong-dan`, `/gv/lich-su` → `/gv/dang-huong-dan`; `/gv/thong-bao/gui` → `/gv` (OQ-041(g)); đổi link nội bộ còn trỏ route cũ: `RoundHomePage.tsx` ~118–121, `WorkspaceHeader.tsx` ~24, `WorkspacePage.tsx` ~110 (`notFoundHref`); xóa `gv/de-tai`, `gv/huong-dan`, `gv/thong-bao/gui` page, `SupervisionPage*`, `SendNoticePage*` (nếu còn); `LecturerTopicsPage` còn dùng làm nguồn tách ở P7 nên xóa cuối.
**Test:** BE (chỉ đề tài của mình, trạng thái chặng đúng với mốc, `openRequestCount`, `unseenCount` tăng khi SV nộp và về 0 sau `seen`, `seen` lặp không lỗi, GV khác 404, AA/SV 403); FE (lọc, huy hiệu, mở panel gọi `seen`, redirect). **Xong khi:** hai checkbox GV (trang Đề tài đang hướng dẫn; bỏ mục sidebar GV) đạt.

### P9. Giữ chỗ Sinh viên và form gửi đề tài (L, lớn nhất)

Hiện **chưa có** thực thể/endpoint giữ chỗ (PDR-068 mới là quyết định). Làm theo bốn gói con, mỗi gói một PR/commit; P9d phụ thuộc P7. Email chỉ làm sau khi OQ-033(c) được chốt.

#### P9a. Entity, migration, API gửi đề tài kèm Sinh viên (BE)
- `TopicReservation` (Domain/Entities/Topics): `Id, TopicId, RoundId, StudentId, Status (Pending|Confirmed|Declined|Expired|Cancelled|Superseded), CreatedById, CreatedAt, RespondedAt?`. Index: duy nhất `(TopicId, StudentId)` có `HasFilter("\"Status\" = 'Pending'")` (enum lưu chuỗi như `IX_ThesisTopics_ActiveGroupId` trong `ApplicationDbContext.cs` ~264); chỉ mục `(RoundId, StudentId, Status)`. Chốt chặn cuối cho "một SV một nhóm" là chỉ mục duy nhất có sẵn `GroupMember (RoundId, StudentId)`. Migration `AddTopicReservations` (chỉ tạo). Ràng buộc nghiệp vụ nằm ở handler, không chỉ DB.
- Mở rộng `TopicInputDto` thêm `ReservedStudentIds: List<Guid>?` (ID, không dùng mã vì FE chọn từ danh sách P7); sửa FE `TopicInput` ở `types/topic.ts` cùng lúc. `POST /api/topics` và `PUT /api/topics/{id}` (đã `[Authorize(Roles = Lecturer)]`) xử lý: thêm lời mời mới, hủy lời mời `Pending` bị bỏ; **không** gỡ được SV đã `Confirmed` (409). Trong một transaction.
- Kiểm tra (400/403/404/409): GV phải có vai trò Hướng dẫn (PDR-070) → 403; trong mốc "GV gửi đề tài" (`TopicRules.SubmitBlocker`) → 409 ngoài hạn; SV không thuộc đợt → 400; trùng SV trong danh sách → 400; số SV (đã xác nhận + giữ chỗ Pending) vượt `round.MaxGroupSize` → 400; SV đã có nhóm/ghi danh/đề xuất đang hoạt động → 409 (không được chọn); SV đang được giữ chỗ ở đề tài khác → **cho phép** (PDR-079), trả cảnh báo trong response (`warnings[]`). Hai GV cùng lúc mời một SV là hợp lệ (ai được xác nhận trước thắng, P9b).
- Số chỗ: `RegisterTopicHandler`/`TopicRules` phải tính cả giữ chỗ `Pending` khi kiểm tra chỗ trống (SV khác ghi danh không chiếm chỗ đang giữ) và `TopicDto` thêm `reservedCount`, `openSeats` (PDR-068 mục 5). Xóa/hủy đề tài → hủy giữ chỗ `Pending` (`Cancelled`) và báo SV.
- Lịch sử `TopicHistoryEntry` (Category `Nhóm`) cho mọi chuyển trạng thái; thông báo trong ứng dụng cho SV (`Notification` kind mới `reservation`, Href tới màn xác nhận) — dùng cùng cơ chế gửi như `NotificationPostRequests.cs`.
- Hằng `ThesisGroup.MaxMembers = 2` còn sót: không dùng cho giữ chỗ.
- Test: tất cả mã lỗi ở trên, `PUT` thêm/bớt, đồng thời hai GV mời cùng SV (chỉ sinh hai bản `Pending`, không lỗi), vượt số chỗ khi hai yêu cầu đồng thời (một thành công, một 409/400; `[PostgresFact]`), `reservedCount/openSeats`. Ghi danh SV khác vào chỗ trống test ở P9b (phụ thuộc câu G1).

#### P9b. Sinh viên xác nhận/từ chối (BE + FE tối thiểu)
- `GET /api/topics/reservations/mine?roundId` (`[Authorize(Roles = Student)]`), `POST /api/topics/reservations/{id:guid}/confirm`, `POST …/{id}/decline` (cùng quyền; chỉ chính SV được mời, người khác 404/403). Chỉ trong thời gian đăng ký (mốc "Công bố đề tài · SV đăng ký", `TopicRules.RegistrationOpen`); ngoài hạn 409.
- **Mô hình nhóm (câu G1 mục 5, phải chốt trước khi code):** code hiện chỉ cho cả nhóm nhận trọn đề tài (`topic.GroupId`), không có "vào nhóm có sẵn". Phương án mặc định theo PDR-068 mục 3–4: SV xác nhận đầu tiên tạo `ThesisGroup` (đại diện là SV đó) và gán `topic.GroupId`, đề tài `Registered`; SV xác nhận sau được thêm `GroupMember` vào nhóm đó; chỗ còn trống (Max − thành viên − Pending) mở cho SV khác: mở rộng `RegisterTopicHandler` cho phép SV chưa có nhóm (đi một mình hoặc kèm thành viên vừa đủ chỗ) vào nhóm sẵn có của đề tài giữ chỗ. SV đã có nhóm chưa có đề tài (nhóm giữ lại sau hủy ghi danh, PDR-047) coi là "đã có nhóm": không mời được, xác nhận → 409. Lời mời chỉ hiện và xác nhận được sau khi đợt công bố đề tài (`RegistrationOpen` cần `TopicsPublishedAt`).
- `confirm` **idempotent và chống đua**: trong một transaction khóa dòng (hoặc điều kiện cập nhật có `WHERE Status='Pending'`), kiểm SV chưa có nhóm, đề tài còn chỗ (`confirmed + pending khác ≤ MaxGroupSize` đã được giữ cho SV này); tạo `ThesisGroup`/`GroupMember`/`TopicRegistration` bằng **cùng đường mã** với `RegisterTopicHandler` (tách hàm dùng chung, không sao chép), đặt đề tài `Registered` (PDR-068 mục 3); các lời mời `Pending` khác của SV đó chuyển `Superseded` và GV tương ứng được báo. Gọi `confirm` lần hai trả kết quả hiện tại (200 hoặc 409 rõ ràng), không tạo nhóm thứ hai. Bắt vi phạm khóa duy nhất để trả 409 thay vì 500.
- `decline`: `Declined`, chỗ trả lại, GV nhận thông báo; idempotent.
- FE tối thiểu (SV là vòng sau, chỉ làm đủ để luồng chạy): thẻ lời mời ở `/sv/don-dang-ky` hoặc theo `Href` của thông báo, hai nút Xác nhận/Từ chối với toast; không làm lại trang SV. Hỏi người dùng nếu canvas có màn "Lời mời giữ chỗ" (`DonDangKy`).
- Test: xác nhận, từ chối, hai SV cùng tranh một chỗ, hai đề tài cùng mời một SV (chỉ một xác nhận thành công), SV khác ghi danh vào chỗ còn lại, người khác gọi → 403/404, hết hạn → 409, gọi lặp; các ca đồng thời dùng `[PostgresFact]`.

#### P9c. Hết hạn, tác vụ nền, cảnh báo Trang chủ
- Hết hạn = cuối ngày kết thúc mốc "Công bố đề tài · SV đăng ký" (23:59 giờ Việt Nam, PDR-064). Làm hai lớp: (1) **tính lười** khi đọc/ghi: `Pending` mà quá hạn coi như `Expired` trong mọi truy vấn và `confirm` (409); (2) tác vụ nền `ReservationExpiryJob` (đăng ký ở `Program.cs` như `MilestoneReminderJob`, quét 5 phút) cập nhật `Expired`, ghi lịch sử (tác nhân "Hệ thống"), thông báo GV. Cập nhật có điều kiện `WHERE Status='Pending'` để nhiều worker/lặp lại không nhân đôi thông báo. **Đã kiểm 06/12:** không có job "đóng đăng ký" (PDR-064 mục 3–4 chưa có code; đóng đăng ký đang tính lười qua `TopicRules`). Ghi nhận vào PR, không làm PDR-064 trong gói này khi chưa hỏi. Mốc đăng ký chưa có ngày kết thúc thì lời mời không hết hạn (khớp `RegistrationOpen`).
- `AttentionAlertKinds.ReservationExpiring` ở P3: đếm lời mời `Pending` mà mốc đăng ký kết thúc trong ≤ `ReservationExpiringDays` ngày (OQ-041(c) mặc định 2 ngày); target `/giao-vu/dot/{id}?tab=sinh-vien`. Thêm test.
- Test: ranh giới 23:59 (trước/sau), job chạy hai lần, job và `confirm` chạy đồng thời.

#### P9d. Form gửi đề tài có ô chọn Sinh viên (FE)
- `TopicFormDialog.tsx` (tách ở P7) thêm `StudentPicker.tsx`: ô tìm theo mã/tên gọi `GET /api/rounds/{id}/students/status?search=` (debounce, giữ lại lựa chọn), dòng gợi ý có chip trạng thái: *Chưa có nhóm* (chọn được), *Đang được giữ chỗ ở đề tài khác* (chọn được, cảnh báo ngay dòng), *Đã có nhóm* (disable kèm lý do); tối đa `maxGroupSize` (hiện "k/n", disable khi đầy); chip SV đã chọn gỡ được; gửi `reservedStudentIds`. Combobox: padding phải đủ, chevron canh giữa (DESIGN lưu ý 06/12). Lỗi 400/409 từ BE hiện tại ô.
- Test: tìm, ba trạng thái, giới hạn số, gửi đúng body, hiển thị cảnh báo giữ chỗ khác.
**Xong P9 khi:** checkbox G8.5 form gửi đề tài có ô chọn SV và phần giữ chỗ của dòng "Cần xử lý" đạt; ba checkbox G3.4 (PDR-068) đạt, trừ phần email nếu OQ-033(c) chưa chốt (giữ `[ ]` kèm ghi chú); test `[PostgresFact]` ở P9a–c xanh trên PostgreSQL local.

### P10. Dọn và đồng bộ tài liệu (S)

1. `grep` xóa component, test, service demo không còn dùng (`SendNoticePage`, `SupervisionPage`, `ExportTopicsDialog`, `topicExport`, hàm CSV ở `statisticsData.ts`); riêng `ReviewerAssignmentPage`/`CouncilBoardPage` (không còn route từ P1) là việc riêng: chuyển 23 ca test của chúng sang `ReviewerPanel`/`CouncilPanel` chế độ nhúng rồi bỏ chế độ không nhúng (ô chọn đợt, `?dot=`, `router.replace`) khỏi hai Panel; dọn `roundDemoService`/`topicDemoService`/seed nếu có nhánh cho API đã đổi (phải giữ khớp hợp đồng thật; không để demo lệch API).
   - Đã làm ở P6b: xóa `topics.csv`, `registrations.csv`, `grades.csv` và `StatisticsExport`, `ExportTopicsDialog`, `topicExport`.
2. `app/frontend/src/features/*/index`/export dư; `docs/DESIGN/01-sitemap.md` (route mới/cũ), `03-dac-ta-man-hinh.md`; PDR-079 thêm ghi chú "Đã triển khai"; đóng OQ-041/042 đã chốt.
3. Tick checkbox G8.5 trong `MVP-COMPLETION-PLAN.md` (từng dòng đủ bằng chứng; dòng còn thiếu giữ `[ ]` kèm ghi chú), cập nhật số liệu tiến độ hiện hành nếu có.
4. Chạy toàn bộ: backend `dotnet test`, frontend typecheck/lint/test/build/format:check.


**Trạng thái 2026-12-07:** P1–P9 đã triển khai trên `phuc` (xem ghi chú từng PDR và checkbox G8.5). P10 đã làm: chuyển test của `ReviewerAssignmentPage`/`CouncilBoardPage` thành `ReviewerPanel.test.tsx`/`CouncilPanel.test.tsx`, bỏ chế độ không nhúng (ô chọn đợt, `?dot=`, `router.replace`) khỏi hai Panel; xóa `SendNoticePage`, `SupervisionPage`, `ExportTopicsDialog`, `topicExport`, CSV lẻ. Còn để lại: `roundDemoService`/`topicDemoService` chỉ dùng cho test (chưa có trường giữ chỗ, seen); test `[PostgresFact]` cho giữ chỗ chưa có vì không có PostgreSQL local; email giữ chỗ (OQ-033(c)).
---

## 5. Điều kiện/giả định cần người dùng xác nhận

| Mã | Câu hỏi | Phương án mặc định đề xuất | Chặn gói |
| --- | --- | --- | --- |
| OQ-041(a) | Sự kiện chính xác, thứ tự, thời gian giữ của "Mới cập nhật" | Bốn loại ở P4, 7 ngày, tối đa 10, tự biến mất khi hết điều kiện, không lưu bảng riêng | P4 |
| OQ-041(b) | "Chưa xem" của huy hiệu Mới | Theo đề tài/GV (một GVHD), đánh dấu khi mở side panel hoặc không gian đề tài | P8 |
| OQ-041(c) | Ngưỡng "sắp hết hạn", nộp trễ đếm theo chặng nào, còn hiện sau khi xử lý | 2 ngày; mọi chặng nộp có `Late`; hết khi GV đã nhận xét/duyệt bản đó | P3, P9c |
| OQ-041(d) | Cấu trúc zip, tên PDF, đề tài chưa có bản cuối | `ho-so-dot-{slug}.zip` / `ho-so-dot.xlsx` / `tep/{ma-de-tai}/{ten-goc}.pdf`; thiếu bản cuối thì không tạo thư mục | P6 |
| OQ-041(e) | Cách chọn nội dung xuất (đề xuất tạm) | Ô tick như PDR-079; chỉ sheet → `.xlsx`; ít nhất một mục | P6 |
| OQ-041(f) | GV gửi thông báo ở đợt Nháp/Kết thúc | Không (BE đã trả 404/409; UI khóa kèm lý do); Giáo vụ cũng vậy | P5 |
| OQ-041(g) | Route cũ chuyển hướng về đâu | Bảng ở P1 và P8 | P1, P8 |
| OQ-041(i) | Trang chủ GV còn popup "Soạn thông báo" | Bỏ (đã có tab Thông báo và side panel) | P7 |
| OQ-042(a) | `NoGroup`, `Ineligible` có tính chưa xác nhận | Không tính | P6 |
| OQ-042(b) | Đề tài đã hủy/bị hủy đăng ký | Không tính (cùng nhóm không có điểm) | P6 |
| OQ-042(c) | Đợt không có đề tài đã xác nhận nào mà đòi điểm/PDF | 409 với `unconfirmedCount = 0` | P6 |
| OQ-042(d) | Hủy xác nhận sau khi đã xuất | Chỉ ghi `RoundAuditEntry`, không ghi cảnh báo vào tệp | P6 |
| OQ-042(e) | 409 trả danh sách đầy đủ hay tối đa N | Tổng + tối đa 50 mã | P6 |
| OQ-033(c) | Hạn liên kết email giữ chỗ và cách nhắc | Chưa làm email; chỉ in-app (P9b) cho tới khi chốt | P9b email |
| G1 (mới) | Khi SV xác nhận giữ chỗ thì nhóm hình thành thế nào, và chỗ còn trống mở cho SV khác bằng cách nào (code hiện chỉ cho cả nhóm nhận trọn đề tài) | Xem P9b: SV xác nhận đầu tiên tạo nhóm và làm đại diện, người sau vào nhóm đó; SV khác ghi danh vào chỗ còn lại qua `RegisterTopicHandler` mở rộng | P9b. Cập nhật 07/12: đã làm theo phương án mặc định (phiên điều phối chốt), chưa có xác nhận trực tiếp của người dùng. |
| G2 (mới) | Tab Sinh viên ở `/gv/dot/{id}`: GV chỉ có vai trò PB/HĐ có xem được không; GV có thấy nhóm của GV khác không | Chỉ GV có vai trò HD (403 với vai trò khác); với nhóm của GV khác chỉ hiện "Đã có nhóm" | P7 |
| G3 (mới) | Điểm trong Excel ghi chuỗi `7.13` (luôn dấu chấm, không cộng được) hay ô số (Excel tiếng Việt hiện `7,13`) | Chuỗi dấu chấm, đúng DESIGN/02 | P6 |
| G4 (mới) | Thêm gói NuGet ClosedXML ở backend, đặt API xuất ở `RoundsController`, SV chỉ có UI xác nhận tối thiểu ở P9b | Như P6a, P9b; người dùng không đồng ý thêm gói thì tự ghi OpenXML | P6, P9b. Cập nhật 06/12 P6a: chưa thêm gói nào; Excel tự ghi bằng `System.IO.Compression` (`Common/Export/ExcelCell.cs`), lock file không đổi. |
| G5 (mới, 06/12 P5) — **đã chốt 06/12** | Tab Thông báo của trang đợt Giáo vụ liệt kê "Tôi đã gửi" hay mọi thông báo của đợt kèm người gửi (DESIGN/03)? | Chốt (phiên điều phối, theo PDR-079/DESIGN/03): cả hai, lọc Tất cả / Tôi đã gửi; nút Ẩn chỉ ở Tôi đã gửi; BE trả mọi bài của đợt cho Giáo vụ | P5 (đã xong) |

Kết quả xác nhận ghi lại vào `OPEN_QUESTIONS.md`/PDR trong cùng PR, rồi mới bỏ nhãn tạm trong code.

---

## 6. Rủi ro và kiểm soát

| Rủi ro | Kiểm soát |
| --- | --- |
| **Giữ chỗ: hai GV mời một SV; hai SV tranh một chỗ; xác nhận lặp** | Chỉ mục duy nhất `(TopicId, StudentId)` khi Pending; `confirm` trong transaction, cập nhật có điều kiện `Status='Pending'`, kiểm SV chưa có nhóm và chỗ trống trong cùng transaction; bắt vi phạm khóa trả 409; test đồng thời trên PostgreSQL (SQLite không đủ cho khóa) |
| **Hết hạn giữ chỗ chạy trùng nhiều worker/job và đua với `confirm`** | Tính lười ở mọi đường đọc/ghi + job cập nhật `WHERE Status='Pending'` (idempotent); ghi lịch sử/thông báo chỉ khi cập nhật được dòng; ranh giới 23:59 giờ Việt Nam có test |
| **Xuất hồ sơ: điểm lộ khi chưa xác nhận hết, hoặc người dùng đổi trạng thái giữa chừng** | Kiểm tra và đọc dữ liệu trong cùng một lượt truy vấn (một transaction đọc hoặc kiểm tra lại sau khi đọc); 409 do backend, không chỉ ẩn nút; một hàm luật duy nhất; test gọi trực tiếp |
| Xuất: tệp lớn gây hết RAM, đọc MinIO chậm, tệp mất | Ghi zip thẳng ra response, mỗi lần một tệp; giới hạn/ghi log; `ReadAsync` null không làm hỏng gói (`_khong-doc-duoc.txt`); cân nhắc giới hạn một lần xuất đồng thời mỗi đợt nếu thấy tải nặng |
| Xuất: chèn công thức, zip slip, tên tệp | `ExcelCell.Safe` mọi ô chuỗi; làm sạch tên tệp/thư mục; test với `=HYPERLINK(...)`, `..\`, tên trùng |
| Thêm gói NuGet làm hỏng CI `--locked-mode` | Cập nhật mọi `packages.lock.json` bị đổi cùng PR, chạy `dotnet restore Backend.sln --locked-mode` sau đó |
| Hai migration (P8, P9a) làm song song làm hỏng snapshot | Tạo tuần tự; nhánh sau rebase rồi tạo lại migration của mình, không sửa migration đã áp dụng |
| Bộ đếm Mới sai/nhảy do hai tab | Upsert đơn điệu `max(SeenAt)`, idempotent; đếm theo `CreatedAt > SeenAt` |
| Số liệu thẻ đợt/overview chậm (N+1 theo đợt) | Gộp truy vấn theo đợt, đo trên dữ liệu seed lớn; không thêm gọi API mới ở Trang chủ |
| Bỏ route làm gãy liên kết cũ/thông báo cũ (`Href` trong `Notification`) | Chuyển hướng ở P1/P8; `grep` mọi `Href` do backend sinh (`/gv`, `/sv`, `/de-tai/{id}?tab=…`) chỉ trỏ route còn sống |
| Đổi dấu thập phân làm vỡ test/parse (nhập `7,5`) | Hàm `formatScore` một chỗ; parse nhận cả hai dấu; rà test có chuỗi dấu phẩy |
| Làm lẫn phạm vi SV (vòng sau) | P9b chỉ làm xác nhận/từ chối tối thiểu; còn lại ghi vào OQ |
| Working tree `phuc` có docs chưa commit (PDR-078…) và 8 file `app/` chỉ khác CRLF | Nhờ người dùng commit docs trước; không ghi đè/stash/commit hộ; mỗi gói chỉ `git add` file của mình, kiểm `git diff --ignore-cr-at-eol` |

---

## 7. Hoàn tất mỗi gói

1. Test backend + frontend của gói xanh; lệnh ở mục 0.8; `format:check` đã chạy.
2. Đã đối chiếu hai phía API (ghi method/URL/body/mã lỗi trong mô tả PR); không có `style={{}}`/hex mới.
3. Migration (nếu có) chỉ được tạo, SQL đã review, chưa chạy lên Neon/production.
4. Checkbox G8.5 liên quan được tick (hoặc ghi lý do chưa tick) trong cùng PR; docs/PDR cập nhật.
5. Báo cáo cuối gói: nhánh/commit, file chính đã đổi, test đã chạy và kết quả, các OQ đã dùng phương án mặc định, việc còn lại.
