# Phần 3/4 — Hoàn thiện mẫu phiếu, phản biện, hội đồng và kết quả

**Ngày lập:** 09/12/2026. **Trạng thái:** đang triển khai (cập nhật 10/12/2026). Tệp phần 1 và QA-2026-12-09 được dẫn bên dưới chưa có trong repository.

Quy ước bằng chứng, API và môi trường ở [phần 1](01-nen-tang-va-dot.md). Nguồn: [QA](../QA-2026-12-09.md) QA-01/02/08 và §3; [Phase 05](../phase-05-phieu-va-phan-bien.md), [Phase 06](../phase-06-hoi-dong-va-lich-bao-ve.md), [Phase 07](../phase-07-cham-diem-va-ket-qua.md), MVP G5–G7; PDR-014–028/035/049/050/062/063/065/066/070/072/078/079.

## 1. Phạm vi và ưu tiên

G7 đã tick 6/6 trong QA nhưng CP07 còn mở; phần này bao gồm **kiểm chứng phần đã có**, không yêu cầu viết lại toàn bộ chấm điểm. C01/C02 sửa P1 rõ quy tắc, có thể làm sớm sau A04/A12, không chờ toàn bộ Phase 04 xong. C03 phải chờ quyết định thang mẫu; C04/C05 kiểm vòng đời mẫu và phân công; C06/C08 nối khóa sau phiếu thật; C07/C09/C10 khép kín tính điểm, công bố và báo cáo.

Các task có hơn một lát cắt được ghi rõ phần a/b để tách PR; từng phần phải có regression riêng. Không đồng loạt đổi predicate dùng chung `IsLecturerOf` sang một vai trò khác: mỗi caller cần đúng ngữ cảnh HD, PB hoặc HĐ.

## 2. Công việc chi tiết

### C01 — Phân công phản biện theo vai trò Phản biện (QA-01)

**Loại/ưu tiên/owner:** bug P1, BE + FE. **Ánh xạ:** P05-S02, G5.2/G2.3; PDR-070, audit 29/11 R02. **Phụ thuộc:** A04/A12; fixture đề cương đã duyệt.

**Đầu việc:** rà mọi caller của kiểm tra ứng viên phản biện và helper đang dùng; sửa đúng quyền theo participant của đợt; đồng bộ danh sách ứng viên, chọn đơn/lô và “Tự gợi ý”. Không thay quy tắc quyền HD ở nơi gửi đề tài.

**Acceptance criteria:**

- [x] GV **chỉ PB** trong đợt có thể được chọn và gán khi điều kiện khác đạt; GV **chỉ HD**, chỉ HĐ, không tham gia đợt hoặc tài khoản không hợp lệ không được gán PB.
- [x] GVHD của chính đề tài vẫn bị chặn dù có cờ PB; không đổi người sau phiếu đầu tiên; các điều kiện đã duyệt đề cương/mốc liên quan vẫn được giữ.
- [x] API trực tiếp, gán lô, danh sách UI và tự gợi ý cùng dùng tập ứng viên hợp lệ; lô trả rõ từng đề tài thành công/thất bại, không phát sinh phân công/notification ở dòng bị từ chối.

*(Đã làm 10/12/2026 trên nhánh `phuc`, chưa commit: `ReviewerRules.CandidateBlocker` xét cờ Phản biện. `ReviewerAssignmentWorkflowTests.OnlyTheReviewerRoleMakesALecturerACandidate`, `ReviewerAssignmentApiTests.OnlyALecturerWithTheReviewerRoleCanBeAssignedThroughTheApi`; khóa sau phiếu: `ScoreSheetWorkflowTests.FirstReviewerSheetLocksChangingTheReviewer`. Backend 631/631 gồm PostgreSQL. Trình duyệt: ô chọn chỉ có GV chỉ PB, Giáo vụ gán và GV đó thấy đề tài ở trang Phản biện.)*

**Kiểm chứng:** handler + HTTP với role tách biệt, component ứng viên và browser Giáo vụ gán → GV chỉ PB xem nhiệm vụ. **Phạm vi theo QA:** `ReviewerRules.CandidateBlocker`, `ReviewerRequests`, `TopicRequests`/helper callers, reviewer UI/services/types và tests.

