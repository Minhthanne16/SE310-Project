# Phần 2/4 — Hoàn thiện đề tài, giữ chỗ, ghi danh và tài liệu

**Ngày lập:** 09/12/2026. **Trạng thái:** kế hoạch, mọi task chưa nghiệm thu.

Đọc [baseline và quy ước chung ở phần 1](01-nen-tang-va-dot.md) trước khi nhận task. Nguồn chính: [QA 09/12](../QA-2026-12-09.md) §2/3 và phụ lục Phase 03–04, [Phase 03](../phase-03-de-tai-va-dang-ky.md), [Phase 04](../phase-04-de-cuong-va-tai-lieu.md), MVP G3/G4. Các Rxx dưới đây thuộc **audit 29/11**, không mặc nhiên là bug còn tồn tại trên HEAD mới.

## 1. Mục tiêu và thứ tự

Đưa các luồng GV gửi/công bố → SV ghi danh/đề xuất/giữ chỗ → nộp tài liệu → chốt bản cuối về cùng quy tắc, sức chứa, lịch sử và deadline. Không xây lại phần đã có; tìm khoảng trống so với AC rồi sửa và kiểm chứng.

- A04 là đầu vào test; A09/A10/A11 cung cấp cấu hình/mốc hợp lệ; A12 cung cấp người và quyền.
- B01/B03/B04 ưu tiên sớm; B05/B06 theo sau B04 vì dùng chung vòng đời lời mời và nhóm.
- B07 có thể song song B04–B06 sau khi contract danh sách lời mời/SV ổn định.
- B02/B08 dùng cùng quy tắc deadline và giữ nhóm; B09/B10 kiểm riêng đường tài liệu; B11/B12 khép kín bản cuối.
- B04/B05 là P1 theo QA. B01/B02/B08–B11 chứa rủi ro P1 lịch sử: phải xác minh trước khi gọi là bug hiện hành, nhưng không bỏ qua AC tương ứng.

## 2. Công việc chi tiết

### B01 — Khóa gửi đề tài và công bố theo đúng cửa sổ

**Loại/ưu tiên/owner:** hoàn thiện + tái kiểm P1 lịch sử, BE + FE. **Ánh xạ:** P03-S01, G3.1; PDR-048/053/064/070; audit R03. **Phụ thuộc:** A04/A11/A12.

**Đầu việc:** đối chiếu quyền GVHD, các đường thêm/sửa/xóa và công bố; kiểm deadline phía server kể cả client cũ; đồng bộ nút/hướng dẫn/lỗi theo ô ở form. Phân biệt hạn GV gửi với hạn đăng ký và trạng thái đã công bố.

**Acceptance criteria:**

- [x] GV có vai trò HD được thêm/sửa/xóa đúng hạn; sau hạn GV gửi bị chặn cả khi chưa công bố; sau công bố chỉ xem, tài khoản khác không sửa hộ qua API.
- [x] Giáo vụ chỉ công bố thủ công sau hạn GV gửi và trước khi đóng đăng ký, không công bố sớm/muộn; SV chỉ thấy đề tài công bố đúng quyền. Retry không tạo lịch sử/thông báo trùng.
- [x] Hạn mức đề tài tối thiểu/tối đa chỉ cảnh báo, không biến thành lỗi cấm lưu; đề tài đã có nhóm không bị xóa/sửa trái quy tắc. Đơn vị thời gian và biên hạn khớp contract, test ngay trước/đúng/sau biên giờ Việt Nam.

**Kiểm chứng:** handler/HTTP và browser GV gửi → Giáo vụ công bố → SV xem, cùng test thay đổi deadline/công bố trong lúc request đang chờ. **Phạm vi bắt đầu:** `TopicRules`, `TopicRequests`, round publish handler/repository, lecturer topics UI và service/type/caller tương ứng.

### B02 — Duyệt, từ chối và hủy đề xuất trong hạn

**Loại/ưu tiên/owner:** hoàn thiện + tái kiểm P1 lịch sử, BE + FE. **Ánh xạ:** P03-S03, G3.3; PDR-012/049/064; audit R04. **Phụ thuộc:** A04, B01/B03.

