# Phân tích chi tiết các điểm bất hợp lý và mâu thuẫn sau QA 09/12/2026

**Ngày lập:** 09/12/2026. **Mục đích:** làm rõ vấn đề, nguồn, tác động và điều kiện xử lý; không thay thế quyết định nghiệp vụ.

## 1. Phạm vi và mức độ chắc chắn

Nguồn chính là file QA do người dùng cung cấp, tương ứng [QA-2026-12-09.md](../QA-2026-12-09.md), được đối chiếu với OQ/PDR, phase/MVP, SCOPE/WORKFLOWS/REPORT_SPEC và các mô tả DESIGN liên quan; đã mở kiểm tra hình [Sitemap.png](../../DESIGN/Sitemap.png). Không chạy lại test hoặc review toàn bộ source trong tác vụ này; không khẳng định mọi finding vẫn còn trên HEAD `96d825974b265d130789445d62ec000cdb2dad4d` với working tree đang thay đổi.

Tách bốn loại bằng chứng:

| Nhãn | Ý nghĩa | Có được tự sửa nghiệp vụ? |
| --- | --- | --- |
| **Sai lệch theo QA** | QA tại `da441f6` dẫn đoạn code/tình huống; chưa là regression đã chạy trong tác vụ này | Chỉ sửa sau tái kiểm, theo PDR đã chốt |
| **Mâu thuẫn còn mở** | Hai cách hiểu có nguồn, OQ chưa có quyết định đủ phạm vi | Chưa sửa phần phụ thuộc trước khi chốt |
| **Tài liệu lạc hậu** | Quyết định thay thế đã rõ nhưng ghi chú khác còn như hiện hành | Đồng bộ theo quyết định đã có; không cần tái quyết định phần đã chốt |
| **Thiếu bằng chứng** | Chưa có đủ test/runtime/upgrade/browser để kết luận | Bổ sung kiểm chứng; không tự gọi là bug hoặc đã hoàn thành |

MT01–MT22 là mã phân tích trong bộ tài liệu này, **không phải OQ mới đã được duyệt**. Các R trong `plan/REVIEW.md` và R trong audit 29/11 là hai hệ mã khác nhau; ví dụ REVIEW R02 nói mở lại kết quả, audit R02 nói sai vai trò PB/HĐ. Khi giao việc phải kèm tên nguồn/ngày, không ghi mỗi “sửa R02”.

Không dùng quy tắc “tài liệu mới hơn luôn thắng” một cách máy móc: chỉ áp phần PDR nêu rõ thay thế/bổ sung và còn hiệu lực. Phần chưa giải quyết giữa PDR/requirements/DESIGN phải giữ câu hỏi mở. Báo cáo QA mô tả hiện trạng kiểm tra, không tự cấp quyền triển khai mặc định tạm hay tác động database.

## 2. Các sai lệch đã được QA nêu, cần sửa hoặc tái hiện

| QA | Quy tắc/điểm bất hợp lý | Tác động và điều kiện kết luận | Task |
| --- | --- | --- | --- |
| 01 — P1 | Chọn PB qua predicate kiểm `IsSupervisor` thay `IsReviewer`, trái PDR-070 | Chặn GV chỉ PB, cho người chỉ HD vào sai việc. Phải kiểm cả ứng viên/gán/API, không đổi helper chung làm hỏng nơi cần HD | C01 |
| 02 — P1 | Hội đồng kiểm HD thay `IsCommittee`, trái PDR-070 | Có thể chọn sai CT/TK; cần giữ cấm GVHD tự chấm và cho PB có cờ HĐ tham gia đúng PDR-063 | C02 |
| 03 — P2 | Link cảnh báo Pending sắp hết hạn chỉ mở tab SV, không lọc | Cảnh báo có số nhưng không dẫn đến đúng việc. Plan P9c và PDR-079 không cùng mức yêu cầu | D02a |
| 04 — P2 | Lỗi tải lời mời bị biến thành danh sách rỗng/không render | SV không phân biệt “không có lời mời” với “không đọc được”, có thể bỏ hạn | B07a |
| 05 — P2 | Picker để chọn kết quả cũ khi query/đợt đã đổi hoặc API lỗi | Có thể mời nhầm SV; kiểm cả stale response, không chỉ xóa khi từ khóa rỗng | B07b |
| 06 — P3 | Response tìm kiếm cũ ghi đè bảng GV | Dữ liệu hiển thị không khớp từ khóa hiện tại; cần promise trả đảo thứ tự để chứng minh | D02b |
| 07 — P3 | `aria-label` thiếu trạng thái giữ chỗ | Người dùng trình đọc màn hình không nhận cảnh báo mà người nhìn thấy có | B07c |
| 08 — P2/OQ | Mẫu chấp nhận 20/100 trong khi PDR-035 yêu cầu tổng lá 10 | Không tự chuyển thang vì có phiếu legacy và cơ chế quy đổi; xem MT01 | A02/C03 |
| 09 — P1/race | Kiểm sức chứa trước transaction, ghi lời mời không kiểm lại dưới cùng cơ chế đồng bộ | Có khả năng vượt max khi hai request cùng sửa; chưa tái hiện runtime trong QA, phải test PostgreSQL | B04 |
| 10 — P1 | Ghi danh Y để Pending X tiếp tục trừ chỗ dù SV không thể confirm X | Chỗ bị giữ bởi lời mời không còn khả thi; cần đồng bộ vòng đời cùng membership, không chỉ sửa số hiển thị | B05 |
| 11 — P1 | Validator đòi mỗi hệ số >0, trần 10, lại cho số lẻ | Trái miền nguyên không âm/tổng dương của PDR-065; test hiện có còn xác nhận hành vi sai | A09 |
| 12 — P1/race | Lưu cấu hình dựa trạng thái Nháp đã đọc trước khi request khác mở đợt | Có thể thay cấu hình đã khóa, ảnh hưởng công thức/sức chứa. Phải test cả grading/maxGroupSize và mặc định | A10 |
| 13 — P2 | Dùng có lịch sử reservation để cho join, không xét hiệu lực | Đề tài thường có thể bị nhập nhóm ngoài quy tắc chỉ vì lời mời cũ bị từ chối/hủy/hết hạn | B06a |
| 14 — P2 | Confirmed lịch sử còn sau hủy, gọi confirm cũ trả thành công không đúng membership | “Idempotent” đang che kết quả không còn đúng; cần kiểm quan hệ nhóm/đề tài hiện tại | B06b |
| 15 — P2/mặc định tạm | Export chỉ xử lý bytes null, chưa xử lý lỗi đọc riêng tệp bằng exception | Một PDF có thể làm hỏng cả hồ sơ; phải phân biệt lỗi riêng file, lỗi toàn storage và cancel. Chính sách một phần còn OQ | D03 |
| 16 — P2/race | Chống trùng A làm rollback toàn lô A+B | Không trùng không có nghĩa đủ người nhận: B có thể bị bỏ sót. Cần kiểm tính đầy đủ cùng tính idempotent | D01a |