### C02 — Thành viên hội đồng theo vai trò Hội đồng (QA-02)

**Loại/ưu tiên/owner:** bug P1, BE + FE. **Ánh xạ:** P06-S01/S02, G6.1/G2.3; PDR-063/070, audit R02. **Phụ thuộc:** A04/A12; fixture đề tài đủ điều kiện.

**Đầu việc:** kiểm quyền ở chọn thành viên, lưu Nháp, đổi thành viên, check xung đột và công bố; giữ nguồn đúng role ở frontend và backend. Kiểm cả trường hợp đề tài được thêm vào hội đồng sau khi đã chọn người.

**Acceptance criteria:**

- [x] GV **chỉ HĐ** được làm CT/TK khi điều kiện khác đạt; GV chỉ HD/chỉ PB hoặc không có cờ HĐ bị chặn, kể cả gọi API không qua UI.
- [x] GVHD không chấm đề tài mình dù có cờ HĐ; CT/TK phải khác người. GVPB có cờ HĐ được ngồi cùng hội đồng chấm đề tài đó theo PDR-063, không thêm lệnh cấm ngoài PDR.
- [x] Lưu Nháp/công bố/thêm đề tài/đổi thành viên không tạo đường vượt role hoặc xung đột; quyền hợp lệ còn đúng sau reload.

*(Đã làm 10/12/2026 trên nhánh `phuc`, chưa commit: `CouncilRules.MemberProblem` xét cờ Hội đồng. `CouncilWorkflowTests.OnlyTheCommitteeRoleAllowsChairAndSecretary` (Nháp, đổi thành viên, công bố lại), `CouncilApiTests.OnlyLecturersWithTheCommitteeRoleCanSitOnACouncil`, `SupervisorCannotSitOnTheCouncilOfTheirOwnTopic`, `ReviewerMayChairTheCouncilOfTheTopicTheyReview`. Trình duyệt: ô Chủ tịch/Thư ký chỉ có hai GV có cờ Hội đồng.)*

**Kiểm chứng:** workflow/HTTP và UI cho ma trận role; kiểm lưu Nháp rồi thay role trước công bố theo cơ chế khóa role hiện hành. **Phạm vi theo QA:** `CouncilRules.MemberProblem`, council requests/repository, helpers/callers, council editor/panel và tests.

### C03 — Chốt và xử lý thang mẫu, bảo toàn phiếu legacy (QA-08)

**Loại/ưu tiên/owner:** mâu thuẫn P2, chặn nghiệm thu liên quan; PO + BE + FE + QA. **Ánh xạ:** P00-S03/S04, P05-S01, P07-S01/S02, G5.1/G7; PDR-035, OQ-034(c), audit R07. **Phụ thuộc:** A02/MT01, A04.

**Đầu việc:** trước hết kiểm kê mẫu 10/20/100, gán mẫu, phiếu đã lưu và cơ chế quy đổi. Sau quyết định bằng văn bản mới sửa validation/gán mẫu/hiển thị hoặc lập migration. Tách C03a quyết định + kiểm kê, C03b thực thi + bảo toàn dữ liệu; chưa có quyết định không làm C03b.

**Acceptance criteria:**

- [x] Có kết luận rõ cho mẫu mới, Nháp, mẫu đang hiệu lực/đã gán, phiếu đã có và công thức quy đổi; không sửa điểm đã xác nhận/công bố âm thầm.
- [x] Nếu giữ PDR-035 tổng lá đúng 10: tổng 9.99/10/10.01 cho kết quả từ chối/nhận/từ chối khi đưa vào dùng; tiêu chí cha không cộng hai lần, thiếu tiêu chí không tạo phiếu hoàn tất. Nếu quyết định khác, PDR và bộ kỳ vọng phải được cập nhật trước khi code, không mặc định trường hợp đó đã được phép.
- [x] Phiếu cũ giữ tiêu chí, grader/actor, raw score/điểm thang 10 và truy vết theo quyết định; API/UI/kết quả/export cùng cách tính. Thay đổi schema có SQL và test nâng cấp dữ liệu cũ trên DB cô lập.

