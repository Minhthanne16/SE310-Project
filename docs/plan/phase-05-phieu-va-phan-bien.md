# Phase 05 — Mẫu phiếu đánh giá và phân công phản biện

## Mục tiêu

Giáo vụ cấu hình mẫu điểm có hiệu lực và phân công phản biện đúng điều kiện, không để thay mẫu làm sai phiếu đã nhập.

## Step P05-S01 — Mẫu phiếu và tiêu chí

**Tham chiếu:** [DOMAIN_MODEL — Mẫu phiếu](../architecture/DOMAIN_MODEL.md), [DESIGN — Mẫu phiếu](../DESIGN/03-dac-ta-man-hinh.md#mẫu-phiếu-đánh-giá), [PDR-024](../decisions/PDR-024-mau-hoi-dong-chung-phieu-diem-rieng.md), [PDR-025](../decisions/PDR-025-phien-ban-hoa-mau-phieu-da-gan.md), [PDR-026](../decisions/PDR-026-khoa-phien-ban-mau-trong-dot-sau-diem.md), [PDR-027](../decisions/PDR-027-chi-xoa-mau-nhap-chua-gan.md), [PDR-028](../decisions/PDR-028-dong-mau-khong-chan-dot-dang-dung.md), [PDR-035](../decisions/PDR-035-cong-diem-tieu-chi-cap-cuoi.md), R05.

**Công việc:**
- [x] Dùng mẫu HD, PB và mẫu hội đồng chung cho Chủ tịch/Thư ký theo PDR-024; đặt điểm tối đa ở tiêu chí cấp cuối sao cho tổng đúng 10 và tính điểm phiếu bằng tổng điểm cấp cuối theo PDR-035. *(10/12/2026, nhánh `phuc`: bằng chứng ở [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md), C01 và C03–C05.)*
- [x] Mẫu Nháp chưa gán được sửa trực tiếp; từ khi đã gán phải tạo phiên bản mới và giữ bản cũ theo PDR-025. Khóa chuyển phiên bản đang dùng của từng loại mẫu trong đợt từ phiếu đầu tiên theo PDR-026. Chỉ xóa Nháp chưa từng gán theo PDR-027; Đóng ngăn gán mới nhưng đợt cũ vẫn chấm theo PDR-028. *(10/12/2026, nhánh `phuc`: bằng chứng ở [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md), C01 và C03–C05.)*
- [x] Triển khai form, validation trùng tên/thiếu tiêu chí và bản chụp mẫu gắn phiếu để giữ lịch sử. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): `EvaluationTemplateWorkflowTests.RejectsDuplicateTemplateNameIgnoringCaseAndSpaces`, `ActiveTemplateMustHaveMatchingTotals`, `DraftMayBeIncompleteButNotDuplicated`; `EvaluationTemplatePage.test.tsx`. "Bản chụp" thực hiện bằng khóa phiên bản đã gán, phiếu giữ `TemplateId` (`ScoreSheetWorkflowTests.TwoStudentsOfOneGroupGetTheirOwnSupervisorSheetWithFullTrace`).)*

