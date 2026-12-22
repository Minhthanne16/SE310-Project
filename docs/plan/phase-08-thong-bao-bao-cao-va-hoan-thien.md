# Phase 08 — Thông báo, báo cáo và hoàn thiện luồng xuyên suốt

## Mục tiêu

Người dùng nhận đúng việc cần làm; Giáo vụ theo dõi/xuất dữ liệu; toàn bộ một đợt chạy từ mở đến công bố với bằng chứng kiểm thử và vận hành.

## Step P08-S01 — Thông báo và lịch sử nghiệp vụ

> **Cập nhật 2026-12-15 (B10):** cảnh báo Giáo vụ khi nhóm quá hạn nộp báo cáo cuối kỳ hiệu lực đã có (`ReminderRules.FinalOverdueTopics`, test `ReminderWorkflowTests.FinalOverdue*`: ranh giới 23:59/00:00 giờ Việt Nam, chỉ Giáo vụ, không gửi trùng, bản giữa kỳ không thay cuối kỳ, hạn trễ). Chưa tick P08-S01: còn kiểm trình duyệt và hạn riêng theo nhóm.
**Cập nhật 2026-12-15 theo [PDR-084](../decisions/PDR-084-chot-gioi-han-nhom-va-cong-bo-luot-bao-ve.md):** Xác nhận giới hạn nội dung 4.000 ký tự. Còn triển khai cảnh báo và thông báo Giáo vụ khi nhóm thiếu báo cáo cuối kỳ đã hết hạn nộp hiệu lực. Kiểm thử không báo quá hạn trước hạn, khi đang gia hạn và không gửi trùng khi chạy lại.

**Tham chiếu:** [FEATURE — Vận hành](../FEATURE.md), [BUSINESS_RULES — Truy vết](../requirements/BUSINESS_RULES.md), [DESIGN — Chuông/Gửi thông báo](../DESIGN/03-dac-ta-man-hinh.md), [PDR-038](../decisions/PDR-038-an-thong-bao-da-gui-chi-voi-nguoi-gui.md), R14.

**Công việc:**
- [x] Chốt ai gửi/nhận và phạm vi nhóm/đợt; áp dụng PDR-038 cho thao tác ẩn thông báo đã gửi, tách bảng thông báo và trạng thái đọc của từng người nhận.
- [x] Triển khai thông báo thủ công và sự kiện nghiệp vụ quan trọng, gồm sửa mốc đợt (PDR-067/R49); đảm bảo gửi/lưu không tạo bản trùng khi thao tác lặp.
- [x] Cung cấp chuông, danh sách, đánh dấu đã đọc; lịch sử đề tài lọc theo nhóm, bài nộp, phân công, điểm.

**Acceptance criteria:**
- [x] SV chỉ thấy thông báo đúng đợt/nhóm; GV chỉ gửi cho nhóm mình hướng dẫn; Giáo vụ gửi đúng phạm vi đã chọn.
- [x] Ẩn thông báo đã gửi làm mục đó biến mất khỏi “Tôi đã gửi” của chính người gửi, nhưng người nhận vẫn xem được từ các nơi được phép, trạng thái đã đọc và lịch sử gửi không đổi; người khác không ẩn hộ được.
- [x] Mốc đăng ký, duyệt, phân công, đổi điểm, xác nhận và công bố có lịch sử đọc được với người/thời điểm/nội dung.

**Verification:** Test quyền người gửi/người nhận, thao tác gửi lặp, đánh dấu đã đọc và truy vết từ một đề tài mẫu.

**Dependencies:** `CP01`–`CP07`; PDR-038 đã chốt thao tác ẩn phía người gửi.