**Nhận xét xuyên suốt:** các vấn đề tập trung ở chỗ khác nhau giữa “dữ liệu tồn tại” và “dữ liệu còn hiệu lực”, “đã kiểm ở UI” và “đã bảo vệ lúc ghi”, “không trùng” và “không mất việc”. Test cần assert bất biến sau giao dịch và side effect, không chỉ status code/không ném exception.

## 3. Danh sách mâu thuẫn và điểm cần xử lý chi tiết

### MT01 — Thang mẫu 10 hay đến 100, và cách giữ phiếu cũ

**Loại/mức:** mâu thuẫn còn mở, cao; QA-08 là P2 trong báo cáo, không nâng thành P1 mới.

**Nguồn:** [PDR-035](../../decisions/PDR-035-cong-diem-tieu-chi-cap-cuoi.md) yêu cầu tổng điểm tiêu chí lá của mẫu hiệu lực đúng 10; [OQ-034(c)](../../OPEN_QUESTIONS.md) ghi module cho tới 100 và phiếu quy về thang 10; Phase 05/07 cùng phản ánh hai mặt này.

**Bất hợp lý/tác động:** tổng lá đúng `MaxScore` không đủ chứng minh đúng 10. Nếu chỉ chặn mẫu mới mà không xét phiên bản đã gán, đợt cũ có thể không chấm tiếp được; nếu tự chia lại điểm có thể làm đổi raw score, điểm tổng hoặc dấu vết đã công bố.

**Cần quyết định:** phạm vi mẫu mới/legacy, có chặn lúc kích hoạt/gán hay cả lúc lưu; xử lý mẫu Nháp, đang gán, có phiếu, đã xác nhận/công bố ra sao; cơ chế quy đổi nào còn hợp lệ.

**Đóng khi:** PO có quyết định theo từng trạng thái, BA cập nhật PDR/OQ và C03 có test 9.99/10/10.01, cây nhiều cấp, phiếu cũ trước/sau upgrade. **Owner/task:** PO + BE/QA, A02/C03/C04/D09.

### MT02 — Chủ tịch sửa phiếu mọi lúc hay chỉ khi lệch

**Loại/mức:** mâu thuẫn còn mở, cao. **Nguồn:** [PDR-066](../../decisions/PDR-066-lech-diem-so-voi-diem-khoa-luan.md) mục 4 gắn quyền sửa với lệch, mục 6 nói quyền sửa không kèm điều kiện; PDR-050/P07-S01 và OQ-034(a) ghi hiện giới hạn khi lệch.

**Tác động:** cùng người/cùng phiếu có thể được phép hoặc bị chặn tùy cách đọc; thay một điều kiện quyền vẫn ảnh hưởng tính hợp lệ của toàn quy trình, không phải chỉnh giao diện đơn thuần.

**Cần quyết định:** CT có được sửa khi không lệch không, và trạng thái nào mở quyền đó. Phạm vi cả CTHĐ/TKHĐ đã nêu trong PDR-066 mục 6; khóa sau Giáo vụ xác nhận và lịch sử phân biệt grader/actor vẫn phải được giữ và kiểm chứng. Việc bỏ bước CT xác nhận/trả lại đã chốt, không mở lại câu hỏi đó.