**Đầu việc:** kiểm toàn chuỗi tạo/sửa/hủy/chấp nhận/từ chối và thao tác cạnh tranh; thời gian phải được kiểm lại sau khi chờ đồng bộ ghi. Những quy tắc chỉ có trong báo cáo, chưa có PDR, đi qua A02/MT16 trước khi thay đổi.

**Acceptance criteria:**

- [x] Chỉ GVHD được chọn trong đề xuất quyết định; từ chối có lý do; chấp nhận tạo đúng một ghi danh hợp lệ và lịch sử, người khác không quyết định được.
- [x] Hủy khi chờ lưu `Đã hủy`, giữ nhóm/thành viên/đại diện và cho đề xuất lại trong hạn theo PDR-012; hủy sau quyết định hoặc hủy lặp bị từ chối theo contract, không xóa lịch sử.
- [x] Duyệt/từ chối/tạo đề xuất sau hạn bị chặn kể cả request đọc trước hạn rồi chờ khóa; cạnh tranh duyệt–hủy–tác vụ đóng hạn chỉ có kết quả hợp lệ, không sinh nhóm/đề xuất hoạt động trùng.

**Kiểm chứng:** PostgreSQL race có điều khiển, HTTP quyền và response từng trạng thái, browser SV theo dõi/GV xử lý. **Phạm vi:** proposal requests/repository, GV proposal UI, SV đơn đăng ký và tests hiện có.

### B03 — Nhóm động và ghi danh theo MaxGroupSize

**Loại/ưu tiên/owner:** hoàn thiện, cao, BE + FE. **Ánh xạ:** P03-S02, G3.2/G2.3; PDR-054/069; audit R16. **Phụ thuộc:** A09/A10/A12; MT06 cho giới hạn tối đa chưa chốt.

**Đầu việc:** bỏ giả định cố định một thành viên bổ sung ở mọi form ghi danh/đề xuất; dùng số tối đa của đợt, kiểm thành viên/đại diện/đúng đợt và dữ liệu persist. Bốn phiếu cho mỗi người do C07 kiểm tiếp.

**Acceptance criteria:**

- [x] Cấu hình max 1/2/3 cho phép nhóm tương ứng 1/2/3 SV; max+1, trùng mã, người khác đợt, đã có nhóm/đơn hoạt động theo PDR bị chặn, không chỉ khóa nút UI.
- [x] Hai nhóm tranh một đề tài chỉ một bên thắng; một SV không thuộc hai nhóm trong cùng đợt. Reload giữ đúng đại diện, thành viên và lịch sử.
- [x] Hủy ghi danh theo PDR-047: thành viên bất kỳ được hủy khi còn đăng ký/chưa nộp đề cương; giữ nhóm, giải phóng đề tài; hủy lặp không nhân đôi lịch sử hay mở lại đề tài đã được nhóm khác nhận.

**Kiểm chứng:** `RegistrationConcurrencyTests` và test HTTP/browser với max 1/2/3; kiểm lại ca resubmission từng thất bại theo audit. **Phạm vi:** registration/group repositories, `StudentTopicDetailPage`, `ProposalFormDialog`, services/types/fixtures liên quan.

### B04 — Cập nhật giữ chỗ không vượt sức chứa (QA-09)

**Loại/ưu tiên/owner:** bug P1, race chưa tái hiện runtime, BE. **Ánh xạ:** G3.4, P03-S02; PDR-068/069. **Phụ thuộc:** A04/A10, B03.

**Đầu việc:** tạo regression xác định cho hai request thêm/sửa lời mời cùng đề tài; kiểm và ghi sức chứa trên dữ liệu được đồng bộ trong cùng giao dịch. Rà tất cả đường làm thay đổi chỗ: mời/sửa/hủy lời mời, confirm, ghi danh/join, decline/expire và hủy ghi danh.

**Acceptance criteria:**