**Ghi nhận triển khai 2026-12-01 (nhánh `feat/thong-bao-lich-su`, xếp trên `feat/cham-diem-ket-qua`):** bảng `NotificationPosts` (migration `AddNotificationPosts`) giữ nội dung gốc, phạm vi, số người nhận và dấu ẩn phía người gửi; mỗi người nhận vẫn một dòng `Notifications` với trạng thái đọc riêng và `TopicId` của nhóm. `POST /api/notifications/posts` (Id do máy khách sinh, gửi lặp trả lại bài cũ): Giáo vụ gửi sinh viên/giảng viên/cả hai của đợt đang diễn ra, giảng viên chỉ gửi nhóm mình hướng dẫn (403 khi chọn nhóm khác). `GET /api/notifications/posts?roundId=&source=all|giaovu|mine` cho Bảng thông báo (từ 2026-12-06, PDR-079 P5: Giáo vụ với `source` khác `mine` nhận mọi bài của đợt cho tab Thông báo trang đợt), `POST /api/notifications/posts/{id}/hide` chỉ người gửi (người khác 404), `GET /api/topics/{id}/notices` cho tab Thông báo của đề tài. Sự kiện mới: đổi ngày mốc khi đợt đang diễn ra báo theo "Thông báo cho" của mốc trong cùng lần lưu, lưu y nguyên không gửi lại (R49); GV chấp nhận/từ chối đề xuất báo nhóm cùng transaction. Các sự kiện đã có từ trước: mở đợt, ghi danh (thành viên được thêm), đề cương/bài nộp (nhận xét, yêu cầu, duyệt), phân công phản biện, lịch hội đồng, lệch điểm và công bố kết quả (P07). Lịch sử đề tài lọc theo nhóm Trạng thái/Nhóm/Bài nộp/Phân công/Lịch bảo vệ/Điểm ở Chi tiết đề tài của Giáo vụ; ghi danh, duyệt đề cương, phân công, nhập/sửa điểm, xác nhận và công bố có test lịch sử (`GroupRegistrationTests`, `OutlineWorkflowTests`, `ReviewerAssignmentWorkflowTests`, `ScoreWorkflowTests`). Frontend: trang `/giao-vu/thong-bao/gui`, `/gv/thong-bao/gui` (soạn, Tôi đã gửi, hộp xác nhận "Ẩn khỏi danh sách đã gửi của bạn"), Bảng thông báo Trang chủ và tab Thông báo của Không gian đề tài dùng API thật. Bằng chứng: `NoticeWorkflowTests`, `NotificationApiTests`, `TopicWorkflowTests` (backend 527/527 trên PostgreSQL 17 ngày 2026-12-01); frontend `SendNoticePage.test.tsx`, `roundApiService.test.ts`, `WorkspacePage.test.tsx`. Chưa kiểm thử E2E qua trình duyệt.

