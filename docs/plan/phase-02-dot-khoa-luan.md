# Phase 02 — Đợt khóa luận, mốc và người tham gia

## Đối chiếu PR #69 với main ngày 13/12/2026

`IRoundRepository.GetMilestoneAsync` mới trên main làm `BarrierRoundRepository` trong `RoundConfigConcurrencyTests` không biên dịch (CS0535); đã bổ sung ủy quyền cùng chữ ký như repository thật. Build Release đạt, backend **742/742 pass, 0 skip** trên PostgreSQL test cô lập. Phase 02 vẫn **9/25, còn 16; CP02 0/3** vì bản sửa chỉ khôi phục kiểm thử, các tiêu chí nghiệm thu bên dưới còn mở.

## Bằng chứng bổ sung 13/12/2026

Full backend **686/686 pass trên PostgreSQL cô lập, 0 skip**; frontend **727/727 pass**. `RoundLecturerRoleTests` **7/7 pass** xác nhận import cùng GV qua mã/email chỉ nhận một dòng, báo trùng theo dòng và audit cập nhật vai trò đơn/hàng loạt có target, cờ trước/sau. `LecturerRoleImportDialog.test.tsx` đọc `.xlsx` thực, preview và import cùng dữ liệu. `RoundWorkflowTests` kiểm xóa Nháp đóng liên kết mẫu; `RoundConfigTab.test.tsx` kiểm gợi ý dời cả khoảng mốc; `RoundConfigConcurrencyTests` kiểm transaction/khóa khi mở. Browser 12/12 xác nhận Giáo vụ tạo Nháp, tự điền chín mốc, lưu/reload và thấy Gantt. **Quyết định mới 13/12:** HD/PB/HĐ tham gia đợt đều xem tab Sinh viên và trạng thái nhóm theo [PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md); test `RoundStudentBoardTests`, `TopicApiTests.LecturerRoundStudentsOverHttp`, `LecturerRoundPage.test.tsx` đạt. Giữ các ô A11/A12 gộp và CP02 mở: chưa nghiệm thu copy/xóa/mở/kết thúc toàn luồng, import Excel qua UI/API thật, dashboard/HTTP đủ ba vai trò; OQ-033(a), MT06, OQ-033(e/f) còn chờ quyết định.

## Mục tiêu

**Cập nhật 2026-12-15 theo [PDR-084](../decisions/PDR-084-chot-gioi-han-nhom-va-cong-bo-luot-bao-ve.md):** Cấu hình tối đa theo đợt và mặc định theo chương trình phải nằm trong 1–2. Còn kiểm dữ liệu cũ, giao diện, API sửa cấu hình và đường sao chép đợt.

**Đối chiếu 12/12/2026, HEAD `ffe5b99` + local đang sửa:** **9/25, 16 mở; CP02 0/3**. Không tick/bỏ tick phase này. A09/A10 do agent khác bổ sung test, R30/Gantt do McClintock sửa; ghi nhận dưới đây là đọc code trước bàn giao, không là kết quả test bản sửa. Phiên chính báo suite PostgreSQL cô lập ban đầu **641/641 pass, 0 skip**; lượt chạy cuối và browser đang chờ phiên chính. Docker đang lên stack mới, không có kết luận bị chặn hạ tầng. Chi tiết AC/owner/OQ ở [MINH-IMPLEMENTATION](MINH-IMPLEMENTATION-2026-12-10.md).

**Targeted evidence tiếp theo từ phiên chính:** A09 guard đầu vào decimal lớn để validation trả 400 thay overflow/500, **67 pass**; A10 PostgreSQL **5 pass**, đã có deterministic cấu hình commit trước mở với defaults và hai phía thứ tự tranh chấp. Không cộng các số targeted vào 641; đây không phải lượt full rerun. Gibbs đang sửa A12 duplicate alias và audit target/before/after, chưa bàn giao test; Kant đang làm browser nhập người dùng. Các AC gộp/OQ/CP02 giữ mở. Nguồn test và giới hạn được ghi trong MINH-IMPLEMENTATION.