**Đóng khi:** bảng quyền role × trạng thái lệch × xác nhận có ví dụ được PO duyệt và test API/UI tương ứng; không chỉ sửa text PDR. **Owner/task:** PO + BE/FE, A02/C07/C09.

### MT03 — Nhận xét kèm điểm và phạm vi SV nhìn thấy sau công bố

**Loại/mức:** thiếu đặc tả/quyền, cao. **Nguồn:** OQ-034(b), OQ-039(b/c), PDR-072; DESIGN có nhận xét, còn quyết định chưa nêu đủ người xem/giới hạn.

**Tác động:** có thể lộ nhận xét kín hoặc điểm bạn cùng nhóm; câu “đã hiển thị sáu giá trị” chỉ mô tả code tạm, không xác nhận được phép. Không được nhầm nhận xét phiếu điểm chưa chốt với nhận xét/yêu cầu sửa bài nộp theo PDR-057/060 đã có quy tắc.

**Cần quyết định:** ai đọc/sửa từng loại nhận xét, giới hạn độ dài, SV thấy thành phần/Điểm KL/xếp loại nào sau công bố, nội dung thông báo công bố và dữ liệu trước công bố.

**Đóng khi:** ma trận field-level có positive/negative HTTP tests, SV cùng nhóm không xem dữ liệu của nhau ngoài quyết định; C07/C09/D07 cập nhật. **Owner:** PO/BA + BE/QA.

### MT04 — Sao chép đợt lấy khung nguồn hay mặc định chương trình

**Loại/mức:** mâu thuẫn nguồn/ngoại lệ còn mở, cao. **Nguồn:** PDR-034 chỉ khung mốc/cờ nộp trễ; PDR-065 mô tả mặc định chương trình khi tạo; PDR-077 mục 1/7 nêu nhắc và maxGroupSize của đợt sao chép lấy nguồn; audit 29/11 R43 và OQ-033(e/f).

**Tác động:** thay một quy tắc chung “copy không cấu hình” có thể làm hỏng phần ngoại lệ đã được PDR-077 bổ sung. Ghi chú “copy đã test” không giải quyết hết grading, số SV, hạn mức GV và trường chương trình đích.

**Cần quyết định:** bảng từng trường: lấy nguồn/lấy mặc định chương trình/lấy hệ thống/xóa/nhập mới; phân biệt create mới với copy; ghi rõ phần PDR mới đã thay phần cũ, phần nào còn chờ.

**Đóng khi:** bảng nguồn giá trị có phê duyệt, test source và default khác nhau, không copy ngày/người/phiếu/điểm/history nghiệp vụ. **Owner/task:** PO + BE/FE, A02/A11; giữ regression mặc định điểm/nhóm độc lập, không coi R42 vẫn lỗi nếu đã sửa.

### MT05 — Mốc 8 song song và “mốc trống thì chưa mở chức năng”

**Loại/mức:** mâu thuẫn diễn đạt + phạm vi chưa đủ rõ, cao. **Nguồn:** [PDR-067](../../decisions/PDR-067-tu-dien-moc-va-mo-dot-khi-du-ba-moc-dau.md) mục 1 cho mốc 8 bắt đầu cùng mốc 6, mục 2 cấm mốc sau bắt đầu trước mốc trước; audit R08/R19/R50, OQ-033(a).

**Tác động:** áp tuần tự tuyệt đối làm mốc 8 vi phạm mốc 7; bỏ validation toàn bộ lại cho cấu hình vô nghĩa. Mở đợt với 3 mốc đã được phép, nhưng không có nghĩa mọi chức năng của mốc 4–9 được chạy khi trống.

**Cần làm rõ:** ngoại lệ thứ tự mốc 8/9 và gợi ý dời ngày; thao tác chuẩn bị Nháp nào được phép trước khi có mốc PB/bảo vệ, thao tác phân công/công bố nào phải khóa. Độ dài mặc định vẫn tạm, không tự chốt 2/4 tuần.

**Đóng khi:** bảng dependency mốc–thao tác và ví dụ timeline được duyệt; A11/B09/C05/C06 có test mốc thiếu đầu/cuối, biên hạn và concurrent sửa mốc. **Owner:** PO/BA + FE/BE.

### MT06 — MaxGroupSize ≥1 nhưng UI/backend giới hạn 10; SCOPE còn 1–2

**Loại/mức:** một điểm cần quyết định và một tài liệu lạc hậu, vừa/cao. **Nguồn:** [PDR-069](../../decisions/PDR-069-so-sinh-vien-toi-da-moi-nhom.md) quyết định số nguyên ≥1; ghi chú triển khai 1..10; [SCOPE](../../product/SCOPE.md) còn “một hoặc hai”; audit R16/R44.

**Tác động:** chưa thể kết luận trần 10 là lỗi nếu đã có quyết định khác chưa dẫn nguồn; đồng thời không được lấy limit UI làm yêu cầu sản phẩm. Form/phiếu/export cố định hai người không đáp ứng trường hợp max=3 đã được PDR yêu cầu kiểm.

