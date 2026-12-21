# Phase 04 — Đề cương, bài nộp và bản khóa luận cuối

## Mục tiêu

> **Cập nhật 2026-12-15 (B10):** cảnh báo quá hạn báo cáo cuối kỳ đã có ở tác vụ nhắc (xem Phase 08). Hạn riêng cho báo cáo cuối kỳ của từng nhóm vẫn chờ chốt; P04-S02 giữ `- [ ]`.
**Cập nhật 2026-12-15 theo [PDR-084](../decisions/PDR-084-chot-gioi-han-nhom-va-cong-bo-luot-bao-ve.md):** Kiểm tra luồng nộp PDF Báo cáo cuối kỳ của đúng đề tài để cấp điều kiện công bố lịch. Luồng hạn riêng cho báo cáo cuối kỳ còn mở theo câu 20. Hạn riêng của bản khóa luận theo PDR-011 áp dụng cho loại bài nộp khác.
> **Cập nhật 2026-12-12 (phần 2/4, PR #67):** PDF phải có header `%PDF-` và trailer `startxref … %%EOF` (dùng chung đề cương/báo cáo), mốc thiếu ngày không còn là OnTime, chốt bản cuối loại trừ với yêu cầu sửa cuối kỳ, Không đủ điều kiện công bố chỉ từ trạng thái nguồn PDR-011. CP04 chưa đóng: thiếu bằng chứng storage thật.

Nhóm nộp tài liệu theo phiên bản; GVHD nhận xét/duyệt đề cương; bản khóa luận cuối được chốt theo quy tắc đã quyết định.

## Step P04-S01 — Đề cương và yêu cầu chỉnh sửa

**Tham chiếu:** [WORKFLOWS — Thực hiện](../requirements/WORKFLOWS.md), [BUSINESS_RULES — Tài liệu](../requirements/BUSINESS_RULES.md), [PDR-013](../decisions/PDR-013-yeu-cau-chinh-sua-de-cuong.md), [PDR-041](../decisions/PDR-041-han-nop-tre-rieng-tung-moc.md), [PDR-049](../decisions/PDR-049-vong-doi-ket-qua-theo-nhom-de-tai.md), [PDR-057](../decisions/PDR-057-de-cuong-va-yeu-cau-chinh-sua.md).

**Trạng thái (2026-11-12):** đã làm theo [PDR-057](../decisions/PDR-057-de-cuong-va-yeu-cau-chinh-sua.md) (API `api/topics/{id}/outline`, màn `/de-tai/[id]`, `/sv/de-tai`, `/gv/huong-dan`). Còn thiếu nhận nộp trễ của mốc Đề cương vì chưa lưu hạn trễ riêng (PDR-041, phụ thuộc P02).

**Công việc:**
- [x] Áp dụng PDR-013: GVHD tạo/đóng từng yêu cầu, nhóm nộp một phiên bản cho cả lần sửa, mốc Đề cương chung; xác định bản hiện hành đang chờ GVHD xử lý.
- [x] Triển khai nộp phiên bản, nhận xét, yêu cầu sửa, nộp lại có liên kết yêu cầu và duyệt đề cương; giữ phiên bản cũ.
- [x] ~~Chuyển đề tài sang `Đang thực hiện` chỉ khi đề cương được GVHD hợp lệ duyệt.~~ Thay bằng PDR-049: `Đang thực hiện` bắt đầu khi hết thời gian đăng ký; duyệt đề cương chỉ hoàn tất chặng Đề cương, lưu người/thời điểm/phiên bản duyệt và **không đổi trạng thái** đề tài.

**Acceptance criteria:**
- [x] Nộp lại không ghi đè bản cũ; GVHD chỉ duyệt đề cương mình hướng dẫn; SV nhìn được yêu cầu cần xử lý.
- [x] Nhóm không tự đóng yêu cầu; một lần nộp lại có thể xử lý nhiều yêu cầu; còn bất kỳ yêu cầu nào mở thì không duyệt (trạng thái đề tài không đổi khi duyệt, theo PDR-049). *(Audit 29/11: OutlineWorkflowTests.RevisionLoopWithSeveralRequestsUntilApproval và GroupMembersCannotResolveRequestsAndOtherLecturersCannotReview đạt; full PostgreSQL 492/492 sau build tuần tự cũng đạt, gồm OutlineConcurrencyTests cho BE-07.)*

**Verification:** Test vòng yêu cầu sửa nhiều lần, quyền GV khác, lịch sử phiên bản và trạng thái đề tài.

- Bằng chứng (2026-11-12):
  - `OutlineWorkflowTests` (17 ca): vòng nhiều yêu cầu, quyền, phiên bản cũ, hạn mốc, duyệt cũ, ghi đồng thời, tóm tắt GVHD.
  - `TopicApiTests.OutlineEndpointsOverHttp`: multipart, tải PDF, 400/403/404/409.
  - Test giao diện `OutlineSection`, `SupervisionPage`.
  - E2E 34/34 trên PostgreSQL + MinIO qua proxy Next.js: tệp 15 MB, hai lần nộp đồng thời, cascade khi xóa đợt.
  - Kiểm thử trình duyệt 27/27 gồm bề rộng 390px.

**Dependencies:** `CP03`; PDR-013/041 cho yêu cầu sửa và nhánh nộp trễ.

## Step P04-S02 — Báo cáo giữa kỳ/cuối kỳ và lưu trữ

**Tham chiếu:** [DESIGN — Không gian đề tài](../DESIGN/03-dac-ta-man-hinh.md#không-gian-đề-tài-sinh-viên), [NON_FUNCTIONAL](../requirements/NON_FUNCTIONAL.md), [PDR-039](../decisions/PDR-039-chi-nhan-pdf-cho-ban-nop-hoc-thuat.md)–[PDR-042](../decisions/PDR-042-giu-moi-phien-ban-tai-lieu-khong-tu-xoa.md), R11.

**Công việc:**
- [x] Áp dụng PDF tối đa 20 MB mỗi tệp theo PDR-039/040, hạn trễ riêng từng mốc theo PDR-041 và giữ mọi phiên bản sau kết thúc đợt theo PDR-042; xác định quyền tải/xem theo vai trò, thiết kế storage không đưa secret lên frontend.
- [x] Triển khai upload/đọc tài liệu theo quyền; ghi người nộp, thời điểm, phiên bản, ghi chú thay đổi khi quy tắc yêu cầu.
- [ ] Kết nối cấu hình mốc của đợt với nhận/từ chối nộp, nhãn nộp trễ và lỗi file. *(Audit 29/11: SubmissionRules chưa xử lý mốc chưa cấu hình theo PDR-067. )*

**Acceptance criteria:**
- [ ] Tệp không phải PDF, giả PDF, quá 20 MB hoặc vượt quyền bị từ chối; PDF hợp lệ có thể tải lại, mọi phiên bản cũ còn nguyên sau khi đợt kết thúc. *(2026-12-19, một phần: E2E `app/scripts/e2e-phan-2-luong-chinh.py` trên Postgres + MinIO thật 36/36 qua; file giả PDF và quá 20 MB bị 400, chưa đăng nhập không tải được, bản cũ vẫn tải được. Còn thiếu: kiểm tra sau khi đợt kết thúc.)*
- [ ] Trước, đúng và sau hạn cho kết quả theo quyết định; thao tác thất bại không để bản ghi/tệp mồ côi.

**Verification:** Test upload thật trên storage test, quyền tải của SV/GVHD/GVPB/Giáo vụ và tình huống lỗi storage.

*(2026-11-16: Hoàn thành Không gian đề tài theo [PDR-061](../decisions/PDR-061-khong-gian-de-tai-khung-va-tab.md); màn hình không gian đề tài dùng chung cho cả 3 vai trò: Sinh viên, Giảng viên hướng dẫn và Giáo vụ (`WorkspacePage`); điều kiện "đề cương đã duyệt" để mở Báo cáo giữa kỳ và Cuối kỳ đã hoàn tất; tiến độ 6 chặng được tính toán thuần túy từ dữ liệu thật. Còn lại: upload thật trên MinIO qua proxy Next.js với tệp gần 20 MB; quyền của GV phản biện chờ P05; nhận xét và checklist yêu cầu cho Giữa kỳ/Cuối kỳ theo A13.)*

**Dependencies:** `P04-S01`, `P02-S02`; PDR-039–042.

## Step P04-S03 — Chốt bản cuối và ngoại lệ không có bản nộp

**Tham chiếu:** [BUSINESS_RULES — Chấm điểm](../requirements/BUSINESS_RULES.md), [DESIGN — Không gian đề tài/Kết quả](../DESIGN/03-dac-ta-man-hinh.md), OQ-002/R01.

**Công việc:**
- [ ] Giữ PDR-011: không có bản nào lúc hết hạn → chờ ngoại lệ; Giáo vụ cấp hạn bổ sung riêng **một lần** ưu tiên cấu hình nộp trễ chung; nhóm tự chốt hoặc hệ thống chốt bản mới nhất khi hết hạn; nếu vẫn không có bản, Giáo vụ kết thúc đề tài ở trạng thái riêng `Không đủ điều kiện công bố` có lý do, không tự đánh không đạt và không mở lại bằng thao tác thường. *(Audit 29/11: PDR-060 còn race với yêu cầu sửa báo cáo cuối kỳ và chốt bản. )*
- [ ] Triển khai chốt thủ công/tự động theo quyết định; idempotent để job chạy lặp không tạo nhiều bản cuối. *(Audit 29/11: SubmissionRepository có race giữa upload và chốt, cần test PostgreSQL. )* *(2026-12-19, một phần: E2E `app/scripts/e2e-phan-2-luong-chinh.py` trên Postgres + MinIO thật 36/36 qua; job chạy lặp không nhân đôi lịch sử chốt, chốt thủ công bị chặn khi còn yêu cầu sửa. Còn thiếu: đua upload/chốt đã có `ThesisSubmissionConcurrencyTests` (PostgreSQL thật, 857/857 qua 2026-12-19); còn thiếu kiểm tra nhiều tab đồng thời qua UI.)*
- [x] Hiển thị trạng thái bản cuối và trường hợp chờ xử lý ngoại lệ cho Giáo vụ.
- [x] (2026-12-20, [PDR-090](../decisions/PDR-090-chot-ban-cuoi-trong-bao-cao-cuoi-ky.md)) Chốt bản cuối chuyển vào Báo cáo cuối kỳ: Sinh viên chốt phiên bản mới nhất ở khối Cuối kỳ của Không gian đề tài; hết hạn mốc 5 hệ thống tự chốt bản mới nhất; Giáo vụ chỉ xác nhận kết quả khi đã có bản cuối. Code và test đã xong (2026-12-21: backend 877/877 kể cả test PostgreSQL thật, frontend 846/846; `SubmissionWorkflowTests`, `SubmissionReviewWorkflowTests`, `ScoreWorkflowTests.ConfirmNeedsTheLockedFinalVersion`, `SubmissionPanel.test.tsx`). Thử tay trên trình duyệt với đợt demo ở bản chạy tách biệt (2026-12-21): Sinh viên nộp 2 bản rồi chốt; Giáo vụ bị khóa nút Xác nhận khi chưa chốt; hết hạn hệ thống tự chốt bản mới nhất và Giáo vụ xác nhận được. E2E `e2e-phan-2-luong-chinh.py` 36/36.

**Acceptance criteria:**
- [x] Chỉ một phiên bản được đánh dấu bản cuối; bản trước còn tra cứu được; trường hợp không có bản được xử lý rõ theo OQ-002.
- [x] Hạn bổ sung của một nhóm không mở quyền nộp cho nhóm khác; nhóm được cấp hạn nhìn thấy thời điểm kết thúc và lý do.
- [ ] Nếu nhóm đã nộp trong hạn bổ sung nhưng chưa tự chốt, hệ thống chốt đúng bản mới nhất khi hết hạn; job chạy lại không đổi bản cuối hoặc nhân đôi lịch sử. *(Audit 29/11: Có nguy cơ chọn bản cũ nếu job chờ giao dịch upload. )* *(2026-12-19, một phần: E2E `app/scripts/e2e-phan-2-luong-chinh.py` trên Postgres + MinIO thật 36/36 qua; job tự chốt đúng bản mới nhất khi hết hạn mốc, chạy lặp không đổi bản cuối. Còn thiếu: kịch bản hạn bổ sung do Giáo vụ cấp (đua với upload đã có `ThesisSubmissionConcurrencyTests`, 857/857 qua 2026-12-19).)*
- [ ] Khi hết hạn bổ sung mà vẫn không có bản, hệ thống không tự kết thúc; chỉ Giáo vụ được ghi quyết định “Không đủ điều kiện công bố”, có lý do và lịch sử, không xuất thành điểm không đạt. *(Audit 29/11: Có nguy cơ xác định thiếu bản trong lúc upload đang commit. )*
- [x] Quyết định kết thúc đưa đề tài vào trạng thái riêng, không vào `Đã hoàn tất`; hạn riêng cho đúng nhóm vẫn nhận nộp khi cấu hình nộp trễ chung tắt.
- [x] Sau khi đã cấp hạn bổ sung một lần, yêu cầu cấp lần hai cho cùng nhóm/đề tài bị từ chối và lịch sử lần đầu vẫn còn.
- [x] Đề tài đã kết thúc `Không đủ điều kiện công bố` không nhận nộp/chấm tiếp hoặc mở lại bằng thao tác thông thường.
- [x] Điều kiện công bố được Phase 07 dùng đúng, không tự coi hết hạn là có bản cuối nếu quyết định không cho. *(Audit 29/11: phần chốt bản cuối đã có, tích hợp công bố kết quả chờ P07.)* *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): `ResultRules.PublishBlocker` đòi có bản khóa luận và đã chốt hoặc hết hạn (kể cả hạn bổ sung); `ResultWorkflowTests.PublishNeedsAConfirmedTopicWithALockedThesisThenNotifiesOnlyTheGroup`, `AfterTheFinalDeadlinePublishLocksTheLatestThesisVersion`. Race ở bước chốt vẫn mở tại các mục trên.)*

**Verification:** Test không có bản, một bản, nhiều bản, chốt lặp và job sau hạn.

**Dependencies:** `P04-S02`; OQ-002.

**Đối chiếu lại 01/12/2026:** còn mở, xác nhận trong mã: `SubmissionPolicy.IsPdf` chỉ kiểm chữ ký đầu và `%%EOF` (R13); mốc chưa đặt ngày được coi là còn đúng hạn (`SubmissionRules.Window`, R08); kiểm yêu cầu sửa Cuối kỳ nằm ngoài giao dịch chốt (R05).

## Checkpoint CP04 — Tài liệu có thể truy vết

- [ ] Đề cương duyệt/chỉnh sửa, báo cáo nhiều phiên bản và bản cuối hoạt động trên dữ liệu thật.
- [ ] PDR-011/013/039–042 được đối chiếu; quyền tải và lỗi tệp có bằng chứng kiểm thử.

> **Ghi chú 2026-12-19 ([PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md)):** các route Sinh viên nêu ở mục này (`/sv/dang-ky`, `/sv/don-dang-ky`, `/sv/de-tai`) nay chuyển hướng; danh sách đề tài và đề xuất của Sinh viên là tab của `/sv/dot/{id}`. Trạng thái các bước phía trên không đổi.