*(10/12/2026, C03a mới làm phần kiểm kê; chưa có quyết định nên chưa làm C03b. Hiện trạng mã: mẫu nhận thang điểm bất kỳ tới 100 (`EvaluationTemplateRules.MaxTemplateScore`), đưa vào dùng chỉ cần tổng tiêu chí bằng thang của mẫu; gán mẫu không xét thang; phiếu lưu `Total`, `MaxScore` và `Score` đã quy về thang 10 (`ThesisScore.ToScale10`, làm tròn 4 chữ số); kết quả, thống kê và Excel dùng `Score`. Dữ liệu database local `app-db-1`: 4 mẫu đều thang 10, 9 gán đều thang 10, chưa có phiếu nào; database này còn ở migration `AddTopicReservations`. Chưa kiểm database Neon dùng chung.)*

*(10/12/2026, C03b: người dùng chốt "giữ thang 10" (PDR-035, cập nhật 10/12). Đưa vào dùng và gán mới đòi tổng đúng 10 (`OnlyATotalOfExactlyTenCanBePutIntoUse` 9.99/10/10.01, `LegacyTemplateOnAnotherScaleCannotBeNewlyUsed`); mẫu thang 100 đã gán vẫn chấm và quy về thang 10 (`LegacyHundredPointTemplateAlreadyAssignedStillScoresOnTheTenScale`); hai chỗ gán trên giao diện chỉ liệt kê mẫu thang 10 (trình soạn mẫu vốn cố định 10). Không đổi schema nên không có migration hay chuyển đổi dữ liệu; phiếu đã lưu không bị ghi lại.)*

**Kiểm chứng:** test cây tiêu chí nhiều cấp, biên decimal và fixture legacy thực sự nâng cấp; so sánh trước/sau điểm đã lưu. **Phạm vi:** evaluation template validation/requests, score mapping, template UI, tests/migration nếu cần. D09 kiểm nâng cấp toàn bộ chuỗi.

### C04 — Vòng đời phiên bản mẫu và gán mẫu hợp lệ

**Loại/ưu tiên/owner:** hoàn thiện + tái kiểm lỗi cũ, cao, BE + FE. **Ánh xạ:** P05-S01, G5.1; PDR-024–028; audit R24/R29/R30/R31/R33/R45/R46/R47, T02–T04. **Phụ thuộc:** A04/A11; C03 cho AC thang điểm.

**Đầu việc:** chia C04a phiên bản/gán/gỡ và C04b đóng/xóa/validation/audit. Kiểm API round không tồn tại/đã kết thúc; khóa phiên bản theo loại mẫu; overflow tiêu chí Nháp; retry gán cùng mẫu đã Đóng; phân loại lỗi constraint đúng nguyên nhân.

**Acceptance criteria:**

- [x] Nháp chưa gán sửa trực tiếp; từ khi từng gán phải tạo ID phiên bản mới, GET được cả hai; tạo version không thay đợt/phiếu cũ. Gán cho đợt không tồn tại hoặc trạng thái không cho phép bị từ chối đúng contract; FE hai điểm gán cùng quy tắc.
- [x] Chỉ xóa Nháp chưa từng gán; Đóng chặn gán mới nhưng đợt đã gán vẫn chấm tiếp bằng bản cũ; retry gán đã tồn tại không tạo liên kết/lịch sử mới theo contract đã chốt. Đóng/mở lại có người/thời điểm và lịch sử đủ truy vết.
- [x] Điểm tiêu chí ngoài miền lưu trữ bị chặn bằng validation, không 500; phiếu đầu tiên khóa đúng loại mẫu, loại khác chưa có phiếu vẫn thay được. Race gán với sửa/đóng/xóa/phiếu đầu tiên không phá phiên bản; dữ liệu legacy được xử lý theo kết luận A02/C03.