**Cần quyết định:** giới hạn nghiệp vụ chính thức và biên kỹ thuật; nếu có trần, cập nhật PDR với nguồn xác nhận. Phần thay “1–2” bằng “1..max của đợt” đã có PDR, chỉ cần đồng bộ tài liệu.

**Đóng khi:** A02/A03 có nguồn nhất quán; A11/B03/C07/D04 chứng minh 1/2/3, max+1 và không overflow ở biên dữ liệu được duyệt. **Owner:** PO + FE/BE/QA.

### MT07 — Yêu cầu email giữ chỗ so với mới có xác nhận trong ứng dụng

**Loại/mức:** thiếu chức năng/chi tiết còn mở, cao. **Nguồn:** [PDR-068](../../decisions/PDR-068-gv-gui-de-tai-kem-sinh-vien-giu-cho.md) có email hoặc ứng dụng và token một lần/đúng tài khoản; OQ-033(c) vẫn mở; G3.4 ghi email chưa làm.

**Tác động:** xác nhận trong app đã có không đủ chứng minh kênh email đã nghiệm thu; cũng không được tự chọn tuổi thọ token theo reset password hoặc coi câu “hoặc” là được tự loại kênh email khỏi backlog team đang giữ.

**Cần quyết định:** kênh phải bàn giao, TTL theo mốc nào, gửi lại/đổi hạn/decline/hủy/ghi danh chỗ khác xử lý link cũ ra sao, đối tượng nhắc.

**Đóng khi:** phạm vi được PO ghi rõ và D06 có email test đúng tài khoản, một lần, hết hạn, retry/cạnh tranh với app. Nếu bỏ email phải cập nhật phạm vi chính thức, không chỉ tick G3.4. **Owner/task:** PO + BE/FE, A02/D06.

### MT08 — Lịch sử lời mời bị dùng như quyền và sức chứa hiện tại

**Loại/mức:** sai lệch mô hình theo QA, cao; QA-09/10/13/14. **Nguồn:** PDR-047/068/069, QA dẫn `TopicReservations`, `GroupRepository`, `TopicRegistrationRequests`.

**Tác động:** Pending không thể confirm vẫn trừ chỗ; Declined/Expired/Cancelled tạo quyền join; Confirmed cũ trả thành công sau hủy. Dùng chung “có reservation” cho mọi trạng thái làm ba bài toán lịch sử, quyền và seat count sai cùng lúc.

**Hướng xử lý đã đủ căn cứ:** giữ lịch sử nhưng tính quyền/chỗ theo quan hệ nhóm và lời mời còn hiệu lực, nguyên tử với membership. Không cần tái quyết định việc “đã có nhóm thì không còn được giữ chỗ khả dụng ở nơi khác”; chỉ hỏi PO nếu cách gắn trạng thái/lý do/thông báo chưa có quy tắc, không tự tạo enum.

**Đóng khi:** ma trận trạng thái × membership và race PostgreSQL B04–B06 đạt, history giữ nguyên và không vượt max; confirm lặp chỉ thành công khi kết quả hiệu lực còn đúng. **Owner:** BE + QA, B04/B05/B06/B08.

### MT09 — Nhắc hạn có cốt lõi đã chốt nhưng nhiều mặc định chưa duyệt

**Loại/mức:** đặc tả một phần, vừa/cao. **Nguồn:** PDR-066/077, OQ-039(a), OQ-040(a–g).

**Các điểm chưa chốt:** role theo từng mốc; thông báo lúc mở/hết hạn; có nhắc hạn trễ/bổ sung, bỏ người đã hoàn thành không; mặc định của đợt cũ; nội dung/cách soạn nhắc; nhắc lệch hội đồng thủ công gửi CT+TK hay người đứng phiếu lệch.

**Tác động:** cùng lời hứa UI có thể không khớp job; “mỗi người tối đa một lần” chưa đảm bảo người B nhận khi lô trùng A (QA-16). Không có thông báo mở/hết hạn hiện được PDR-077 ghi rõ, không tự coi mọi sự thiếu đó là bug đã xác nhận.

**Đóng khi:** bảng loại nhắc–role–mốc–điều kiện đã làm xong–ngày Việt Nam–nội dung có người duyệt; D01/D05 kiểm không trùng/không mất người, UI nói đúng việc đang làm. **Owner:** PO/BA + BE/FE.

### MT10 — Feed, seen marker và cảnh báo đang lấy giá trị tạm

**Loại/mức:** mặc định tạm + QA-03/06, vừa/cao. **Nguồn:** PDR-071/079, OQ-033(d), OQ-041(a/b/c).

**Hiện mô tả:** feed bốn loại, 7 ngày/tối đa 10; seen theo GVHD/đề tài khi mở panel/workspace; “sắp hết hạn” 2 ngày; nộp trễ là bản mới nhất chặng trễ chưa được GVHD nhận xét. Đây là cách triển khai ghi trong docs, chưa là toàn bộ yêu cầu đã duyệt.