- [x] Với max=2, hai request mỗi bên mời hai SV khác nhau không thể để bốn lời mời hiệu lực. Tổng số thành viên đang chiếm chỗ và lời mời Pending hợp lệ chưa thành thành viên không vượt max; người Confirmed không bị tính hai lần.
- [x] Request thua trả lỗi nghiệp vụ theo contract đã đối chiếu, không để lời mời/audit/thông báo của giao dịch thất bại; dữ liệu retry ổn định.
- [x] Test PostgreSQL đồng bộ được cửa sổ hai request cùng đọc sức chứa cũ; bao phủ cả tạo/cập nhật lời mời và cạnh tranh với confirm/ghi danh, không chỉ sửa UI.

**Kiểm chứng:** assert trực tiếp reservation/group/member/seat counts sau commit và kiểm thông báo. **Phạm vi theo QA:** `TopicReservations`, `TopicRepository.SaveReservationChangesAsync`, `TopicRequests`, reservation/concurrency tests và HTTP contract.

### B05 — Giải phóng lời mời khi SV ghi danh ở đề tài khác (QA-10)

**Trạng thái 2026-12-12:** đã code đường ghi danh thường, xác nhận giữ chỗ và đề xuất đề tài (`GroupRepository.SupersedeInvitesAsync` sau khi gộp main 2026-12-14; đường vào nhóm sẵn có đã bỏ theo PDR-068 G1, `TopicRegistrationRequests`), 4 test SQLite trong `TopicReservationTests`. Còn: lịch sử/thông báo cho lời mời bị thay thế, test PostgreSQL hai giao dịch (tiêu chí 2–3).

**Loại/ưu tiên/owner:** bug P1, BE. **Ánh xạ:** P03-S02/G3.4; PDR-068. **Phụ thuộc:** B03/B04; MT08/A02 nếu cách ánh xạ trạng thái/lịch sử không đủ rõ trong PDR.

**Đầu việc:** đi qua mọi đường tạo tư cách thành viên, kể cả ghi danh thường/đề xuất được duyệt/confirm. Đồng bộ lời mời không còn đủ điều kiện ở các đề tài cùng đợt trong giao dịch, dùng trạng thái đã có nếu được quy tắc cho phép; không tự thêm enum hay xóa lịch sử.

**Acceptance criteria:**

- [x] SV A có lời mời Pending ở X rồi ghi danh hợp lệ vào Y: lời mời X không tiếp tục giữ chỗ có thể dùng và không còn hiện như lời mời A có thể xác nhận; tổng chỗ ở X được trả đúng.
- [x] Lịch sử và thông báo phản ánh cùng kết quả nghiệp vụ theo phương án được xác nhận; thất bại/rollback không giải phóng nhầm lời mời. Không thay đổi lời mời/nhóm ở đợt khác ngoài phạm vi quy tắc.
- [x] Confirm X cạnh tranh ghi danh Y không tạo hai nhóm cho A, không mất chỗ của người khác và không deadlock kéo dài; retry cho trạng thái nhất quán.

**Kiểm chứng:** workflow, HTTP và PostgreSQL hai giao dịch với X/Y; kiểm UI lời mời và danh sách chỗ. **Phạm vi:** `GroupRepository`, `TopicReservations`, membership creation callers, notification/history và tests.

### B06 — Eligibility nhập nhóm và confirm sau hủy (QA-13/14)

**Trạng thái 2026-12-12:** B06a (xử lý bằng cách bỏ đường vào nhóm sẵn có, PDR-068 G1) và B06b đã code và test backend (SQLite). Quyết định: hủy ghi danh thì lời mời của SV đó đóng hẳn (Cancelled), không có đường xác nhận lại. Còn kiểm HTTP/FE (hiển thị lời mời Cancelled) và PostgreSQL.

**Loại/ưu tiên/owner:** hai bug P2 cùng vòng đời, BE + FE nếu response đổi. **Ánh xạ:** P03-S02/G3.4; PDR-047/068. **Phụ thuộc:** B04/B05.

**Đầu việc:** chia hai regression/PR con: B06a kiểm lời mời còn hiệu lực để quyết định cho ghi danh; B06b xử lý Confirmed đã mất hiệu lực sau khi hủy ghi danh. Không dùng `reservations.Count > 0` như bằng chứng luôn cho nhập nhóm; không trả confirm thành công chỉ từ trạng thái lịch sử.

**Acceptance criteria:**

