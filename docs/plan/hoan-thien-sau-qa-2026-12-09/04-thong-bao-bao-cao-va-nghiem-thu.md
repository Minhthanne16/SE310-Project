# Phần 4/4 — Hoàn thiện thông báo, báo cáo, kiểm thử và nghiệm thu MVP

**Ngày lập:** 09/12/2026. **Trạng thái:** đang triển khai (cập nhật 10/12/2026).

Nguồn: [QA](../QA-2026-12-09.md) QA-03/06/15/16, §3–7; [Phase 08](../phase-08-thong-bao-bao-cao-va-hoan-thien.md), [MVP G8](../MVP-COMPLETION-PLAN.md), [plan PDR-079](../dot-gv-giao-vu-06-12.md), PDR-038/056/064/071/073–081, OQ-033/035/039–042. Tuân theo [quy ước phần 1](01-nen-tang-va-dot.md).

## 1. Mục tiêu, phụ thuộc và cách chia việc

Đóng khoảng trống giữa suite đã xanh và đợt chạy thật: đúng người nhận, đúng link/bộ lọc, xuất được hồ sơ với dữ liệu/lỗi thực, kiểm quyền và nâng cấp an toàn, rồi nghiệm thu ba vai trò.

- D01/D02/D03/D05 chuẩn bị và sửa độc lập sau A04, khi contract liên quan đã đối chiếu; riêng mặc định tạm phải qua A02 trước khi thay đổi nghiệp vụ.
- D04 phụ thuộc bộ dữ liệu C09/C10a và quyết định export; C10b kiểm file sau D04. D06 chờ OQ email, không trì hoãn fix giữ chỗ trong ứng dụng.
- D07/D08/D09 chạy sớm cùng các phần khác để phát hiện blocker; chạy lại đúng phạm vi sau các thay đổi tương ứng.
- D10 ổn định vận hành/route/UI; D11 chạy E2E trên candidate commit đủ task; D12 đối chiếu checklist và đề xuất nghiệm thu.
- Không đặt lịch ngày hoàn thành khi chưa có người nhận việc. Khi team ước lượng, gắn effort cho từng lát cắt sau A01/A04 và quyết định còn mở; không suy ra thời lượng từ phần trăm checkbox.

## 2. Công việc chi tiết

### D01 — Nhắc hạn/lô chồng lấn không mất người nhận (QA-16)

**Loại/ưu tiên/owner:** bug P2, race chưa tái hiện runtime + hoàn thiện nhắc hạn, BE. **Ánh xạ:** P08-S01, G8.1/G2.3; PDR-066/077, OQ-039/040. **Phụ thuộc:** A04/A11/A12; A02/MT09 cho chính sách chưa chốt.

**Đầu việc:** D01a tạo regression hai lô `{A}` và `{A,B}`, sửa idempotency/retry để duplicate A không rollback mất B; D01b kiểm job nhiều worker, nhắc thủ công/ngày Việt Nam và thay đổi mốc. Giữ contract response từng loại: không nhầm báo bỏ qua theo đề tài ở nhắc lệch với 409 nhắc thủ công đợt.

**Acceptance criteria:**

- [x] Hai lô chồng lấn hoàn tất theo cách mỗi khóa/người nhận tối đa một thông báo; A không trùng và B vẫn nhận, không phụ thuộc người dùng tự bấm lại sau 409. Audit/dispatch/notification không lệch nhau khi retry.
- [x] Nhắc tự động chỉ đợt đang diễn ra, trong cửa sổ, bỏ tài khoản vô hiệu hóa, mỗi mốc/ngày kết thúc/người tối đa một lần; đổi hạn được nhắc cho hạn mới, đổi số ngày nhắc không tự gửi lặp. Nhiều worker/restart không làm mất người hợp lệ.
- [ ] Nhắc SV chưa có đề tài, GV HD dưới tối thiểu và nhắc lệch điểm theo đúng quyền/điều kiện đã chốt; ngày Việt Nam kiểm qua nửa đêm. Người nhận, late/supplemental deadline và nội dung còn tạm chỉ đóng khi OQ-039/040 có quyết định và test tương ứng.

*(10/12/2026, nhánh `feat/phan-4-hoan-thien`) `ReminderRepository.TrySendAsync` lưu cả lô, đụng trùng/deadlock thì lưu lại từng người. `ReminderWorkflowTests` (gồm `OverlappingBatchStillSendsToTheRecipientsNotYetReminded`, `DisabledAccountsAreNotReminded`, `ChangingTheReminderDaysDoesNotResendForTheSameDeadline`) và `ReminderConcurrencyTests` trên PostgreSQL 17 đạt. AC3 mở: chờ OQ-039/040.*

**Kiểm chứng:** PostgreSQL barriers cho lô chồng lấn/nhiều worker; assert dispatch+notification+history, HTTP response counts và UI toast. **Phạm vi theo QA:** `ReminderRepository`, `ReminderRequests`, `MilestoneReminderJob`, reminder tests; không bắt mọi unique violation thành thành công.

### D02 — Cảnh báo mở đúng đối tượng và tìm kiếm không bị ghi đè (QA-03/06)

**Loại/ưu tiên/owner:** QA-03 P2, QA-06 P3, FE + BE. **Ánh xạ:** G8.4/G8.5, P02-S03/P08-S03; PDR-079. **Phụ thuộc:** A04, B04–B08 để dữ liệu giữ chỗ có hiệu lực; A02/MT10 nếu đổi ngưỡng cảnh báo.

**Đầu việc:** D02a chốt contract filter trạng thái lời mời/SV và URL link từ overview, sửa tab Sinh viên đọc filter; D02b ngăn response tìm kiếm cũ ở trang đợt GV ghi đè mới. Tên tham số mới chỉ là thiết kế sau đối chiếu hai phía, không suy ra contract từ tên gợi ý trong plan.