**Sửa theo review PR #56 (2026-12-01):**
- Thông báo đổi mốc giờ kèm hạn trễ: "nộp trễ đến dd/MM/yyyy" khi mốc cho nộp trễ, "không còn nhận nộp trễ" khi vừa tắt. Chỉ đổi `LateEndDate` hoặc `AllowLate` cũng gửi thông báo (`NoticeWorkflowTests.ChangingOnlyTheLateDeadlineNotifiesTheNewLateDate`).
- "Tôi đã gửi" phân trang bằng `offset`: `GET /api/notifications/posts?...&limit=&offset=` và nút "Tải thêm (n bài cũ hơn)". Ẩn xong vẫn giữ các bài đã tải, nên người gửi tìm và ẩn được mọi bài cũ (`NoticeWorkflowTests.SentListPagesWithOffsetSoOldPostsStayReachable`, `SendNoticePage.test.tsx`).
- Nhánh đã merge lại `feat/cham-diem-ket-qua` (đã có `main` và #54). Migration `AddNotificationPosts` được tạo lại sau `AddTopicResults` và có cùng nội dung.

**Ghi nhận triển khai 2026-12-01 — [PDR-077](../decisions/PDR-077-nhac-han-va-nhac-thu-cong-trong-dot.md) (chưa tick mục nào):** thêm nhắc trước hạn tự động và hai thao tác nhắc thủ công của Giáo vụ, lưu `ReminderDispatches` để không gửi lặp. Chưa có thông báo khi mốc mở, hết hạn (thông báo đổi mốc và gửi/ẩn thông báo thủ công do P08-S01 ở phần trên; OQ-040). Nhắc trước hạn tự động dùng lại `Notification` và loại `deadline` của hạ tầng thông báo, độc lập với thông báo đổi mốc, nên một lần đổi ngày mốc và một lần nhắc có thể cùng tới một người.

## Step P08-S02 — Thống kê và xuất dữ liệu

**Tham chiếu:** [FEATURE — Kết quả/Vận hành](../FEATURE.md), [DESIGN — Thống kê/Kết quả/Đề tài](../DESIGN/03-dac-ta-man-hinh.md).

**Công việc:**
- [x] Xác định mẫu xuất danh sách đề tài/bảng điểm, cột, phạm vi quyền và thời điểm dữ liệu; không suy từ file canvas. *(Hai danh sách theo DESIGN/03 từ 17/11; bảng điểm và phân bố theo [PDR-078](../decisions/PDR-078-bang-diem-va-phan-bo-diem.md), người dùng chốt 2026-12-02.)*
- [x] Triển khai thống kê trạng thái đề tài, 6 chặng, tải GV, phân bố điểm từ dữ liệu bền vững.
- [x] Xuất file an toàn (giá trị văn bản không được thực thi như công thức), giữ nhất quán với lọc/đợt và quyền công bố.

**Acceptance criteria:**
- [x] Số liệu tổng khớp danh sách chi tiết; đợt rỗng/đầu đợt hiển thị rõ; bảng điểm xuất khớp kết quả đã xác nhận/công bố theo quyền.
- [x] Người không có quyền không tải được file qua API trực tiếp; dữ liệu CSV/Excel có nội dung bắt đầu `=`, `+`, `-`, `@` không chạy thành công thức.

**Verification:** Đối chiếu thủ công bộ dữ liệu test có 1/2 SV, nhiều trạng thái; mở file xuất và kiểm tra quyền.

**Dependencies:** `CP03`, `CP07`.

**Ghi nhận triển khai 2026-11-17 — P08-S02 (chưa hoàn tất CP07):**
- Trang `/giao-vu/thong-ke` lấy dữ liệu thật theo đợt qua `GET /api/statistics/{roundId}`: số đề tài theo trạng thái, bằng chứng hoàn thành 6 chặng, tải GV hướng dẫn theo định mức của đợt, danh sách chi tiết và sinh viên tham gia. `snapshotAt` là thời điểm máy chủ tổng hợp lần tải gần nhất; nút Làm mới yêu cầu dữ liệu lại. Đợt Nháp/rỗng được hiển thị rõ thay vì dùng dữ liệu mẫu.
- Danh sách đề tài xuất theo bộ lọc trạng thái/tìm kiếm/GV của đợt đang chọn, gồm **Mã, Tên đề tài, Lĩnh vực, GV hướng dẫn, Nhóm, Nguồn, Trạng thái, Tiến độ khóa luận**. Danh sách đăng ký xuất toàn đợt, mỗi SV một dòng, gồm **MSSV, Họ tên, Lớp, Mã đề tài, Tên đề tài, GV hướng dẫn, Trạng thái đăng ký**. Mẫu cột theo phần **Chi tiết đợt → Tab Đề tài → Popup xuất Excel** của [DESIGN/03](../DESIGN/03-dac-ta-man-hinh.md), không lấy từ artboard. Excel dùng dữ liệu đang hiển thị ở lần tải gần nhất; API CSV truy vấn dữ liệu mới tại thời điểm yêu cầu xuất.
- Chỉ vai trò **Giáo vụ** được truy cập `/api/statistics/{roundId}` và các endpoint xuất `topics.csv`, `registrations.csv`, `grades.csv`, kể cả gọi API trực tiếp. Cả CSV UTF-8 BOM và Excel đều vô hiệu hóa chuỗi có tiền tố công thức `=`, `+`, `-`, `@` (kể cả khoảng trắng/ký tự điều khiển đầu ô).
- **Chưa nghiệm thu phân bố điểm và xuất bảng điểm:** CP07 chưa lưu đủ phiếu chấm và kết quả xác nhận/công bố trong DB. `grades.csv` trả **409 Conflict** cho Giáo vụ và vẫn từ chối **401/403** đối với người không có quyền; UI thông báo thiếu dữ liệu và vô hiệu hóa xuất điểm. Sau CP07 cần chốt các cột bảng điểm, nguồn điểm theo từng SV, thời điểm chốt và phạm vi xem theo trạng thái xác nhận/công bố trước khi bật xuất.
- **Audit 29/11:** `TopicApiTests.StatisticsAndAllExportsRequireAcademicAffairsOverHttp`, `StatisticsTotalsAndCsvMatchPersistedGroupsAndFilters`, `StatisticsExportTests` đạt trong full backend 492/492 trên PostgreSQL 17; `xlsx.test.ts` đạt trong FE 607/607 với 2 worker. `NotificationApiTests` đã kiểm tra phạm vi cá nhân, giới hạn, ID ngoài quyền và đánh dấu đã đọc lặp. Các tiêu chí bao gồm chức năng gửi/ẩn/lịch sử, bảng điểm và E2E còn để mở; chưa xác minh trực quan file xuất hoặc quy trình qua trình duyệt.

**Ghi nhận triển khai 2026-12-02 — bảng điểm và phân bố điểm ([PDR-078](../decisions/PDR-078-bang-diem-va-phan-bo-diem.md), nhánh `feat/thong-ke-bang-diem`):**
- `GET /api/statistics/{roundId}` trả thêm `grades` (mỗi SV của đề tài Đã xác nhận/Đã hoàn tất một dòng) và `gradeDistribution` (đếm theo năm mức xếp loại của đợt, trung bình/cao nhất/thấp nhất); bỏ `gradesAvailable`. `grades.csv` trả bảng điểm 17 cột thay cho 409, đợt chưa có kết quả xác nhận chỉ có dòng tiêu đề. Excel và CSV dùng chung tập dòng này, nên phân bố, tệp xuất và màn kết quả cùng số liệu.
- Trang `/giao-vu/thong-ke`: khối "Phân bố điểm khóa luận" và hai nút "Excel bảng điểm", "CSV bảng điểm" (vô hiệu khi chưa có đề tài được xác nhận). *(2026-12-06: hai nút này và nút "Xuất danh sách" ở tab Đề tài sẽ bỏ, gộp vào "Xuất hồ sơ đợt" theo [PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md); việc nằm ở MVP-COMPLETION-PLAN G8.5.)*
  *(2026-12-06 14:41: điểm và báo cáo cuối kỳ trong "Xuất hồ sơ đợt" chỉ xuất khi đã xác nhận hết đề tài của đợt, API trả 409 nếu chưa; xem PDR-079 mục 4, G8.5.)*
- Bằng chứng: `ScoreWorkflowTests.GradebookAndDistributionCoverOnlyConfirmedOrPublishedTopics` (nhóm 2 SV khác điểm, đề tài công bố, đề tài chỉ Đã cho điểm và đề tài chưa chấm bị loại, điểm khớp `GET /api/topics/{id}/results`, tiêu đề `=HYPERLINK(…)` được vô hiệu hóa trong CSV), `EmptyRoundHasNoGradesAndZeroDistribution`, `TopicApiTests.StatisticsAndAllExportsRequireAcademicAffairsOverHttp` (401/403 cho cả bốn route, Giáo vụ tải `grades.csv` 200); frontend `statisticsData.test.ts` (cột, định dạng, Excel giữ `=`/`@` là chữ), `StatisticsPage.test.tsx`. Chưa mở thử tệp bằng Excel thật và chưa chạy qua trình duyệt với dữ liệu đợt thật.

## Step P08-S03 — Kiểm thử xuyên suốt và chuẩn bị vận hành

**Tham chiếu:** [VISION](../product/VISION.md), [NON_FUNCTIONAL](../requirements/NON_FUNCTIONAL.md), [NEON](../NEON.md). Đánh giá chịu tải theo PDR-046 được để sau phase này.

**Công việc:**
- [ ] Chạy kịch bản một đợt từ tạo tài khoản đến công bố cho nhóm 1/2 SV và các ngoại lệ đã chốt; kiểm tra vai trò trực tiếp ở backend.
- [ ] Kiểm tra dữ liệu và quyền qua luồng UI→API→DB trên môi trường test; xác nhận bài nộp, điểm và lịch sử còn đúng sau khởi động lại ứng dụng.
- [ ] Kiểm tra CI, build, migration SQL, cấu hình email/storage/DB, secret và hướng dẫn vận hành; loại kho demo khỏi các luồng đã nghiệm thu. *(2026-12-19, một phần: CI xanh trên PR #75/#76, [DEPLOY.md](../DEPLOY.md) nêu cấu hình production/email/storage/DB, tạo Giáo vụ đầu tiên và danh sách kiểm tra; còn thiếu kiểm tra migration SQL trên bản sao dữ liệu thật và thử gửi thư/tệp trên môi trường đích.)*
- [ ] Rà lại `docs/CONTENT.md`, `OPEN_QUESTIONS.md`, quyết định và màn hình để không còn khác hệ thống đã giao.

**Acceptance criteria:**
- [ ] Một đợt có thể theo dõi từ ghi danh đến công bố mà bảng tính không là nguồn dữ liệu chính; lịch sử giải thích được các thay đổi trọng yếu.
- [ ] Tất cả tiêu chí chức năng đã chốt có bằng chứng kiểm thử; tài liệu vận hành nêu đúng môi trường, cấu hình cần thiết và giới hạn còn lại.

**Verification:** Chạy lệnh phù hợp trong `AGENTS.md`/`README.md`, luồng UI→API→DB trên môi trường test và test quyền; không thử trên database chung/production. Audit 29/11: PostgreSQL suite 492/492 và FE 607/607 với hai worker; SQL idempotent lỗi, production build frontend chưa đạt, kiểm tra tĩnh còn R51; harness E2E chưa khởi động browser thành công và lượt chạy lại bị nền tảng từ chối trước thực thi. Xem [báo cáo audit](AUDIT-2026-11-29.md). Giữ toàn bộ checkbox nghiệm thu CP08 mở.

**Dependencies:** `CP01`–`CP07`; OQ-007/PDR-046 không chặn checkpoint chức năng này.

**Kiểm chứng bổ sung 30/11/2026 — R01:** Đã thêm dấu `;` cho raw SQL trong `AddThesisFinalization`; backend Release build đạt, script idempotent chạy hai lần trên PostgreSQL 17 test (`ON_ERROR_STOP=1`), đều exit 0; lịch sử có 26 migration. Chưa kiểm thử nâng cấp với dữ liệu cũ hoặc rollback. Giữ P08-S03 và CP08 chưa tick.

**Kiểm chứng Neon 01/12/2026:** Branch thử nghiệm nâng cấp 4→26 migration đạt; đã tạo branch snapshot trước nâng cấp và áp lên `main` bằng kết nối direct. Đọc lại `__EFMigrationsHistory` trên `main`: 26 dòng, không pending. DB chưa có bản ghi `Products`/`Users`; chưa kiểm thử rollback hoặc luồng end-to-end, nên P08-S03 và CP08 vẫn mở.

**Đối chiếu lại 01/12/2026 (chưa tick mục nào):** `dotnet test` 544 đạt, 39 ca PostgreSQL bỏ qua; frontend 670/670, typecheck, lint, build đạt. Kết quả đã lưu trong database nhưng `grades.csv` vẫn trả 409, phân bố điểm và `topicsScored`/`topicsWithDeviation` của Trang chủ vẫn trống. Điểm sửa chỉ nằm trong nhật ký phiếu, chưa vào lịch sử đề tài. `/giao-vu/ket-qua`, `/giao-vu/thong-bao/gui`, `/gv/thong-bao/gui`, `/gv/lich-su` vẫn là trang giữ chỗ, trong khi nhiều liên kết và câu hướng dẫn đang trỏ tới `/giao-vu/ket-qua`. Xem thêm lỗi lộ điểm ở [Phase 07](phase-07-cham-diem-va-ket-qua.md).

## Checkpoint CP08 — Hoàn thiện sản phẩm mục tiêu

**Trang công khai PDR-081 (xác nhận 09/12 sau merge):** `/` là trang giới thiệu UIT và tra cứu đề tài hoàn tất; API ẩn danh chỉ trả bốn trường cơ bản. Products và endpoint mẫu đã gỡ theo PDR-080/OQ-026. Chưa tick P08-S03/CP08 vì chưa nghiệm thu luồng E2E ba vai trò và dữ liệu thật trên môi trường cô lập.

**Kiểm tra CI 10/12/2026 tại HEAD `96d8259` và thay đổi local:** GitHub Actions run `48448666787` chỉ lỗi ở `Frontend CI` bước `npm audit --omit=dev --audit-level=high` do `exceljs@4.4.0` kéo `unzipper@0.10.14` (GHSA-2756-j7rr-9464). Ghim `unzipper@0.12.5` bằng npm override; các import ExcelJS ở frontend dùng browser bundle để build không kéo module S3 tùy chọn. `npm ci`, audit production (0 High, 6 Moderate), 706/706 test frontend, typecheck, lint và format đạt trên máy local. Build local chưa chạy hết vì mạng không tải được hai Google Fonts; build trên run CI cũ đã đạt. Chưa có run CI cho thay đổi chưa commit; P08-S03/CP08 giữ mở do các cổng nghiệm thu khác chưa đạt.

**Đối chiếu 02/12/2026, HEAD `9476c1c`:** 6/20 ô đã tick, đều thuộc P08-S01; không tick thêm. P08-S02 (0/5), P08-S03 (0/6) và CP08 (0/3) còn mở do `grades.csv` trả 409, thiếu phân bố điểm/E2E ba vai trò, build mới lỗi EPERM với `.next`, backend test mới bị cache `obj` chặn. PR #58 đang conflict và chưa nằm trong HEAD; nhắc hạn của PR không được tính là đã hoàn thành trên `main`. Xem [audit 02/12](AUDIT-2026-12-02.md).

- [ ] Ba vai trò thực hiện được phần việc của mình trong một đợt trọn vẹn.
- [ ] Không còn màn nghiệp vụ nghiệm thu chỉ dùng dữ liệu giả, stub hoặc trạng thái “Đang xây dựng”.
- [ ] Các câu hỏi mở ảnh hưởng sản phẩm đã có quyết định và test; giới hạn còn lại được ghi rõ, không trình bày như đã hoàn thành.

**Ghi chú 10/12/2026** (nhánh `feat/phan-4-hoan-thien`): đã sửa QA-03/06/15/16, thêm test quyền, migration và PostgreSQL trong CI. Không tick thêm mục nào của Phase 08; CP08 chưa đạt. Bằng chứng và phần còn mở ở [kế hoạch phần 4](hoan-thien-sau-qa-2026-12-09/04-thong-bao-bao-cao-va-nghiem-thu.md).

> **Ghi chú 2026-12-19 ([PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md)):** Href thông báo gửi Sinh viên đổi sang `/sv/dot/{id}` và `/de-tai/{id}`; thêm `GET /api/rounds/{id}/members`. Không tick thêm mục Phase 08; nghiệm thu giao diện thật ở G8.6.