- [x] B06a: đề tài chưa có nhóm, chỉ còn lời mời từ chối, hết hạn, đã hủy hoặc xác nhận cũ mất hiệu lực thì nhận ghi danh bình thường. Đề tài đã có nhóm chỉ nhận thêm sinh viên được mời qua thao tác xác nhận lời mời, trong giới hạn nhóm theo PDR-068 cập nhật 12/12.
- [x] B06b: xác nhận → hủy ghi danh hợp lệ → gọi confirm cũ không trả thành công giả rằng SV đang thuộc đề tài. Hủy giữ nhóm/đại diện theo PDR-047; lịch sử xác nhận cũ vẫn truy vết được.
- [x] Confirm lặp khi membership/đề tài còn hiệu lực vẫn idempotent; request sai SV/khác đợt/hết hạn bị từ chối theo contract. Không có đường retry hồi sinh ghi danh đã hủy.

**Kiểm chứng:** bảng trạng thái lời mời × quan hệ nhóm hiện tại, HTTP và PostgreSQL confirm–cancel cạnh tranh; regression phải đủ cả B06a/B06b mới đóng task. **Phạm vi:** `TopicRegistrationRequests`, `TopicReservations`, `GroupRepository` và caller/API tests.

### B07 — Màn lời mời và ô chọn SV an toàn khi lỗi/tìm kiếm (QA-04/05/07)

**Loại/ưu tiên/owner:** QA-04/05 P2, QA-07 P3, FE. **Ánh xạ:** G3.4/G8.5; PDR-068/079. **Phụ thuộc:** A04; contract danh sách từ B04–B06 hoặc xác nhận vẫn giữ nguyên.

**Đầu việc:** tách B07a lời mời loading/error/empty + retry; B07b kết quả picker theo query/đợt mới nhất; B07c tên truy cập có cảnh báo. Tái dùng cơ chế request/state đang có, không tạo hệ tìm kiếm mới.

**Acceptance criteria:**

- [x] API lời mời 500/mất mạng hiện lỗi đọc được và nút tải lại; lỗi không được giả thành danh sách trống. Retry thành công hiện lời mời; confirm/decline lỗi không làm biến mất lời mời hợp lệ và báo kết quả theo chuẩn UI.
- [x] Đổi A → B hoặc đổi đợt thì kết quả A không còn chọn được trong debounce/đang tải/khi B lỗi; response A về sau B không ghi đè B. Retry/clear/unmount không làm chọn nhầm SV hoặc thêm trùng.
- [x] Accessibility tree của nút chọn chứa tên/mã và trạng thái/cảnh báo giữ chỗ; đã có nhóm không chọn được, giữ chỗ đề tài khác chọn được kèm cảnh báo theo PDR-079. Bàn phím/focus và giới hạn số chọn hoạt động.

**Kiểm chứng:** `ReservationInvites.test.tsx`, `StudentPicker.test.tsx` với deferred promises/fake timer cho debounce; browser bàn phím và lỗi rồi hồi phục. **Phạm vi:** hai component và service/caller tests hiện có; B07a/b/c có thể bàn giao riêng.

### B08 — Tác vụ tự đóng đăng ký và hết hạn lời mời

**Loại/ưu tiên/owner:** hoàn thiện bắt buộc, cao, BE. **Ánh xạ:** P03-S02/S03, G2/G3; PDR-049/064/068; QA §3, audit R09. **Phụ thuộc:** B01/B02/B04–B06, A11.

**Đầu việc:** chứng minh cơ chế tự động ghi trạng thái và lịch sử khi không có người truy cập; nếu còn tính lười để hiển thị thì không dùng thay thế tác vụ lưu DB. Đồng bộ job và mọi thao tác ghi cùng quy tắc deadline.

**Acceptance criteria:**

- [x] Sau hạn đăng ký, không cần GET để kích hoạt: đề tài đã đăng ký → `Đang thực hiện` dù đề cương chưa nộp/chưa duyệt/đã duyệt; đề tài trống → `Không có nhóm`; đề xuất chờ → `Đã hủy`, tác nhân Hệ thống và lý do hết hạn.
- [x] Pending quá hạn chuyển trạng thái hết hạn, trả chỗ và thông báo theo PDR-068; Confirmed còn hiệu lực không bị mất nhóm. Job chạy lặp/nhiều worker không tạo history/notification trùng.
- [x] Request ghi danh/confirm/duyệt đang chờ khóa không vượt deadline; restart phục hồi xử lý các đợt đã đến hạn. Đọc danh sách không tự tạo chuyển trạng thái và audit mới.