**Acceptance criteria:**

- [x] Có nhiều SV nhưng chỉ một Pending sắp hết hạn: click cảnh báo tới đúng đợt/tab và tập SV/lời mời cần xử lý, có trạng thái lọc dễ thấy và gỡ lọc được; không chỉ mở danh sách chung. Count và tập lọc dùng cùng điều kiện hiệu lực/ngưỡng đã chốt.
- [x] Dán URL/reload/back-forward vẫn giữ lọc; query không hợp lệ được xử lý theo contract; người không có quyền không đọc thêm dữ liệu nhờ URL. Các cảnh báo nộp trễ/lệch/chưa xác nhận còn hoạt động.
- [x] Tìm A rồi B, B trả trước A: chỉ B hiển thị; đổi đợt/tab hoặc unmount không cho response cũ ghi state hiện tại; lỗi có retry và không trình bày dữ liệu cũ như kết quả mới.

*(10/12/2026, nhánh `feat/phan-4-hoan-thien`) Link cảnh báo mang `loc=chua-co-de-tai` / `loc=giu-cho`, tab Sinh viên lọc và có nút "Bỏ lọc"; tìm kiếm trang đợt GV bỏ response cũ và có "Thử lại" (`LecturerRoundPage.test.tsx`, 7/7). 11/12/2026: AC1, AC2 đã thử trên trình duyệt với API thật (3 sinh viên, 1 lời mời đang chờ): cảnh báo mở `?tab=sinh-vien&loc=giu-cho` chỉ còn sinh viên đó, reload/back/forward giữ lọc, "Bỏ lọc" và giá trị `loc` lạ hiện đủ 3, 390px không cuộn ngang; cảnh báo còn lại kiểm bằng `OverviewAlertsTests`, `RoundHomePage.test.tsx`; sửa ngày trong câu cảnh báo sang dd/mm/yyyy. Sau review PR #65: danh sách đề tài của đợt trả `reservations` (trước đó bộ lọc "giữ chỗ" ra trống với API thật), cảnh báo đếm theo sinh viên (`TopicReservationTests.StaffTopicListCarriesReservationsAndTheAlertCountsStudents`).*

**Kiểm chứng:** `OverviewAlertsTests`, `RoundParticipantsTab`/home tests, `LecturerRoundPage` deferred promises và browser click alert→filter. **Phạm vi:** `OverviewRequests`, round student status contract, tab Sinh viên, lecturer round search, callers/services/types/tests.

### D03 — Xuất hồ sơ tiếp tục khi một tệp lỗi (QA-15)

**Loại/ưu tiên/owner:** bug P2 theo mặc định tạm đã ghi, BE + QA. **Ánh xạ:** P08-S02/G8.2/G8.5; PDR-079 P6a, OQ-041(d). **Phụ thuộc:** A04/B10; A02/MT11 cho chính sách gói xuất chưa chốt.

**Đầu việc:** phân loại không tìm thấy bytes, lỗi đọc riêng một tệp, storage mất toàn cục và request bị hủy; không `catch` mọi exception rồi báo ZIP thành công. Triển khai hành vi từng loại theo quyết định; giữ nội dung chưa chốt mở dù có test mặc định tạm.

**Acceptance criteria:**

- [ ] Với hai PDF cuối, một tệp đọc được và một tệp trả null hoặc ném lỗi đọc **riêng tệp**, gói còn chứa file tốt; theo phương án tạm hiện có, danh sách lỗi ghi mã/tên trong `tep/_khong-doc-duoc.txt`. Cách ghi cuối cùng phải được xác nhận OQ-041(d).
- [x] Request bị hủy không bị nuốt thành thành công; lỗi toàn hệ thống không bị trình bày là chỉ thiếu một file. Error contract và audit phản ánh đúng kết quả, không lộ path nội bộ/secret.
- [ ] ZIP/XLSX mở được, đường dẫn entry an toàn, không trùng/thoát thư mục do tên file; chỉ xuất bản cuối đúng quyền, không tự kèm đề cương/giữa kỳ hay thay đổi file học thuật gốc.

*(10/12/2026, nhánh `feat/phan-4-hoan-thien`) Một tệp lỗi đọc thì ghi vào `tep/_khong-doc-duoc.txt`; 3 lỗi liên tiếp hoặc không đọc được tệp nào thì trả 503 (`RoundExportTests`). Ngưỡng 3 là tạm. Hủy giữa chừng và lỗi kho lưu trữ đều không ghi nhật ký đã xuất; middleware trả 503 với câu chung, không lộ đường dẫn (`CancellingDuringPackagingIsNotReportedAsSuccess`, `StorageOutageFailsTheExport`); tên tệp không thoát khỏi thư mục đề tài (`FileNamesCannotEscapeTheTopicFolder`). Còn mở: OQ-041(d), mở ZIP/XLSX thật.*

**Kiểm chứng:** `RoundExportTests` có null, exception riêng tệp, hủy và storage toàn cục; HTTP download có dữ liệu thật, giải nén và so bytes. **Phạm vi theo QA:** `RoundExport.WriteFiles`, storage adapter/exception mapping, export tests. Không tự đổi chính sách PO bằng xử lý exception.

### D04 — Cổng xác nhận hết và nội dung hồ sơ đợt

**Loại/ưu tiên/owner:** hoàn thiện/kiểm chứng, cao, BE + FE + QA. **Ánh xạ:** P08-S02, G8.2/G8.5, P07-S02; PDR-078/079, OQ-041(e/h)/042. **Phụ thuộc:** C09/C10a/D03; A02/MT11–12 cho phần chưa chốt. Không chờ C10b vì đó là bước đối chiếu XLSX sau D04.