**Acceptance criteria:**
- [ ] HD/PB dùng đúng mẫu của mình; Chủ tịch/Thư ký dùng cùng phiên bản mẫu hội đồng nhưng có hai phiếu điểm độc lập cho mỗi Sinh viên. Phiếu cũ giữ được tên/điểm tiêu chí dù mẫu mới thay đổi. *(Đồng bộ merge 02/12 trên nhánh `phuc`: bằng chứng của nhánh — `ScoreSheetWorkflowTests.SecretaryEntersTwoSeparateCouncilSheetsOnTheSameTemplate`, `FirstSheetOfARoleLocksTheTemplateVersionOfThatRoleOnly`, `EvaluationTemplateWorkflowTests.PreviouslyAssignedTemplateRetainsCriteriaAfterUnassignment` đạt sau merge; giữ chưa tick theo trạng thái của main, chờ team duyệt.)* *(10/12/2026, nhánh `phuc`: bằng chứng ở [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md), C01 và C03–C05.)*
- [ ] Không sửa trực tiếp tiêu chí của phiên bản mẫu đã gán; tạo phiên bản mới không tự sửa phiếu cũ hoặc tự đổi mẫu đang dùng của đợt. *(Audit 29/11: đã khóa sửa tiêu chí và tạo version mới độc lập; EvaluationTemplateWorkflowTests:329–356. Bảo toàn phiếu cũ chờ P07.)* *(Đồng bộ merge 02/12 trên nhánh `phuc`: phiếu thật nay có; mẫu đã gán bị khóa sửa, phiên bản mới có ID riêng và không có gán (`PreviouslyAssignedTemplateRetainsCriteriaAfterUnassignment`); phiếu giữ `TemplateId` cũ. Giữ chưa tick theo trạng thái của main, chờ team duyệt.)* *(10/12/2026, nhánh `phuc`: bằng chứng ở [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md), C01 và C03–C05.)*
- [x] Sau phiếu đầu tiên của một loại mẫu, các phiếu còn lại trong đợt dùng đúng phiên bản đã khóa; loại mẫu khác chưa có phiếu vẫn có thể chọn phiên bản mới có lịch sử. *(2026-12-01: gán/gỡ mẫu bị chặn khi vai trò đã có phiếu trong đợt, vai trò khác vẫn gán được — `ScoreSheetWorkflowTests.FirstSheetOfARoleLocksTheTemplateVersionOfThatRoleOnly`; đua với phiếu đầu tiên trên PostgreSQL — `ScoreSheetConcurrencyTests.FirstSheetAndTemplateSwapLeaveSheetsOnTheAssignedTemplate`.)*
- [x] Mẫu đã từng gán không xóa được dù hiện đã gỡ gán hoặc chưa có điểm; mẫu Nháp chưa từng gán xóa được theo quyền Giáo vụ. *(Audit 29/11: EvaluationTemplateWorkflowTests dòng 234–243, 313–365 đạt trên suite mặc định; áp dụng cho mẫu mới có lịch sử xác thực. Xử lý Nháp legacy cần chốt riêng.)*
- [x] Mẫu đã Đóng không gán được cho đợt mới; các đợt đã gán trước khi Đóng vẫn lưu phiếu còn thiếu bằng đúng phiên bản và không đổi phiếu cũ. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): chặn gán mới có test (`AssignsOnlyActiveTemplatesAndBlocksDeletingAssignedOnes`); chưa có test chấm tiếp bằng mẫu đã Đóng ở đợt đã gán.)* *(10/12/2026, nhánh `phuc`: `ClosedTemplateStillScoresTheRoundThatAlreadyUsesIt`, `RepeatingAnAssignmentOfAClosedTemplateIsStillAccepted`.)*
- [x] Mẫu có tổng tối đa khác 10 không được đưa vào dùng; tiêu chí cha không bị cộng hai lần, điểm phiếu khớp tổng điểm cấp cuối. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): chưa đạt, thang mẫu vẫn cho đến 100 (R07, OQ-034c); phiếu chỉ quy đổi về thang 10.)* *(10/12/2026, nhánh `phuc`: bằng chứng ở [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md), C01 và C03–C05.)*
- [x] Không xóa/sửa mẫu đang được phiếu điểm tham chiếu theo quy tắc đã chốt. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): phiếu chỉ tạo trên mẫu đã gán (đã khóa); `CannotDeleteAssignedTemplateEvenWhenRemovalIsConfirmed`, `PreviouslyAssignedTemplateRetainsCriteriaAfterUnassignment`, FK `ScoreSheet.TemplateId` Restrict; đổi/gỡ gán sau phiếu bị 409 (`FirstSheetOfARoleLocksTheTemplateVersionOfThatRoleOnly`).)*

**Verification:** Test gán mẫu, sửa sau gán, sửa sau khi có phiếu, trùng tiêu chí, tổng tối đa 10 và cấu trúc cha/con nhiều cấp.

**Dependencies:** `CP02`; PDR-024–028/035.

## Step P05-S02 — Phân công phản biện

