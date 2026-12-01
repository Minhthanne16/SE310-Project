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
- [x] Hiện thực điểm khóa luận theo hệ số cấu hình của đợt (mặc định 1 : 1 : 2 : 2), làm tròn số học lên hai chữ số theo PDR-008 và xếp loại theo PDR-065. *(2026-12-01: cận xếp loại đã cấu hình theo đợt, `ThesisGrade.Classify` dùng cận của đợt, test trong `RoundGradingAndConfigTests`; còn thiếu việc tính và hiển thị điểm khóa luận kèm xếp loại trong luồng kết quả thật.)* *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): luồng kết quả thật tính và trả điểm kèm xếp loại: `ResultWorkflowTests.ResultDataUsesTheRoundWeightsThresholdAndGradeBounds`, `PublishNeedsAConfirmedTopicWithALockedThesisThenNotifiesOnlyTheGroup`, `RoundGradingAndConfigTests.ThesisScore_CalculatesWeightedScoreAndRoundsCorrectly`, `MyResult.test.tsx`. Sinh viên thấy xếp loại; bảng của Giáo vụ mới hiện điểm.)*
- [ ] Hiện thực xét lệch theo PDR-066: so từng điểm với điểm khóa luận có hệ số, ngưỡng theo đợt; cảnh báo trước khi lưu, chặn lưu khi điểm đang nhập lệch, lưu-gắn cờ-thông báo khi điểm người khác lệch; Giáo vụ không xác nhận được khi còn lệch. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): đã có so lệch và chặn xác nhận; chưa có cảnh báo trước khi lưu, chặn lưu điểm đang nhập bị lệch, thông báo tự động.)*
- [x] Tổng hợp trạng thái từng SV và đề tài khi một thành viên thiếu phiếu. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): `ResultWorkflowTests.StatusFollowsTheSheetsOfEveryStudent`, `IncompleteGroupIsSkippedWithTheMissingSheetsAndABatchReportsEveryTopic` (nêu phiếu thiếu của từng SV).)*

**Acceptance criteria:**
- [ ] Chỉ tính điểm tổng khi đủ bốn giá trị mỗi SV; cùng đầu vào cho cùng kết quả ở API/UI/xuất dữ liệu.
- [ ] Mốc lệch ngay dưới và đúng bằng ngưỡng, hệ số khác mặc định, điểm đang nhập lệch so với điểm người khác lệch, cùng các giá trị làm tròn giữa và biên xếp loại được test bằng ví dụ đã chốt.

**Verification:** Unit test công thức và test tích hợp 1/2 SV, thiếu một phiếu, điểm 0/10, cảnh báo biên.

**Dependencies:** `P07-S01`; PDR-008/049/065/066.

## Step P07-S03 — Xác nhận, công bố và xem kết quả

**Tham chiếu:** [BUSINESS_RULES — Chấm điểm](../requirements/BUSINESS_RULES.md), [WORKFLOWS — Chấm điểm](../requirements/WORKFLOWS.md), [PDR-049](../decisions/PDR-049-vong-doi-ket-qua-theo-nhom-de-tai.md), [PDR-011](../decisions/PDR-011-tham-quyen-xu-ly-nhom-chua-nop-ban-khoa-luan.md), [PDR-059](../decisions/PDR-059-chot-ban-khoa-luan-cuoi.md), [DESIGN — Kết quả](../DESIGN/03-dac-ta-man-hinh.md#kết-quả), R01/R02/R09.

**Công việc:**
- [ ] Áp dụng PDR-049 cho xác nhận/công bố **cả đề tài** khi mọi SV đủ bốn phiếu và không lệch điểm; lô báo cáo **từng đề tài**; giữ PDR-011 về Giáo vụ xử lý nhóm chưa có bản nào; áp dụng PDR-005 cho mở lại trước công bố. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): quy tắc cả nhóm, lô và mở lại đã có test; chưa test chuyển `Đã xác nhận` → `Không đủ điều kiện công bố` (OQ-031/T40).)*
- [ ] Triển khai xác nhận/công bố từng đề tài và theo lô: chỉ xử lý đề tài đủ điều kiện, báo lý do từng đề tài bị bỏ qua; khóa sửa điểm cả nhóm khi đã xác nhận, cho Giáo vụ mở lại trước công bố với lý do/lịch sử, xác nhận lại rồi mới công bố. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): `ResultWorkflowTests`, `ResultApiTests` đạt; chưa chạy đồng thời trên PostgreSQL và chưa thử trên trình duyệt.)*
- [ ] Cập nhật trạng thái `Đã cho điểm`/`Đã hoàn tất` đúng quy tắc; chỉ SV liên quan thấy điểm sau công bố. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): trạng thái đúng theo test, nhưng chưa đạt vế "chỉ SV liên quan thấy điểm sau công bố": xem lỗi lộ điểm ở ghi chú dưới.)*