**Đầu việc:** kiểm `GET /api/rounds/{id}/export?sections=...` với đợt có dữ liệu, popup khóa/retry, response lỗi có data; đối chiếu tập đề tài chưa xác nhận với bộ lọc. Không dùng test đợt rỗng `unconfirmedCount=0` thay thế kiểm đợt có đề tài chưa xác nhận.

**Acceptance criteria:**

- [ ] Có đề tài cần xác nhận nhưng chưa đủ: yêu cầu chứa điểm/PDF trả 409 và count/mã đúng theo chính sách OQ-042 đã chốt; chỉ các mục không điểm vẫn 200, sheet Đề tài không rò cột/giá trị điểm. Có đủ xác nhận xuất đúng dữ liệu dù chưa công bố, theo PDR-079.
- [ ] Kiểm riêng mọi trạng thái loại trừ, đợt không có đề tài có điểm, hủy xác nhận sau lần export, payload vượt giới hạn mã; popup/count/link lọc và backend khớp. Không tự đóng OQ-042 từ giả định loại trừ đang chạy.
- [x] Chỉ Giáo vụ xuất được; request thiếu/sai/trùng sections bị validation; chọn rỗng khóa nút, 409 giữ popup và hiện lý do mới. XLSX/ZIP đúng phần chọn, điểm dấu chấm/ngày Việt Nam, chuỗi `= + - @` sau whitespace vẫn là text và không chạy công thức.

*(10/12/2026, nhánh `feat/phan-4-hoan-thien`) Thêm `UnconfirmingAfterAnExportBlocksAgainAndLongListsAreCapped`. AC3: `TopicApiTests` (400 sections sai/trùng, 404, 409), `AuthorizationMatrixTests` (401/403), `ExportDossierDialog.test.tsx` (khóa nút khi chọn rỗng, 409 giữ popup), `RoundExportTests` (đúng phần chọn, chuỗi công thức thành text). 11/12/2026: thử popup trên trình duyệt (chưa đề tài nào xác nhận: khóa Điểm chi tiết và PDF kèm lý do). Còn mở: OQ-042, mở file trong Excel, đổi dữ liệu giữa lúc mở popup và bấm xuất trên trình duyệt.*

**Kiểm chứng:** HTTP 401/403/404/400/409/200 theo ca, mở file trong Excel/ứng dụng tương thích và so row-by-row với C10; browser đổi dữ liệu giữa mở popup và bấm xuất. **Phạm vi:** export rules/DTO/controller, `FailWithData` và frontend error parser, dossier service/dialog, tests. Xác minh các CSV cũ đã 404, không khôi phục vì plan cũ.

### D05 — Trang chủ, trang đợt, huy hiệu Mới và thông báo đúng phạm vi

**Loại/ưu tiên/owner:** hoàn thiện/kiểm chứng, cao, FE + BE. **Ánh xạ:** P02-S03, P08-S01/S03, G8.1/G8.4/G8.5; PDR-038/071/079. **Phụ thuộc:** A12, B09, C08; A02/MT09–10/13 cho chi tiết còn tạm.

**Đầu việc:** D05a nghiệm thu trang chủ hai role và route trung tâm đợt; D05b feed/seen/side panel; D05c gửi/ẩn/đọc thông báo. Kiểm phần G8.4 Trang chủ GV còn mở, không chỉ trang chi tiết đợt đã có năm tab.

**Acceptance criteria:**

- [ ] GV thấy đúng đợt đang tham gia, việc có hạn/nhãn role, lịch hội đồng và thông báo; thẻ mở `/gv/dot/{id}`. Giáo vụ tới `/giao-vu/dot/{id}`, counters “đã có điểm/có lệch” khớp dữ liệu thật; link cũ theo đích được chốt, không còn trang nghiệp vụ giữ chỗ.
- [ ] “Mới cập nhật”, huy hiệu Mới và side panel dùng sự kiện, cửa sổ lưu, dấu đã xem và quyền theo quyết định OQ-041; mở một nhóm không đánh seen cho nhóm/GV khác, reload/mở tab khác không mất sự kiện chưa xem do race. Không coi 7 ngày/10 dòng hay đánh seen khi mở panel là quy tắc đã duyệt khi chưa có xác nhận.
- [ ] Giáo vụ gửi toàn đợt, GV chỉ gửi nhóm mình hướng dẫn trong đợt theo quyền; người ngoài không đọc/gửi/hide hộ qua API. Gửi lặp không trùng; ẩn “Tôi đã gửi” chỉ ẩn phía người gửi, người nhận vẫn đọc và trạng thái đọc/history giữ nguyên; tải thêm vẫn truy cập bài cũ.

*(10/12/2026, nhánh `feat/phan-4-hoan-thien`) 12/12/2026: Trang chủ GV theo G8.4 đã làm theo phương án tạm (không đặt ngưỡng "sắp hết hạn", hạn gần nhất lên trước; thay đổi trong 7 ngày): `GET /api/lecturer/home` (`LecturerHomeTests`, 5 test), `LecturerHomeSections.test.tsx`, `RoundHomePage.test.tsx`. Trình duyệt 12/12/2026 (stack local, DB tạm): trang `/gv` hiện đủ bốn khối, nhãn HD/PB/HĐ, việc "Thiếu đề tài" kèm hạn, nút Xử lý mở `/gv/dot/{id}`, 375px không cuộn ngang, vùng bấm ≥40px; chưa xem trên trình duyệt phiếu chấm/thay đổi/lịch hội đồng (có test backend). AC1 còn mở vì còn phần Giáo vụ/link cũ (OQ-041(g)), AC2, AC3 chưa kiểm cho phần mới.*