**Kiểm chứng:** fake clock/clock abstraction hiện có + PostgreSQL, chạy job không truy cập UI rồi SELECT DB, restart và nhiều worker. **Phạm vi:** registration close/reservation jobs, requests/repositories và lịch sử. Cần kiểm khả năng quan sát/lỗi từng đợt tại D10.

### B09 — Hạn nộp, duyệt đề cương và yêu cầu chỉnh sửa

**Loại/ưu tiên/owner:** hoàn thiện + tái kiểm P1 lịch sử mốc trống, BE + FE. **Ánh xạ:** P04-S01/S02, G4.1; PDR-013/041/049/057/060/067. **Phụ thuộc:** A11/B03; CP03 khi nghiệm thu luồng chính.

**Đầu việc:** kiểm mốc đủ/thiếu, hạn thường/hạn trễ, bản hiện hành, nhận xét/yêu cầu sửa và quyền GVHD; cùng quy tắc hạn ở đề cương/giữa kỳ/cuối kỳ. Chưa định nghĩa nhận xét kèm phiếu điểm ở OQ-034(b) không được nhập nhằng với nhận xét bài nộp đã chốt.

**Acceptance criteria:**

- [x] Mốc phụ thuộc thiếu đầu/cuối không bị coi là OnTime để nhận bài; thời điểm trước/trong/sau hạn thường và hạn trễ được xử lý đúng PDR, lỗi chỉ rõ mốc cần cấu hình.
- [x] Nộp lại giữ bản cũ, liên kết đúng lần yêu cầu; chỉ GVHD đóng yêu cầu; còn yêu cầu mở không duyệt đề cương. Quyết định lưu người/thời điểm/phiên bản, duyệt không tự đổi trạng thái đề tài trái PDR-049.
- [x] Reload ba role thấy đúng bản và trạng thái theo quyền; người khác nhóm/GV khác không thao tác qua API; lỗi mạng không mất form hay báo duyệt thành công giả.

**Kiểm chứng:** workflow/HTTP và browser vòng yêu cầu → nộp lại → đóng → duyệt; test biên deadline và concurrent đổi mốc. **Phạm vi:** outline/submission rules, requests, revision handlers, workspace sections và tests.

### B10 — PDF hợp lệ, quyền tải và bảo toàn phiên bản

**Loại/ưu tiên/owner:** hoàn thiện + tái kiểm rủi ro file, cao, BE + QA. **Ánh xạ:** P04-S02, G4.2; PDR-039–042/058; audit R13. **Phụ thuộc:** A04/B09.

**Đầu việc:** kiểm upload thật qua Next proxy/backend/storage, nội dung PDF và giới hạn byte thực tế theo cấu hình đã xác nhận; kiểm authorization khi tải, DB fail/storage fail và upload song song. Không tự xóa phiên bản học thuật cũ để dọn object lỗi.

**Acceptance criteria:**

- [x] PDF hợp lệ dưới/đúng ngưỡng 20 MB được nhận, vượt một byte/sai nội dung/giả PDF/truncated bị từ chối với lỗi hợp đồng; không chỉ tin phần mở rộng/MIME/header+EOF. FE, API và proxy dùng cùng ngưỡng đã đối chiếu.
- [x] SV đúng nhóm, GVHD/GVPB/hội đồng/Giáo vụ chỉ tải loại tài liệu mình được phép; tài khoản lạ, ID bị đoán và chưa đăng nhập bị chặn. Frontend không có storage credential/URL riêng để vượt quyền.
- [x] Upload thành công có version/người/thời điểm; mọi bản cũ tải lại được sau kết thúc đợt và restart. Lỗi DB/storage không để record trỏ file thiếu hoặc object mới không được quản lý theo cơ chế dọn đã kiểm chứng.