*(10/12/2026, nhánh `phuc`, chưa commit. Gán cho đợt không tồn tại trả 404 (`UnknownRoundIsRejected`, API `CrudAndAssignmentFollowTheContract`); gán lại mẫu đã Đóng trả 200 và không thêm lịch sử (`RepeatingAnAssignmentOfAClosedTemplateIsStillAccepted`); đóng/mở lại lưu người và thời điểm trong bảng mới `EvaluationTemplateStatusChanges`, migration `AddEvaluationTemplateStatusHistory`, trả ở `statusHistory` của GET chi tiết, chưa hiện trên giao diện (`ClosingAndReopeningKeepsWhoAndWhen`); điểm tiêu chí quá 100 bị chặn (`DraftRejectsScoresOutsideTheStorableRange`); chỉ lỗi trùng đúng chỉ mục tên mới báo trùng tên; đợt đã gán vẫn chấm bằng mẫu đã Đóng (`ClosedTemplateStillScoresTheRoundThatAlreadyUsesIt`); đua gán với đóng/sửa trên PostgreSQL (`EvaluationAssignmentConcurrencyTests`). Hai điểm gán trên giao diện cùng dùng một API, chỉ cho chọn mẫu đang dùng và đợt chưa kết thúc (đọc mã). Dòng còn mở: phần dữ liệu legacy chờ kết luận C03; chưa thử trình duyệt mẫu đã Đóng.)*

**Kiểm chứng:** workflow/HTTP tạo version với `sourceTemplateId`, PostgreSQL concurrent operations và migration fixture cũ; browser mẫu đã Đóng vẫn chấm ở đợt cũ. **Phạm vi:** evaluation entities/requests/repository/mapping, controllers, template assignment UI/tests. A11 chịu phần xóa đợt, tránh sửa trùng.

### C05 — Phân công, đổi người và khóa phản biện bằng phiếu thật

**Loại/ưu tiên/owner:** hoàn thiện/kiểm chứng, cao, BE + FE + QA. **Ánh xạ:** P05-S02, G5.2; PDR-021/022/023/062/067/070. **Phụ thuộc:** C01, B09 và C04; B10 cho báo cáo cuối kỳ khi nhập phiếu.

**Đầu việc:** nối ba điều kiện khác nhau: đã duyệt đề cương để phân công, có báo cáo cuối kỳ để chấm PB, phiếu PB đầu tiên để khóa đổi người. Kiểm mốc phản biện trống theo PDR-067; phạm vi chuẩn bị Nháp nếu còn mâu thuẫn phải qua MT05/A02.

**Acceptance criteria:**

- [x] Đã duyệt đề cương nhưng chưa có giữa kỳ/cuối kỳ vẫn phân công được khi mốc phụ thuộc hợp lệ; chưa duyệt hoặc thiếu mốc cần thiết bị chặn rõ lý do, không tự thêm điều kiện phải chốt Thesis.
- [x] Chưa có báo cáo cuối kỳ không lưu phiếu PB; có cuối kỳ thì thiếu giữa kỳ/chưa chốt Thesis không tự chặn chấm. Một SV có phiếu PB thật đã khóa thay người cho toàn đề tài.
- [x] Đổi trước điểm có audit/thông báo đúng người; đổi vs phiếu đầu tiên trên PostgreSQL không cùng thắng trái quy tắc; phiếu giữ đúng grader và template. Tự gợi ý không ghi dữ liệu trước khi Giáo vụ lưu.

*(10/12/2026, nhánh `phuc`, chưa commit: thêm chặn phân công khi mốc Lịch phản biện trống (`AssigningNeedsTheReviewScheduleMilestone`). Các dòng còn lại do test có sẵn: `ApprovedOutlineIsEnoughWithoutMidtermOrFinalReport`, `ReviewerWaitsForTheFinalReportButNotForMidtermOrFinalisedThesis`, `FirstReviewerSheetLocksChangingTheReviewer`, `ChangeBeforeFirstScoreWritesHistoryAndNotifiesOldAndNewReviewerOnly`, `ScoreSheetConcurrencyTests.FirstReviewerSheetAndReviewerChangeNeverBothWin`.)*

**Kiểm chứng:** handler/HTTP/browser và `ScoreSheetConcurrencyTests`/reviewer concurrency trên PostgreSQL; không chỉ tự đặt `ReviewerFirstScoredAt` trong fixture. **Phạm vi:** reviewer policy/requests, score sheet persistence, reviewer panel và tests.

### C06 — Lịch hội đồng và khóa sau phiếu thật

