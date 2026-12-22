# Phase 07 — Chấm điểm, xác nhận và công bố kết quả

## Mục tiêu

Mỗi SV nhận bốn thành phần điểm độc lập; kết quả được tính, kiểm tra, xác nhận và công bố đúng điều kiện, không lộ sớm cho SV.

## Step P07-S01 — Nhập phiếu theo phân công

**Tham chiếu:** [BUSINESS_RULES — Chấm điểm](../requirements/BUSINESS_RULES.md), [ROLES](../product/ROLES.md), [PDR-050](../decisions/PDR-050-bo-buoc-chu-tich-xac-nhan-diem.md), [PDR-022](../decisions/PDR-022-dieu-kien-nhap-diem-phan-bien.md), [PDR-023](../decisions/PDR-023-khoa-thay-giang-vien-phan-bien-sau-phieu.md), [PDR-024](../decisions/PDR-024-mau-hoi-dong-chung-phieu-diem-rieng.md), [PDR-035](../decisions/PDR-035-cong-diem-tieu-chi-cap-cuoi.md), [DESIGN — Không gian đề tài GV](../DESIGN/03-dac-ta-man-hinh.md#không-gian-đề-tài-góc-nhìn-giảng-viên), R03/R05.

**Công việc:**
- [x] Thiết kế phiếu theo SV, vai trò chấm, người nhập và phiên bản mẫu; Thư ký nhập điểm CTHĐ và TKHĐ theo PDR-050 (thay PDR-006) và PDR-024 cho hai phiếu hội đồng độc lập cùng mẫu.
- [x] Khi lưu phiếu PB đầu tiên, đặt `ThesisTopic.ReviewerFirstScoredAt` bằng một câu UPDATE có điều kiện `ReviewerId = @me` trong cùng transaction với phiếu (dấu khóa PDR-023; xem [PDR-062](../decisions/PDR-062-phan-cong-phan-bien-mot-gvpb-moi-de-tai.md)); dùng `ReviewerRules.ScoreBlocker` cho điều kiện PDR-022.
- [x] Triển khai nhập/sửa điểm HD, PB, CTHĐ, TKHĐ theo quyền ngữ cảnh; chỉ cho nhập điểm PB sau báo cáo cuối kỳ theo PDR-022, khóa thay PB từ phiếu đầu tiên theo PDR-023; tính tổng điểm cấp cuối theo PDR-035.
- [x] Khóa sửa khi đã xác nhận theo quyết định; ghi mọi lần thay đổi điểm.

**Acceptance criteria:**
- [x] Một nhóm 2 SV có thể có điểm khác nhau; thiếu hạng mục không lưu phiếu hoàn tất; người không được phân công không nhập điểm.
- [x] Phiếu phản biện bị chặn nếu chưa có báo cáo cuối kỳ; vẫn nhập được nếu thiếu báo cáo giữa kỳ hoặc chưa chốt bản cuối, khi các điều kiện khác hợp lệ.
- [x] Trên mỗi phiếu biết rõ ai chấm, ai nhập, thời điểm và bản mẫu dùng để chấm.
- [x] Với mỗi Sinh viên, phiếu CTHĐ và TKHĐ có thể có điểm khác nhau, tham chiếu cùng phiên bản mẫu hội đồng và không được gộp thành một phiếu.
- [x] Điểm phiếu bằng tổng điểm các tiêu chí cấp cuối đã chấm, trong khoảng 0–10; thiếu tiêu chí hoặc vượt mức làm phiếu chưa hợp lệ, tiêu chí cha không cộng trùng.
- [x] Thư ký nhập và sửa điểm CTHĐ, TKHĐ cho tới khi Giáo vụ xác nhận kết quả; Chủ tịch không có thao tác xác nhận hay trả lại; được sửa phiếu hội đồng khi có lệch điểm theo PDR-066 (cập nhật PDR-050).

**Verification:** Test ma trận bốn thành phần điểm, nhóm 1 đến MaxGroupSize SV, thiếu điểm, quyền Chủ tịch sửa phiếu hội đồng khi lệch, quyền Thư ký nhập hai phiếu, sửa trước/sau khi Giáo vụ xác nhận, sai hội đồng và truy vết.

**Trạng thái (2026-12-01):** đã triển khai theo [PDR-072](../decisions/PDR-072-phieu-diem-theo-sinh-vien.md) trên nhánh `feat/phieu-cham-diem`: backend (`ScoreSheet`, migration `AddScoreSheets`, `GET/PUT /api/topics/{id}/score-sheets`), tab Điểm số của Không gian đề tài và test (unit, workflow SQLite, đồng thời PostgreSQL, giao diện). Chủ tịch chỉ sửa phiếu hội đồng khi điểm hội đồng lệch, chờ xác nhận ở [OQ-034](../OPEN_QUESTIONS.md). Cảnh báo/chặn lệch trước khi lưu và thông báo thuộc P07-S02; nhận xét kèm phiếu chưa làm.

**Dependencies:** `CP04`, `CP05`, `CP06`; PDR-050 cho quyền nhập điểm hội đồng; PDR-022/023 cho điểm và phân công PB.

## Step P07-S02 — Tính điểm và cảnh báo

**Tham chiếu:** [BUSINESS_RULES — Chấm điểm](../requirements/BUSINESS_RULES.md), [PDR-066](../decisions/PDR-066-lech-diem-so-voi-diem-khoa-luan.md) (thay PDR-007), [PDR-065](../decisions/PDR-065-cau-hinh-diem-theo-dot.md), [PDR-008](../decisions/PDR-008-lam-tron-diem-tong.md), R04/R09.

**Công việc:**
- [x] Hiện thực điểm khóa luận theo hệ số cấu hình của đợt (mặc định 1 : 1 : 2 : 2), làm tròn số học lên hai chữ số theo PDR-008 và xếp loại theo PDR-065. *(Đồng bộ merge 02/12 trên nhánh `phuc`: cận xếp loại cấu hình theo đợt (PDR-065) đã nối vào kết quả: `ThesisGrade.Classify(điểm, cấu hình đợt)`; `ScoreWorkflowTests.ResultGradeFollowsTheGradeBoundsOfTheRound`, `RoundGradingAndConfigTests`.)* *(2026-12-17: quy tắc làm tròn đổi sang một chữ số, điểm thành phần lẻ 0,5 theo [PDR-087](../decisions/PDR-087-lam-tron-mot-chu-so-va-diem-le-nua.md); kiểm chứng `dotnet test` 855 qua với PostgreSQL tạm, Vitest 770 qua.)*
- [x] Hiện thực xét lệch theo PDR-066: so từng điểm với điểm khóa luận có hệ số, ngưỡng theo đợt; cảnh báo trước khi lưu, chặn lưu khi điểm đang nhập lệch, lưu-gắn cờ-thông báo khi điểm người khác lệch; Giáo vụ không xác nhận được khi còn lệch.
- [x] Tổng hợp trạng thái từng SV và đề tài khi một thành viên thiếu phiếu.

**Acceptance criteria:**
- [ ] Chỉ tính điểm tổng khi đủ bốn giá trị mỗi SV; cùng đầu vào cho cùng kết quả ở API/UI/xuất dữ liệu. *(API và UI dùng cùng công thức/làm tròn, có test. Từ 2026-12-02 `grades.csv` và Excel bảng điểm lấy cùng hàng điểm với màn kết quả ([PDR-078](../decisions/PDR-078-bang-diem-va-phan-bo-diem.md), `ScoreWorkflowTests.GradebookAndDistributionCoverOnlyConfirmedOrPublishedTopics`); để người phụ trách P07 xét tick.)* *(10/12/2026, nhánh `phuc`: `ResultsStatisticsAndExcelAgreeRowByRow`, `ZeroWeightStillNeedsAllFourScoresAndRoundingDoesNotAffectDeviation`; đối chiếu thống kê và Excel thật trên trình duyệt.)*
- [x] Mốc lệch ngay dưới và đúng bằng ngưỡng, hệ số khác mặc định, điểm đang nhập lệch so với điểm người khác lệch, cùng các giá trị làm tròn giữa và biên xếp loại được test bằng ví dụ đã chốt.

**Verification:** Unit test công thức và test tích hợp 1/2 SV, thiếu một phiếu, điểm 0/10, cảnh báo biên.

**Dependencies:** `P07-S01`; PDR-008/049/065/066.

**Ghi nhận 2026-12-01 (dựng lại trên P07-S01 của PR #54 sau review PR #55):** lưu phiếu qua `PUT /api/topics/{id}/score-sheets/...` của P07-S01; sau khi câu UPDATE trên dòng đề tài đã khóa dòng, `ScoreFollowUps` đọc lại các phiếu đã lưu và tính hệ quả trong cùng transaction: chặn lưu (409) khi chính điểm đang nhập lệch so với Điểm KL chưa làm tròn, theo hệ số và ngưỡng của đợt (PDR-066); điểm người khác lệch thì vẫn lưu, gắn cờ và báo người có điểm lệch (lệch hội đồng báo cả Chủ tịch và Thư ký); trạng thái đề tài tính lại thành Đang cho điểm / Đã cho điểm / Có lệch điểm (PDR-049), có ghi lịch sử. Giao diện cảnh báo trước khi lưu theo `grading` của bảng phiếu. `ResultRules` (backend) và `topicUtils.totalScore/scoreDeviations` (frontend) làm tròn nửa lên. Các ca sau có test ở `ScoreWorkflowTests`, `ScoreCard.test.tsx`, `topicUtils.test.ts`: biên 5,60/5,61 (lệch đúng 2,00/1,99), hệ số 1:1:1:1 với ngưỡng 1,5, ví dụ PDR-066, 7,125 → 7,13. `ScoreConcurrencyTests` (PostgreSQL 17) kiểm bốn phiếu lưu song song không để trạng thái sai.

## Step P07-S03 — Xác nhận, công bố và xem kết quả

**Tham chiếu:** [BUSINESS_RULES — Chấm điểm](../requirements/BUSINESS_RULES.md), [WORKFLOWS — Chấm điểm](../requirements/WORKFLOWS.md), [PDR-049](../decisions/PDR-049-vong-doi-ket-qua-theo-nhom-de-tai.md), [PDR-011](../decisions/PDR-011-tham-quyen-xu-ly-nhom-chua-nop-ban-khoa-luan.md), [PDR-059](../decisions/PDR-059-chot-ban-khoa-luan-cuoi.md), [DESIGN — Kết quả](../DESIGN/03-dac-ta-man-hinh.md#kết-quả), R01/R02/R09.

**Công việc:**
- [x] Áp dụng PDR-049 cho xác nhận/công bố **cả đề tài** khi mọi SV đủ bốn phiếu và không lệch điểm; lô báo cáo **từng đề tài**; giữ PDR-011 về Giáo vụ xử lý nhóm chưa có bản nào; áp dụng PDR-005 cho mở lại trước công bố.
- [x] Triển khai xác nhận/công bố từng đề tài và theo lô: chỉ xử lý đề tài đủ điều kiện, báo lý do từng đề tài bị bỏ qua; khóa sửa điểm cả nhóm khi đã xác nhận, cho Giáo vụ mở lại trước công bố với lý do/lịch sử, xác nhận lại rồi mới công bố.
- [x] Cập nhật trạng thái `Đã cho điểm`/`Đã hoàn tất` đúng quy tắc; chỉ SV liên quan thấy điểm sau công bố.

**Acceptance criteria:**
- [x] Không thể công bố đề tài chưa xác nhận hoặc trường hợp bản cuối không đủ điều kiện; lô hỗn hợp xử lý đề tài hợp lệ và trả báo cáo từng đề tài bị bỏ qua với lý do rõ.
- [x] Một SV thiếu phiếu chặn xác nhận/công bố **toàn bộ đề tài**; sau khi cả đề tài công bố, mỗi SV chỉ xem điểm của mình; Giáo vụ thấy lý do bị chặn.
- [x] Mở lại trước công bố ghi lý do và không xóa dấu vết điểm/xác nhận cũ; mở lại sau công bố bị từ chối.
- [x] Nhóm được Giáo vụ kết thúc `Không đủ điều kiện công bố` vì không nộp bản nào sau hạn bổ sung không xuất hiện như điểm không đạt, kết quả đã công bố hoặc đề tài `Đã hoàn tất`; lý do quyết định tra cứu được theo quyền.

**Verification:** Test trường hợp không có bản cuối, bản có nhưng chưa chốt, đủ/thiếu 4 phiếu, hai SV khác trạng thái, lô toàn hợp lệ/toàn không hợp lệ/hỗn hợp, thao tác lặp và sửa sau xác nhận.

**Ghi nhận triển khai 2026-12-01:**
- API, chỉ Giáo vụ: `POST /api/topics/results/confirm|publish|remind` (body `{ topicIds, message? }`, trả kết quả từng đề tài) và `POST /api/topics/{id}/results/unconfirm` (`{ reason }`).
- `GET /api/topics/{id}/results` trả kết quả theo quyền: Giáo vụ kèm lý do chặn; GVHD, GVPB và hội đồng thấy mọi sinh viên; Sinh viên chỉ thấy dòng của mình sau công bố.
- Điều kiện xác nhận/công bố tính lại từ phiếu trong khóa dòng đề tài. Trạng thái chuyển bằng UPDATE có điều kiện, nên bấm lặp hay bấm đồng thời chỉ ghi một lần.
- Hủy xác nhận giữ lần xác nhận cũ và điểm trong lịch sử; sau công bố thì bị từ chối (PDR-005).
- Công bố cần có bản khóa luận, và nhóm đã chốt bản cuối hoặc đã hết hạn chốt (PDR-059). Công bố xong thì gửi thông báo cho SV của nhóm.
- (2026-12-20, PDR-090) Xác nhận kết quả cần bản cuối (nhóm chốt hoặc hệ thống tự chốt bản báo cáo cuối kỳ mới nhất khi hết hạn). Kiểm chứng: `ScoreWorkflowTests.ConfirmNeedsTheLockedFinalVersion`, `topicUtils.test.ts`, `RoundTopicsTab.test.tsx`.
- Tab Đề tài của Chi tiết đợt dùng API thật.
- Theo review PR #55: cột điểm hiện hệ số thực của đợt, và lời nhắc lệch điểm dùng ngưỡng của đợt và cách xét của PDR-066 (`TopicResultPanel.test.tsx`).
- Migration `AddTopicResults` chỉ thêm `ResultConfirmedAt/ById` và `ResultPublishedAt/ById`.
- Bằng chứng: `ScoreWorkflowTests`, `ScoreConcurrencyTests` (PostgreSQL 17), `ScoreApiTests`; frontend `ScoreCard.test.tsx`, `RoundTopicsTab.test.tsx`, `TopicResultPanel.test.tsx`, `topicUtils.test.ts`.
- Sau merge 02/12 (nhánh `phuc`): giữ nguyên cài đặt trên; thêm nhắc lệch điểm tối đa một lần mỗi người, mỗi đề tài, mỗi ngày Việt Nam (dấu đã nhắc ở `ReminderDispatches`, PDR-066/077; `ScoreWorkflowTests.DeviationReminderReachesEachGraderOncePerTopicPerVietnamDay`), xếp loại theo cận của đợt (PDR-065) và ẩn mục lịch sử loại `Điểm` khỏi Sinh viên.
- Chưa kiểm thử E2E qua trình duyệt với DB test.

**Dependencies:** `P07-S02`, `P04-S03`; PDR-005/011/049/059. OQ-031 đã chốt theo PDR-011: Giáo vụ có thể chuyển trực tiếp `Đã xác nhận` → `Không đủ điều kiện công bố` sau hạn bổ sung nếu không có bản Thesis, có lý do và lưu lịch sử; vẫn cần kiểm chứng API/DB trong G4/G7.

**Lỗi P1 phát hiện khi đối chiếu 01/12/2026, đã sửa (đồng bộ merge 02/12 trên nhánh `phuc`):** `ConfirmResultsCommand` ghi lịch sử đề tài "Xác nhận kết quả" kèm `Điểm KL: <MSSV>: <điểm>` của mọi thành viên, và "Hủy xác nhận kết quả" kèm lý do và điểm (`Scores/ScoreRequests.cs`). Sinh viên đọc được lịch sử này trước khi công bố qua `ListMyProposalsHandler` (`/sv/don-dang-ky` hiển thị lịch sử) và qua `GetTopicHandler` với đề tài do chính nhóm đề xuất, trái BUSINESS_RULES (Sinh viên chỉ thấy điểm sau công bố) và PDR-049. Sửa: mọi mục lịch sử loại `Điểm` (nhập/sửa điểm, xác nhận, hủy xác nhận, gắn cờ và nhắc lệch) không được trả cho Sinh viên ở cả hai đường đọc; Giáo vụ vẫn thấy. Bằng chứng: `ScoreWorkflowTests.StudentsNeverSeeScoreHistoryOfTheirOwnProposal` (backend 554 đạt, 41 test PostgreSQL bỏ qua ở lượt merge 02/12). Chưa kiểm chứng UI→API→DB.

## Checkpoint CP07 — Kết quả đúng và có thể giải thích

**Đối chiếu 02/12/2026, HEAD `9476c1c`:** 21/25 ô đã tick nhờ PR #54/#55; không tick thêm. `StatisticsController.Grades` vẫn trả 409 nên tiêu chí P07-S02 về API/UI/xuất dữ liệu còn mở. Cả ba ô CP07 vẫn mở vì chưa có E2E một và hai SV qua UI→API→DB, chưa kiểm được build/backend suite mới trong lượt audit, và OQ-034/PDR-035 còn chưa chốt/đáp ứng đầy đủ. Frontend typecheck/lint và 655/655 test đạt; chi tiết ở [audit 02/12](AUDIT-2026-12-02.md).

- [ ] Một đề tài 1 SV và một đề tài 2 SV đi hết luồng chấm → xác nhận → công bố. *(2026-12-01: đạt ở mức handler/HTTP với DB thật — `ScoreWorkflowTests`, `ScoreConcurrencyTests`; chưa chạy E2E qua giao diện trên môi trường test.)* *(2026-12-19, một phần: đề tài nhóm 2 SV chạy thật trên Postgres + MinIO qua API và giao diện: 4 phiếu → cờ lệch điểm CBHD 2.67/CBPB 2.33 chặn xác nhận → sửa phiếu → xác nhận → công bố; tổng 7.8/7.3, Thống kê khớp (TB 7.55). Nhóm 1 SV cũng chạy thật cùng ngày: giảng viên phản biện nhập phiếu bằng giao diện (giao diện chặn lưu khi lệch ≥ ngưỡng; sửa lại thì lưu được, toast "Đã lưu CBPB cho 1 sinh viên"), GVHD sửa 10→9 hết lệch, xác nhận và công bố, tổng 7.7 Khá, trạng thái Completed. Còn thiếu: thao tác Chủ tịch sửa điểm lệch của chính mình trên dữ liệu thật; chip "Điểm hướng dẫn/phản biện/hội đồng" ở Tiến độ chưa kiểm tra đổi trạng thái sau khi lưu.)*
- [ ] Công thức, cảnh báo, quyền xem/sửa và lịch sử có test với dữ liệu thực tế.
- [ ] R01–R04/R09 đã chốt; không còn hai điều kiện công bố khác nhau giữa tài liệu và hệ thống.