**Quyết định 2026-12-15 theo [PDR-085](../decisions/PDR-085-lich-nhap-cong-bo-phan-cong-va-gia-han-dang-ky.md):** Còn triển khai chuẩn bị phân công trước khi có lịch và chặn SV thấy GVPB trước khi Giáo vụ công bố. GV được phân công thấy thông tin của mình từ khi lưu.

**Đối chiếu phụ thuộc A11/R30 ngày 12/12/2026 (HEAD `ffe5b99c` + working tree):** xóa đợt Nháp nay gỡ gán mẫu hiện hành, đóng lịch sử xác thực còn mở và giữ mẫu/khóa phiên bản/lịch sử cũ, không tác động đợt khác. Bằng chứng đỏ→xanh: `RoundWorkflowTests.DeletingDraftRemovesAssignmentsAndClosesKnownHistoryWithoutDeletingTemplates`; nhóm test RoundWorkflow/EvaluationTemplateWorkflow/RoundMilestoneRule đạt **59/59** (SQLite). Không sửa cấu hình điểm hay repository mẫu; chưa kiểm cạnh tranh PostgreSQL hoặc giải quyết legacy. Không thay tick P05-S01/CP05; Phase 05 **10/20, còn 10**.

**Tham chiếu:** [ROLES](../product/ROLES.md), [WORKFLOWS — Phân công](../requirements/WORKFLOWS.md), [DESIGN — Giảng viên phản biện](../DESIGN/03-dac-ta-man-hinh.md#giảng-viên-phản-biện), [PDR-021](../decisions/PDR-021-phan-cong-phan-bien-sau-duyet-de-cuong.md), [PDR-022](../decisions/PDR-022-dieu-kien-nhap-diem-phan-bien.md), [PDR-023](../decisions/PDR-023-khoa-thay-giang-vien-phan-bien-sau-phieu.md), R05.

**Công việc:**
- [x] Giao phản biện từ khi đề cương đã duyệt theo PDR-021, không chờ hai báo cáo; chỉ mở **nhập điểm** sau khi có báo cáo cuối kỳ theo PDR-022, hiển thị lý do chưa đủ điều kiện. *(Đã làm và test: phân công, lý do chưa đủ điều kiện, `ReviewerRules.ScoreBlocker` và cờ `canScore` ở `/api/reviewer-assignments/mine`. Còn lại: chặn lưu phiếu thật, thuộc P07-S01.)* *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): phần chặn lưu phiếu thật đã xong: `ScoreSheetWorkflowTests.ReviewerWaitsForTheFinalReportButNotForMidtermOrFinalisedThesis`, `ReviewerAssignmentWorkflowTests.ApprovedOutlineIsEnoughWithoutMidtermOrFinalReport`.)*
- [x] Triển khai gán từng đề tài/hàng loạt; chặn GVHD phản biện chính đề tài mình, kiểm tra một người được gán đồng thời (nghĩa của "đồng thời" ở [PDR-062](../decisions/PDR-062-phan-cong-phan-bien-mot-gvpb-moi-de-tai.md)).
- [x] Nếu giữ chức năng “Tự gợi ý”, chốt thuật toán và tính chất gợi ý; Giáo vụ xác nhận trước khi lưu (giữ chức năng; thuật toán và tính chất ở PDR-062, chỉ điền sẵn bản nháp).
- [x] Cho đổi Giảng viên phản biện trước phiếu có lịch sử/thông báo; kiểm tra mốc phản biện đã cấu hình (PDR-067/R50); từ phiếu đầu tiên khóa thay người theo PDR-023, kể cả khi chỉ một Sinh viên đã có phiếu (khóa dựa trên `ReviewerFirstScoredAt`; P07 đặt dấu này cùng transaction với phiếu đầu tiên). *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): khóa bằng phiếu thật đã có test; còn thiếu kiểm mốc phản biện đã cấu hình (R50).)* *(10/12/2026, nhánh `phuc`: đã chặn phân công khi mốc trống, `AssigningNeedsTheReviewScheduleMilestone`.)*