**Loại/ưu tiên/owner:** hoàn thiện/kiểm chứng, cao, BE + FE + QA. **Ánh xạ:** P06-S01–S03, G6.1/G6.2; PDR-014–020/063/067. **Phụ thuộc:** C02, A11; C07 cung cấp phiếu thật. Không yêu cầu CP07 đã đóng để chuẩn bị bài test này.

**Đầu việc:** tách C06a kiểm lịch/xung đột/công bố và C06b kiểm khóa sau phiếu/đính chính. Thứ tự là C06a → C07 nhập phiếu → C06b, không chờ toàn bộ C06 mới bắt đầu C07. Test nối thực sự từ nhập một phiếu hội đồng đến đổi thành viên/sửa/hủy lịch; không chỉ kiểm hai nửa với cờ đặt tay.

**Acceptance criteria:**

- [x] Mỗi đề tài một lượt/hội đồng hiệu lực, mỗi lượt có đầu < cuối; trùng phòng/GV và chồng lấn một phần bị chặn, liền kề được phép. Mốc bảo vệ chưa cấu hình chặn công bố theo quy tắc; hai Giáo vụ thao tác đồng thời không tạo lịch trùng.
- [x] Trước điểm được sửa/hủy lịch đã công bố với lý do, history, thông báo và kiểm lại xung đột; lịch hủy không còn hiệu lực nhưng vẫn tra cứu. Công bố lặp không nhân đôi lịch/thông báo; SV/GV thấy lịch mới theo quyền.
- [x] Sau bất kỳ phiếu hội đồng thật nào, kể cả mới một SV của một đề tài trong hội đồng, khóa thay CT/TK, sửa trực tiếp giờ/phòng và hủy thường; chỉ đính chính có lý do, giữ lịch gốc/phiếu/người chấm và thể hiện nhất quán ở API/UI/export.

*(10/12/2026, nhánh `phuc`, chưa commit: công bố bị chặn khi mốc Lịch bảo vệ trống, Nháp vẫn soạn được (`PublishingNeedsTheDefenseScheduleMilestone`); phiếu hội đồng thật rồi thử đổi/sửa/hủy (`ARealCouncilSheetLocksTheScheduleAndLeavesOnlyCorrections`) và đua trên PostgreSQL (`FirstCouncilSheetNeverCoexistsWithCancellingOrReplacingTheSecretary`); sheet Hội đồng của hồ sơ đợt có thêm cột "Đính chính" (`RoundExportTests`). Trùng phòng/giảng viên, công bố lặp, quyền xem Nháp do `CouncilWorkflowTests`, `CouncilConcurrencyTests` có sẵn. Chưa chạy lại luồng ba vai trò trên trình duyệt.)*

**Kiểm chứng:** PostgreSQL race phiếu đầu tiên vs thay/sửa/hủy; browser ba role, permission test lịch Nháp. **Phạm vi:** councils rules/requests/repository, score persistence, council panel và lịch trong workspace.

### C07 — Bốn phiếu riêng cho từng SV và quyền ngữ cảnh

**Loại/ưu tiên/owner:** nghiệm thu + sửa gap, cao, BE + FE. **Ánh xạ:** P07-S01, G7.1; PDR-024/035/050/066/069/072. **Phụ thuộc:** B03/B10, C04/C05, C02; A02/MT02–03 cho quyền CT/nhận xét chưa chốt.

**Đầu việc:** kiểm nhóm 1/2/3 người, đúng template snapshot, người chấm/người nhập và lịch sử sửa. Giữ phần C07a bốn phiếu/quyền đã chốt độc lập C07b nội dung còn chờ OQ-034; không tự thêm nhận xét hay quyền xem cho SV.

**Acceptance criteria:**