**Bằng chứng đến sau cùng ngày:** phiên chính đã chạy UI ba role login→trang role→reload, `/api/auth/me` 200; Giáo vụ tạo Nháp `Nghiem thu Minh1212` (`9d030151-c61f-4f68-bf0b-ba8587c4fbd6`), auto9 từ **14/12/2026**, lưu có toast, reload assertion ngày đầu giữ nguyên và tab Tiến độ không còn trạng thái Gantt rỗng. Artifact `.playwright-cli/` tạm, phiên chính sẽ giữ script. Đọc lại diff McClintock: DeleteAsync đã remove assignments/đóng history xác định, nút gợi ý đã dịch cả start/end giữ độ dài hợp lệ. R30/R19 ở các ghi nhận đọc ban đầu bên dưới chuyển thành **có fix local, chờ regression/lượt cuối**, không phải “chưa có fix”. Chưa đủ vòng đời/copy/xóa/gợi ý xung đột/import/quyền để đóng A11/A12; các AC gộp/CP02 và quyết định mở giữ nguyên.

Giáo vụ vận hành một đợt có mốc và người tham gia; SV/GV chỉ thấy đợt được phép. Thay kho demo frontend bằng dữ liệu bền vững.

## Step P02-S01 — Mô hình đợt và vòng đời

**Tham chiếu:** [WORKFLOWS — Mở đợt](../requirements/WORKFLOWS.md), [DOMAIN_MODEL](../architecture/DOMAIN_MODEL.md), [DESIGN — Danh sách/Chi tiết đợt](../DESIGN/03-dac-ta-man-hinh.md), [PDR-031](../decisions/PDR-031-chi-ket-thuc-dot-khi-moi-de-tai-ket-thuc.md), [PDR-032](../decisions/PDR-032-du-chin-moc-hop-le-truoc-khi-mo-dot.md), [PDR-033](../decisions/PDR-033-mo-dot-duoc-khi-chua-co-nguoi-tham-gia.md), [PDR-034](../decisions/PDR-034-sao-chep-khung-cau-hinh-dot.md), R07.

**Công việc:**
- [x] Đặc tả trạng thái Nháp/Đang diễn ra/Đã kết thúc, thao tác tạo/mở/kết thúc/xóa và dữ liệu không được xóa.
- [ ] Đối chiếu hợp đồng API với UI hiện có; triển khai backend, migration và frontend cho danh sách/chi tiết/tạo/mở/kết thúc/xóa.
- [ ] Sao chép đợt chỉ tạo Nháp mới với khung chín mốc/cờ “Cho nộp trễ”, không mang ngày, hạn trễ, người hoặc dữ liệu nghiệp vụ theo PDR-034; mở đợt phải có ba mốc đầu và hạn trễ của các mốc bật nộp trễ hợp lệ theo PDR-067/041 (PDR-067 thay PDR-032) nhưng thiếu người chỉ cảnh báo theo PDR-033; kết thúc đợt theo PDR-031.

**Acceptance criteria:**
- [ ] Nháp chỉ Giáo vụ thấy; mở đợt chuyển khả năng nhìn thấy theo quyền; xóa chỉ áp dụng với Nháp đủ điều kiện.
- [ ] Sau tải lại trang, dữ liệu đợt vẫn còn và trạng thái đồng nhất ở ba vai trò.
- [x] Đợt có đề tài chưa ở một trong ba trạng thái cuối `Đã hoàn tất`, `Không đủ điều kiện công bố`, `Không có nhóm` không kết thúc được và nêu đề tài còn dở; các trạng thái cuối hợp lệ không bị chặn (PDR-031/048; RoundWorkflowTests và TopicWorkflowTests).
- [x] Không mở đợt thiếu một trong ba mốc đầu, mốc thiếu đầu/cuối hoặc sai thứ tự; lỗi chỉ rõ mốc để sửa. Mốc 4–9 được để trống khi mở (PDR-067). *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): `RoundMilestoneRuleTests.OpenRound_SucceedsWithOnlyFirstThreeMilestones`, `OpenRound_FailsWhenMissingThirdMilestone`, `RoundWorkflowTests.OpenIsBlockedByMissingMilestoneDates`, `MilestoneValidationReportsPerMilestoneErrors`; `RoundDetailPage.test.tsx`/`RoundListPage.test.tsx` liệt kê mốc lỗi.)*
- [x] Đợt đủ mốc nhưng thiếu SV, GV hoặc cả hai vẫn mở được sau cảnh báo rõ vai trò thiếu; không tự tạo người, thao tác sau mở vẫn kiểm tra người tham gia. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): `RoundWorkflowTests.OpenWorksWithoutParticipants`; `setupWarnings` nêu từng vai trò thiếu; `RoundListPage.test.tsx` "opens a draft after a confirmation that warns about missing people".)*
- [x] Đợt sao chép ở trạng thái Nháp, không có ngày/giờ/hạn trễ, người, mẫu phiếu, đề tài, điểm hoặc lịch sử từ nguồn; lưu được tham chiếu đợt nguồn và không mở được trước khi nhập đủ mốc/hạn trễ hợp lệ. *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): `RoundWorkflowTests.CopyKeepsAudienceAndLateTogglesButNoDatesOrPeople` (Nháp, không ngày/người, có `CopiedFromId`), `OpenIsBlockedByMissingMilestoneDates`; `RoundMapping.NewRound` không tạo hạn trễ, gán mẫu, đề tài, điểm hay lịch sử nguồn. Việc sao chép cả cấu hình điểm/số SV mỗi nhóm (R43) là câu hỏi riêng, chưa xử lý.)*