**Kiểm chứng:** overview/notice/supervision workflow+HTTP, browser ba role, restart và thay đổi sự kiện trong lúc đánh seen. **Phạm vi:** overview/notification/supervision queries, home/round pages, notice panel, seen marker và tests; không thêm SV tự đóng revision request.

### D06 — Hoàn thiện xác nhận giữ chỗ qua email sau khi chốt

**Loại/ưu tiên/owner:** còn thiếu/chờ quyết định, PO + BE + FE. **Ánh xạ:** G3.4, P03-S02/P08-S01; PDR-068, OQ-033(c). **Phụ thuộc:** A02/MT07, A07, B04–B08.

**Đầu việc:** xác nhận rõ phạm vi cần giao của kênh email, hạn token, nhắc/gửi lại, đổi hạn đăng ký và chống dùng lại. PDR có yêu cầu token dùng một lần và đúng tài khoản; không tự lấy toàn bộ chính sách reset password áp vào lời mời.

**Acceptance criteria:**

- [ ] Có quyết định về kênh cần giao và thời hạn/phạm vi token; nếu email vẫn thuộc MVP thì thư test dẫn đúng lời mời và yêu cầu đăng nhập đúng SV trước khi xác nhận.
- [ ] Token chỉ dùng một lần, hết hạn/đã dùng/bị hủy/sai SV bị chặn; retry không tạo thêm nhóm hay vượt sức chứa; decline/ghi danh nơi khác/expire làm link cũ không giữ quyền sai.
- [ ] SMTP lỗi/gửi lại không lộ token và không báo thành công giả; từ email đi qua UI→API→DB có kết quả thống nhất với confirm trong ứng dụng và thông báo GV.

*(10/12/2026, nhánh `feat/phan-4-hoan-thien`) Chưa làm: chờ PO quyết định OQ-033(c).*

**Kiểm chứng:** SMTP capture, HTTP/browser links và PostgreSQL cạnh tranh email-confirm/in-app-confirm. **Phạm vi:** invitation delivery/token lifecycle/controller/UI route theo contract được duyệt; không định nghĩa endpoint mới trước A02. Nếu PO đổi phạm vi, cập nhật PDR/MVP bằng văn bản; không tự bỏ email để tick G3.4.

### D07 — Rà quyền, dữ liệu nhạy cảm và tệp xuyên suốt

**Loại/ưu tiên/owner:** thiếu kiểm chứng mức cao, BE + QA bảo mật. **Ánh xạ:** G1/G4/G7/G8.3, P08-S03; QA §3. **Phụ thuộc:** A04; chạy trên candidate sau các sửa liên quan.

**Đầu việc:** lập ma trận route × role × đối tượng × trạng thái; test truy cập ngang, session/cookie, OTP/reset, storage, thông báo, kết quả và export. Kiểm log/response/inner exception và query ẩn danh PDR-081 nếu đã nhận vào baseline; không suy ra an toàn từ 627 test cũ.

**Acceptance criteria:**

- [x] Không đăng nhập/sai role/khác đợt/khác nhóm/ID bị đoán không đọc hoặc sửa dữ liệu trái quyền; 401/403/404 theo contract, không chỉ ẩn UI. Có ca SV cùng nhóm xem điểm của người khác và GV chỉ PB/HĐ truy dữ liệu ngoài nhiệm vụ.
- [ ] Cookie HttpOnly và cấu hình HTTPS/CORS/forwarded proxy/CSRF hoặc biện pháp tương ứng được kiểm theo mô hình triển khai; vô hiệu hóa/reset/đổi mật khẩu thu hồi phiên đúng. Log/CSV/XLSX/ZIP không lộ OTP/token/password/secret/PII ngoài quyền.
- [ ] Upload/download/archive/public endpoints không tạo đường vượt backend storage; lỗi dependency không lộ nội bộ. Mỗi phát hiện mới có mức ảnh hưởng, tái hiện, task sửa/test hoặc quyết định xử lý trước khi đóng nghiệm thu liên quan.

*(10/12/2026, nhánh `feat/phan-4-hoan-thien`) `AuthorizationMatrixTests`: mọi endpoint trả 401 khi chưa đăng nhập (trừ 5 route auth) và 403 khi sai role. Truy cập ngang: `ObjectAccessTests` (3 test) — sinh viên ngoài đợt, sinh viên cùng đợt khác nhóm, GV ngoài đề tài, GV chỉ phản biện, GV chỉ ngồi hội đồng; sinh viên cùng nhóm xem điểm: `ScoreWorkflowTests.StudentsSeeOnlyTheirOwnScoresAndOnlyAfterPublish`; ẩn thông báo hộ: `NoticeWorkflowTests`. Còn mở: rà log/lộ dữ liệu, cấu hình khi triển khai.*

**Kiểm chứng:** báo cáo review chuyên biệt có negative HTTP tests, capturing logger và kiểm cấu hình test giống cách deploy; không tấn công môi trường dùng chung. Không tuyên bố “an toàn production” khi thiếu chứng cứ vận hành.

### D08 — CI PostgreSQL, clean install và build lặp lại

**Loại/ưu tiên/owner:** hạ tầng kiểm thử, cao, DevOps + BE/FE lead. **Ánh xạ:** G0.2/G8.3, P08-S03; QA-T02, audit R25. **Phụ thuộc:** A04.

**Đầu việc:** cấu hình PostgreSQL test cô lập trong CI, biến test đúng target và artifact kết quả; clean restore/install bằng lockfile; phân biệt lỗi môi trường ENOENT/timeout/EPERM với assertion lỗi. Giữ nguyên phạm vi test, không skip để xanh.

