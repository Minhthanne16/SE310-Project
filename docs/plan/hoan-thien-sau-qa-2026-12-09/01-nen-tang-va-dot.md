# Phần 1/4 — Chốt đầu vào, hoàn thiện nền tảng và đợt khóa luận

**Ngày lập:** 09/12/2026. **Trạng thái:** đang triển khai, chưa nghiệm thu toàn bộ A01–A12.

**Kiểm chứng 13/12/2026:** xem [MINH-IMPLEMENTATION](../MINH-IMPLEMENTATION-2026-12-10.md) để đối chiếu mới nhất. Backend 686/686 pass trên PostgreSQL cô lập, frontend 727/727 pass và build 30 route; acceptance HTTP PostgreSQL/MinIO/Mailpit 6/6 nhóm pass. A12 import trùng alias/audit trước-sau, test đọc `.xlsx`, quyền tab Sinh viên cho HD/PB/HĐ đã sửa/test; các ô nghiệm thu gộp vẫn mở vì UI/API Excel thật, dashboard ba vai trò và quyết định mốc/trần nhóm chưa đủ bằng chứng.

## 1. Bộ tài liệu và cách sử dụng

| File | Phạm vi | Mã công việc |
| --- | --- | --- |
| [01 — Nền tảng và đợt](01-nen-tang-va-dot.md) | Phase 00–02; chuẩn bị kiểm thử và các lỗi cấu hình | A01–A12 |
| [02 — Đề tài và tài liệu](02-de-tai-giu-cho-va-tai-lieu.md) | Phase 03–04; giữ chỗ, đăng ký, đề xuất, bài nộp, bản cuối | B01–B12 |
| [03 — Đánh giá và kết quả](03-phan-bien-hoi-dong-va-ket-qua.md) | Phase 05–07; mẫu phiếu, phản biện, hội đồng, điểm | C01–C10 |
| [04 — Thông báo và nghiệm thu](04-thong-bao-bao-cao-va-nghiem-thu.md) | Phase 08; nhắc hạn, trang chủ, xuất hồ sơ, CI, migration, E2E | D01–D12 |
| [05 — Bất hợp lý và mâu thuẫn](05-bat-hop-ly-va-mau-thuan.md) | Phân loại vấn đề, nguồn đối chiếu, quyết định cần chốt và tác động | MT01–MT22 |

Bốn phần là gói công việc, không tạo thêm Phase 09–12 và không thay thế checklist Phase 00–08 của team. Từng mã A/B/C/D là đầu việc có thể bàn giao; nếu vượt một phiên triển khai, tách PR con nhưng giữ nguyên acceptance criteria (AC) của đầu việc gốc. Người phụ trách trong tài liệu là **vai trò đề xuất**, chưa phải phân công cá nhân hay cam kết thời gian.

## 2. Nguồn, baseline và giới hạn kết luận