**Bằng chứng A11 ngày 12/12 (đọc code):** PDR-082 §3 bổ sung PDR-034: copy cả grading/maxGroupSize từ nguồn, không lấy defaults chương trình thay nguồn; `RoundMapping.NewRound` thực hiện nhánh này. Ghi chú R43 “chưa chốt” của lượt 01/12 ở trên là lịch sử. `CopyKeepsAudienceAndLateTogglesButNoDatesOrPeople` chưa assert source grading khác defaults nên cần bổ sung ca đó. R30 còn trong `DeleteRoundHandler`/`RoundRepository.DeleteAsync`: chỉ kiểm Nháp rồi Remove/Save, không đóng/xóa assignment; mapping `EvaluationTemplateAssignment.RoundId` là string không FK tới đợt. McClintock nhận sửa, chờ diff + test xóa đợt đã gán mẫu, giữ assignment history và không để liên kết hoạt động mồ côi. Vì vậy công việc vòng đời/copy/xóa và AC tổng vẫn mở.

**Verification:** Test sao chép từ đợt có ngày/người/điểm, mở khi thiếu SV/GV, kết thúc khi đề tài còn dở/đã kết thúc, 401/403, thao tác lặp, danh sách theo vai trò và luồng UI→API.

**Dependencies:** `CP00` cho R07; `CP01` cho tài khoản.

## Step P02-S02 — Cấu hình chín mốc và chính sách thời gian

**Quyết định 2026-12-15 theo [PDR-085](../decisions/PDR-085-lich-nhap-cong-bo-phan-cong-va-gia-han-dang-ky.md):** Kiểm mặc định chín mốc khi tạo và hai điều kiện riêng của mốc 8/9 khi lưu.

**Đối chiếu A11 ngày 12/12/2026 (HEAD `ffe5b99c` + working tree):** R30 đã sửa trong riêng `RoundRepository.DeleteAsync`: một lần SaveChanges xóa đợt/gán mẫu hiện hành và đóng các khoảng lịch sử xác thực còn mở; giữ mẫu, khóa phiên bản, lịch sử đã đóng/legacy không chắc chắn và gán của đợt khác. Test đỏ→xanh `RoundWorkflowTests.DeletingDraftRemovesAssignmentsAndClosesKnownHistoryWithoutDeletingTemplates`; nhóm RoundWorkflow/EvaluationTemplateWorkflow/RoundMilestoneRule đạt **59/59** trên SQLite. R19 đã sửa tại nút gợi ý của `RoundConfigTab`: dời cả ngày đầu/cuối cùng khoảng lệch, giữ độ dài hợp lệ; `RoundConfigTab.test.tsx` kiểm cuối năm, năm nhuận và mốc một ngày, lưu qua service test rồi đọc lại/vẽ Gantt; suite rounds frontend **213/213**. Không đổi quy tắc mốc 8/9: PDR-067 mục 1–2 và MT04 còn mâu thuẫn. Chưa kiểm PostgreSQL xóa đợt/cạnh tranh hoặc browser API thật trong lát cắt này; không tick thêm P02-S01/S02, CP02 hay G2 chỉ từ bằng chứng này. Số hiện hành Phase 02 **9/25, còn 16**.

**Tham chiếu:** [DESIGN — Gantt/Chi tiết đợt](../DESIGN/03-dac-ta-man-hinh.md), [NON_FUNCTIONAL](../requirements/NON_FUNCTIONAL.md), [PDR-041](../decisions/PDR-041-han-nop-tre-rieng-tung-moc.md).