**Tác động:** mở panel có thể đánh mất badge trước khi GV thực sự xử lý; cảnh báo có thể còn sau khi xử lý hoặc đếm khác danh sách; link không lọc vi phạm phần PDR-079 đã rõ. Tìm kiếm trả ngược thứ tự là bug state, không cần PO chốt lại.

**Đóng khi:** PO xác nhận tập sự kiện/ngưỡng/seen và vòng đời cảnh báo; D02/D05 kiểm count→link→filter→xử lý→refresh, độc lập giữa các GV. **Owner/task:** PO + FE/BE, A02/D02/D05.

### MT11 — Xuất hồ sơ: phạm vi chốt rồi nhưng cấu trúc/lỗi file còn tạm

**Loại/mức:** đặc tả một phần + QA-15, vừa/cao. **Nguồn:** PDR-079 mục 4, OQ-041(d/e/h), plan P6a/P6b.

**Đã chốt:** gộp xuất về trang đợt, Giáo vụ được chọn nội dung, chỉ PDF bản cuối, khóa điểm/PDF đến khi xác nhận hết. **Còn tạm:** UI năm checkbox/mặc định, `.xlsx` khi chỉ chọn sheet, tên file/folder, không có bản cuối xử lý thế nào và manifest file đọc lỗi.

**Tác động:** test null không đủ kiểm storage exception; “ZIP vẫn tải được” cũng chưa chứng minh gói đầy đủ hay lỗi toàn storage được báo thật. Xuất file tốt và báo file lỗi có ích, nhưng không được tự coi phương án manifest đã được PO chấp thuận.

**Đóng khi:** PO chốt phần còn mở, D03/D04 kiểm null/exception/cancel/toàn storage, ZIP/XLSX mở thật và đường dẫn an toàn; phần đã chốt không bị mở lại như lựa chọn tùy ý. **Owner:** PO + BE/FE/QA.

### MT12 — “Xác nhận hết” loại trạng thái nào và 409 nói gì

**Loại/mức:** định nghĩa còn mở, cao. **Nguồn:** PDR-079, OQ-042(a–e). Đang tạm loại NoGroup/Ineligible/Cancelled/Rejected/NotRegistered/PendingApproval; chưa có đề tài xác nhận có thể 409 với `unconfirmedCount=0`; payload tối đa 50 mã theo ghi chú triển khai.

**Tác động:** 409 kèm “còn 0 đề tài chưa xác nhận” gây hiểu nhầm nếu thực chất là đợt chưa có điểm nào đủ điều kiện. Điều kiện không xuất điểm một phần đã chốt nhưng tập đối tượng cần xét và lý do chặn chưa đầy đủ. File đã tải không thể thu hồi khi hủy xác nhận.

**Cần quyết định:** bảng từng trạng thái có tính không; đợt không có điểm có xuất PDF không; trường reason/count/list/truncation; cảnh báo snapshot/hủy xác nhận sau export. Không tự sửa contract bằng cách đổi 0 thành số giả.

**Đóng khi:** bảng trạng thái và ví dụ count=0/count>N được duyệt; backend/UI/filter/count cùng dữ liệu, tests có đợt thật và stale popup. **Owner/task:** PO/BA + BE/FE, A02/D04/C10.

### MT13 — Trang đợt cho mọi role GV nhưng tab SV chỉ cho HD; route cũ chưa chốt đích

**Loại/mức:** phạm vi quyền/điều hướng cần làm rõ, vừa. **Nguồn:** PDR-079 cho trang GV năm tab và thẻ đợt theo vai trò, ghi chú P7 dùng mặc định G2 chỉ HD gọi `/students/status`; OQ-041(f/g/i) còn gửi ở đợt Nháp/Kết thúc, redirect route bỏ và popup soạn ở Trang chủ.

**Tác động:** GV chỉ PB/HĐ có thể thấy tab không dùng được nếu chưa định nghĩa rõ “xem đợt” khác “xem danh sách SV”; route chuyển về trang tổng hợp có thể làm mất đợt/tab và link thông báo không dẫn đến việc.

**Cần làm rõ:** tab nào role nào thấy, response 403/404 cho người không tham gia/không đủ vai trò, thông tin nhóm của GV khác, đích redirect có/không `dot`, gửi thông báo ở trạng thái nào. Ghi câu hỏi vào OQ phù hợp khi chưa có ID, không tự coi G2 mặc định là quyền đã duyệt.

**Đóng khi:** bảng role×tab và legacy route mapping có xác nhận; D05/D07/D10 test link trực tiếp, refresh, notification href, không rò dữ liệu. **Owner:** PO + FE/BE.

### MT14 — Plan tính trạng thái khi đọc trái yêu cầu tự lưu DB/lịch sử

**Loại/mức:** sai lệch theo QA với quy tắc đã chốt, cao. **Nguồn:** PDR-064/OQ-025(f)/OQ-030 đã chốt; QA §3 nêu plan P9c còn cách tính lười; PDR-068 ghi hết hạn lời mời có tính lười+tác vụ nền.

**Tác động:** nếu chỉ query tính trạng thái, không có truy cập thì không có chuyển trạng thái/history thật; thống kê/DB/export/job có thể thấy trạng thái khác nhau. Sự tồn tại của job expire lời mời chưa chứng minh job đã xử lý cả đề xuất chờ và đề tài.