- Nguồn chính: file người dùng cung cấp `D:/Downloads/QA-2026-12-09.md`, nội dung các dòng trùng với [bản QA trong repository](../QA-2026-12-09.md) khi đối chiếu; khác hash tệp không được suy ra khác nội dung nghiệp vụ.
- Báo cáo QA đánh giá `da441f6` (PR #62), không phải mọi thay đổi trong workspace hiện tại. HEAD lúc lập bộ plan: `96d825974b265d130789445d62ec000cdb2dad4d` — merge `origin/main` vào nhánh sửa audit. Working tree còn nhiều thay đổi có sẵn, gồm PDR-081/trang chủ công khai. Có trạng thái conflict ở lần kiểm tra đầu; lần kiểm tra sau không còn đường dẫn unmerged. Đây không phải bằng chứng nghiệm thu nội dung merge.
- Chỉ thực hiện đối chiếu tài liệu và lập kế hoạch; không audit lại toàn bộ source, không tái hiện bug hay chạy lại suite. Đường dẫn code/test trong các phần sau là điểm bắt đầu **theo QA/phase**, phải xác minh lại khi nhận task.
- QA ghi 16 phát hiện: 6 P1, 8 P2, 2 P3; QA-09/12/16 là race chưa tái hiện runtime. QA-08 là mâu thuẫn cần quyết định, không được tự đổi validator hay dữ liệu lịch sử.
- Kết quả 627 backend/706 frontend test và build xanh thuộc lần QA tại `da441f6`; không dùng như kết quả kiểm tra của tác vụ lập plan này.
- Tài liệu bổ sung: [CONTENT](../../CONTENT.md), [OPEN_QUESTIONS](../../OPEN_QUESTIONS.md), [MVP](../MVP-COMPLETION-PLAN.md), [rule matrix](../PHASE-00-RULE-MATRIX.md), các file phase và PDR được dẫn theo từng task. Báo cáo QA và các plan cũ là đầu vào phân tích, không là ủy quyền sửa code/DB hoặc chốt nghiệp vụ.

### 2.1. Số liệu để lập kế hoạch

| Phase | QA tại da441f6: tick/tổng | QA: mở | Workspace khi lập plan: tick/tổng | Workspace: mở |
| --- | ---: | ---: | ---: | ---: |
| 00 | 12/18 | 6 | 15/24 | 9 |
| 01 | 5/22 | 17 | 15/42 | 27 |
| 02 | 9/25 | 16 | 9/25 | 16 |
| 03 | 12/22 | 10 | 12/22 | 10 |
| 04 | 14/23 | 9 | 14/23 | 9 |
| 05 | 10/20 | 10 | 10/20 | 10 |
| 06 | 14/21 | 7 | 14/21 | 7 |
| 07 | 21/25 | 4 | 21/25 | 4 |
| 08 | 11/20 | 9 | 11/20 | 9 |
| **Tổng** | **108/196** | **88** | **121/222** | **101** |

Đếm mọi checkbox trong chín file phase, gồm AC và checkpoint, loại file rule matrix. Đây là số đếm văn bản, chưa kiểm chứng lại dấu tick. Phase 00–01 đã có thêm tiêu chí chi tiết; không được dùng chênh lệch hai cột làm số chức năng vừa hoàn thành.

MVP của QA sau mở lại G3.4/G8.5 là **43/81, còn 38**; workspace đang ghi **46/81, còn 35** (G0 2/6, G1 3/9, G2 4/10, G3 5/10, G4 2/6, G5 1/4, G6 1/4, G7 6/6, G8 22/26). Cần A01/D12 hòa giải trạng thái checklist, đặc biệt G3.4/G8.5, thay vì cộng số hoặc ghi đè số lịch sử. Tất cả CP00–CP08 vẫn cần nghiệm thu riêng.

## 3. Quy ước chung cho cả bốn phần

1. **Chọn việc:** kiểm lại HEAD, diff và thay đổi của người khác; tái hiện finding trên baseline sẽ triển khai. Finding cũ đã hết thì bổ sung bằng chứng và bỏ phần sửa thừa, vẫn giữ regression cần thiết.
2. **Quyết định:** nội dung đã có PDR thực thi theo PDR còn hiệu lực. Với mâu thuẫn chưa được PDR giải quyết hoặc OQ còn mở, chỉ tiếp tục phần độc lập; không tự chọn mặc định mới. MTxx ở file 05 là mã phân tích, **không phải** quyết định mới hay mã OQ chính thức.
3. **Hợp đồng:** trước khi đổi API, đối chiếu controller/DTO/validator/error middleware và frontend service/type/caller/proxy. Ghi method, URL, input/output, nullability, 400/401/403/404/409/503 theo endpoint; kiểm cả request trực tiếp. Không ép mọi endpoint trả tất cả mã lỗi. Giữ `{ success, message, data, errors? }`; lỗi xuất hồ sơ cần giữ `data` khi contract đã quy định.
4. **Bằng chứng:** mỗi task lưu commit được test, môi trường, lệnh/kịch bản, dữ liệu đầu vào, kỳ vọng/thực tế, số pass/fail/skip và artifact phù hợp trong PR hoặc báo cáo QA. Không chỉ ghi “test xanh”. Test race cần barrier/đồng bộ xác định, không dựa vào sleep may rủi.
5. **Test cô lập:** DB PostgreSQL, storage và email test riêng; không tự migration/seed/restore lên DB chung/production. Không in secret. Test cần PostgreSQL không được thay bằng SQLite rồi xem là đã chứng minh khóa/transaction.
6. **UI:** dùng token và `app-*`; CRUD dữ liệu có sẵn theo chỉ xem → chỉnh sửa → lưu/hủy; cảnh báo rời khi sửa dở. Toast cho kết quả thao tác; lỗi form tại chỗ. Loading/error/empty phân biệt, giữ focus, tên truy cập và vùng bấm theo DESIGN.
7. **Đóng task:** đủ mọi AC và kiểm tra phù hợp mới tick; ghi bằng chứng cạnh checklist phase/MVP liên quan. Không tự tick CP do hoàn thành một bug. Không bỏ tick chỉ vì chưa chạy lại; mở lại khi có bằng chứng regression.

### Kiểm tra áp dụng khi triển khai

Backend từ `app/backend/`: `dotnet restore Backend.sln --locked-mode`, `dotnet test Backend.sln --no-restore`; build Release theo CI. Dùng `QLKLTN_TEST_POSTGRES` chỉ tới DB test cô lập và kiểm số skip thực tế.

Frontend từ `app/frontend/`: `npm ci` cho clean install; `npm run typecheck`, `npm run lint`, `npm test`, `npm run format:check`, `npm run build` khi phù hợp. Sửa UI phải chạy các kiểm tra màu, font, lưới và vùng bấm ở cuối [DESIGN](../../DESIGN.md), rồi kiểm browser. Lỗi môi trường phải ghi riêng, không giảm test hay đổi AC để có kết quả xanh.

## 4. Thứ tự triển khai

- A01 → A02/A03; A04 chuẩn bị hạ tầng test có thể làm song song với việc chốt tài liệu.
- Ưu tiên sửa các P1 đã có quy tắc: A09/A10 (QA-11/12), B04/B05 (QA-09/10), C01/C02 (QA-01/02). Không cần chờ mọi OQ toàn sản phẩm đóng để làm phần đã chốt.
- A05–A08 và A11/A12 hoàn thiện nền Phase 01–02; B01–B12 nối các luồng Phase 03–04.
- C03–C10 hoàn thiện Phase 05–07; C03 phụ thuộc quyết định về thang mẫu. D01/D03/D05 có thể làm song song sau khi contract liên quan ổn định.
- D06–D12 đóng kiểm chứng tích hợp và release gate. Nghiệm thu CP theo đúng phụ thuộc; chuẩn bị test cho checkpoint sau không đồng nghĩa checkpoint trước đã đạt.

## 5. Công việc chi tiết

### A01 — Hòa giải baseline và trạng thái kế hoạch

**Loại/ưu tiên/owner:** chuẩn bị, cao, Tech lead + QA. **Ánh xạ:** P00-S04, G0, G8.3; QA §1/5. **Phụ thuộc:** không.

**Đầu việc:** lập diff từ `da441f6` đến HEAD nhận triển khai và working tree; tách thay đổi đã merge, local chưa bàn giao và chứng cứ chỉ có trong checkout QA. Đối chiếu từng mục mở của chín phase, 16 QA và các R cũ; ghi trạng thái “còn lỗi/đã sửa/chưa xác minh/chờ quyết định”.

**Acceptance criteria:**

- [ ] Có baseline commit và phạm vi diff cụ thể; không mất hay ghi đè thay đổi của thành viên khác.
- [ ] Giải thích được 108/196 so với 121/222 và 43/81 so với 46/81; G3.4/G8.5 được đối chiếu với QA-09/03 bằng bằng chứng, không chỉ dựa checkbox.
- [ ] Mỗi finding có một task nhận xử lý; nội dung PDR-081 sau QA được tách khỏi regression của PDR-080.

**Kiểm chứng/bàn giao:** bảng truy vết commit–finding–task, diff checklist và chủ sở hữu phần local. File liên quan: chín phase, MVP, README plan, báo cáo QA; không sửa source trong task này.

### A02 — Chốt quyết định thật sự chặn nghiệm thu

**Loại/ưu tiên/owner:** nghiệp vụ, cao, PO + Tech lead. **Ánh xạ:** P00-S01–S04, CP00, G0.1. **Phụ thuộc:** A01.

**Đầu việc:** dùng file 05 mở phiên quyết định theo nhóm: mẫu thang 10/legacy, quyền CT/nhận xét/điểm SV; sao chép/mặc định/giới hạn nhóm/mốc 8; email giữ chỗ; nhắc hạn/feed/seen/export. Chốt riêng từng nhánh OQ-020/025/033/034/035/039–042, không đóng cả OQ nếu chỉ trả lời một ý.

**Acceptance criteria:**

- [ ] Mỗi điểm chặn có câu hỏi cụ thể, người quyết định, kết luận bằng văn bản hoặc trạng thái còn chờ, và task bị chặn tương ứng.
- [ ] Quyết định ảnh hưởng dữ liệu cũ có phương án bảo toàn, không tự chuẩn hóa lại điểm/phiếu đã lưu.
- [ ] Phần chưa chốt vẫn mở; OQ-007/kiểm tải 100 người được giữ sau MVP theo PDR-046.

**Kiểm chứng/bàn giao:** biên bản quyết định liên kết PDR/OQ và ví dụ kỳ vọng. Các task độc lập tiếp tục trong lúc chờ PO.

### A03 — Đồng bộ quy tắc, hợp đồng và ma trận kiểm thử

**Loại/ưu tiên/owner:** tài liệu + contract, cao, BA + FE/BE lead. **Ánh xạ:** P00-S01–S04, G0.1/G0.2. **Phụ thuộc:** A01; A02 cho từng nội dung còn mở.

**Đầu việc:** bổ sung ma trận hiện có đến PDR-080 và PDR-081 nếu đưa vào baseline; mỗi chuyển trạng thái có tiền điều kiện, quyền, mốc, lịch sử, retry/race và lỗi dự kiến. Cập nhật SCOPE, REPORT_SPEC, DESIGN, WORKFLOWS, README theo các PDR đã xác nhận; lập checklist SQL/migration và quy ước thời gian/paging/filter từ contract hiện hành.

**Acceptance criteria:**

- [ ] Có ca cho hệ số 0/số lẻ, mốc trống, vai trò PB/HĐ độc lập, giữ chỗ đồng thời, khóa sau phiếu, xác nhận toàn đề tài và xuất có/không điểm.
- [ ] PDR bị thay thế được ghi rõ phạm vi; không còn dùng bốn cặp lệch, nhóm tối đa cố định 2, chín mốc bắt buộc hay route cũ làm nguồn hiện hành.
- [ ] Mỗi AC còn mở có test hoặc kịch bản cần chạy, và bước A/B/C/D nhận trách nhiệm; ngưỡng tạm có nhãn và OQ.

**Kiểm chứng/bàn giao:** review chéo BA–dev–QA, bảng API hai phía và rule matrix. Không coi lập ca giấy là đã chạy ca thực tế.

### A04 — Chuẩn bị stack và fixture kiểm thử cô lập

**Loại/ưu tiên/owner:** hạ tầng test, cao, QA + DevOps. **Ánh xạ:** G0.2, QA-T01/T02/T03. **Phụ thuộc:** A01.

**Đầu việc:** chuẩn bị PostgreSQL tương thích, MinIO/storage test, SMTP capture, frontend/backend và tài khoản đủ role; fixture có đợt Nháp/Đang diễn ra/Kết thúc, GV chỉ HD/PB/HĐ, nhóm 1/2/3 SV. Chốt cách kiểm soát thời gian và đồng bộ concurrency; ghi rõ dữ liệu được phép xóa.

**Acceptance criteria:**

- [ ] Có hướng dẫn dựng/dọn môi trường lặp lại được; xác định DB test bằng cấu hình đã kiểm tra, không dựa tên biến một cách mù quáng.
- [ ] UI gọi backend thật qua proxy; lưu/đọc được dữ liệu, file và email test; không dùng account/profile thật.
- [ ] Chạy thử được một test PostgreSQL có ghi DB và một upload/download; log không lộ credential.

**Kiểm chứng/bàn giao:** cấu hình mẫu không secret, danh sách fixture và smoke artifacts; D08 tích hợp nền này vào CI.

### A05 — Khép kín đăng nhập, kích hoạt và thu hồi phiên

**Loại/ưu tiên/owner:** kiểm chứng + sửa gap, cao, BE + FE. **Ánh xạ:** P01-S01, G1.1; audit 29/11 R11/R32, cần xác minh lại. **Phụ thuộc:** A04.

**Đầu việc:** đối chiếu `/api/auth/*`, form login/activation và cookie; kiểm OTP/resend/lockout, SV so với GV/Giáo vụ theo PDR-055, phiên thu hồi sau khi JWT đã được xác thực; xác minh throttling đăng nhập thực tế tại app/ingress trước khi sửa.

**Acceptance criteria:**

- [ ] Ba vai trò đăng nhập qua UI/API thật; SV chờ kích hoạt bị chặn nghiệp vụ, OTP hết hạn/sai lần 5/resend sớm xử lý đúng PDR-003.
- [ ] Phiên bị thu hồi trả 401 theo contract ở các thao tác liên quan, UI xử lý phiên hết hiệu lực; không đổi mật khẩu/phát OTP sau khi phiên không còn hợp lệ.
- [ ] Có bằng chứng cơ chế chống thử đăng nhập hàng loạt kể cả email không tồn tại; nếu chưa có ngưỡng được duyệt thì ghi quyết định cần chốt trước khi đóng tiêu chí, không tự đặt ngưỡng.

**Kiểm chứng/bàn giao:** HTTP + browser + test thời điểm thu hồi có điều khiển. Phạm vi: Auth controller/requests, frontend auth/login, middleware và cấu hình ingress liên quan.

### A06 — Nghiệm thu Excel/CSV và quản trị người dùng

**Loại/ưu tiên/owner:** hoàn thiện, cao, BE + FE + QA. **Ánh xạ:** P01-S01/S02, G1.1/G1.2; PDR-004/052/055. **Phụ thuộc:** A05; A02 cho MT15 về reset/xóa tham chiếu.

**Đầu việc:** chạy Excel → CSV → preview → commit qua UI/API/DB; tạo/sửa/vô hiệu hóa/kích hoạt/xóa/reset và audit. Kiểm cạnh tranh import/import và import/create trùng email/mã trên PostgreSQL.

**Acceptance criteria:**

- [ ] Preview không ghi DB; 2 MB/2000 dòng, dữ liệu thiếu/sai/trùng được báo theo dòng; commit chỉ ghi tập dòng hợp lệ nguyên tử, xung đột trả lỗi theo contract và cho preview lại.
- [ ] GV/Giáo vụ có mật khẩu khi tạo và dùng theo PDR-055; SV dùng MSSV và luồng OTP, từ chối password do Giáo vụ cung cấp; không trả password trong báo cáo nhập/audit.
- [ ] Thao tác quản trị đúng quyền, không tự xóa/vô hiệu hóa mình; tài khoản có tham chiếu không bị xóa sai; audit có actor/đối tượng/trước-sau, phiên cũ bị thu hồi khi cần.

**Kiểm chứng/bàn giao:** test HTTP PostgreSQL hai giao dịch trùng, browser import `.xlsx`, kiểm audit sau reload. Phạm vi: users/import controllers, user management/repository, users UI/services/types/tests.

### A07 — Khôi phục mật khẩu và bảo vệ log/email

**Loại/ưu tiên/owner:** kiểm chứng + sửa gap, cao, BE + QA. **Ánh xạ:** P01-S02, G1.2; PDR-037/044/045/052; audit R28/R37/R40/T01. **Phụ thuộc:** A04/A05.

**Đầu việc:** nối kết quả test repository đã có với HTTP, thư thực tế và browser; kiểm SMTP lỗi, restart và redaction; không mở rộng thành hệ thống gửi mail mới khi chưa chứng minh cần thiết.

**Acceptance criteria:**

- [ ] Email đúng định dạng có/không có tài khoản, bị giới hạn hoặc không đủ điều kiện nhận cùng response trung tính; chỉ tài khoản hoạt động/đã kích hoạt được gửi và dùng link.
- [ ] Link 30 phút, một lần; hết hạn trong lúc chờ lock bị từ chối; reset làm phiên cũ mất hiệu lực. Biên 60 giây, lần 5/6/email, 20/21/nguồn và đồng thời không gửi vượt giới hạn.
- [ ] SMTP lỗi/exception lồng nhau không lộ OTP/token/password/connection string; hành vi retry/delivery và giới hạn khi restart được chứng minh hoặc ghi blocker có quyết định, không báo gửi thành công khi chưa có bằng chứng.

**Kiểm chứng/bàn giao:** HTTP đồng thời với email capture và capturing logger, browser nhận link trong hộp thư test. Giữ regression R28/T01 đã có, không coi chúng còn lỗi chỉ vì audit cũ.

### A08 — Hồ sơ và avatar trên storage thật

**Loại/ưu tiên/owner:** hoàn thiện, P2/rủi ro dữ liệu, BE + FE. **Ánh xạ:** P01-S03, G1.3; audit R21. **Phụ thuộc:** A04/A05.

**Đầu việc:** nghiệm thu hồ sơ/đổi mật khẩu/avatar, quyền xem và edit mode; tái hiện upload/upload, upload/delete, DB fail sau upload và storage fail.

**Acceptance criteria:**

- [ ] Cả ba role chỉ sửa trường được phép; Giáo vụ sửa tên người khác có lịch sử; reload giữ dữ liệu, liên kết đề tài/phiếu vẫn đúng người.
- [ ] JPG/PNG/WebP dưới/đúng 2 MB được nhận, vượt một byte/sai nội dung bị chặn và giữ ảnh cũ; frontend không nhận storage secret/key để tự đọc.
- [ ] Sau race hoặc lỗi ghi, ảnh đang được DB tham chiếu tải được; object mới không được dùng được xử lý theo cơ chế dọn đã kiểm chứng; loading/error/empty, bàn phím và chỉ xem–sửa–lưu/hủy hoạt động.

**Kiểm chứng/bàn giao:** PostgreSQL + storage test thật, test đồng bộ hóa điểm lỗi, browser đủ role. Gắn bằng chứng vào CP01 sau A05–A08, không tick CP chỉ từ unit test.

### A09 — Sửa miền giá trị hệ số điểm (QA-11)

**Trạng thái 2026-12-12:** đã code và test backend + form (validator `RoundRequests.cs`, `GradingConfigSection.tsx`, `RoundGradingAndConfigTests`, `RoundEvaluationTab.test.tsx`). Còn kiểm tiêu chí 3 (phép tính/xuất khi một hệ số bằng 0) và regression HTTP.

**Loại/ưu tiên/owner:** bug P1, BE + FE. **Ánh xạ:** P02-S02, G2.3, G7.2; PDR-065, audit R41. **Phụ thuộc:** A04; A02 chỉ cho giới hạn lớn còn mơ hồ.

**Đầu việc:** đồng bộ validator, form, types và test kỳ vọng đang cho hệ số thập phân; kiểm giới hạn biểu diễn/lưu trữ của dữ liệu, không tự giữ trần 10 như quy tắc nghiệp vụ.

**Acceptance criteria:**

- [x] `(hCT,hTK,hHD,hPB)=(0,1,2,2)` được lưu khi Nháp; `(1.5,1.5,2.5,2.5)`, số âm và `(0,0,0,0)` bị từ chối ở API và UI.
- [x] Không có giới hạn nghiệp vụ mới ngoài PDR/biên đã được xác nhận; đầu vào quá miền lưu trữ trả validation, không overflow/500. (Trần 999 theo `numeric(5,2)`; bỏ trần 10 cũ.)
- [ ] Đủ bốn phiếu mới tính tổng dù một hệ số bằng 0; xem trước UI, kết quả backend và xuất dùng cùng cấu hình đợt.

**Kiểm chứng/bàn giao:** regression validator/HTTP, form và phép tính; `RoundGradingAndConfigTests` không còn xác nhận sai yêu cầu. C07/C08 kiểm tiếp tác động kết quả.

### A10 — Khóa cấu hình nguyên tử với mở đợt (QA-12)

**Loại/ưu tiên/owner:** bug P1, race chưa tái hiện, BE. **Ánh xạ:** P02-S01/S02, G2.3; PDR-065/069, audit R48. **Phụ thuộc:** A04/A09.

**Đầu việc:** tái hiện open vs lưu điểm/maxGroupSize/mặc định chương trình; bảo đảm các thao tác dùng cơ chế đồng bộ thống nhất và recheck trạng thái tại lúc ghi. Lựa chọn khóa/kiểm phiên bản theo kiến trúc hiện có, không mặc định phải thêm schema.

**Acceptance criteria:**

- [ ] Kiểm cả hai thứ tự tranh chấp: cấu hình hợp lệ hoàn tất trước mở được giữ; request lưu tiếp sau khi đợt mở không thay được cấu hình đã khóa.
- [ ] Request bị từ chối không để thay đổi một phần ở đợt, mặc định chương trình, audit hay thông báo; các request không cạnh tranh vẫn đúng contract.
- [ ] Test chạy trên PostgreSQL có barrier tái hiện cửa sổ đọc Nháp rồi mở đợt; kiểm trực tiếp DB, không chỉ response.

**Kiểm chứng/bàn giao:** regression concurrency cho grading và maxGroupSize. Phạm vi bắt đầu theo QA: `RoundHandlers`, `RoundRepository`, contract round và tests liên quan.

### A11 — Hoàn thiện vòng đời, mốc và mặc định đợt

**Loại/ưu tiên/owner:** hoàn thiện + tái kiểm rủi ro cũ, cao, BE + FE. **Ánh xạ:** P02-S01/S02, G2.1/G2.3; audit R19/R30/R42/R43/R44. **Phụ thuộc:** A09/A10; A02 cho MT04/05/06.

**Đầu việc:** tách triển khai thành ba lát cắt nhỏ: vòng đời/sao chép/xóa; mốc/Gantt/gợi ý/hạn trễ; mặc định điểm và nhóm. Kiểm trạng thái gán mẫu khi xóa đợt Nháp; ca mốc trống được B09/C06 kiểm tại endpoint phụ thuộc.

**Bằng chứng A11 12/12/2026 (`ffe5b99c` + working tree):** đã sửa R30 tại riêng `RoundRepository.DeleteAsync` và R19 tại `RoundConfigTab`; test đỏ→xanh xóa gán/đóng lịch sử xác thực, bảo toàn mẫu/đợt khác, gợi ý giữ độ dài khi qua năm/năm nhuận/mốc một ngày và đọc lại Gantt qua service test. Nhóm backend RoundWorkflow/EvaluationTemplateWorkflow/RoundMilestoneRule **59/59**, suite rounds frontend **213/213**; typecheck, lint, format:check đạt. Giữ ba AC bên dưới mở vì chưa đủ browser API thật/PostgreSQL xóa đợt/cạnh tranh và MT04: không tự diễn giải mốc 8/9 hoặc đổi độ dài mặc định tạm của OQ-033(a).

**Acceptance criteria:**

- [ ] Nháp chỉ đúng quyền thấy; mở với ba mốc đầu hợp lệ, thiếu người chỉ cảnh báo; kết thúc bị chặn nếu còn đề tài ngoài ba trạng thái cuối theo PDR-031/048. Sao chép/xóa không mang dữ liệu nghiệp vụ hoặc để liên kết mẫu đang hoạt động mồ côi.
- [ ] Gợi ý dời mốc giữ độ dài/thứ tự đã chốt, xử lý riêng mốc 8; nhận gợi ý và tự sửa đều hợp lệ sau reload. Hạn trễ riêng phải sau hạn thường; đổi mốc/hạn trễ tạo thông báo đúng một lần khi có thay đổi thực.
- [ ] Lưu mặc định điểm không ghi đè mặc định nhóm và ngược lại; đợt đã có không đổi theo mặc định mới; sao chép và giới hạn nhóm theo kết luận MT04/06, chưa chốt thì giữ phần đó mở.

**Kiểm chứng/bàn giao:** test workflow/HTTP/UI, reload Gantt, PostgreSQL xóa/sao chép và cạnh tranh liên quan. Ghi bằng chứng từng lát cắt, không đánh dấu cả task nếu chỉ xong mốc.

### A12 — Người tham gia, vai trò GV và quyền theo đợt

**Loại/ưu tiên/owner:** hoàn thiện + kiểm chứng, cao, BE + FE. **Ánh xạ:** P02-S03, G2.2/G2.3; PDR-029/030/070, audit R38. **Phụ thuộc:** A06/A11.

**Đầu việc:** kiểm thêm/gỡ SV/GV, import phân vai `.xlsx`, mặc định HD, bảo toàn vai trò không có trong file, audit và dashboard ba role. Các lỗi chọn PB/HĐ do C01/C02 sửa.

**Acceptance criteria:**

- [ ] Hai request mở/thêm đồng thời không làm SV thuộc hai đợt đang diễn ra; người chưa có dữ liệu được gỡ có lịch sử, đã có dữ liệu bị chặn, chỉ có thông báo không tự khóa gỡ theo PDR-030.
- [ ] Mỗi GV có ít nhất một vai trò, thêm mặc định HD; import không tạo user mới, preview không ghi, mã sai/trùng/không phải GV hoặc bỏ vai trò đang có tham chiếu báo lỗi theo dòng; audit đủ cờ trước/sau và actor/đối tượng.
- [ ] SV/GV chỉ thấy đúng đợt được phép và không thao tác xuyên đợt qua API trực tiếp; dashboard lấy số thật, reload không đổi trạng thái hay mất quyền.

**Kiểm chứng/bàn giao:** PostgreSQL concurrency, HTTP sai role/xuyên đợt, browser import và dashboard. Chỉ đề xuất đóng CP02 sau A09–A12 và bằng chứng CP01/đầu vào nghiệp vụ tương ứng.

## 6. Checkpoint bàn giao phần 1

- [ ] A01–A04 có đầu ra truy vết và môi trường; quyết định mở đã gắn task, không bị che bằng mặc định.
- [ ] A05–A08 đủ AC để xét CP01; A09–A12 đủ AC để xét CP02; CP00 xét riêng cả phê duyệt nghiệp vụ và bằng chứng các luồng phụ thuộc.
- [ ] Checklist Phase 00–02, MVP G0/G1/G2 và file ảnh hưởng gián tiếp được cập nhật theo bằng chứng; giữ nguyên số liệu lịch sử có ngày.

**Ngoài phạm vi phần này:** tự triển khai sản phẩm trong tác vụ lập tài liệu, tự merge/commit/push, thao tác DB dùng chung, bổ sung role mới hoặc tự quyết chính sách đang mở.

**LUƯ Ý:** Quy tắc cập nhật tiến độ (Task Tracking Rule):

Ngay sau khi hoàn thành một task hoặc sub-task bất kỳ, bạn bắt buộc phải tự động mở file danh sách task tương ứng và đánh dấu hoàn thành vào các checkbox liên quan (đổi - [ ] thành - [x]).

Chỉ đánh dấu hoàn thành khi công việc đã được thực hiện xong và kiểm tra không có lỗi.

Không cần đợi tôi nhắc lại; việc cập nhật trạng thái phải đi kèm trực tiếp trong cùng lượt xử lý để tôi luôn theo dõi chính xác tiến độ tổng thể.