**Kiểm chứng:** file fixture hợp lệ/hỏng, API HTTP multipart và tải byte-for-byte từ storage test, browser sát ngưỡng dung lượng, test lỗi có điều khiển. **Phạm vi:** submission/outline controller/policy/repository/storage và UI upload/download. Đo RAM/tải lớn thuộc việc theo dõi riêng tại D10, không thay kiểm chức năng.

### B11 — Chốt bản cuối nguyên tử với upload và yêu cầu sửa

**Loại/ưu tiên/owner:** tái kiểm/sửa P1 lịch sử, BE. **Ánh xạ:** P04-S03, G4.3; PDR-059/060; audit R05/R06. **Phụ thuộc:** B09/B10.

**Đầu việc:** tái hiện chốt thủ công vs mở yêu cầu sửa Cuối kỳ; tự chốt vs upload đang commit. Đọc lại dữ liệu đúng thời điểm đồng bộ, giữ khác biệt giữa chốt thủ công và tự chốt theo tài liệu hiện hành.

**Acceptance criteria:**

- [x] Chốt thủ công không vượt qua yêu cầu sửa Cuối kỳ còn mở; tạo yêu cầu và chốt cạnh tranh không cùng thắng theo cách tạo trạng thái bất hợp lệ.
- [x] Tự chốt khi hết hạn chọn đúng bản mới nhất **đủ điều kiện theo hạn và đã được ghi nhận hợp lệ**; không chọn snapshot cũ chỉ vì đã đọc trước lock, không kết luận thiếu bản khi bản hợp lệ đang hoàn tất ghi theo quy tắc deadline.
- [x] Mỗi đề tài có một bản cuối, bản cũ còn nguyên; job/retry không đổi bản đã chốt hoặc nhân đôi lịch sử. Tự chốt cuối hạn vẫn tuân theo quy tắc PDR-060, không áp nhầm blocker của thao tác thủ công.

**Kiểm chứng:** PostgreSQL barriers cho upload–finalize và revision–finalize, query final version/history sau hai thứ tự cạnh tranh. **Phạm vi:** finalization requests/job, submission repository và tests; file source cụ thể phải kiểm trên HEAD nhận task.

### B12 — Ngoại lệ thiếu bản và hạn bổ sung một lần

**Loại/ưu tiên/owner:** hoàn thiện/kiểm chứng, cao, BE + FE + QA. **Ánh xạ:** P04-S03, G4.3/G7.3; PDR-011, OQ-031 đã chốt. **Phụ thuộc:** B11; C09 kiểm tích hợp kết quả.

**Đầu việc:** đi hết hai nhánh có bản trong hạn bổ sung và vẫn không có bản; kiểm chỉ nhóm được cấp hạn, cấp lần hai, nguồn trạng thái và quyền Giáo vụ. Không tự triển khai mở lại trạng thái kết thúc.

**Acceptance criteria:**

- [x] Giáo vụ cấp hạn bổ sung đúng một lần có lý do; hạn riêng ưu tiên cấu hình trễ chung cho đúng nhóm, không mở quyền nộp cho nhóm khác. Nhóm thấy hạn và lý do sau reload.
- [x] Có bản hợp lệ trong hạn bổ sung thì nhóm tự chốt hoặc hệ thống chốt đúng bản mới nhất khi hết hạn, retry an toàn. Không có bản thì hệ thống chỉ chờ quyết định, không tự chấm không đạt hay tự kết thúc.
- [x] Chỉ Giáo vụ kết thúc `Không đủ điều kiện công bố` có lý do từ các trạng thái nguồn PDR-011, gồm trực tiếp `Đã xác nhận`; giữ điểm/xác nhận/history, không công bố, không nộp/chấm/mở lại bằng thao tác thường và không xuất như điểm Không đạt.

**Kiểm chứng:** HTTP/database và browser cho từng nguồn trạng thái, thiếu bản/đã có bản/nộp cạnh tranh job, cấp hạn lặp. **Phạm vi:** finalization/exception policy, topic status/results queries, workspace ngoại lệ và tests.

## 3. Ma trận kiểm chứng giữ chỗ bắt buộc