**Acceptance criteria:**
- [x] Đề tài đã duyệt đề cương nhưng chưa nộp một hoặc cả hai báo cáo vẫn được phân công; đề tài chưa duyệt bị chặn với lý do. Gán hợp lệ hiện ở màn GV phản biện; GV không được phân công không xem/chấm dữ liệu kín.
- [x] Đã phân công nhưng chưa có báo cáo cuối kỳ thì không lưu được phiếu phản biện; thiếu báo cáo giữa kỳ hoặc chưa chốt bản cuối không tự khóa nhập điểm nếu báo cáo cuối kỳ đã nộp. *(2026-12-01: `ScoreSheetWorkflowTests.ReviewerWaitsForTheFinalReportButNotForMidtermOrFinalisedThesis` — 409 khi thiếu cuối kỳ, lưu được khi có cuối kỳ dù không có giữa kỳ/bản chốt.)*
- [x] Gán trùng, gán GVHD và thay sau điểm được xử lý theo quy tắc; thao tác hàng loạt báo rõ dòng thành công/thất bại. *(Audit 29/11: cơ chế khóa theo cờ đã test; chưa có phiếu thật và vai trò PDR-070 còn sai.)* *(Đồng bộ merge 02/12 trên nhánh `phuc`: `ReviewerRules.CandidateBlocker` vẫn dùng `IsLecturerOf` (vai trò Hướng dẫn) thay vì vai trò Phản biện (R02).)* *(10/12/2026, nhánh `phuc`: R02 đã sửa (C01); `OnlyTheReviewerRoleMakesALecturerACandidate`, API cùng tên vai trò, `BatchReportsEachRowAndKeepsValidRows`, `FirstReviewerSheetLocksChangingTheReviewer`; backend 631/631 gồm PostgreSQL; đã thử gán trên trình duyệt.)*
- [x] Đổi người sau phiếu đầu tiên bị từ chối; điểm đã nhập giữ nguyên người chấm; đổi trước phiếu lưu lịch sử và thông báo người bị ảnh hưởng. *(2026-12-01: phiếu PB thật đặt dấu khóa cùng transaction, đổi sau phiếu trả lý do khóa PDR-023, phiếu giữ `GraderId` — `ScoreSheetWorkflowTests.FirstReviewerSheetLocksChangingTheReviewer`; đua phiếu đầu tiên với đổi GVPB chỉ một bên thắng trên PostgreSQL — `ScoreSheetConcurrencyTests.FirstReviewerSheetAndReviewerChangeNeverBothWin`.)* *(Đã test từ chối khi `ReviewerFirstScoredAt` đã đặt, đổi trước phiếu có lịch sử và thông báo cả hai GV, đua với dấu khóa trên PostgreSQL; "điểm giữ nguyên người chấm" cần phiếu thật ở P07.)*

**Verification:** Test ma trận điều kiện, quyền, xung đột gán và dữ liệu đồng thời; luồng Giáo vụ gán → GV xem.

**Dependencies:** `P04-S01` cho đề cương đã duyệt; báo cáo cuối kỳ ở `P04-S02` chỉ là điều kiện nhập điểm phản biện trong Phase 07, không chặn phân công; PDR-021–023.

**Đối chiếu lại 01/12/2026:** đợt `Đã kết thúc` không gán/gỡ mẫu được (`FinishedRoundRejectsAssigningAndUnassigningTemplates`), nhưng API vẫn nhận gán cho mã đợt không tồn tại (R29 còn một phần); gán lại đúng mẫu đã Đóng trả 400 (R33).

**10/12/2026 (nhánh `phuc`):** đã sửa R29 (đợt không tồn tại trả 404) và R33 (gán lại mẫu đã Đóng trả 200). Xem C04 trong [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md).

## Checkpoint CP05 — Phản biện sẵn sàng chấm

- [x] Có mẫu có hiệu lực, phân công hợp lệ và danh sách GV phản biện lấy dữ liệu thật. *(10/12/2026, nhánh `phuc`: bằng chứng ở [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md), C01 và C03–C05.)*
- [x] Mẫu/phiếu có lịch sử phiên bản; điều kiện phân công không mâu thuẫn với WORKFLOWS. *(10/12/2026, nhánh `phuc`: bằng chứng ở [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md), C01 và C03–C05.)*
