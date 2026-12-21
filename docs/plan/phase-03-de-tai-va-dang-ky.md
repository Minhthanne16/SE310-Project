# Phase 03 — Đề tài, ghi danh và đề xuất

## Mục tiêu

**Cập nhật 2026-12-15 theo [PDR-084](../decisions/PDR-084-chot-gioi-han-nhom-va-cong-bo-luot-bao-ve.md):** Trần mới là 2 sinh viên. Tiêu chí max=3 trong ghi chú lịch sử thay bằng ca từ chối nhóm 3 sinh viên ở luồng mới. CP03 vẫn cần nghiệm thu browser nhóm 1 và 2 người.

> **Cập nhật 2026-12-15 (S01, S02):** giữ chỗ `Confirmed` mất nhóm đọc là `Cancelled` ở danh sách sinh viên, danh sách đề tài của Giáo vụ/giảng viên và số chỗ trống (`TopicReservationTests.LegacyConfirmedInvitationWithoutGroupReadsAsCancelledEverywhere`, DB không đổi, xác nhận lại vẫn 409). Test tái hiện S02 trên PostgreSQL thật (hạn bị rút trong lúc chờ khóa) đỏ ở ghi danh, hủy và xác nhận giữ chỗ, đã xanh sau khi nạp lại mốc dưới khóa. CP03 vẫn chưa đóng: thiếu kiểm tra trình duyệt nhóm 3 sinh viên.
> **Rà soát 2026-12-14 trên `bd66fb4`:** xác nhận cũ của đề tài đã trả nhóm không còn giữ chỗ. Tạo và sửa đề xuất, từ chối lời mời kiểm lại hạn sau khi chờ ghi. Hai tác vụ hết hạn đọc lại mốc đăng ký dưới khóa trước khi ghi trạng thái và lịch sử. Xem [bằng chứng B02/B06/B08](hoan-thien-sau-qa-2026-12-09/02-de-tai-giu-cho-va-tai-lieu.md). CP03 vẫn cần kiểm thử trình duyệt với nhóm 3 sinh viên.
> **Cập nhật 2026-12-12 (phần 2/4, PR #67):** Khóa gửi/sửa/công bố đề tài theo cửa sổ (GV chỉ xem sau công bố), sức chứa giữ chỗ, giải phóng lời mời, confirm sau hủy và job tự đóng đăng ký đã có test (SQLite và PostgreSQL thật). CP03 chưa đóng: còn thiếu kiểm tra trình duyệt cho max=3.

Tạo được đề tài công bố, nhóm từ 1 đến số SV tối đa của đợt (PDR-069), ghi danh, giữ chỗ (PDR-068) hoặc đề xuất; bảo đảm một đề tài không bị hai nhóm nhận và toàn bộ lịch sử được giữ.

## Step P03-S01 — Đề tài của giảng viên và công bố danh sách

**Quyết định 2026-12-15 theo [PDR-085](../decisions/PDR-085-lich-nhap-cong-bo-phan-cong-va-gia-han-dang-ky.md):** Còn triển khai gia hạn ngày kết thúc đăng ký khi lỡ công bố, kèm lý do và lịch sử, giữ quy tắc không thu hồi công bố. **Cập nhật 2026-12-15 (audit B08):** đã có endpoint `POST /api/rounds/{id}/extend-registration`, hộp thoại “Gia hạn đăng ký”, audit `RegistrationExtended` và test (`RegistrationExtensionTests`, `RoundApiTests`, `RoundTopicsTab.test.tsx`); chưa mở lại dữ liệu đã đóng theo hạn cũ nên chưa tick các mục liên quan.

**Tham chiếu:** [BUSINESS_RULES — Đợt, đề tài và nhóm](../requirements/BUSINESS_RULES.md), [DESIGN — GV Đề tài/Giáo vụ Đề tài](../DESIGN/03-dac-ta-man-hinh.md).

**Công việc:**
- [x] Đặc tả trường đề tài, thời điểm thêm/sửa/xóa, điều kiện công bố danh sách và cảnh báo mức đề tài GV.
- [x] Triển khai API/UI theo quyền GVHD và Giáo vụ; xuất danh sách từ dữ liệu thật; giữ trạng thái và lịch sử.
- [ ] Chặn thay đổi bị cấm sau công bố; mức tối thiểu/tối đa chỉ cảnh báo theo BUSINESS_RULES. *(Audit 29/11: TopicRules chưa khóa đầy đủ sau hạn/công bố theo PDR-048/053. )*

**Acceptance criteria:**
- [ ] Trước/sau công bố cho phép đúng thao tác; danh sách SV chỉ hiện khi đã công bố; cảnh báo vượt mức không cản lưu. *(Audit 29/11: RoundHandlers cho công bố sớm và TopicRules chưa áp đủ hạn. )*
- [x] Đề tài đã có nhóm không bị xóa/sửa trái quy tắc.
- [ ] Theo quyết định 2026-11-18: GV chỉ thêm/sửa/xóa đến hết hạn mốc GV gửi, chặn cả ba thao tác từ khi hết hạn kể cả chưa công bố; công bố thủ công chỉ sau hạn GV gửi và trước hạn đăng ký, sau công bố GV chỉ xem (PDR-048/053, OQ-025(c)).

**Verification:** Test ma trận quyền–trạng thái–trường sửa và một luồng GV gửi → Giáo vụ công bố → SV xem.

*(2026-11-07: hợp đồng và lựa chọn triển khai tại [PDR-053](../decisions/PDR-053-de-tai-giang-vien-va-cong-bo-danh-sach.md); test handler (SQLite) và API cho ma trận quyền–trạng thái–trường sửa; luồng GV gửi → Giáo vụ công bố → SV xem chạy trên trình duyệt với PostgreSQL local. "Đề tài đã có nhóm" mới kiểm bằng trạng thái lưu, nhóm thật thuộc P03-S02.)*

**Quy tắc bổ sung 2026-11-18 (PDR-048/053/064, cần triển khai/kiểm chứng):** GV bị khóa thêm/sửa/xóa từ khi hết mốc gửi đề tài, dù chưa công bố; Giáo vụ không công bố sớm, chỉ công bố thủ công trong cửa sổ sau hạn GV gửi và trước hạn đăng ký. Trạng thái hết hạn đăng ký phải lưu CSDL và lịch sử bằng tác vụ tự động thay vì chỉ tính khi đọc. Các tiêu chí `[x]` phía trên phản ánh kiểm chứng trước quyết định mới, **chưa xác nhận** các nhánh thời hạn và khóa thao tác mới.

**Bổ sung 2026-12-21 ([PDR-092](../decisions/PDR-092-nhap-de-tai-excel-va-de-xuat-nhieu-giang-vien.md)):** GV nhập đề tài từ Excel (tệp mẫu, kiểm tra MSSV có trong đợt, dòng lỗi bỏ qua). Test: `TopicWorkflowTests.ImportSkipsRowsWithStudentCodesOutsideTheRoundAndSendsTheRest`, `TopicImportDialog.test.tsx`. Chưa thử trên trình duyệt.

**Dependencies:** `CP02`.

## Step P03-S02 — Ghi danh nhóm vào đề tài công bố

**Tham chiếu:** [BUSINESS_RULES](../requirements/BUSINESS_RULES.md), [WORKFLOWS — Mở đợt và đăng ký](../requirements/WORKFLOWS.md), [DESIGN — Chi tiết đề tài](../DESIGN/03-dac-ta-man-hinh.md), [PDR-047](../decisions/PDR-047-huy-ghi-danh-de-tai-cong-bo.md), R15.

**Công việc:**
- [ ] Xác thực thành viên thuộc đợt, chưa có nhóm, từ 1 đến số tối đa của đợt (PDR-069), có một đại diện; chỉ người được phép gửi yêu cầu. *(Audit 29/11: PDR-069: frontend giới hạn cứng một thành viên bổ sung. )*
- [x] Thiết kế ràng buộc database/transaction cho cạnh tranh ghi danh và thao tác lặp; lưu lịch sử từng thành viên.
- [x] Dựng tìm kiếm, chi tiết, xác nhận ghi danh và lỗi đề tài vừa được nhóm khác nhận.
- [x] Triển khai hủy ghi danh theo PDR-047: chỉ đại diện thao tác (sửa 2026-12-12; trước đó bất kỳ thành viên) khi đợt còn mở đăng ký và nhóm chưa nộp đề cương; giữ nguyên nhóm và lịch sử, đề tài quay lại `Chưa đăng ký`.

**Acceptance criteria:**
- [x] Hai nhóm ghi danh đồng thời: đúng một nhóm thành công; nhóm thua nhận lỗi rõ và có thể làm mới danh sách.
- [x] Một SV không thuộc hai nhóm trong cùng đợt; sau tải lại không thay đổi đại diện hay thành viên.
- [x] Thành viên không phải đại diện cũng hủy được cho cả nhóm trong thời hạn hợp lệ; sau hủy nhóm/đại diện không đổi, đề tài trống trở lại, lần ghi danh cũ tra cứu được đúng quyền; hủy lặp không làm sai trạng thái.
- [ ] OQ-025(d): đề tài có nhóm đăng ký hợp lệ giữ `Đã đăng ký` trước hạn dù đã nộp/duyệt đề cương; hết hạn tự lưu `Đang thực hiện` kèm lịch sử ngay cả khi chưa nộp hoặc chưa duyệt đề cương (PDR-049/064).

**Verification:** Test tích hợp đồng thời và ranh giới 1/2/3 thành viên, quyền SV khác đợt, thao tác lặp; kiểm tra trạng thái trước/sau hạn với ba trường hợp chưa nộp, đã nộp chưa duyệt, đã duyệt đề cương và lịch sử tác vụ đóng hạn.

*(2026-11-07: backend xong theo [PDR-054](../decisions/PDR-054-ghi-danh-nhom-de-tai-cong-bo.md), có test handler/API và E2E đồng thời trên PostgreSQL local. Còn: giao diện sinh viên (mục dựng tìm kiếm/chi tiết/xác nhận) và điều kiện "chưa nộp đề cương" khi hủy, chờ mô-đun nộp bài P04; hai tiêu chí còn lại chưa tick vì cần kiểm tra trên giao diện.)*

*(2026-11-08: giao diện `/sv/dang-ky` và `/sv/dang-ky/[id]` đã nối API thật (xem PDR-054 · Giao diện sinh viên). Test đồng thời tự động trên PostgreSQL thật (`RegistrationConcurrencyTests`) và luồng qua proxy Next.js trên stack cô lập đều qua; một lệnh chạy: `app/scripts/test-ghi-danh.ps1`. Mục hủy ghi danh vẫn để trống vì điều kiện "nhóm chưa nộp đề cương" chờ mô-đun nộp bài P04; mọi phần khác của mục đã xong.)*

**Dependencies:** `P03-S01`, `P02-S03`; PDR-047 đã chốt thao tác hủy ghi danh.

## Step P03-S03 — Đề xuất, duyệt/từ chối và hủy

**Tham chiếu:** [BUSINESS_RULES](../requirements/BUSINESS_RULES.md), [DESIGN — Đề xuất/Đơn đăng ký](../DESIGN/03-dac-ta-man-hinh.md), OQ-001, R12.

**Công việc:**
- [x] Giữ PDR-012: chỉ hủy khi Chờ GV duyệt, lưu đề xuất `Đã hủy` trong lịch sử và ẩn khỏi danh sách chờ; giữ nguyên nhóm, cho đề xuất lại bằng nhóm đó ngay khi đợt còn mở và không có đơn khác đang hoạt động.
- [ ] Triển khai tạo/sửa/hủy theo quyết định; chỉ GVHD được nêu trong đề xuất chấp nhận/từ chối, từ chối bắt buộc lý do. *(Cập nhật 14/12: backend đã có ca chờ khóa cho tạo/sửa đề xuất và duyệt. Còn kiểm xuyên suốt luồng SV/GV trên trình duyệt.)*
- [x] Thêm màn GV xử lý và SV theo dõi; ghi lịch sử người/thời điểm/lý do.

**Acceptance criteria:**
- [x] Đề xuất được chấp nhận chuyển `Đã đăng ký` đúng một lần; từ chối giữ lý do và lịch sử; người khác không duyệt được. *(QA 14/12: `TopicWorkflowTests.AProposalIsAcceptedExactlyOnceAndItsHistoryIsVisibleToAcademicAffairs`, `OnlyTheNamedSupervisorAcceptsOrRejectsAndRejectionKeepsItsReason`, `ProposalConcurrencyTests` và `RegistrationConcurrencyTests.AnAcceptWaitingOnTheLockNeverCommitsAfterTheDeadline` đều đạt trong 801/801 test backend Release, 0 skip.)*
- [x] Hủy khi còn chờ được lưu `Đã hủy` với người/thời điểm; hủy sau khi GV xử lý hoặc hủy lặp bị từ chối; đề xuất lại dùng cùng nhóm/thành viên/đại diện, không sinh nhóm thứ hai.
  > 2026-12-21 (PDR-093): sửa lỗi nhóm kẹt sau khi đề xuất bị từ chối. Test `AGroupWhoseProposalWasRejectedCanProposeAgainOrRegisterAnotherTopic` và `StudentProposalsPage.test.tsx` đạt; Migration `AllowNewTopicAfterRejectedProposal` đã chạy trên PostgreSQL 17 local; 877/884 test backend đạt trên PostgreSQL (0 skip, 7 test rớt cũng rớt trên main khi chạy bằng runtime .NET 11); đã thử trên app: từ chối, đề xuất lại, từ chối, ghi danh.

**Verification:** Test chuỗi tạo → sửa → chấp nhận/từ chối/hủy, quyền sai, xử lý đồng thời và lịch sử GV/Giáo vụ.

*(2026-11-10: API `api/topics/proposals` bảo vệ theo vai trò và kiểm tra GVHD tại handler; chuyển trạng thái có điều kiện trong transaction để chỉ một thao tác thắng. UI: SV `/sv/don-dang-ky`, GV `/gv/de-xuat`; cả hai hiển thị lịch sử. Test handler SQLite bao phủ chuỗi/quyền/lịch sử; test PostgreSQL tùy chọn (`RegistrationConcurrencyTests`) bao phủ đua duyệt–hủy và đề xuất lại đồng thời. Chạy toàn bộ kịch bản PostgreSQL bằng `app/scripts/test-ghi-danh.ps1` khi có Docker.)*

**Quy tắc bổ sung 2026-11-18 (PDR-064, cần triển khai/kiểm chứng):** tự hủy đề xuất còn `Chờ GV duyệt` khi hết hạn, giữ nhóm/lịch sử và chặn GV duyệt/từ chối sau hạn. Test cũ về hủy thủ công/chuyển trạng thái cạnh tranh chưa chứng minh nhánh tự hủy của hệ thống.

**Bổ sung 2026-12-21 ([PDR-092](../decisions/PDR-092-nhap-de-tai-excel-va-de-xuat-nhieu-giang-vien.md)):** đề xuất gửi được tới nhiều GV (bảng `ProposalInvitations`), GV nhận trước thì hướng dẫn và lời mời khác hủy; lý do từ chối không bắt buộc (thay "từ chối bắt buộc lý do" ở trên). Test: `TopicWorkflowTests.AProposalSentToSeveralLecturersGoesToTheFirstWhoAcceptsAndCancelsTheOthers`, `EachRejectionNotifiesTheGroupAndTheProposalIsRejectedOnlyWhenNoLecturerIsLeft`, `ProposalFormDialog.test.tsx`, `LecturerProposalsPage.test.tsx`. Chưa thử trên trình duyệt; mục chưa tick giữ nguyên.

**Dependencies:** `P03-S02`; PDR-012.

## Checkpoint CP03 — Đăng ký xong không cần bảng tính

- [ ] Một nhóm 1 SV và một nhóm 2 SV đi hết luồng ghi danh hoặc đề xuất; lỗi cạnh tranh được xử lý nhất quán.
- [ ] Giáo vụ/GV/SV thấy cùng trạng thái và lịch sử tương ứng với quyền.
- [ ] PDR-012 và R12 đã được xử lý trong tài liệu và test.

> **Ghi chú 2026-12-19 ([PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md)):** các route Sinh viên nêu ở mục này (`/sv/dang-ky`, `/sv/don-dang-ky`, `/sv/de-tai`) nay chuyển hướng; danh sách đề tài và đề xuất của Sinh viên là tab của `/sv/dot/{id}`. Trạng thái các bước phía trên không đổi.