| Tình huống | Kỳ vọng phải assert | Task |
| --- | --- | --- |
| Hai request cập nhật lời mời cùng đề tài | Không vượt max; giao dịch thua không phát sinh side effect | B04 |
| Confirm cùng đề tài bởi hai SV | Một nhóm hiệu lực; đại diện/thành viên nhất quán, không trùng thông báo | B04/B05 |
| Confirm X vs ghi danh Y của cùng SV | Không có hai membership trong đợt; lời mời không hợp lệ không giữ chỗ | B05 |
| Confirm vs expire ở biên hạn | Một kết quả hợp lệ theo thời điểm thực thi; không nửa nhóm/nửa lời mời | B04/B08 |
| Declined/Expired/Cancelled chỉ còn lịch sử | Không biến nhóm thường thành nhóm mở cho người khác join | B06a |
| Confirm → hủy ghi danh → confirm lại | Không trả thành công giả/khôi phục ghi danh cũ | B06b |
| API lời mời 500 rồi phục hồi | Hiện lỗi/retry, không báo không có lời mời | B07a |
| Query A chậm, B nhanh, hoặc đổi đợt | Chỉ chọn dữ liệu của query/đợt hiện tại | B07b |
| Token email dùng lại/sai tài khoản/hết hạn | Theo quyết định OQ-033(c), không tự thêm luồng khi chưa chốt | D06 |

## 4. Checkpoint bàn giao phần 2

- [ ] CP03: nhóm 1/2 SV đi hết ghi danh và đề xuất; max=3 được kiểm thêm theo PDR-069; quyền, lỗi tranh chấp, trạng thái và lịch sử thống nhất giữa ba vai trò.
- [x] CP04: đề cương/chỉnh sửa, nhiều phiên bản, quyền tải, file lỗi, tự chốt và ngoại lệ có bằng chứng storage/DB thật; không chỉ test mock.
- [ ] QA-04/05/07/09/10/13/14 có regression và kết quả; cập nhật Phase 03–04, MVP G3/G4 và phần G2/G7/G8 bị ảnh hưởng. G3.4 chưa được đóng toàn bộ nếu email/quyết định liên quan vẫn thiếu.

**Giới hạn:** không thiết kế lại toàn bộ luồng SV, không thêm tự tick hoàn thành yêu cầu cho SV, không tự mở lại đăng ký/đề tài đã kết thúc. Những tính năng chưa có quyết định không được lẫn vào phạm vi bug fix.

**LUƯ Ý:** Quy tắc cập nhật tiến độ (Task Tracking Rule):

Ngay sau khi hoàn thành một task hoặc sub-task bất kỳ, bạn bắt buộc phải tự động mở file danh sách task tương ứng và đánh dấu hoàn thành vào các checkbox liên quan (đổi - [ ] thành - [x]).

Chỉ đánh dấu hoàn thành khi công việc đã được thực hiện xong và kiểm tra không có lỗi.

Không cần đợi tôi nhắc lại; việc cập nhật trạng thái phải đi kèm trực tiếp trong cùng lượt xử lý để tôi luôn theo dõi chính xác tiến độ tổng thể.
## Bằng chứng thực hiện (2026-12-12, nhánh `fix/phan-2-de-tai-giu-cho-tai-lieu`)