**Acceptance criteria:**

- [x] Job concurrency chủ đích chạy đủ 41 ca PostgreSQL đã có trong QA và các ca mới; báo tổng pass/fail/skip, không chỉ exit 0. Thiếu DB test phải làm gate này thất bại rõ, không âm thầm pass với skip.
- [x] Backend restore locked + Release build/test, frontend `npm ci` + typecheck/lint/test/format/build chạy từ checkout sạch; không tái dùng `node_modules` như lần QA. Lưu log/runtime/version và kết quả để tái chạy.
- [x] CI không dùng credential DB chung, dọn service test và không publish/deploy chỉ vì chạy kiểm tra; trigger publish hiện có được xác minh trên HEAD, không coi kết luận audit cũ là hiện trạng.

*(10/12/2026, nhánh `feat/phan-4-hoan-thien`) `ci.yml` có service PostgreSQL 17, `QLKLTN_REQUIRE_POSTGRES` và lưu file trx; `PostgresGateTests` fail khi thiếu DB. [CI run 48497846973](https://github.com/Minhthanne16/SE310-Project/actions/runs/48497846973) tại `d0c98a4` đạt: backend 667/667, 0 skip (.NET 10, Release, trx lưu ở artifact `backend-test-results`); frontend `npm ci`, format, 711/711 test, audit mức high đạt. Ca thiếu DB test đã kiểm ở máy cục bộ (`PostgresGateTests` fail). `publish.yml` chỉ chạy trên `main` hoặc chạy tay.*

**Kiểm chứng:** một pipeline sạch và ca cố ý không có DB test chứng minh gate không bỏ qua; không sửa/xóa test để giảm số lượng. **Phạm vi:** `.github/workflows/ci.yml`, test environment/fixture/runner config, lockfiles chỉ khi thực sự thay dependency.

### D09 — Nâng cấp schema cũ lên candidate, bảo toàn dữ liệu

**Loại/ưu tiên/owner:** dữ liệu/migration, cao, BE + DevOps + QA. **Ánh xạ:** G0.2/G8.3, P08-S03; QA §3; PDR-025/080, audit R01/R24 và T03. **Phụ thuộc:** A04; C03/C04 nếu có thay đổi schema/legacy.

**Đầu việc:** xác định chuỗi migration giữa mốc cũ và candidate (QA yêu cầu review năm migration mới ở baseline da441f6; HEAD mới phải kiểm lại danh sách). Dựng DB cũ thực sự có dữ liệu giả lập nghiệp vụ rồi upgrade; không chỉ tạo fixture sau migration và đặt cờ tay.

**Acceptance criteria:**

- [x] Có SQL, danh sách migration/index/constraint và phân tích phần mất dữ liệu; `RemoveProducts` chỉ loại bảng mẫu, xác minh dữ liệu Products cần giữ trước áp dụng thật. `Down` tạo bảng rỗng không được mô tả là khôi phục dữ liệu đã xóa.
- [ ] Sau upgrade, user/đợt/nhóm/đề tài/bài nộp/phiếu/xác nhận/template version và assignment history vẫn đúng; so số lượng, khóa/tham chiếu và giá trị trọng yếu trước/sau; phiếu legacy giữ đúng điểm theo quyết định C03.
- [ ] Script idempotent chạy lại trên DB test không hỏng; ứng dụng candidate đọc và thao tác được dữ liệu sau upgrade. Có phương án khôi phục được diễn tập trên bản test phù hợp với phần phá hủy, không mặc định chạy Down là đủ.

*(10/12/2026, nhánh `feat/phan-4-hoan-thien`) `MigrationUpgradeTests` nâng DB có dữ liệu từ `20261201141410_AddMilestoneReminders`: chỉ mất bảng `Products`, các bảng khác giữ nguyên nội dung. Script idempotent chạy 2 lần không lỗi. 11/12/2026: phân tích SQL và diễn tập `pg_dump` → nâng cấp → `pg_restore` ở [d09-nang-cap-schema.md](d09-nang-cap-schema.md); script idempotent chạy 2 lần; backend 672/679 trên PostgreSQL thật (7 ca fail do .NET 11 trên máy). Còn mở: AC2 (dữ liệu lịch sử gán mẫu, xác nhận kết quả), smoke ứng dụng sau nâng cấp.*

**Kiểm chứng:** SQL review + upgrade cũ→candidate + ứng dụng smoke + artifact so sánh trước/sau và restore test. **Phạm vi:** migration SQL/EF snapshot, migration integration tests, runbook; không sửa migration đã áp dụng để che drift, không tự áp Neon/main.

### D10 — Dọn nguồn demo, kiểm vận hành và giao diện thật

**Loại/ưu tiên/owner:** hoàn thiện/kiểm chứng, cao, FE + BE + DevOps. **Ánh xạ:** G8.3, P08-S03; QA-T04, PDR-073–076/080/081; audit R15/R23/R25/R35/R36/R39/R51. **Phụ thuộc:** A05–A12; B/C/D liên quan đã có candidate.

**Đầu việc:** tách D10a route/data source, D10b vận hành/job, D10c browser UI. Rà entrypoint/flag `NEXT_PUBLIC_ROUNDS_API`, demo/fallback báo cáo; test Products đã gỡ; kiểm cấu hình SMTP/storage/DB/secrets và lỗi dependency; kiểm browser màn nghiệp vụ, không chỉ login.

**Acceptance criteria:**

- [ ] Mọi route nghiệm thu dùng API thật, không tự fallback dữ liệu demo khi thiếu cấu hình hoặc API lỗi. Các method/route Products đã gỡ trả 404 và OpenAPI không còn Products; CSV cũ đã gỡ vẫn 404. `/` theo baseline có PDR-081 là trang công khai, không áp lại test redirect cũ; archive chỉ trả bốn trường cho đề tài Completed, không lộ điểm/tệp/PII.
- [ ] Readiness phản ánh dependency thiết yếu theo hợp đồng vận hành; job đóng hạn/chốt bản/nhắc hạn có bằng chứng lần chạy/kết quả/lỗi/retry để phát hiện đình trệ, một đối tượng lỗi không vô hình chặn tất cả. Hướng dẫn cấu hình/restart có thể làm lại; lỗi API có thông tin truy vết phù hợp mà không lộ secret. Rủi ro RAM/N+1 được đo hoặc ghi backlog có phạm vi, không tự đặt SLA/tối ưu toàn hệ thống.
- [ ] Desktop và mobile 390px có font/chữ Việt, không cuộn ngang cả trang, focus/keyboard/dialog/return-focus/ARIA/contrast đúng DESIGN; kiểm iOS thực hoặc ghi rõ chưa kiểm. CRUD chỉ xem trước/sửa sau, loading/error/empty/toast và vùng bấm ≥40px có bằng chứng; chạy kiểm tra màu/font/lưới ở DESIGN, OQ-035 phần active/loading/skeleton chỉ thay sau quyết định.

*(10/12/2026, nhánh `feat/phan-4-hoan-thien`) Tab báo cáo ở trang đề tài không còn rơi về dữ liệu demo khi thiếu `NEXT_PUBLIC_ROUNDS_API`. Còn mở: `/health` chưa kiểm dependency, bằng chứng chạy job, kiểm giao diện 390px/accessibility.*

**Kiểm chứng:** browser screenshot/accessibility tree/computed styles, API smoke và network log không dùng demo; dừng dependency trong môi trường test, restart/job retry và kiểm dữ liệu. **Phạm vi:** entrypoints/config/services, health/jobs/error middleware/runbook, UI shared components trong phạm vi lỗi được xác minh.

### D11 — E2E ba vai trò và hồi quy release candidate

**Loại/ưu tiên/owner:** nghiệm thu tích hợp, cao, QA cả team. **Ánh xạ:** CP01–CP08, P08-S03/G8.3; QA-T03. **Phụ thuộc:** các task chức năng liên quan đủ AC; A02 giải quyết quyết định chặn, D07–D10 đủ kiểm tra phù hợp.

**Đầu việc:** dựng candidate cố định với stack riêng, chạy các kịch bản dưới đây qua UI→API→DB; kiểm file/email/notification/history và đọc lại sau reload/restart. Không dùng mock API ở các ca nghiệm thu E2E.

**Acceptance criteria:**

- [ ] Nhóm 1 và 2 SV đi hết từ tài khoản/mở đợt đến công bố; nhóm max=3 có ca bổ sung từ đăng ký qua bốn phiếu/SV tới export; ba vai trò nhìn cùng dữ liệu nhưng đúng phạm vi quyền.
- [ ] Các ngoại lệ/race/đường lỗi trong ma trận mục 3 có kết quả và artifact, bao gồm vấn đề 16 QA và trạng thái chờ quyết định còn lại; thao tác thất bại không mất dữ liệu hay sinh lịch sử/thông báo trùng.
- [ ] Sau refresh/restart, nhóm/bài nộp/bản cuối/điểm/xác nhận/đã đọc và lịch sử còn đúng; full suite/build trên candidate không regression. Mỗi lỗi còn mở có tái hiện, mức ảnh hưởng và task, không chỉ ghi “E2E chưa đạt”.

*(10/12/2026, nhánh `feat/phan-4-hoan-thien`) Chưa chạy E2E UI→API→DB.*

**Kiểm chứng:** báo cáo test tại commit cụ thể, browser trace/screenshot, HTTP/DB assertion, file xuất/email test; không chứa secret hay dữ liệu cá nhân thật.

### D12 — Đối chiếu checklist, tài liệu và phê duyệt nghiệm thu

**Loại/ưu tiên/owner:** bàn giao, cao, QA + Tech lead + PO. **Ánh xạ:** P00-S04, P08-S03, CP00–CP08, G0–G8. **Phụ thuộc:** D11 và tất cả quyết định/AC ảnh hưởng release.

**Đầu việc:** đối chiếu từng tiêu chí gốc thay vì tick theo task A/B/C/D. Cập nhật phase/MVP/README/OQ/PDR/requirements/DESIGN và runbook đúng phần đã thay đổi; giữ các bản audit lịch sử có ngày. Ghi proposal nghiệm thu có giới hạn còn lại, không tự deploy/commit/push.

**Acceptance criteria:**

- [ ] Mọi checkbox được tick có bằng chứng hiện hành; mỗi mục chưa đủ có thiếu gì/ai xử lý/phụ thuộc. G3.4/G8.5 hòa giải QA-09/03, các tick G7/G8 không thay cho CP; regression đã xác nhận được mở lại có lý do.
- [ ] Không còn P1 chưa xử lý trong phạm vi nhận nghiệm thu; P2/P3 được sửa hoặc có quyết định chấp nhận rõ phạm vi/ảnh hưởng, không tự coi là được hoãn. Các quyết định OQ ảnh hưởng hành vi giao phải có văn bản/test hoặc phần đó vẫn chưa nghiệm thu; CP còn phê duyệt thì giữ mở.
- [ ] Báo cáo cuối có HEAD/diff, số tick/tổng/mở từng phase và G0–G8 theo phương pháp thống nhất, thay đổi tick kèm evidence, test pass/fail/skip, bug/OQ và phần chưa kiểm. PO/tech/QA xác nhận các checkpoint đúng thẩm quyền; không gọi sẵn sàng production chỉ vì hoàn tất lập plan hoặc suite xanh.

*(10/12/2026, nhánh `feat/phan-4-hoan-thien`) Backend 660 pass / 7 fail trên 667 ca (PostgreSQL bật); 7 ca fail cũng fail trên `origin/phuc` ở máy này (chỉ có .NET 11 runtime) và đều đạt trên CI với .NET 10. Frontend sau `npm ci`: typecheck, lint, format, build, audit đạt; 711/711 test đạt. Còn mở: các mục chưa tick ở trên.*

**Kiểm chứng:** review hồ sơ bằng chứng và diff tài liệu; kiểm liên kết nội bộ/mã truy vết, re-count checklist. Các cổng phê duyệt trong MVP được xét riêng, không tính như chức năng đã làm.

## 3. Ma trận E2E tối thiểu

| Mã | Kịch bản qua UI→API→DB | Dữ liệu/ngoại lệ cần assert | Task chịu trách nhiệm |
| --- | --- | --- | --- |
| E01 | Import/tạo tài khoản → kích hoạt SV → đăng nhập ba role → đổi/reset mật khẩu | preview không ghi, OTP/rate-limit/thu hồi phiên, SMTP capture, role sai | A05–A08, D07 |
| E02 | Tạo đợt → cấu hình → người tham gia → mở → sửa mốc | ba mốc đầu, thiếu người, mặc định độc lập, config vs open, SV hai đợt, reload Gantt | A09–A12 |
| E03 | GV gửi → Giáo vụ công bố → hai nhóm tranh đăng ký → hủy/đăng ký lại | đúng hạn, nhóm 1/2/3, một đề tài/một nhóm, giữ đại diện/history | B01/B03 |
| E04 | SV đề xuất → GV chấp nhận/từ chối hoặc SV hủy → đề xuất lại → hết hạn | lý do, chỉ đúng GV, giữ nhóm, duyệt vs hủy/job, trạng thái lưu không cần GET | B02/B08 |
| E05 | Mời giữ chỗ → SV confirm/decline → hết hạn → ghi danh nơi khác → hủy | QA-04/05/07/09/10/13/14, số chỗ, link email nếu trong phạm vi đã chốt | B04–B08, D06 |
| E06 | Nộp đề cương → yêu cầu sửa → nộp lại → đóng → duyệt → giữa/cuối kỳ | mốc trống, PDF giả/đúng/quá ngưỡng, quyền tải, phiên bản, storage/DB lỗi | B09/B10 |
| E07 | Nộp Thesis → chốt tay/job; thiếu bản → hạn bổ sung → chốt hoặc kết thúc ngoại lệ | upload vs finalize/revision, một lần bổ sung, không tự đánh Không đạt | B11/B12 |
| E08 | Mẫu/version → gán → phân công PB/HĐ → công bố lịch → nhập phiếu đầu | QA-01/02/08, role độc lập, PB kiêm HĐ hợp lệ, khóa template/người/lịch bằng phiếu thật | C01–C07 |
| E09 | Nhập bốn phiếu/SV → cảnh báo lệch → sửa → xác nhận → hủy → xác nhận → công bố | hệ số 0, biên/ngưỡng/làm tròn, lô hỗn hợp, không lộ điểm SV/điểm bạn cùng nhóm | C08/C09 |
| E10 | Trang chủ → cảnh báo lọc → nhắc → feed/seen → gửi/ẩn/đọc thông báo | QA-03/06/16, lô chồng lấn, đúng người/đợt, sau reload, OQ còn tạm | D01/D02/D05 |
| E11 | Thống kê → xuất không điểm → export 409 → xác nhận hết → xuất XLSX/ZIP | QA-15, count/mã, quyền, file lỗi/cancel, formula injection, hủy xác nhận | C10, D03/D04 |
| E12 | Nâng cấp DB cũ → chạy lại → restart → kiểm public/root/Products | không mất dữ liệu miền, Products 404, archive bốn trường theo PDR-081, không demo | D08–D10 |

## 4. Truy vết đầy đủ 16 phát hiện QA

| Finding | Mức trong QA | Task chính | Bằng chứng để đóng |
| --- | --- | --- | --- |
| QA-01 | P1 | C01 | Role PB độc lập, HD-only bị chặn, handler+HTTP+UI |
| QA-02 | P1 | C02 | Role HĐ độc lập, lưu Nháp/công bố, cấm GVHD tự chấm |
| QA-03 | P2 | D02a | Click cảnh báo→đúng tập lọc, count/link/reload khớp |
| QA-04 | P2 | B07a | API 500 có lỗi/retry rồi phục hồi lời mời |
| QA-05 | P2 | B07b | A→B/đổi đợt không chọn kết quả cũ, debounce/error/retry |
| QA-06 | P3 | D02b | Promise trả đảo thứ tự không ghi đè query hiện tại |
| QA-07 | P3 | B07c | Accessibility tree+keyboard nghe được cảnh báo giữ chỗ |
| QA-08 | P2, cần quyết định | A02/C03 | Quyết định OQ-034(c), biên tổng lá, bảo toàn legacy |
| QA-09 | P1, race chưa tái hiện | B04 | PostgreSQL hai request không vượt max, side effect nguyên tử |
| QA-10 | P1 | B05 | Ghi danh Y trả chỗ X, đúng trạng thái/history/notification |
| QA-11 | P1 | A09 | Hệ số nguyên không âm/tổng dương, HTTP+form+score |
| QA-12 | P1, race chưa tái hiện | A10 | Open vs grading/maxGroupSize và mặc định, hai thứ tự giao dịch |
| QA-13 | P2 | B06a | Lịch sử lời mời vô hiệu không cho join nhóm thường |
| QA-14 | P2 | B06b | Confirm→hủy→confirm không thành công giả, giữ nhóm/history |
| QA-15 | P2, mặc định tạm | D03 | Null/exception riêng file/total outage/cancel; gói mở được |
| QA-16 | P2, race chưa tái hiện | D01a | Lô `{A}`/`{A,B}` không trùng A, không mất B |

## 5. Bao phủ các bước Phase 00–08 còn phải hoàn thiện

Bảng này là ánh xạ thực thi cho các checkbox còn mở ở QA và checklist hiện tại, không thay thế tiêu chí chi tiết trong file phase. Khi một task không thỏa toàn bộ một bước, bước đó tiếp tục mở.

| Bước gốc | Công việc tiếp nhận | Checkpoint cần chứng minh |
| --- | --- | --- |
| P00-S01 | A01–A03, A11/A12, B01–B08 | Quyền/trạng thái/thời gian/đồng thời và lịch sử, quyết định nguồn rõ |
| P00-S02 | A02/A03, B09–B12, C05/C06 | Ngoại lệ tài liệu/lịch có người xử lý và kết quả xác định |
| P00-S03 | A02/A03, A05–A09, C03/C07–C09 | Điểm, quyền tài khoản, mẫu và công bố không mâu thuẫn |
| P00-S04 | A01–A03, D12 | Quyết định mới được truy vết và phê duyệt, docs đồng bộ |
| P01-S01 | A05/A06, D07/D08 | Auth/OTP/import qua API/UI thật và concurrency |
| P01-S02 | A06/A07, D07 | CRUD/reset/quyền/xóa có tham chiếu/email/redaction/audit |
| P01-S03 | A08, D05/D10 | Hồ sơ/avatar/shell/chuông, storage lỗi và UX thật |
| P02-S01 | A10/A11, C04, D09 | Vòng đời/sao chép/xóa/giữ assignment và dữ liệu cũ |
| P02-S02 | A09–A11, B09, C05/C06, D01 | Hệ số/mốc/hạn trễ/Gantt và chức năng phụ thuộc mốc |
| P02-S03 | A12, D02/D05 | Người tham gia/phân vai/import/quyền/dashboard thật |
| P03-S01 | B01 | GV gửi/công bố đúng cửa sổ, quyền/cảnh báo |
| P03-S02 | B03–B08, D06 | Nhóm/max, giữ chỗ, hủy, concurrency và trạng thái hết hạn |
| P03-S03 | B02/B08 | Quyết định đề xuất đúng người/hạn, hủy/lịch sử/đề xuất lại |
| P04-S01 | B09 | Vòng yêu cầu/nộp lại/duyệt, deadline và quyền |
| P04-S02 | B09/B10, D07 | PDF/phiên bản/mốc/storage thật/quyền và lỗi |
| P04-S03 | B11/B12, C09, D10 | Chốt/job/ngoại lệ/nguyên tử/không mất dữ liệu |
| P05-S01 | C03/C04/C07, D09 | Thang mẫu/version/lock/close/delete/legacy/phiếu cũ |
| P05-S02 | C01/C05 | Vai trò PB, mốc, lô, đổi người và khóa bằng phiếu thật |
| P06-S01 | C02/C06 | Thành viên HĐ/đề tài/quyền, khóa sau điểm |
| P06-S02 | C06 | Xung đột, mốc, hủy/sửa/đính chính và lịch gốc |
| P06-S03 | C06, D05 | Công bố idempotent, đúng người nhận/nhìn thấy |
| P07-S01 | C03–C07 | Bốn phiếu/SV, template/actor/quyền và khóa |
| P07-S02 | A09, C08/C10, D04 | Công thức/lệch/trạng thái và cùng số ở export |
| P07-S03 | B12, C09, D04/D07 | Xác nhận/công bố/mở lại/quyền/ngoại lệ |
| P08-S01 | D01/D05/D06, D07 | Nhắc/gửi/ẩn/đọc/audit/người nhận/idempotency |
| P08-S02 | C10, D03/D04 | Thống kê/xuất/phân bố/khóa điểm/file lỗi |
| P08-S03 | D07–D12 | E2E/bảo mật/migration/CI/ops/demo/docs và phê duyệt |

## 6. Cổng bàn giao cuối

- [ ] Có kết luận từng CP00–CP08, không đồng nhất checkbox công việc với nghiệm thu checkpoint.
- [ ] Các việc P1/QA/race có bằng chứng trên candidate; quyết định mở và phần chưa kiểm được công khai; các giả định tạm không được ghi như đã duyệt.
- [ ] Báo cáo tiến độ và tài liệu vận hành có thể bàn giao cho người chưa tham gia hội thoại; không cần bảng tính làm nguồn vận hành chính.

**Ngoài phạm vi:** tự deploy/publish, dùng DB production làm fixture, cam kết SLA mới, lấy kiểm tải 100 người làm blocker Phase 00–08 hoặc tự triển khai quy trình bảo vệ lại/làm lại đề tài chưa đặc tả.

**LUƯ Ý:** Quy tắc cập nhật tiến độ (Task Tracking Rule):

Ngay sau khi hoàn thành một task hoặc sub-task bất kỳ, bạn bắt buộc phải tự động mở file danh sách task tương ứng và đánh dấu hoàn thành vào các checkbox liên quan (đổi - [ ] thành - [x]).

Chỉ đánh dấu hoàn thành khi công việc đã được thực hiện xong và kiểm tra không có lỗi.

Không cần đợi tôi nhắc lại; việc cập nhật trạng thái phải đi kèm trực tiếp trong cùng lượt xử lý để tôi luôn theo dõi chính xác tiến độ tổng thể.