**Công việc:**
- [ ] Ba mốc đầu bắt buộc trước khi mở đợt theo PDR-067 (thay PDR-032), tự điền các mốc từ ngày bắt đầu và gợi ý ngày khi sửa gây xung đột; chốt ý nghĩa từng mốc và phân biệt mốc nhắc với mốc khóa thao tác.
- [ ] Lưu cấu hình theo đợt và cung cấp UI Gantt cho từng vai trò; kiểm tra ngày sai thứ tự và khoảng trống.
- [ ] Bật “Cho nộp trễ” chỉ khi có hạn trễ riêng sau hạn thường của từng mốc Đề cương/Giữa kỳ/Cuối kỳ; hiện hạn cho nhóm liên quan, ghi lịch sử khi đổi theo PDR-041.

**Acceptance criteria:**
- [ ] Cấu hình không hợp lệ bị từ chối với lỗi chỉ rõ mốc; thay đổi hợp lệ hiện đúng trên Gantt sau tải lại.
- [ ] Đợt Nháp thiếu hoặc sai một trong ba mốc đầu không mở được; đủ ba mốc đầu hợp lệ thì không bị chặn bởi điều kiện mốc. Cấu hình điểm, số Sinh viên tối đa và vai trò Giảng viên của đợt làm theo PDR-065/069/070 (xem G2.3).
- [ ] Thời gian cho điểm chỉ nhắc, không tự khóa phiếu chấm theo DESIGN; nộp đúng hạn/trong khoảng trễ/sau hạn trễ cho kết quả đúng PDR-041, hạn bổ sung riêng PDR-011 chỉ áp dụng đúng nhóm.

**Verification:** Test ranh giới ngày/giờ, lệch múi giờ, trạng thái trước/trong/sau mốc, cấu hình điểm/nhóm cạnh tranh với mở đợt và thông báo đổi mốc (R48/R49); kiểm tra mốc trống chặn thao tác phụ thuộc (R50).

**Đối chiếu A11 ngày 12/12 (đọc code):** `RoundConfigTab` nút nhận gợi ý chỉ patch startDate, `suggestStart` dùng ngày bắt đầu mốc trước, chưa dịch cả khoảng giữ độ dài (R19); McClintock đang sửa, cần test nhận gợi ý/tự sửa, nhiều mốc và ngoại lệ 8/9 rồi lưu→reload→Gantt. Độ dài 2/4 tuần vẫn OQ-033(a), ngoại lệ thứ tự PDR-067 §1/§2 còn MT05. R49 đã có code `UpdateRoundMilestonesHandler`/`MilestoneNotifications` và nguồn test `NoticeWorkflowTests.ChangingAMilestoneOfARunningRoundNotifiesItsAudienceOnce`, `ChangingOnlyTheLateDeadlineNotifiesTheNewLateDate`; không còn kết luận “thông báo đổi mốc chưa có”. Chưa tự chạy lại các ca này hoặc browser. `StageProgramGradingDefaultsAsync` và `StageProgramGroupSizeAsync` ghi các trường độc lập, có `ReminderWorkflowTests.GroupSizeDefaultIsSavedOnlyWhenAskedAndGradingDefaultKeepsIt` cho R42. Trần maxGroupSize 10 ở `UpdateRoundValidator` vẫn MT06/R44 cần PO chốt; PDR-082 không chốt trần. AC của S02 là tiêu chí gộp, vẫn mở.

**Dependencies:** `P02-S01`; PDR-041 đã chốt chính sách hạn trễ.

**Ghi nhận triển khai 2026-12-01 — [PDR-077](../decisions/PDR-077-nhac-han-va-nhac-thu-cong-trong-dot.md) (chưa tick mục nào):** tab Cấu hình lưu số ngày nhắc trước hạn theo mốc và mặc định số sinh viên mỗi nhóm theo chương trình; tab Giảng viên, Sinh viên, Đề tài có cột và khối số liệu. Bằng chứng: `ReminderWorkflowTests` (SQLite), `RoundReminders.test.tsx`. Còn thiếu cho các mục của step này: migration `AddMilestoneReminders` chưa áp, chưa chạy trên PostgreSQL và trình duyệt; thông báo đổi mốc (R48/R49) chưa có.

## Step P02-S03 — Danh sách người tham gia

**Tham chiếu:** [DESIGN — Chi tiết đợt](../DESIGN/03-dac-ta-man-hinh.md), [BUSINESS_RULES](../requirements/BUSINESS_RULES.md), [PDR-029](../decisions/PDR-029-mot-sinh-vien-mot-dot-dang-dien-ra.md), [PDR-030](../decisions/PDR-030-khoa-go-nguoi-tham-gia-da-co-du-lieu.md), R07.