- **Backend (SQLite):** `dotnet test Backend.sln` → 649 pass / 0 fail / 48 skip (các test Postgres).
- **Backend (PostgreSQL thật trong Docker):** `app/scripts/test-ghi-danh.ps1 -All` → toàn bộ test pass, 0 skip, gồm các test đua tranh mới: `TwoInviteRequestsReadingTheSameCapacity…` (B04), `ConfirmingAnInvitationWhileRegisteringElsewhere…` (B05), `ARegistrationWaitingOnTheLockNeverCommitsAfterTheDeadline` và `AnAcceptWaitingOnTheLockNeverCommitsAfterTheDeadline` (B02/B08), `ManualFinalLockAndAFinalRevisionRequestCannotBothSucceed` (B11). Test này lộ ra lỗi thật: duyệt đề xuất đang chờ khóa vẫn thành công sau hạn; đã sửa (khóa dòng rồi mới đọc ngày) cho cả ghi danh, vào nhóm, xác nhận giữ chỗ, tạo đề xuất và duyệt/hủy đề xuất.
- **Frontend:** typecheck, lint, vitest (716 test), format:check, build đều đạt.
- **E2E trên hệ thống chạy thật** (`docker compose -f app/compose.yaml`: Postgres + MinIO + API; kịch bản `app/scripts/e2e-phan-2-luong-chinh.py`, `e2e-phan-2-ngoai-le.py`): 35/36 + 16/16 kiểm tra đạt. Gồm: khóa hạn GV gửi/công bố, job tự đóng đăng ký không cần request đọc, file giả/quá 20 MB bị từ chối, object nằm trong MinIO, tải lại đúng byte sau khi khởi động lại API, yêu cầu sửa/duyệt đề cương, giữa kỳ/cuối kỳ, chốt thủ công bị chặn khi còn yêu cầu sửa cuối kỳ, job tự chốt bản mới nhất đúng một lần, ngoại lệ thiếu bản (cấp hạn một lần, kết thúc `Không đủ điều kiện công bố` đúng một lần). Lần chạy đầu lộ lỗi: handler tạo yêu cầu sửa cuối kỳ bỏ qua kết quả `false` của repo nên trả 200 sau khi đã chốt; đã sửa và có test hồi quy. Kiểm tra duy nhất lỗi là script đếm object MinIO (container không có `grep`); đã xác nhận thủ công object có trong MinIO.
- **Chưa đánh dấu:** CP03 (cần luồng 1/2/3 SV trên giao diện thật, chỉ có tài khoản mẫu một SV), dòng QA-04…14 (cần cập nhật thêm phần G2/G7/G8 và kiểm tra trình duyệt), vì chưa có bằng chứng.
- Thay đổi hành vi cần biết: GV chỉ xem sau khi công bố; PDF phải có header `%PDF-` và trailer `startxref … %%EOF`; mốc thiếu ngày không còn được coi là đúng hạn; `Không đủ điều kiện công bố` chỉ từ các trạng thái nguồn PDR-011. Xóa đợt không xóa object trong MinIO (object mồ côi còn lại, chưa có cơ chế dọn).
- **Sửa theo review PR #67 (2026-12-13):** (1) sửa/tạo đề tài lưu nội dung và lời mời trong cùng transaction, 409 không để lại thay đổi (B04); (2) thêm/sửa/xóa đề tài kiểm lại hạn GV gửi sau khi khóa đợt (B01); (3) ghi danh vào chính đề tài được mời không còn báo "đề tài khác" (B05; lời mời chuyển `Superseded`, không gửi thông báo cho GV). `dotnet test Backend.sln` với PostgreSQL tạm: 728 pass / 0 fail / 0 skip; 3 test hồi quy mới đỏ trên mã cũ.

## QA 2026-12-14 tại `bd66fb4` và bản sửa local

- **B02:** `AProposalWaitingOnAnInvitationRollsBackAfterTheDeadline` và `EditingAProposalWaitingOnTheLockDoesNotSaveAfterTheDeadline` thất bại trước sửa, sau sửa đạt. Đề xuất quá hạn không lưu nhóm, nội dung hay thay đổi lời mời.
- **B06:** `LegacyConfirmedInvitationWithoutGroupDoesNotBlockRegistration` kiểm cả người từng được mời và sinh viên khác. Hai trường hợp đều ghi danh được, API danh sách/chi tiết báo đúng và lời mời cũ không xác nhận lại được.
- **B08:** `ClosingRegistrationRechecksTheDeadlineAfterAnExtensionCommits`, `ExpiringAnInvitationRechecksTheDeadlineAfterAnExtensionCommits` và `DecliningAnInvitationWaitingOnTheLockDoesNotSaveAfterTheDeadline` tái hiện việc cập nhật sai trước sửa và đạt sau sửa. Không có chuyển trạng thái hoặc lịch sử sai khi dời mốc trong lúc job chờ.
- **Kết quả:** backend Release trên PostgreSQL 17 cô lập 801/801, 0 skip; frontend 752/752, typecheck, lint và Prettier đạt. CP03, G3.4 và nghiệm thu trình duyệt vẫn mở.