**Xử lý:** không hỏi lại “lưu hay tính” vì PDR đã quyết; chứng minh hoặc bổ sung tác vụ tự động độc lập GET, cùng deadline/transaction và idempotency. Nếu đề nghị thay quyết định phải qua PO, không do plan cũ tự ghi đè.

**Đóng khi:** B08 chạy không có request đọc vẫn có trạng thái DB/history tác nhân hệ thống, nhiều worker/restart và race request cuối hạn đạt. **Owner/task:** BE/QA, B02/B08/D10.

### MT15 — Tài khoản: reset GV/Giáo vụ, “có tham chiếu”, BCrypt và case

**Loại/mức:** nhóm câu hỏi/rủi ro cần tái kiểm, cao. **Nguồn:** OQ-025(h/i/j), PDR-004/052/055; audit 29/11 R10/R11/R22/R32/R37/R40.

**Tác động:** reset về mã người dùng trong luồng không OTP có rủi ro khác SV; định nghĩa “đã có dữ liệu” khác nhau ảnh hưởng xóa tài khoản/audit; cost 10/12 và so sánh mã hoa thường có thể không nhất quán. Những điểm này không đồng nghĩa hiện đã có takeover hoặc lộ secret: cần kiểm chứng lại trên baseline.

**Cần quyết định/kiểm chứng:** chính sách reset bởi Giáo vụ từng role, tập tham chiếu chặn xóa, nguồn chính sách băm/case; giữ PDR-055 phần đã chốt, không tự bắt OTP cho GV để lấp khoảng trống. Phần hồi phục mật khẩu tự phục vụ theo PDR-044/045/052 kiểm riêng.

**Đóng khi:** A05–A08/D07 có HTTP/SMTP/log tests và audit trước/sau, quyết định cho phần thiếu; thông tin nhạy cảm không lọt response/exception. **Owner:** PO + BE/QA bảo mật.

### MT16 — REPORT_SPEC còn trộn quy tắc cũ, mới và quy tắc chưa có PDR