**Công việc:**
- [x] Thêm/gỡ SV và GV bằng tài khoản có thật; chặn SV thuộc hai đợt `Đang diễn ra` khi thêm vào đợt mở hoặc mở đợt Nháp theo PDR-029; khóa gỡ cả SV/GV đã có dữ liệu nghiệp vụ liên quan theo PDR-030.
- [ ] Cập nhật các trang chủ theo vai trò để lấy đúng đợt và việc cần làm từ backend.
- [ ] Ghi lịch sử mở/kết thúc/thay người, bảo toàn tham chiếu khi đợt đã có đề tài.

**Acceptance criteria:**
- [ ] Sinh viên không được ghi danh vào đề tài của đợt mình không tham gia; người bị gỡ không còn quyền thao tác dữ liệu đợt.
- [x] Sinh viên có thể ở danh sách chuẩn bị của đợt Nháp, nhưng không mở được đợt nếu người đó đang thuộc đợt khác `Đang diễn ra`; hai thao tác mở/thêm đồng thời không tạo hai đợt đang diễn ra cho cùng người.
- [x] Gỡ người đã có dữ liệu nghiệp vụ trong đợt bị chặn cho cả Sinh viên và Giảng viên, nêu bản ghi liên quan; chỉ có thông báo thì không tự khóa gỡ. Gỡ người chưa có dữ liệu có lịch sử.
- [x] Trường hợp trùng người, gỡ người đã có dữ liệu và hai thao tác đồng thời cho kết quả theo quyết định đã chốt.

**Verification:** Test quyền xuyên đợt, trùng người khi thêm/mở đợt, hai thao tác đồng thời, chuyển trạng thái có người tham gia; kiểm chứng trang chủ ba vai trò.

**Dependencies:** `P02-S01`; PDR-029/030.

**Đối chiếu A12 ngày 12/12 (đọc code):** khóa participation chung trong Open/Add/Remove và nguồn `RegistrationConcurrencyTests.TwoDraftRoundsWithSameStudentCannotBothOpen`, `OpeningDraftRoundAndAddingItsStudentToRunningRoundCannotBothSucceed`; giữ tick hẹp đã có, không suy ra toàn A12 đạt. Preview phân vai lookup GV có sẵn, không ghi, giữ GV không có trong file; handler chặn không role/bỏ role có tham chiếu. Còn AC import/audit: `PreviewLecturerRolesHandler` không phát hiện trùng cùng user (mã/email); batch updates `ToDictionary`/adds unique index có thể lỗi thay vì báo theo dòng. `UpdateLecturerRolesAsync` audit thiếu Details cờ trước/sau; batch chỉ một `LecturerRolesImported`, không target/cờ trước/sau (R38). Cần regression API trực tiếp, preview không ghi DB, mã sai/trùng/không phải GV và audit actor/target/before/after. `RoundMapping.CanView` lọc membership/non-Draft; `/students/status` chỉ HD là giả định G2/MT13 cần PO duyệt role×tab trước nghiệm thu PB/HĐ-only. Parent nhận browser import/dashboard ba role, HTTP xuyên đợt/sau gỡ; C01/C02 nhận lỗi chọn PB/HĐ. Lượt này không chạy runtime.

**Ảnh chụp lịch sử 01/12/2026 (không dùng làm trạng thái DB/candidate hiện tại):** còn mở, xác nhận trong mã: xóa đợt Nháp không đóng gán mẫu phiếu (R30); công bố đề tài sớm được (R03); nút "Dùng ngày gợi ý" chỉ dời ngày bắt đầu (R19); hệ số điểm vẫn bắt buộc > 0 và cho số lẻ, trái PDR-065 (R41). R42 đã hết: `ReminderWorkflowTests.GroupSizeDefaultIsSavedOnlyWhenAskedAndGradingDefaultKeepsIt`. Migration `AddRoundGradeBounds`, `AddMilestoneReminders` chưa áp database nào; chưa kiểm trên trình duyệt.

## Checkpoint CP02 — Một đợt vận hành được

- [ ] Giáo vụ tạo và mở đợt với cấu hình hợp lệ; SV/GV thấy đúng phần của mình trên dữ liệu thật.
- [ ] Không còn dữ liệu ngày “hôm nay” cố định hoặc kho demo là nguồn chính cho các màn đợt.
- [ ] Quy tắc sao chép/gỡ theo PDR-030/034 và hạn trễ từng mốc theo PDR-041 có bằng chứng kiểm thử.