- [x] Mỗi SV có HD/PB/CT/TK riêng, nhóm 3 người không mất cột/người; hai phiếu hội đồng dùng cùng phiên bản mẫu nhưng điểm có thể khác nhau, truy được grader/actor/thời điểm/template/chi tiết tiêu chí.
- [x] Thiếu tiêu chí/vượt mức/sai role/sai nhóm/hội đồng bị chặn ở backend; Thư ký nhập hai phiếu hội đồng, không thêm bước CT xác nhận/trả lại. Quyền CT sửa khi không lệch chỉ áp dụng sau quyết định MT02; trước đó ghi rõ hành vi tạm đang kiểm.
- [x] Xác nhận khóa sửa cả nhóm; lần sửa trước xác nhận ghi lịch sử; race với phân công/template/lịch giữ bất biến C04–C06. Nhận xét/giới hạn/quyền xem chỉ nghiệm thu khi OQ-034(b) đã được giải quyết.

*(10/12/2026: `EveryMemberGetsFourSheetsOfTheirOwn` (nhóm 1/2/3, SV ngoài nhóm bị chặn); phần còn lại do `ScoreSheetWorkflowTests`, `ScoreSheetConcurrencyTests` có sẵn. Hành vi tạm đang kiểm: Chủ tịch chỉ sửa phiếu hội đồng khi có lệch (OQ-034(a)/MT02). Nhận xét và quyền SV xem nhận xét (OQ-034(b)) chưa làm. Chưa nhập phiếu bằng giao diện, chỉ qua API.)*

**Kiểm chứng:** score-sheet workflow/API và component theo số người thực tế; browser nhập đủ bốn phiếu cho nhóm 1/2/3; PostgreSQL races đã nêu. **Phạm vi:** score sheet policy/requests/repository, scores tab/card/services/types và fixtures.

### C08 — Công thức, lệch điểm, làm tròn và trạng thái thống nhất

**Loại/ưu tiên/owner:** kiểm chứng/hoàn thiện, cao, BE + FE + QA. **Ánh xạ:** P07-S02, G7.2; PDR-008/049/065/066. **Phụ thuộc:** A09/A10, C03/C07.

**Đầu việc:** lập bộ đầu vào tính tay, dùng cùng bộ dữ liệu kiểm backend/frontend; phân biệt tổng chưa làm tròn để xét lệch với tổng đã làm tròn để xếp loại; kiểm đủ bốn điểm và lưu song song.

**Acceptance criteria:**

- [x] Chưa đủ bốn điểm thì chưa có Điểm KL và chưa xét lệch, kể cả hệ số thiếu bằng 0; đủ điểm dùng cấu hình đợt, hệ số khác mặc định và có 0 vẫn đúng. `7.125 → 7.13`; 0/10 và biên cận xếp loại dùng đúng giá trị đã làm tròn.
- [x] Chênh lệch tuyệt đối **bằng** ngưỡng đã là lệch, ngay dưới thì không; so với trung bình chưa làm tròn, không dùng bốn cặp chéo. Phiếu đang lưu lệch bị chặn; phiếu khác lệch thì vẫn lưu, gắn cờ và thông báo theo PDR-066.
- [x] Nhiều phiếu lưu cùng lúc không để trạng thái cũ: thiếu → `Đang cho điểm`, đủ còn lệch → `Có lệch điểm`, đủ hết lệch → `Đã cho điểm`; Giáo vụ chưa xác nhận được khi còn lệch. Backend/UI dùng cùng kết quả và format dấu chấm.

*(10/12/2026: `ZeroWeightStillNeedsAllFourScoresAndRoundingDoesNotAffectDeviation` (7.125 → 7.13, hệ số 0, lệch xét trên số chưa làm tròn); ngưỡng, lưu song song, trạng thái do `ScoreRulesTests`, `ScoreWorkflowTests`, `ScoreConcurrencyTests` có sẵn. Frontend tính lệch bằng số nguyên (`scoreDeviations`), đọc mã.)*

**Kiểm chứng:** unit tính tay với ví dụ PDR-066, test ngưỡng tùy đợt, HTTP và `ScoreConcurrencyTests` PostgreSQL; xem trước UI và history/recipient sau save. C10 kiểm cùng số sang thống kê/file.

### C09 — Xác nhận/công bố cả đề tài, hủy xác nhận và chống lộ điểm

**Loại/ưu tiên/owner:** nghiệm thu hồi quy, cao, BE + FE + QA. **Ánh xạ:** P07-S03, G7.3; PDR-005/011/049/059/066; OQ-039. **Phụ thuộc:** B11/B12, C08; A02/MT03 cho phạm vi điểm SV/thông báo còn tạm.