**Loại/mức:** khác biệt đã ghi nhận nhưng chưa giải quyết hết, cao. **Nguồn:** [REPORT_SPEC §10](../../REPORT_SPEC.md#10-chỗ-báo-cáo-khác-tài-liệu-hiện-hành), OQ-020 và OQ-025(g–l).

**Các nhóm cần xử lý:** trùng lịch chỉ cảnh báo/chặn; duyệt còn yêu cầu; xóa đề xuất/thông báo; hủy ghi danh ai được làm; xóa mẫu đang gán; copy ngày/mẫu; kết thúc đợt; OTP mọi role; hạn trễ tới bảo vệ; MySQL vs PostgreSQL. Các dòng có PDR đã chốt cần ghi theo quyết định, không hỏi lại tất cả.

**Còn cần quyết định riêng:** tối đa một đề xuất chờ, đổi GV chuyển đơn, hoàn tác duyệt đề cương, chỉ xóa hội đồng Nháp, giới hạn 2000 ký tự thông báo và chương trình đợt nếu chưa có nguồn chốt. Không lấy báo cáo làm căn cứ bổ sung code các mục này.

**Đóng khi:** bảng từng dòng có quy tắc hiện hành/PDR hoặc OQ còn mở/owner/task; cập nhật báo cáo thay vì để câu “mục 5–18 vẫn theo Repo” bao trùm cả những mục đã chốt sau đó. **Owner/task:** BA/PO, A02/A03, rồi task nghiệp vụ liên quan.

### MT17 — Tài liệu hướng dẫn và sitemap còn chỉ dẫn lạc hậu

**Loại/mức:** tài liệu lạc hậu đã có nguồn sửa, vừa. **Nguồn đối chiếu trực tiếp:** plan README còn giả định backend chưa có API đợt/đề tài/điểm và “không gỡ Products khi chưa có quyết định mới”; PDR-080 đã chốt gỡ; SCOPE còn 1–2 SV; hình Sitemap còn menu GV “Đề tài của tôi/Hướng dẫn/Lịch sử/Gửi thông báo”, Giáo vụ PB/HĐ/Kết quả/Gửi thông báo và “CT chỉ xem”.

**Tác động:** agent mới có thể tái tạo trang/CSV đã bỏ, giữ endpoint mẫu hay chặn nhóm >2; hình cũ có sức gợi ý mạnh dù văn bản đã có cập nhật. Một số ghi chú phase ghi “còn chờ P07” đã thành lịch sử sau khi P07 có phiếu thật; cần gắn ngày và baseline rõ.

**Xử lý:** đồng bộ phần hiện hành theo PDR-065/066/069/079/080/081; đoạn lịch sử giữ nhưng gắn ngày/nhãn “không dùng để triển khai”. Quyền CT không lệch vẫn là MT02, không tự xóa OQ chỉ vì sửa sitemap. Trích dẫn toast cần trỏ PDR-056; PDR-058 chủ yếu là nộp báo cáo.

**Đóng khi:** không còn chỉ dẫn hiện hành mâu thuẫn quyết định đã chốt; tài nguyên ảnh được đánh dấu cũ hoặc cập nhật ở task được giao riêng. **Owner/task:** BA + FE, A03/D10/D12. Tác vụ lập bộ plan này chỉ tạo Markdown, chưa sửa ảnh/tài liệu nguồn.

### MT18 — Tiến độ nhiều mẫu số, checkbox tính năng bị nhầm checkpoint

**Loại/mức:** đo lường/đồng bộ lạc hậu, cao. **Nguồn:** QA §5, Phase 00/01, README plan, MVP và các bản audit theo ngày.

**Các con số cần phân biệt:** QA 108/196 còn 88; workspace 121/222 còn 101 khi lập plan. MVP QA trước hiệu chỉnh 45/81, sau mở lại G3.4/G8.5 43/81 còn 38; workspace 46/81 còn 35. Không cộng chênh lệch để báo số chức năng. G7 6/6 không có nghĩa CP07 đủ E2E; G8 nhiều sub-checkbox không làm CP08 tự đạt.

**Tác động:** báo hoàn thành sai, bỏ việc mới tách ở Phase 01 hoặc giữ tick regression. QA sửa checkbox trong checkout main riêng không có nghĩa working tree gốc đã đồng bộ.

**Đóng khi:** A01/D12 chốt commit/phạm vi, đếm theo phương pháp nêu ở phần 1, gắn evidence từng tick và phê duyệt CP; số lịch sử có ngày không bị ghi đè. **Owner:** QA + Tech lead. Kế hoạch mới không tự sửa/tick các file phase đang được người khác thay đổi.

### MT19 — Suite xanh nhưng thiếu proof concurrency, HTTP, browser và bảo mật

**Loại/mức:** thiếu bằng chứng nghiệm thu, cao. **Nguồn:** QA §3/4; 627 backend, 706 frontend tại da441f6; backend không PostgreSQL là 586 pass/41 skip. CI chưa cấu hình biến PostgreSQL theo QA; npm ci chưa chạy.

**Bất hợp lý:** exit 0 có thể bao gồm bỏ qua mọi test khóa thật. Test SQLite/mock không chứng minh PostgreSQL race. HTTP export với đợt rỗng không chứng minh 409 đếm đúng trên đợt thật; test null không chứng minh storage exception; hai test riêng đặt cờ khóa không chứng minh phiếu thật nối khóa.

Browser login smoke chỉ frontend, `/api/auth/me` 500 do backend không chạy: không kết luận source auth hỏng từ lần đó, cũng không kết luận đăng nhập thật đã đạt. Review bảo mật chuyên biệt chưa hoàn tất; không thể suy ra an toàn từ suite xanh.

**Đóng khi:** A04/D07/D08/D11 có test PostgreSQL không skip ngoài dự kiến, clean install, HTTP seeded data, browser UI→API→DB và báo cáo bảo mật; lỗi môi trường phân loại riêng, không sửa test/giảm AC để xanh. **Owner:** QA + DevOps + BE/FE lead.

### MT20 — Migration tạo schema mới không chứng minh upgrade dữ liệu cũ an toàn

**Loại/mức:** thiếu bằng chứng dữ liệu/vận hành, cao. **Nguồn:** QA §3/4, migration RemoveProducts, PDR-080, audit R24/T03, ghi chú Neon 26 migration là ảnh chụp 01/12.

**Tác động:** DB test mới có thể qua mọi test nhưng upgrade khóa nhầm template legacy, mất assignment interval hoặc đổi quan hệ phiếu. `RemoveProducts.Down` chỉ tạo bảng rỗng, không khôi phục dữ liệu đã bị drop. Số migration Neon ngày cũ không là trạng thái triển khai hiện tại.

**Cần làm:** kiểm SQL từng migration trong diff candidate, DB cũ có dữ liệu miền và mẫu thật sự ở schema cũ, so trước/sau, diễn tập khôi phục. Phân biệt schema/EF snapshot/DB migration history, không sửa migration đã áp dụng để làm chúng trông đồng bộ.

**Đóng khi:** D09 có artifact upgrade/so sánh/khôi phục trên DB cô lập; deployment thật là việc riêng được ủy quyền, không suy ra từ nhiệm vụ lập plan. **Owner:** BE + DevOps + QA.

### MT21 — NFR/quan sát vận hành và trạng thái UI chưa đầy đủ

**Loại/mức:** một phần còn mở, một phần rủi ro cần đo. **Nguồn:** OQ-007/PDR-046, OQ-035, DESIGN và audit R23/R25/R26/R27/R34/R36/R39/R51.

**Tách rõ:** kiểm tải 100 người/SLA/khôi phục định lượng được để sau MVP; không tự biến chúng thành gate Phase 00–08. Quyền, toàn vẹn, file không mất và job đóng hạn/chốt bản/nhắc chạy được vẫn là yêu cầu hiện tại. N+1/RAM ở tải cuối hạn mới là rủi ro nếu chưa đo, không tự gọi là sự cố thực tế.

**UI:** active/loading/skeleton chưa chốt hết; font tiếng Việt, focus, contrast, vùng bấm, form errors và edit mode đã có chuẩn phải kiểm. Trình duyệt desktop/mobile giả lập không tự chứng minh iOS thực.

**Đóng khi:** D10 ghi được dependency readiness/job lỗi/retry và các giới hạn vận hành; browser chuẩn có bằng chứng; đề xuất đo/tối ưu có phạm vi và không hứa SLA chưa chốt. Phần deferred được giữ backlog rõ thay vì bị quên hoặc chặn vô cớ. **Owner:** PO + DevOps + FE/QA.

### MT22 — QA yêu cầu root redirect nhưng PDR-081 đã chọn trang công khai

**Loại/mức:** khác baseline/quyết định thay thế đã ghi nhận, cao đối với test quyền; không phải bug mới tự kết luận.

**Nguồn:** QA tại da441f6 kiểm `/` 307 → `/login`; [PDR-080](../../decisions/PDR-080-go-bo-ma-mau-products.md) trước đó chọn redirect; [PDR-081](../../decisions/PDR-081-trang-chu-cong-khai-uit-dkkltn.md) xác nhận lại 09/12 chuyển `/` thành trang giới thiệu/tra cứu công khai. PDR-081 đang là phần local khi lập plan, không được coi đã nằm trong bản QA gốc.

**Tác động:** giữ test redirect cũ cho candidate đã nhận PDR-081 sẽ “sửa” ngược yêu cầu mới. Trang công khai cũng không có nghĩa khôi phục endpoint Products ẩn danh hay mở dữ liệu học thuật đầy đủ.

**Đóng khi:** A01 xác định candidate có nhận PDR-081; nếu có, D10/D07 kiểm `/` công khai và `GET /api/topics/archive?search=` chỉ Completed, bốn trường `id/title/field/period`, giới hạn từ khóa 100 và kết quả tối đa 100 theo PDR, không PII/điểm/tệp/mô tả đầy đủ; `/login` và luồng role vẫn đúng. Nội dung/logo UIT chính thức còn chờ, không tự tuyên bố dấu chữ thử nghiệm là logo chính thức. Nếu candidate chưa nhận, giữ expectation theo commit đó và ghi phần chưa bàn giao.

**Owner/task:** PO + FE/BE/QA, A01/A03/D07/D10/D12.

## 4. Thứ tự ra quyết định và công việc không cần chờ

| Đợt xử lý | Nội dung | Đầu ra cụ thể | Việc vẫn có thể chạy song song |
| --- | --- | --- | --- |
| 1 — Đúng quyền/đúng điểm | MT01–03, MT15 | Quyền CT/field SV, thang mẫu và legacy, auth/reset tham chiếu có nguồn | Sửa QA-01/02/11/12 theo phần đã chốt; dựng môi trường A04 |
| 2 — Đợt/nhóm/giữ chỗ | MT04–08, MT14 | Bảng copy/mốc/limit/email và state machine hiệu lực | Sửa race sức chứa/giải phóng lời mời, lỗi UI tìm kiếm/retry; job PDR-064 đã có quy tắc |
| 3 — Nhắc/trang chủ/export | MT09–13 | Người nhận, feed/seen, export-state/409/file policy, redirect role×tab | Regression QA-06/16, test quyền và HTTP non-score export, chuẩn bị CI/migration |
| 4 — Hồ sơ nghiệm thu | MT16–22 | Tài liệu hiện hành nhất quán, baseline/count/evidence/candidate rõ | Clean CI, browser, security review, upgrade test và E2E khi đầu vào đủ |

Đây là thứ tự làm rõ đề xuất, không phải yêu cầu PO duyệt từng thao tác kỹ thuật. Chỉ phần hành vi còn thiếu quyết định mới bị chặn; phần đã được người dùng/PDR cho phép tiếp tục trong phạm vi task.

## 5. Mẫu kết luận cho từng vấn đề

Khi xử lý MTxx hoặc QA-xx, ghi đủ:

1. **Nguồn và baseline:** PDR/OQ/QA/commit, đường dẫn bằng chứng; nội dung nào là lịch sử hoặc mặc định tạm.
2. **Tình huống:** actor, role trong đợt, dữ liệu/trạng thái, thời gian và hai request nếu có race.
3. **Kết luận:** đã chốt sẵn/PO mới quyết/đã tái hiện/chưa tái hiện/không còn lỗi; không dùng “đã xử lý” thay cho “có code”.
4. **Quy tắc cuối:** hành vi được duyệt và phương án dữ liệu cũ; giữ sub-OQ khác mở nếu chưa giải quyết.
5. **Bằng chứng đóng:** test/runtime/file/SQL/browser tại commit nào, pass/fail/skip và giới hạn còn lại; cập nhật task A/B/C/D và checkbox phase đúng phần.

**Trạng thái của tài liệu này:** đã lập danh sách phân tích và truy vết; chưa đóng MT/OQ nào, chưa sửa 16 finding và chưa xác nhận release. Các quyết định/tài liệu nguồn đang được chỉnh trong workspace được giữ nguyên để team review riêng.