**Acceptance criteria:**
- [ ] Không thể công bố đề tài chưa xác nhận hoặc trường hợp bản cuối không đủ điều kiện; lô hỗn hợp xử lý đề tài hợp lệ và trả báo cáo từng đề tài bị bỏ qua với lý do rõ. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): chặn công bố đã có test; lô hỗn hợp mới test ở xác nhận, chưa test ở công bố.)*
- [ ] Một SV thiếu phiếu chặn xác nhận/công bố **toàn bộ đề tài**; sau khi cả đề tài công bố, mỗi SV chỉ xem điểm của mình; Giáo vụ thấy lý do bị chặn. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): chưa đạt do lỗi lộ điểm qua lịch sử đề tài, xem ghi chú dưới.)* **Đã sửa 01/12: mục xác nhận/hủy xác nhận thuộc loại `Điểm`, API không trả loại này cho sinh viên; test `StudentsNeverSeeScoreHistoryOfTheirOwnProposal` (backend 545 đạt, 39 test PostgreSQL bỏ qua).** Mục vẫn mở vì chưa kiểm chứng UI→API→DB.
- [x] Mở lại trước công bố ghi lý do và không xóa dấu vết điểm/xác nhận cũ; mở lại sau công bố bị từ chối. *(2026-12-01: `ResultWorkflowTests.ConfirmLocksTheSheetsAndUnconfirmNeedsAReasonAndKeepsHistory` và `PublishNeedsAConfirmedTopicWithALockedThesisThenNotifiesOnlyTheGroup` đạt trong `dotnet test`.)*
- [ ] Nhóm được Giáo vụ kết thúc `Không đủ điều kiện công bố` vì không nộp bản nào sau hạn bổ sung không xuất hiện như điểm không đạt, kết quả đã công bố hoặc đề tài `Đã hoàn tất`; lý do quyết định tra cứu được theo quyền.

**Verification:** Test trường hợp không có bản cuối, bản có nhưng chưa chốt, đủ/thiếu 4 phiếu, hai SV khác trạng thái, lô toàn hợp lệ/toàn không hợp lệ/hỗn hợp, thao tác lặp và sửa sau xác nhận.

**Trạng thái (2026-12-01):** đã có backend (`ResultsController`, `ResultRules`, `ResultRepository`; không cần migration) và tab Đề tài, thẻ Kết quả của Sinh viên đã nối API. Test: `ResultWorkflowTests` (SQLite), `ResultApiTests` (quyền HTTP), test frontend. Còn thiếu để tick các mục khác: kiểm thử đồng thời trên PostgreSQL (xác nhận song song với sửa phiếu, công bố song song với hủy xác nhận), luồng UI→API→DB trên trình duyệt, trường hợp `Không đủ điều kiện công bố` ở góc nhìn kết quả. P07-S02 còn thiếu cảnh báo trước khi lưu, chặn lưu điểm đang nhập bị lệch và thông báo tự động; phần đã có: so lệch theo PDR-066 và chuyển `Đã cho điểm`/`Có lệch điểm`.

**Sửa sau review (2026-12-01, chưa tick thêm):** lỗi ngoài dự kiến của một đề tài chỉ làm hỏng kết quả đề tài đó trong lô; nhắc lệch điểm tối đa một lần mỗi người, mỗi đề tài, mỗi ngày Việt Nam. Bằng chứng: `ResultWorkflowTests` (SQLite); chưa kiểm thử đồng thời trên PostgreSQL.

**Dependencies:** `P07-S02`, `P04-S03`; PDR-005/011/049/059. OQ-031 đã chốt theo PDR-011: Giáo vụ có thể chuyển trực tiếp `Đã xác nhận` → `Không đủ điều kiện công bố` sau hạn bổ sung nếu không có bản Thesis, có lý do và lưu lịch sử; vẫn cần kiểm chứng API/DB trong G4/G7.

**Lỗi P1 phát hiện khi đối chiếu 01/12/2026 (đọc mã, chưa tái hiện bằng test):** `ConfirmResultsCommand` ghi lịch sử đề tài "Xác nhận kết quả" kèm `Điểm KL: <MSSV>: <điểm>` của mọi thành viên (`ResultRequests.cs`). Sinh viên đọc được lịch sử này trước khi công bố qua `ListMyProposalsHandler` (`/sv/don-dang-ky` hiển thị lịch sử) và qua `GetTopicHandler` với đề tài do chính nhóm đề xuất. Trái BUSINESS_RULES (Sinh viên chỉ thấy điểm sau công bố) và PDR-049. **Đã sửa 01/12: mục xác nhận/hủy xác nhận thuộc loại `Điểm`, API không trả loại này cho sinh viên; test `StudentsNeverSeeScoreHistoryOfTheirOwnProposal` (backend 545 đạt, 39 test PostgreSQL bỏ qua).** Mục vẫn mở vì chưa kiểm chứng UI→API→DB.

## Checkpoint CP07 — Kết quả đúng và có thể giải thích

- [ ] Một đề tài 1 SV và một đề tài 2 SV đi hết luồng chấm → xác nhận → công bố.
- [ ] Công thức, cảnh báo, quyền xem/sửa và lịch sử có test với dữ liệu thực tế.
- [ ] R01–R04/R09 đã chốt; không còn hai điều kiện công bố khác nhau giữa tài liệu và hệ thống.