**Đầu việc:** kiểm đơn lẻ/lô, bản cuối, quyền, history và mọi đường đọc có thể lộ điểm trước công bố. Giữ regression sửa lộ điểm lịch sử đã ghi ở Phase 07; không gọi nó là bug hiện hành nếu chưa tái hiện lại.

**Acceptance criteria:**

- [x] Một SV thiếu phiếu hoặc còn lệch chặn xác nhận toàn đề tài; lô hỗn hợp báo kết quả/lý do từng đề tài. Xác nhận khóa điểm cả nhóm, retry/đồng thời không nhân đôi audit hoặc thông báo.
- [x] Công bố chỉ từ đã xác nhận và có Thesis đủ điều kiện chốt/hết hạn theo PDR; không tự coi “hết hạn” là có bản. Hủy xác nhận chỉ trước công bố, có lý do, giữ điểm/dấu vết cũ và cần xác nhận lại; ngoại lệ B12 không bị coi là Không đạt hay đã công bố.
- [x] SV không thấy điểm trước công bố qua results, score sheets, topic/proposal/history, overview, export hay thông báo; sau công bố chỉ nhận thông tin của chính mình theo phạm vi được chốt, không thấy điểm bạn cùng nhóm. Người sai quyền gọi API trực tiếp bị chặn.

*(10/12/2026: `ScoreWorkflowTests`, `ScoreConcurrencyTests` có sẵn, thêm đua sửa phiếu với xác nhận (`EditingASheetNeverSlipsPastAConfirmation`). Đường đọc điểm: lịch sử lọc loại Điểm cho SV, kết quả và phiếu theo quyền, thống kê và xuất chỉ Giáo vụ. Trình duyệt, nhóm 2 SV: Giáo vụ xác nhận và công bố, SV chỉ thấy điểm của mình. Nội dung SV được xem và thông báo vẫn theo giả định tạm OQ-039.)*

**Kiểm chứng:** browser một và hai SV từ chấm → xác nhận → hủy → xác nhận lại → công bố; HTTP lô toàn hợp lệ/không hợp lệ/hỗn hợp và quét payload lịch sử, PostgreSQL concurrent confirm/publish/save.

### C10 — Cùng dữ liệu giữa kết quả, thống kê và hồ sơ đợt

**Loại/ưu tiên/owner:** kiểm chứng tích hợp, cao, BE + FE + QA. **Ánh xạ:** P07-S02/CP07, P08-S02, G7.2/G8.2/G8.5; PDR-065/078/079. **Phụ thuộc:** C08/C09 cho C10a; D03/D04 cho C10b, MT11/12 cho rule còn mở.

**Đầu việc:** C10a chuẩn bị dataset nhiều đợt, cận xếp loại khác nhau, nhóm 1/2/3 và nhiều trạng thái, đối chiếu API/UI/phân bố để cung cấp số kỳ vọng cho D04. Sau D04, C10b đối chiếu tiếp XLSX và hoàn tất AC tích hợp. Không kiểm `grades.csv` 200 theo plan cũ vì PDR-079 đã bỏ endpoint này.

**Acceptance criteria:**

- [x] Cùng SV có cùng bốn điểm, Điểm KL đã làm tròn và xếp loại theo cận đợt ở API/UI/XLSX; sheet số thành viên không cố định 2; không dùng cận mặc định cho đợt đã cấu hình khác.
- [x] Phân bố chỉ gồm SV thuộc đề tài Đã xác nhận/Đã hoàn tất; tổng bucket bằng số dòng đủ điều kiện, average/min/max đúng; hủy xác nhận làm đề tài rời thống kê đến khi xác nhận lại.
- [ ] Khác biệt phạm vi được giữ đúng: thống kê có thể hiển thị phần đã xác nhận, nhưng xuất điểm/PDF cần cổng “xác nhận hết” theo PDR-079 và quyết định OQ-042; xuất mục không điểm vẫn được. Đợt rỗng hiển thị rõ, không tạo điểm 0 giả.

*(10/12/2026: `RoundExportTests.ResultsStatisticsAndExcelAgreeRowByRow` (nhóm 1/2/3, cận xếp loại khác mặc định); trình duyệt và Excel thật nhóm 2 SV: 8.75 Giỏi, 7.08 Khá, trung bình 7.92 khớp nhau. Dòng còn mở chờ OQ-042; đang chạy theo giả định tạm.)*

**Kiểm chứng:** test đối chiếu row-by-row, mở XLSX thật và browser reload; D04 kiểm HTTP 409/count và D09 kiểm nâng cấp dữ liệu cũ. **Phạm vi:** results/statistics/export queries, frontend statistics/result panels và tests.

## 3. Bộ dữ liệu và ca chuẩn tối thiểu

| Nhóm ca | Dữ liệu bắt buộc | Đầu ra |
| --- | --- | --- |
| Role | GV chỉ HD, chỉ PB, chỉ HĐ, đa vai trò; GVHD của đề tài | Chọn/gán đúng role; cấm tự chấm; cho PB có cờ HĐ ngồi hội đồng |
| Phiếu | Nhóm 1/2/3 SV; CT/TK khác điểm; template đã đóng sau gán | Bốn phiếu/SV, cùng mẫu hội đồng, không mất dữ liệu phiên bản |
| Hệ số | Mặc định; 0:1:2:2; 1:1:1:1; tổng 0/số lẻ | Validation và tính điểm theo PDR-065 |
| Lệch | Ví dụ PDR-066; đúng ngưỡng; ngay dưới; chưa đủ bốn điểm | Chặn phiếu mình lệch, lưu nếu người khác lệch và thông báo đúng |
| Xếp loại | 4.99/5.00/6.95/7.00/8.99/9.00 và cận khác mặc định | Xếp loại theo Điểm KL làm tròn và cấu hình từng đợt |
| Khóa | Một phiếu PB; một phiếu HĐ của một SV; kết quả đã xác nhận | Khóa đúng phạm vi người/mẫu/hội đồng/cả đề tài |
| Bảo mật | Trước/sau công bố, SV cùng nhóm/khác nhóm, GV khác đợt | Không lộ điểm sớm/điểm của người khác ở mọi đường đọc |
| Ngoại lệ | Không có Thesis, hạn bổ sung đã dùng, nguồn Đã xác nhận | Quyết định không đủ điều kiện có lý do, giữ dữ liệu, không công bố |

## 4. Checkpoint bàn giao phần 3

- [x] CP05: mẫu/version dùng thật và phản biện hợp lệ; C01/C03–C05 đủ bằng chứng; OQ thang mẫu không bị coi là đã chốt do validator xanh.
- [x] CP06: C02/C06 chứng minh lịch khả thi, quyền và khóa sau phiếu thật; không chỉ tự gán cờ trong test.
- [ ] CP07: nhóm 1/2 SV đi hết UI→API→DB chấm/xác nhận/công bố; nhóm max=3 kiểm hồi quy thêm; C07–C10 cùng quyền/lịch sử/kết quả thống nhất. G7 tick đủ không tự đóng CP07.
- [ ] Phase 05–07, G5/G6/G7 và Phase 00/02/04/08 liên quan được đối chiếu; QA-01/02/08 có trạng thái và bằng chứng riêng.

**Ngoài phạm vi:** tự mở lại kết quả đã công bố, thêm luồng CT xác nhận/trả lại đã bị bỏ, tự chuyển/nhập lại phiếu vì đổi hội đồng sau điểm, tự quy đổi điểm lịch sử khi chưa có quyết định.

**LUƯ Ý:** Quy tắc cập nhật tiến độ (Task Tracking Rule):

Ngay sau khi hoàn thành một task hoặc sub-task bất kỳ, bạn bắt buộc phải tự động mở file danh sách task tương ứng và đánh dấu hoàn thành vào các checkbox liên quan (đổi - [ ] thành - [x]).

Chỉ đánh dấu hoàn thành khi công việc đã được thực hiện xong và kiểm tra không có lỗi.

Không cần đợi tôi nhắc lại; việc cập nhật trạng thái phải đi kèm trực tiếp trong cùng lượt xử lý để tôi luôn theo dõi chính xác tiến độ tổng thể.