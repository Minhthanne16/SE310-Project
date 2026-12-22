# Kế hoạch hoàn tất MVP QLKLTN

**Trạng thái:** Đang triển khai; chưa đạt nghiệm thu MVP

**Quyết định MVP 2026-12-15 về lịch và mốc:** [PDR-085](../decisions/PDR-085-lich-nhap-cong-bo-phan-cong-va-gia-han-dang-ky.md) chốt câu 11, 16–19. Theo dõi gia hạn đăng ký do lỡ công bố và kiểm tra mốc ở G2/G3; quyền xem phân công, lịch Nháp, điều kiện công bố và xóa Nháp ở G5/G6. Chưa cập nhật bằng chứng nghiệm thu.

**Quyết định MVP 2026-12-15:** [PDR-084](../decisions/PDR-084-chot-gioi-han-nhom-va-cong-bo-luot-bao-ve.md) giữ thông báo tối đa 4.000 ký tự và trang `/` công khai có nút Đăng nhập, chốt trần nhóm 2 sinh viên và yêu cầu chỉ công bố từng lượt bảo vệ khi có báo cáo cuối kỳ hợp lệ. Hạn nộp dùng để phát cảnh báo quá hạn. G2/G3 và G4/G6/G8 theo dõi triển khai tương ứng. Các bằng chứng và số đếm theo ngày bên dưới là lịch sử.

**Kiểm chứng PR #69 sau gộp main `31268f4`, 13/12/2026:** Backend build Release đạt; **742/742 test pass, 0 skip** trên PostgreSQL cô lập sau khi sửa test repository theo interface mới. Frontend CI trước bản sửa đã pass; diff hiện tại chỉ sửa test C#. Phase 00–08: **135/222, còn 87**; backlog G0–G8: **50/81, còn 31** (G0 2/6, G1 3/9, G2 5/10, G3 4/10, G4 2/6, G5 4/4, G6 3/4, G7 6/6, G8 21/26); cộng bốn ô phê duyệt là **50/85**. Không tick thêm trong lượt sửa CI; nghiệm thu MVP và CP02 vẫn mở.

**Ảnh chụp trước khi merge main 13/12/2026:** HEAD `ffe5b99` + working tree chưa commit; backend **686/686 pass, 0 skip** trên PostgreSQL cô lập, frontend **727/727 pass** với `--maxWorkers=4`, typecheck/lint/format/build 30 route pass. HTTP acceptance PostgreSQL + MinIO + Mailpit `tests/acceptance/profile-reset.mjs` **6/6 nhóm pass**. A12 đã sửa import trùng mã/email và audit vai trò có target/cờ trước-sau (`RoundLecturerRoleTests` 7/7 pass); test frontend đọc `.xlsx` thực rồi preview/import cùng dữ liệu; ca gửi lại đề xuất vào nhóm cũ từng lỗi trùng `PK_Users` đã sửa và full suite pass. Quyết định mới 13/12: HD/PB/HĐ trong đợt đều xem tab Sinh viên và trạng thái nhóm; handler/UI và test targeted đã cập nhật theo PDR-079. Đếm trực tiếp checkbox hiện hành G0–G8: **41/82, còn 41** (G0 2/6, G1 3/9, G2 4/10, G3 4/10, G4 2/6, G5 1/4, G6 1/4, G7 6/6, G8 18/27); cộng bốn ô phê duyệt là 41/86. Số 44/81 trong ảnh chụp 12/12 bên dưới đếm sai G8, không dùng làm số hiện hành. Chưa tick thêm backlog/checkpoint vì các mục liên quan còn nghiệm thu UI Excel/API thật, dashboard ba vai trò, copy/xóa/mở/kết thúc đợt và quyết định OQ-033(a)/MT06. Các đoạn ngày 12/12 bên dưới giữ làm lịch sử.

**Đối chiếu hiện hành 12/12/2026 (`ffe5b99` + working tree đang sửa):** backlog G0–G8 **44/81, còn 37** (G0 2/6, G1 3/9, G2 4/10, G3 4/10, G4 2/6, G5 1/4, G6 1/4, G7 6/6, G8 21/26); cộng bốn phê duyệt mục 9 là **44/85, còn 41**. Mở lại hai ô G3.4/QA-09 và G8.5/QA-03 theo bằng chứng đọc code dưới đây; không tick mới hoặc đổi checkpoint. Phase00–08 vẫn **121/222, còn 101**. Đối chiếu chính xác +26 ô so QA 108/196 và +1 tick đặc tả G0.1 so MVP QA 43/81 ở [MINH-IMPLEMENTATION](MINH-IMPLEMENTATION-2026-12-10.md). Các số theo ngày phía dưới là lịch sử, không ghi đè.

Phiên chính xác nhận suite PostgreSQL cô lập ban đầu **641/641 pass, 0 skip**; các agent đang bổ sung test, lượt cuối/browser còn chờ phiên chính trên stack đang dựng. Lượt tài liệu này không tự chạy suite/browser, không khẳng định các AC chỉ còn thiếu browser. PDR-082 chốt copy grading/maxGroupSize, hệ số, throttle và tài khoản trắng; còn mốc/giới hạn nhóm/quyền theo đợt như bản đồ OQ trong MINH-IMPLEMENTATION. G0/G2 vẫn mở theo các tiêu chí riêng.

**Evidence bổ sung 12/12:** phiên chính đã chạy browser ba role login/reload/me200 và Giáo vụ tạo Nháp→auto9 từ 14/12/2026→lưu→reload giữ ngày, tab Tiến độ không rỗng. Diff A11 của McClintock đã có cleanup assignment/history khi xóa Nháp và giữ độ dài start/end khi nhận gợi ý; các ghi nhận R30/R19 bên dưới là trước fix, hiện **chờ regression/lượt chạy cuối**. Không đóng AC gộp/CP hoặc các quyết định đang chờ, gồm cả câu hỏi A02/A06 audit Created có chặn xóa tài khoản trắng hay không (đang hỏi, chưa có quyết định).

**Cập nhật:** 2026-11-17 (rà soát tài liệu Phase 00/G0.1); đối chiếu codebase và test gần nhất ngày 2026-11-16.

**Mục đích:** Biến nền kỹ thuật và các màn hình hiện có thành MVP quản lý khóa luận tốt nghiệp có thể vận hành trọn một đợt trên dữ liệu thật.

## 1. Căn cứ và ranh giới

Nguồn nghiệp vụ ưu tiên theo thứ tự là `docs/requirements/`, `docs/product/`, các PDR trong `docs/decisions/`, rồi `docs/architecture/`. `docs/DESIGN/` chỉ quyết định cách thể hiện khi không mâu thuẫn với các nguồn trên. Các file phase hiện có trong thư mục này là đặc tả chi tiết cho từng luồng; kế hoạch này tổ chức chúng thành backlog thực thi, cổng chất lượng và thứ tự phụ thuộc.

Tài liệu được người dùng đính kèm về **phục hồi chức năng khớp vai** không thuộc sản phẩm QLKLTN. Nó không được dùng để thay đổi vai trò, dữ liệu, thuật toán hoặc phạm vi MVP; chỉ tham khảo cách trình bày một kế hoạch end-to-end.

Không mở rộng MVP sang SLA, RPO/RTO, thời hạn lưu trữ tổng quát hoặc kiểm thử tải. Đây là OQ-007 đang tạm hoãn; bài kiểm thử 100 người dùng đồng thời theo PDR-046 thực hiện sau khi luồng chức năng hoàn chỉnh.

## 2. Đích nghiệm thu MVP

MVP hoàn tất khi một **đợt khóa luận** có thể đi từ chuẩn bị đến công bố kết quả mà không cần bảng tính hoặc kho dữ liệu giả là nguồn chính:

1. Giáo vụ quản lý tài khoản, mở đợt có mốc và người tham gia.
2. Giảng viên tạo/công bố đề tài; Sinh viên lập nhóm, ghi danh hoặc đề xuất đề tài.
3. Nhóm nộp đề cương, báo cáo và bản cuối theo phiên bản; Giảng viên xử lý đúng quyền.
4. Giáo vụ cấu hình mẫu, phân công phản biện, lập hội đồng và công bố lịch.
5. Bốn thành phần điểm của từng Sinh viên được nhập, kiểm tra, xác nhận và công bố đúng điều kiện.
6. Ba vai trò (Sinh viên, Giảng viên, Giáo vụ) chỉ thấy/thao tác dữ liệu thuộc quyền; lịch sử và thông báo giải thích được thay đổi quan trọng.

Ngoài tiêu chí nghiệp vụ, mọi lát cắt MVP phải có migration được review, kiểm soát quyền ở backend, UI dùng API thật, kiểm thử hành vi và hướng dẫn vận hành local/test. Không coi một màn hình, stub 501, seed frontend hoặc API đơn lẻ là hoàn thành.

## 3. Điểm xuất phát cần xử lý

| Nhóm | Có thể dùng làm nền | Chưa đạt MVP / cần hoàn tất |
| --- | --- | --- |
| Xác thực và nhập người dùng | Đăng nhập JWT-cookie, đổi mật khẩu lần đầu, import CSV preview/import và seed local đã có. | Quản trị vòng đời tài khoản, quên/đặt lại mật khẩu có giới hạn, audit; kiểm chứng toàn bộ UI với API thật. |
| Hồ sơ cá nhân | Đọc/sửa hồ sơ, đổi mật khẩu, audit, avatar MinIO và chuông dùng API thật ([PDR-051](../decisions/PDR-051-ho-so-anh-dai-dien-va-chuong-thong-bao.md)). | Áp dụng migration `AddProfileContactAndNotifications` có kiểm soát ở từng môi trường; lịch sử nhiều lần đăng nhập chưa có. |
| Đợt, đề tài, đăng ký, tài liệu, hội đồng, điểm, kết quả | Có nhiều màn frontend/demo và một phần mẫu phiếu đánh giá. | Chưa có mô hình dữ liệu/API nghiệp vụ end-to-end; không được nối trực tiếp UI demo vào nghiệm thu. |
| Hạ tầng dùng chung | PostgreSQL local/Neon hướng dẫn, email và Docker Compose đã có. | Cấu hình storage, migration có kiểm soát, môi trường test cô lập, secret, sao lưu/khôi phục theo phạm vi được chốt. |

`Products` là mô-đun mẫu/legacy; đã gỡ ngày 2026-12-07 theo PDR-080 (migration `RemoveProducts`), không thuộc tiêu chí MVP QLKLTN.

## 4. Thứ tự phụ thuộc

```text
Nền tài khoản + hồ sơ + storage
            ↓
Đợt + chín mốc + người tham gia
            ↓
Đề tài + nhóm + ghi danh/đề xuất
            ↓
Đề cương + bài nộp + bản cuối
            ├────────→ Mẫu phiếu + phân công phản biện
            │                         ↓
            └────────→ Hội đồng + lịch bảo vệ
                                      ↓
                           Chấm điểm + xác nhận + công bố
                                      ↓
                         Thông báo + báo cáo + E2E release gate
```

Không làm song song các migration hoặc thay đổi cùng hợp đồng API. Có thể song song UI với backend **chỉ sau khi** endpoint, request/response, mã lỗi và quyền đã được chốt bằng test/API contract.

## 5. Backlog thực thi theo lát cắt

Mỗi task dưới đây có kích thước S hoặc M. Khi thực hiện phải tách commit/PR đủ nhỏ để review, viết test trước với logic hay bug, rồi cập nhật tài liệu nếu quy tắc nghiệp vụ đổi.

### G0 — Khóa phạm vi và chuẩn bị môi trường

**Phụ thuộc:** Không.  
**Tài liệu chi tiết:** `phase-00-chot-nghiep-vu.md`.

#### G0.1 — Lập ma trận quy tắc, trạng thái và quyền

- [x] Hoàn thiện ma trận entity–trạng thái–chuyển trạng thái–vai trò theo các PDR hiện hành đến PDR-071. *(Review 02/12: T41–T47 bổ sung PDR-065–071, T24–T28/T38 đã sửa, ghi rõ ngoại lệ OQ-033/034; chỉ xác nhận hoàn thành đặc tả giấy.)*
- [ ] Rà các chỗ DESIGN mâu thuẫn PDR và ghi rõ PDR là nguồn thực thi; không biến ghi chú giao diện thành quy tắc mới. *(Review 02/12: sửa DESIGN/01, DESIGN/03 và WORKFLOWS về PDR-055/066; còn các OQ, REPORT_SPEC và đối chiếu canvas.)*
- [ ] Gắn mỗi quy tắc hiện hành với test biên và lỗi dự kiến. *(Đã có T01–T49; còn kiểm tra đầy đủ lỗi hợp đồng và test thực thi R48–R50.)*

**Bằng chứng hoàn thành đầu việc G0.1 (2026-11-17):** [Ma trận Phase 00 và ca giấy T01–T40](PHASE-00-RULE-MATRIX.md), [kết quả Phase 00](phase-00-chot-nghiep-vu.md), [OPEN_QUESTIONS](../OPEN_QUESTIONS.md) và [REVIEW](REVIEW.md). Đây là kết quả rà soát tài liệu, chưa phải bằng chứng test API/DB.

**Nghiệm thu:** Không còn quy tắc chưa xác định trong luồng đợt → công bố; OQ-007 được ghi rõ là ngoài cổng MVP.  
**Kiểm chứng:** Review chéo ma trận với `OPEN_QUESTIONS.md`, `REVIEW.md` và PDR liên quan.
**Tình trạng nghiệm thu G0.1 (cập nhật 2026-11-18):** OQ-028/029/030 đã chốt theo PDR-064; OQ-031 đã chốt theo PDR-011, ca T40 có kết quả kỳ vọng. Cần bổ sung triển khai/test đóng đăng ký, chuyển trạng thái ngoại lệ và audit trong G2/G3/G4/G7. Chưa đạt do OQ-020/025 còn mở và checkpoint CP00 chưa được phê duyệt.

**Review 2026-12-02:** cập nhật ma trận T01–T49, tick tiêu chí hoàn thiện đặc tả giấy của G0.1; còn đối chiếu đầy đủ DESIGN/REPORT_SPEC, test thực thi và quyết định nghiệp vụ đang mở. CP00 vẫn chưa đạt.

#### G0.2 — Chuẩn hóa quy trình kỹ thuật và môi trường test

- [x] Xác định database local/test tách biệt Neon/shared; ghi cách tạo, migrate và reset test an toàn.
- [ ] Chốt contract `ApiResponse`, lỗi 400/401/403/404/409, paging/filter và quy ước thời gian trước khi thêm endpoint.
- [ ] Thêm checklist review migration: SQL, index/ràng buộc, rollback hợp lý và seed chỉ local/test.
  - Kiểm chứng 30/11/2026 (R01): đã sửa dấu kết thúc câu SQL trong `AddThesisFinalization`; build Release và chạy script idempotent hai lần trên PostgreSQL 17 test đều exit 0 (`ON_ERROR_STOP=1`, 26 migration). Còn phải thử nâng cấp DB có dữ liệu và rollback trước khi tick.
  - Kiểm chứng 01/12/2026: `neondb` branch `main` đã nâng cấp 4→26 migration sau khi thử thành công trên branch Neon `audit-migration-2026-12-01`; branch `pre-migration-2026-12-01` giữ trạng thái trước nâng cấp. `main` có 26 migration, 0 pending. Bảng `Products`/`Users` trống; chưa thử chuyển đổi dữ liệu cũ và rollback, nên mục vẫn mở.

**Nghiệm thu:** Không có thao tác test nào yêu cầu migrate/seed database chung; mọi module mới có điểm kiểm thử backend và frontend rõ ràng.

### G1 — Tài khoản, hồ sơ và nền dùng chung

**Phụ thuộc:** G0.  
**Tài liệu chi tiết:** `phase-01-tai-khoan-va-nen-dung-chung.md`.

#### G1.1 — Hoàn tất và kiểm chứng auth/CSV hiện hữu

- [ ] Kiểm thử ba role, cookie HttpOnly, security stamp, OTP, resend, lockout và import CSV transaction/line errors.
  *(Review PR #69 ngày 13/12: login giữ suất thử theo email/IP nguyên tử, test `LoginThrottleTests` 15/15 và backend 685 pass/59 PostgreSQL skip; Compose ingress đã qua `config --quiet`/`nginx -t`. Chưa kiểm HTTP/Compose với IP thật và UI ba vai trò, nên giữ mở.)*
- [ ] Đối chiếu service/type/frontend với endpoint thực tế; xóa nhãn hoặc luồng nào chỉ giả lập.

**Nghiệm thu:** Tài khoản ở từng trạng thái chỉ có đúng quyền đã nêu trong PDR-002/003/004; nhập lại/tranh chấp email không tạo dữ liệu trùng.

#### G1.2 — Quản trị tài khoản và khôi phục truy cập

- [ ] Hoàn chỉnh API/UI danh sách, tạo, sửa, vô hiệu hóa/kích hoạt, xóa khi không có tham chiếu và reset bởi Giáo vụ.
- [ ] Thực hiện quên mật khẩu trung tính, token một lần 30 phút, rate-limit PDR-044 và điều kiện nhận thư PDR-045. *(Audit 29/11: R28 và T01. Kiểm chứng 30/11: R28 đã sửa; T01 có hai test PostgreSQL, 10 yêu cầu đồng thời chỉ một yêu cầu vượt qua ngưỡng 5/giờ/email hoặc 20/giờ/nguồn; toàn bộ 495 test backend đạt. Nghiệm thu UI/API thật và email delivery vẫn mở.)*
- [ ] Audit các thao tác quản trị; token/mật khẩu không được xuất hiện trong log, response hay file xuất. *(Audit 29/11: R40; thiếu kiểm chứng redaction và audit trước/sau của tài khoản. R38 thuộc audit vai trò giảng viên theo đợt ở G2.)*

**Nghiệm thu:** Tài khoản có tham chiếu không bị xóa vật lý; phiên cũ bị thu hồi sau reset/đổi mật khẩu; giới hạn 60 giây, 5/giờ/email và 20/giờ/nguồn có test biên. *(2026-11-07: hợp đồng PDR-004/PDR-052.)*

#### G1.3 — Hoàn tất hồ sơ và avatar trên MinIO

- [x] Review lát `Profiles` đang dở dang, viết migration cho trường hồ sơ đã chọn; không chỉnh migration đã áp dụng.
- [x] Cung cấp `GET/PUT /api/profile`, đổi mật khẩu thường và endpoint/avatar flow theo contract đã chốt; self-service họ tên theo PDR-036 và audit khi Giáo vụ sửa tên người khác.
- [ ] Tích hợp MinIO qua backend: validate magic bytes, JPG/PNG/WebP tối đa 2 MB, object key không đoán được, authorization khi đọc, dọn object mồ côi theo transaction/error strategy. *(Audit 29/11: ProfileRequests có race upload avatar và dọn object mồ côi. )*
- [x] Thay profile demo và stub 501 bằng API thật; hiển thị loading/error/empty có thể dùng bàn phím.

**Nghiệm thu:** Dữ liệu tồn tại sau refresh; user thường không thể xem/sửa hồ sơ người khác qua API; ảnh giả ảnh/quá 2 MB không thay ảnh cũ; đổi mật khẩu thu hồi phiên cũ.

**Checkpoint G1:** Chạy test backend/frontend liên quan trên DB test; luồng login → hồ sơ → logout thực tế thành công cho ba role.

**Review 02/12 (HEAD `9476c1c`):** G1 giữ 3/9 vì các mục tổng hợp chưa đáp ứng toàn bộ. Phase 01 có 15/42 checklist sau khi tách các test độc lập và bổ sung R11/R21/R32/R37/R40, tranh chấp import PostgreSQL, HTTP rate-limit, email/storage thật và OQ-025(j). R28/T01 ở repository đã kiểm chứng ngày 30/11; CP01 0/3.

### G2 — Đợt khóa luận, chín mốc và người tham gia

**Phụ thuộc:** G1.  
**Tài liệu chi tiết:** `phase-02-dot-khoa-luan.md`.

#### G2.1 — Vòng đời đợt và chín mốc

**A11 12/12/2026 (`ffe5b99c` + working tree):** đã sửa R30 và R19, xem bằng chứng tại Phase 02 (59/59 test backend liên quan trên SQLite, 213/213 test rounds frontend). R30 giữ lịch sử/mẫu; gợi ý ngày giữ độ dài qua lưu/đọc lại service test và Gantt. Chưa nghiệm thu browser API thật/PostgreSQL xóa đợt và cạnh tranh; MT04/mốc 8–9 chưa chốt, không đổi quy tắc hay tick G2.1/G2.3/checkpoint.

**A11 ngày 12/12:** R30 còn tại thời điểm đọc `DeleteRoundHandler`/`RoundRepository.DeleteAsync` và mapping assignment `RoundId` string không FK. McClintock đang sửa cleanup gán mẫu và Gantt; chờ diff/test xóa Nháp đã gán mẫu, không để assignment hoạt động mồ côi. `RoundMapping.NewRound` lấy grading/maxGroupSize nguồn theo PDR-082, nhưng test copy hiện hữu chưa assert nguồn khác defaults đủ trường. Giữ công việc tổng mở, các tick hẹp giữ bằng chứng lịch sử.

- [ ] Tạo entity/migration/API/UI cho Nháp, Đang diễn ra, Đã kết thúc, sao chép và xóa đúng điều kiện. *(Audit 29/11: R30: xóa đợt Nháp có thể để lại liên kết gán mẫu đang hoạt động.)*
- [x] Lưu chín mốc, validation thứ tự ngày/giờ, hạn nộp trễ riêng PDR-041 và Gantt dữ liệu thật.
- [x] Mở đợt khi ba mốc đầu hợp lệ, mốc 4–9 có thể trống; thiếu người chỉ cảnh báo; kết thúc bị chặn nếu còn đề tài chưa ở trạng thái cuối hợp lệ (PDR-031/033/048/067). *(RoundMilestoneRuleTests, RoundWorkflowTests và TopicWorkflowTests; chức năng phụ thuộc mốc trống xem G2.3.)*

*(Đối chiếu code 2026-11-16: `RoundHandlers`, `RoundsController`, `RoundRepository`, `RoundRules`, `CreateRoundDialog`, `RoundLifecycleDialog`, `RoundGantt` và `RoundHomePage`; `RoundWorkflowTests` cùng test UI xác nhận sao chép, chín mốc, cảnh báo thiếu người và các điều kiện chuyển trạng thái. Khi chạy frontend cần bật `NEXT_PUBLIC_ROUNDS_API=true` để lấy dữ liệu thật. Mục G2.2 vẫn chưa hoàn tất vì thao tác đồng thời có thể vượt bước kiểm tra trùng SV, chưa ghi đủ history khi gỡ người và cấu hình mặc định còn dùng demo.)*

**Nghiệm thu:** Sao chép chỉ mang khung cấu hình theo PDR-034; các ca sai mốc, mốc giáp ranh và deadline trễ đều có test.

#### G2.2 — Tham gia đợt và dashboard theo quyền

**A12 ngày 12/12:** có transaction/khóa/recheck Open/Add/Remove và nguồn test PostgreSQL `RegistrationConcurrencyTests`; giữ hai tick hẹp dưới đây. Còn browser/dashboard ba role và HTTP xuyên đợt/sau gỡ do phiên chính kiểm. Không đóng A12: preview phân vai chưa phát hiện duplicate cùng user (mã/email); audit role đơn thiếu cờ trước/sau, batch thiếu target/cờ trước/sau (R38). `RoundStudentBoard` HD-only là giả định G2/MT13 cần PO duyệt role×tab cho PB/HĐ-only.

- [x] Thêm/gỡ SV/GV với constraints/transaction chống một SV thuộc hai đợt đang diễn ra.
- [x] Chặn gỡ người đã có dữ liệu nghiệp vụ nhưng cho gỡ người chưa có dữ liệu, đồng thời ghi history.
- [ ] Thay dashboard/round demo bằng query theo role/đợt thật.

**Nghiệm thu:** Quyền xuyên đợt bị từ chối tại backend; thao tác đồng thời không phá PDR-029/030.

#### G2.3 — Cấu hình đợt theo PDR-065/067/069/070 (thay đổi 2026-11-23)

**A11/A12 ngày 12/12:** gợi ý Gantt hiện chỉ patch startDate, chưa dịch cả khoảng giữ độ dài (R19; McClintock đang sửa). Thông báo đổi mốc/hạn trễ **đã có** code và nguồn `NoticeWorkflowTests`, không còn gọi R49 là chưa triển khai; chưa nghiệm thu lại đúng một lần/reload. R42 có hai đường lưu defaults độc lập và `GroupSizeDefaultIsSavedOnlyWhenAskedAndGradingDefaultKeepsIt`. A09/A10 do agent khác bổ sung test, chờ lượt cuối. Trần size 10 vẫn MT06/R44; độ dài mốc OQ-033(a), ngoại lệ 8/9 MT05, quyền defaults/vai trò sau mở OQ-033(e/f) chưa được PDR-082 giải quyết. C01/C02 sở hữu chọn PB/HĐ đúng role. Các ô gộp dưới đây vẫn mở.

- [ ] Tự điền chín mốc từ ngày bắt đầu theo độ dài mặc định (tạm, OQ-033), cảnh báo và gợi ý ngày khi sửa mốc gây xung đột; mốc sau giữ thứ tự, riêng mốc 8 song song mốc 6–7 theo PDR-067; mở đợt với ba mốc đầu, mốc 4–9 cấu hình sau; chức năng phụ thuộc mốc trống bị chặn, thay đổi mốc có thông báo. *(Audit R08/R19/R49/R50; mâu thuẫn mục 1–2 PDR-067 cần diễn đạt rõ.)*
- [ ] Cấu hình điểm theo đợt: bốn hệ số, ngưỡng lệch, bảng xếp loại; khóa khi mở đợt; hỏi lưu mặc định theo chương trình (PDR-065; backend xong 2026-11-23). *(Audit R18/R41/R42/R48: bảng xếp loại cố định, hệ số sai miền giá trị, lưu mặc định chưa độc lập và race với mở đợt. 2026-12-01: phần bảng xếp loại cố định đã xử lý, cận cấu hình được (migration `AddRoundGradeBounds` chưa áp database); các điểm còn lại chưa kiểm lại. 2026-12-12: R41/QA-11 đã sửa, hệ số số nguyên 0–100 theo PDR-082 (sau khi gộp main 2026-12-14), tổng > 0, test backend + form.)*
- [ ] Số Sinh viên tối đa mỗi nhóm theo đợt (mặc định 2, tối thiểu 1), áp cho ghi danh, đề xuất và phiếu chấm (PDR-069; backend xong 2026-11-23). *(Audit R16/R42/R44/R48: UI và phiếu chấm chưa theo nhóm động, mặc định chưa độc lập, giới hạn 10 cần xác nhận và race với mở đợt.)*
- [x] Ba vai trò Hướng dẫn/Phản biện/Hội đồng cho từng Giảng viên trong đợt, chọn phản biện/hội đồng theo vai trò, nhập vai trò hàng loạt bằng `.xlsx` có bước xem trước, và khóa GVHD khỏi phản biện/hội đồng của đề tài mình (PDR-070). *(10/12/2026, nhánh `phuc`: bằng chứng ở [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md).)*

**Nghiệm thu:** Sửa cấu hình điểm/số Sinh viên tối đa sau khi mở đợt bị từ chối; mở đợt chỉ có ba mốc đầu được; nhập xlsx có dòng lỗi chỉ bỏ dòng lỗi và không tạo tài khoản.

**Checkpoint G2:** Giáo vụ tạo–cấu hình–mở một đợt; SV/GV thấy chính xác phần được giao sau reload.

### G3 — Đề tài, nhóm, ghi danh và đề xuất

**Phụ thuộc:** G2.  
**Tài liệu chi tiết:** `phase-03-de-tai-va-dang-ky.md`.

#### G3.1 — Đề tài do Giảng viên quản lý và Giáo vụ công bố

- [x] Xây entity/API/UI cho tạo/sửa/xóa/công bố đề tài và lịch sử.
- [ ] Áp dụng quyền GVHD/Giáo vụ, trạng thái trước/sau công bố và cảnh báo tải đề tài không chặn lưu. *(Audit 29/11: Thiếu guard deadline/công bố theo PDR-048/053. )*

**Nghiệm thu:** Đề tài đã có nhóm không thể bị xóa/sửa trái quy tắc; SV chỉ xem sau công bố. *(2026-11-07: [PDR-053](../decisions/PDR-053-de-tai-giang-vien-va-cong-bo-danh-sach.md).)*

#### G3.2 — Nhóm và ghi danh đề tài công bố

- [ ] Bảo đảm nhóm từ 1 đến MaxGroupSize của đợt, đúng đợt, đúng đại diện và một SV/một nhóm/đợt (PDR-054/069). *(Backend kiểm tra MaxGroupSize và có test nhóm 1–2; thiếu chứng cứ xuyên suốt nhóm >2/UI và race với cấu hình, R16/R48.)*
- [ ] Dùng ràng buộc DB + transaction cho tranh chấp hai nhóm nhận một đề tài và idempotency. *(backend, PDR-054)* *(Audit 29/11: Lượt PostgreSQL trước có test ConcurrentResubmissionAfterCancellationKeepsOneGroupAndOneActiveProposal thất bại; lượt mới 492/492 đạt, cần xác minh tính ổn định và deadline sau lock. )*
- [x] Thực hiện hủy theo PDR-047, giữ nhóm/đại diện/lịch sử để ghi danh lại.

*(Rà soát 2026-11-15: `CancelRegistrationHandler` đã chặn hủy sau khi nộp đề cương, có test tại `OutlineWorkflowTests`; tuy nhiên `RegistrationMapping.BuildAsync` chưa tính điều kiện này vào `canCancel`, nên UI vẫn có thể hiện nút hủy không hợp lệ. Giữ mục này chưa hoàn tất đến khi đồng bộ trạng thái nút với quyền thực tế.)*

**Nghiệm thu:** Một trong hai yêu cầu đồng thời thắng; hủy ở mốc không hợp lệ bị chặn và thao tác lặp không làm sai trạng thái.

#### G3.3 — Đề xuất đề tài và quyết định GVHD

- [ ] Tạo/sửa/hủy đề xuất chờ, duyệt/từ chối có lịch sử và từ chối cần lý do. *(Cập nhật 14/12: backend đã kiểm lại hạn sau khi chờ khóa. Còn kiểm xuyên suốt luồng SV/GV trên trình duyệt.)*
- [x] Áp dụng PDR-012: chỉ hủy khi chờ GV, đề xuất lại dùng nguyên nhóm và không tạo nhóm thứ hai.

*(Đối chiếu 2026-11-15: `TopicProposalRequests`, API đề xuất, màn `/sv/don-dang-ky` và `/gv/de-xuat`; `TopicWorkflowTests`, `RegistrationConcurrencyTests` và test giao diện. PostgreSQL concurrency test cần chạy lại trên DB test khi nghiệm thu E2E.)*

**Checkpoint G3:** Nhóm 1 SV và 2 SV hoàn thành đầy đủ ghi danh hoặc đề xuất trên UI/API thật, gồm ca cạnh tranh.

#### G3.4 — Giữ chỗ Sinh viên khi Giảng viên gửi đề tài (PDR-068)

**Đối chiếu 14/12:** lời mời xác nhận cũ của đề tài không còn nhóm không chặn ghi danh và không sống lại khi đề tài được ghi danh lần nữa. Chuyển Expired kiểm lại hạn trong transaction. G3.4 vẫn mở do OQ-033(c) và nghiệm thu trình duyệt.
> **Cập nhật 2026-12-12 (phần 2/4, PR #67):** QA-09/10/13/14 đã có regression (kể cả đua tranh trên PostgreSQL). G3.4 chưa đóng toàn bộ: email xác nhận chờ OQ-033(c).

**Mở lại 12/12 theo QA-09 (B04):** planner `Backend.Application/Topics/TopicReservations.cs` kiểm sức chứa trước transaction; `TopicRepository.SaveReservationChangesAsync` chỉ BeginTransaction rồi cancel/add/save, không khóa đề tài/đọc lại sức chứa lúc ghi. Vì vậy ô đầu không đủ bất biến concurrent maxGroupSize, dù UI nhập/lookup đã có. Đây là xác nhận gap bằng code, **chưa tái hiện runtime race** trong lượt này. Cần B04 bổ sung kiểm nguyên tử và PostgreSQL barrier test max=2, hai request thêm các SV khác nhau, assert tổng Pending+membership không vượt max. Giữ nội dung triển khai cũ bên dưới làm bằng chứng phần đã có, không là kết luận AC hoàn tất.

- [ ] GV nhập mã Sinh viên khi gửi đề tài, hiện họ tên, kiểm tra thuộc đợt/chưa có nhóm/không vượt số tối đa. Đã triển khai P9 (2026-12-07, nhánh `phuc`), thay ô nhập mã bằng ô tìm theo PDR-079: `reservedStudentIds` ở `POST/PUT /api/topics`, kiểm vai trò HD, mốc gửi đề tài, SV của đợt, trùng, số tối đa (tính cả SV đã vào nhóm và đang giữ chỗ), SV đã có nhóm (409); đang giữ chỗ ở đề tài khác chỉ cảnh báo (PDR-079). Bằng chứng: `TopicReservationTests.LecturerInvitesStudentsWithChecksAndSeatCounts`, `StudentPicker.test.tsx`.
- [ ] Sinh viên xác nhận qua email (liên kết dùng một lần) hoặc trong ứng dụng trong thời gian đăng ký; từ chối hoặc hết hạn thì chỗ mở lại, GV nhận thông báo; người đã xác nhận giữ chỗ. Phần trong ứng dụng đã triển khai P9b (2026-12-07): `GET /api/topics/reservations/mine`, `POST .../{id}/confirm|decline` (chỉ SV được mời, ngoài hạn 409, gọi lặp an toàn); xác nhận theo G1 mặc định (người đầu tạo nhóm làm đại diện, người sau vào nhóm đó), từ chối/hết hạn trả chỗ và báo GV; chỗ trống mở cho SV chưa có nhóm vào nhóm sẵn có; thẻ lời mời ở `/sv/don-dang-ky`. Bằng chứng: `TopicReservationTests` (6 ca), `TopicApiTests.ReservationsOverHttp`, `ReservationInvites.test.tsx`. Còn mở: email kèm liên kết dùng một lần (chờ OQ-033(c)); test đồng thời `[PostgresFact]` chưa viết/chạy vì không có PostgreSQL local (xác nhận đã khóa dòng đề tài `FOR UPDATE` và dựa chỉ mục duy nhất `GroupMembers`).
- [x] Đóng đăng ký (PDR-064) chuyển lời mời chưa xác nhận sang hết hạn, có lịch sử và không trùng khi chạy lại. Đã triển khai P9c (2026-12-07): hết hạn tính lười (qua ngày kết thúc mốc đăng ký) trong mọi truy vấn/xác nhận, `ReservationExpiryJob` 5 phút/lần ghi Expired có điều kiện `Status = Pending`, lịch sử tác nhân hệ thống, báo GV; chạy lại không nhân đôi. Job "đóng đăng ký" chung của PDR-064 vẫn chưa có (đóng đăng ký tính lười). Bằng chứng: `TopicReservationTests.ReservedSeatsBlockOtherGroupsUntilTheyExpire`, `ConfirmBeforePublicationOrOnTheLastDayBehaves`.

**Nghiệm thu:** Hai thao tác đồng thời trên cùng chỗ chỉ một bên thành công; chỉ một trong hai Sinh viên xác nhận thì chỗ còn lại mở cho người khác.

### G4 — Đề cương, phiên bản tài liệu và bản cuối

**Phụ thuộc:** G3.  
**Tài liệu chi tiết:** `phase-04-de-cuong-va-tai-lieu.md`.

#### G4.1 — Đề cương, yêu cầu sửa và duyệt

- [x] Version hóa đề cương, yêu cầu chỉnh sửa của GVHD, nộp lại một bản cho các yêu cầu mở và duyệt (không đổi trạng thái đề tài theo PDR-049; xem [PDR-057](../decisions/PDR-057-de-cuong-va-yeu-cau-chinh-sua.md)).
- [ ] Gắn mọi quyết định với người, thời điểm và bản nộp; áp dụng deadline/late-submission từ đợt. Đã có người/thời điểm/bản nộp và LateDeadline (OutlineRequests.cs:76,162–163); còn kiểm tra biên và mốc chưa cấu hình theo PDR-067.

**Nghiệm thu:** Còn yêu cầu mở không thể duyệt; phiên bản cũ luôn tra cứu được; GVHD khác không xử lý được.

#### G4.2 — Upload báo cáo giữa kỳ/cuối kỳ

- [ ] Dùng storage qua backend, chỉ chấp nhận PDF thực sự tối đa 20 MB, kiểm tra quyền xem/tải và giữ tất cả version theo PDR-039–042.
- [ ] Bảo đảm lỗi storage/database không để record hoặc object mồ côi.

**Nghiệm thu:** File giả PDF/sai quyền/quá dung lượng bị chặn; các mốc đúng hạn, trong hạn trễ và quá hạn cho kết quả đúng. *(2026-11-12: đã triển khai theo [PDR-058](../decisions/PDR-058-nop-bao-cao-giua-ky-cuoi-ky.md), kiểm thử tự động với storage giả; còn thiếu chạy thật trên MinIO và các phần phụ thuộc P04-S01/P05 nên chưa tick.)*

#### G4.3 — Chốt bản khóa luận cuối và ngoại lệ

- [ ] Chốt thủ công/tự động idempotent; hỗ trợ hạn bổ sung một lần theo PDR-011. *(Audit 29/11: Chốt bản cuối có race với upload và yêu cầu sửa. )*
- [x] Giáo vụ mới được kết thúc `Không đủ điều kiện công bố` có lý do nếu vẫn không có bản; trạng thái này không tự thành điểm không đạt.

*(Đối chiếu 2026-11-15: [PDR-059](../decisions/PDR-059-chot-ban-khoa-luan-cuoi.md), `ThesisFinalizationRequests`, `ThesisFinalizationJob`, migration `AddThesisFinalization`, API `/api/topics/{id}/thesis/*`, `SubmissionPanel` và test handler/UI. Đã hoàn thiện đường code và test tự động; **chưa nghiệm thu** job trên PostgreSQL + MinIO thật, migration trên DB test và build frontend production.)*

**Checkpoint G4:** Một nhóm có lịch sử nộp nhiều bản và nhóm không nộp được xử lý đúng, dữ liệu/tệp vẫn truy vết được sau restart.

### G5 — Mẫu đánh giá và phân công phản biện

**Phụ thuộc:** G2, G4.  
**Tài liệu chi tiết:** `phase-05-phieu-va-phan-bien.md`.

#### G5.1 — Mẫu điểm có phiên bản

- [x] Hoàn chỉnh mẫu HD, PB và mẫu hội đồng dùng chung; tiêu chí lá tổng tối đa 10 theo PDR-035. *(10/12/2026, nhánh `phuc`: [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md), C03.)*
- [x] Thực thi draft/version/lock/close/delete theo PDR-024–028; snapshot mẫu cho phiếu sau này. *(10/12/2026, nhánh `phuc`: bằng chứng ở [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md).)*

**Nghiệm thu:** Mẫu từng gán không bị xóa; thay đổi không làm đổi phiếu cũ; mẫu hội đồng dùng chung version nhưng hai phiếu độc lập.

#### G5.2 — Phân công phản biện

- [x] Phân công sau duyệt đề cương; chặn GVHD tự phản biện; triển khai batch có báo cáo từng dòng (P05-S02, PDR-062; test workflow, API và PostgreSQL). *(Audit 29/11: ReviewerRules dùng IsSupervisor thay cho IsReviewer theo PDR-070. )* *(10/12/2026, nhánh `phuc`: bằng chứng ở [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md).)*
- [x] Cho đổi trước phiếu với history, khóa đổi sau phiếu đầu tiên; chỉ mở nhập điểm PB sau báo cáo cuối kỳ. *(Đổi trước phiếu có history/thông báo và khóa theo `ReviewerFirstScoredAt` đã có test; P07-S01 (2026-12-01, PDR-072) đặt dấu khóa bằng UPDATE có điều kiện `ReviewerId = @me` cùng transaction với phiếu đầu tiên và chặn lưu phiếu khi chưa có báo cáo cuối kỳ; có test đồng thời PostgreSQL.)* *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): `ScoreSheetWorkflowTests.FirstReviewerSheetLocksChangingTheReviewer`, `ReviewerWaitsForTheFinalReportButNotForMidtermOrFinalisedThesis`, `ReviewerAssignmentWorkflowTests.ChangeBeforeFirstScoreWritesHistoryAndNotifiesOldAndNewReviewerOnly`.)*

**Checkpoint G5:** Danh sách phản biện cho GV lấy từ API thật, permissions và điều kiện PDR-021–023 có test.

### G6 — Hội đồng và lịch bảo vệ

**Phụ thuộc:** G5.  
**Tài liệu chi tiết:** `phase-06-hoi-dong-va-lich-bao-ve.md`.

#### G6.1 — Hội đồng và bất biến thành viên

- [ ] Quản lý Chủ tịch/Thư ký, thành viên, đề tài và lịch sử; ngăn trùng vai trò, GVHD chấm đề tài mình và hơn một lượt có hiệu lực. *(Audit 29/11: CouncilRules dùng IsSupervisor thay cho IsCommittee theo PDR-070. )*
- [x] Khóa thay Chủ tịch/Thư ký từ phiếu đầu tiên theo PDR-020. *(Khóa dựa trên `DefenseCouncils.FirstScoredAt`; P07-S01 (PDR-072) đặt dấu này cùng transaction với phiếu hội đồng đầu tiên.)* *(10/12/2026, nhánh `phuc`: bằng chứng ở [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md).)*

#### G6.2 — Lập lịch, công bố, sửa/hủy/đính chính

- [x] Nhập start/end/room, chặn trùng phòng và trùng lịch Giảng viên bằng transaction/ràng buộc thích hợp. *(Khóa advisory + kiểm tra lại, chỉ mục lượt có hiệu lực, `expectedVersion`; `CouncilConcurrencyTests` đạt trên PostgreSQL 17 thật qua `app/scripts/test-ghi-danh.ps1` ngày 2026-11-17.)*
- [x] Thực hiện công bố idempotent; sửa/hủy trước điểm có lý do/history/notification; sau điểm chỉ đính chính theo PDR-018/019. *(Audit 29/11: còn kiểm chứng thao tác sau phiếu thật P07.)* *(10/12/2026, nhánh `phuc`: bằng chứng ở [kế hoạch phần 3](phan-3-mau-phieu-phan-bien-hoi-dong-ket-qua.md).)*

*(2026-11-17: [PDR-063](../decisions/PDR-063-hoi-dong-va-lich-bao-ve.md); `CouncilsController`, `Backend.Application/Councils`, `CouncilRepository`, migration `AddDefenseCouncils`; màn `/giao-vu/hoi-dong`, `/gv/hoi-dong`, aside Không gian đề tài; `CouncilWorkflowTests`, `CouncilRulesTests`, `CouncilApiTests` và test frontend. Migration `AddDefenseCouncils` đã áp lên PostgreSQL tạm của test đồng thời; toàn bộ 413 test backend đạt với `QLKLTN_TEST_POSTGRES` (không bỏ qua test nào). Chưa chạy E2E qua giao diện.)*

**Nghiệm thu:** Case chồng lấn, sát giờ, đồng thời, sau điểm đều xác định; lịch cũ/hủy vẫn tra cứu được và không xóa vật lý.

**Checkpoint G6:** Giáo vụ công bố lịch; đúng SV/GV thấy thông tin qua API và UI, các user khác bị chặn.

### G7 — Chấm điểm, xác nhận và công bố

**Phụ thuộc:** G4, G5, G6.  
**Tài liệu chi tiết:** `phase-07-cham-diem-va-ket-qua.md`.

#### G7.1 — Bốn phiếu điểm và luồng Chủ tịch/Thư ký

- [x] Nhập HD, PB, CTHĐ, TKHĐ theo từng SV và quyền bối cảnh; ghi snapshot mẫu, người nhập/chấm, lịch sử sửa và audit. *(P07-S01, PDR-072.)*
- [x] Thư ký nhập/sửa điểm CTHĐ và TKHĐ; Chủ tịch không có bước xác nhận hay trả lại nhưng được sửa phiếu hội đồng khi điểm lệch (PDR-050, PDR-066). *(P07-S01, PDR-072; điều kiện "khi lệch" chờ xác nhận ở OQ-034.)*

#### G7.2 — Công thức, cảnh báo và trạng thái đề tài

- [x] Tính điểm khóa luận theo hệ số của đợt (mặc định 1 : 1 : 2 : 2), làm tròn số học hai chữ số, xếp loại theo bảng của đợt (PDR-065, PDR-008). *(2026-12-01: `ScoreRules.Final`, `ThesisGrade.Classify`; test 7,125 → 7,13 và hệ số khác mặc định.)* *(Đồng bộ merge 02/12 trên nhánh `phuc`: xếp loại theo cận của đợt (PDR-065), `ScoreWorkflowTests.ResultGradeFollowsTheGradeBoundsOfTheRound`.)* *(2026-12-17: quy tắc làm tròn đổi sang một chữ số, điểm thành phần lẻ 0,5 theo [PDR-087](../decisions/PDR-087-lam-tron-mot-chu-so-va-diem-le-nua.md); kiểm chứng `dotnet test` 855 qua với PostgreSQL tạm, Vitest 770 qua.)*
- [x] Khi đủ bốn điểm, so từng điểm với điểm khóa luận có hệ số; lệch từ ngưỡng của đợt trở lên thì cảnh báo trước khi lưu, chặn lưu nếu điểm đang nhập bị lệch, lưu-gắn cờ-thông báo nếu điểm của người khác bị lệch; chặn Giáo vụ xác nhận đề tài khi còn lệch (PDR-066, PDR-049). *(2026-12-01: biên 2,00/1,99, chặn/gắn cờ/thông báo, chặn xác nhận có test backend và frontend.)*

#### G7.3 — Xác nhận/công bố đơn lẻ và theo lô

- [x] Xác nhận/công bố theo từng đề tài hoặc lô đề tài, báo lý do từng đề tài bỏ qua; hủy xác nhận trước công bố cần lý do/history và khóa sau công bố (PDR-049). *(2026-12-01, P07-S03: `/api/topics/results/*`; lô hỗn hợp, lặp/đồng thời ghi một lần có test.)*
- [x] Không công bố khi thiếu điều kiện bản cuối; chỉ SV liên quan xem điểm sau công bố. *(2026-12-01: không có bản/chưa chốt mà chưa hết hạn/Không đủ điều kiện công bố bị bỏ qua kèm lý do; SV chỉ nhận dòng của mình sau công bố.)* *(Đồng bộ merge 02/12 trên nhánh `phuc`: đã bịt lỗi lộ điểm qua lịch sử đề tài, mục loại `Điểm` không trả cho Sinh viên — `ScoreWorkflowTests.StudentsNeverSeeScoreHistoryOfTheirOwnProposal`.)*

**Nghiệm thu:** Đề tài 2 SV có điểm riêng từng người nhưng dùng trạng thái xác nhận/công bố chung của đề tài; các mốc 1,99/2,00 và giá trị làm tròn giữa có test ở API/UI/export.

**Checkpoint G7:** Hai kịch bản 1 SV, 2 SV hoàn thành chấm → xác nhận → công bố không dùng dữ liệu demo.

### G8 — Thông báo, báo cáo và release gate

**Phụ thuộc:** G1–G7.  
**Tài liệu chi tiết:** `phase-08-thong-bao-bao-cao-va-hoan-thien.md`.

#### G8.1 — Thông báo và audit nghiệp vụ

- [x] Event thông báo cho đăng ký, duyệt, thay đổi mốc, phân công, lịch, điểm và công bố; trạng thái đọc riêng từng người nhận (R49). *(2026-12-01, P08-S01: thêm đổi mốc và xét đề xuất; `NoticeWorkflowTests`, `NotificationApiTests`, `TopicWorkflowTests` (backend 527/527 trên PostgreSQL 17 ngày 2026-12-01); frontend `SendNoticePage.test.tsx`, `roundApiService.test.ts`, `WorkspacePage.test.tsx`.)*
- [x] Áp dụng PDR-038: người gửi chỉ ẩn khỏi danh sách của mình, không xóa nội dung hay trạng thái người nhận. *(2026-12-01: `NoticeWorkflowTests.HidingASentNoticeOnlyAffectsTheSendersList`.)*

#### G8.2 — Thống kê và xuất dữ liệu

- [x] Báo cáo trạng thái đề tài, sáu chặng, tải GV và phân bố điểm từ DB thật. *(2026-12-02, P08-S02 / [PDR-078](../decisions/PDR-078-bang-diem-va-phan-bo-diem.md).)*
- [x] Xuất theo quyền/filter/đợt và chống CSV/Excel formula injection cho giá trị bắt đầu `=`, `+`, `-`, `@`. *(2026-12-02: `TopicApiTests`, `StatisticsExportTests`, `ScoreWorkflowTests.GradebookAndDistributionCoverOnlyConfirmedOrPublishedTopics`, `statisticsData.test.ts`.)*

#### G8.3 — E2E, vận hành và dọn demo

- [ ] Chạy kịch bản E2E đầy đủ cho nhóm 1/2 SV cùng các ngoại lệ PDR chính.
- [ ] Chạy test/backend/frontend build tương ứng, review migration SQL và verify cấu hình DB, email, MinIO, secret, CORS/cookie.
- [ ] Loại kho demo/stub khỏi tất cả màn nghiệp vụ được gắn mốc MVP; Products legacy đã gỡ theo PDR-080 (2026-12-07).

#### G8.4 — Trang chủ Giáo vụ và Giảng viên (PDR-071)

Trang chủ Giáo vụ (thẻ đợt mở trang nào, các khối) đổi theo G8.5; mục đầu dưới đây làm theo G8.5.

- [x] Trang chủ Giáo vụ: khối "Cần xử lý" gom bất thường mọi đợt (danh sách tạm, OQ-033), thẻ đợt có trạng thái và số liệu nhanh, mở đúng chỗ đã lọc đợt. Đã triển khai đủ ở P3 (2026-12-06, nhánh `phuc`): `GET /api/statistics/overview` trả dòng cho mọi đợt đang diễn ra, thẻ đợt có số thật (`TopicsScored`, `TopicsWithDeviation`), dòng mở `/giao-vu/dot/{id}` đúng tab đã lọc; bằng chứng `OverviewAlertsTests`, `OverviewStatisticsTests`, `TopicApiTests.StatisticsAndAllExportsRequireAcademicAffairsOverHttp` (401/403), `RoundHomePage.test.tsx`.
- [ ] Trang chủ Giảng viên: đợt đang tham gia, việc cần làm có hạn, thay đổi mới nhất, lịch hội đồng, thông báo từ Giáo vụ; gộp một danh sách có nhãn vai trò. *(12/12/2026, nhánh `feat/phan-4-hoan-thien`: đã làm bằng `GET /api/lecturer/home` và `LecturerHomeSections`, test backend/frontend đạt; giữ chưa tick vì mới thử trên trình duyệt phần đợt và việc thiếu đề tài, và "sắp hết hạn", "thay đổi mới nhất" mới là phương án tạm, OQ-033(d)/OQ-041(a).)*

#### G8.5 — Thay đổi 2026-12-06 ([PDR-079](../decisions/PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md)): trang đợt là trung tâm, luồng Giảng viên và Giáo vụ

Các checkbox dưới đây thêm sau lượt đếm 64 checkbox ở mục rà soát; số liệu lịch sử giữ nguyên, khi tính lại tiến độ thì cộng vào G8. Câu hỏi còn mở: OQ-041, OQ-042.

**Mở lại 12/12 theo QA-03 (D02a):** ô “Cần xử lý” thứ hai chưa đủ AC link đã lọc. `OverviewRequests` nhánh `ReservationExpiring` vẫn trả `?tab=sinh-vien`; `RoundParticipantsTab` chưa có filter Pending/giữ chỗ sắp hết hạn. Không coi tính được count là dẫn tới đúng đối tượng. Cần thống nhất query/filter rồi test click→đúng danh sách, không đổi ngưỡng tạm OQ-041(c) thành quyết định. Chưa chạy browser trong lượt này; parent đang nhận evidence browser. Các phần nộp trễ/lệch điểm/nhắc đã có giữ bằng chứng riêng, không bỏ tick mục khác chỉ vì chưa chạy lại.

- [x] Giáo vụ: bỏ `/giao-vu?dot=`; thẻ đợt ở Trang chủ mở thẳng `/giao-vu/dot/{id}`; "Đợt khóa luận" chỉ để tạo, sao chép, quản lý đợt. Đã triển khai 2026-12-06 (P1, nhánh `phuc`, chưa commit): `RoundHomePage` thẻ đợt Giáo vụ là link, `legacyRedirects.test.ts`, `RoundHomePage.test.tsx`; `npm test` 688/689 (lỗi còn lại là timeout `xlsx.test.ts`, chạy riêng đạt), typecheck/lint/format/build đạt, `dotnet test` 556 đạt/41 bỏ qua.
- [ ] Trang chủ Giáo vụ: khối "Cần xử lý" thêm ba loại (nộp trễ, lệch điểm, giữ chỗ sắp hết hạn), bấm dòng mở đúng tab đã lọc, thao tác một nút (nhắc Giảng viên dưới tối thiểu, nhắc Sinh viên chưa có nhóm) làm ngay trên dòng; ô "đã có điểm", "có lệch" ở thẻ đợt là số thật. Đã triển khai P3 (2026-12-06, nhánh `phuc`, chưa commit) trừ giữ chỗ: `LateSubmissions` (bản mới nhất của chặng nộp trễ, GVHD chưa nhận xét; OQ-041(c) tạm) và `ScoreDeviation` (trạng thái hiệu lực Có lệch điểm) mở `?tab=de-tai&loc=nop-tre|lech-diem`; `RoundTopicsTab` đọc `loc` (`nop-tre`, `lech-diem`, `chua-xac-nhan`) và `topic`; dòng Sinh viên chưa có nhóm / GV dưới tối thiểu có `action` và nút "Gửi nhắc SV"/"Nhắc GV" gọi endpoint PDR-077 (toast kết quả, 409 hiện lý do, khóa khi đang gửi); thẻ đợt có số thật. Bằng chứng: `OverviewAlertsTests` (2 ca), `RoundHomePage.test.tsx` (3 ca mới), `RoundTopicsTab.test.tsx` (4 ca mới). Còn mở: `ReservationExpiring` chỉ khai báo, tính ở P9c. Cập nhật P9c (2026-12-07): `ReservationExpiring` tính thật (lời mời chờ khi mốc đăng ký kết thúc trong ≤ 2 ngày, OQ-041(c) tạm), mở `?tab=sinh-vien`; test trong `TopicReservationTests.ReservedSeatsBlockOtherGroupsUntilTheyExpire`.
- [x] Trang chủ Giáo vụ: khối "Mới cập nhật" (khoảng 10 dòng, chỉ sự kiện dẫn tới việc của Giáo vụ) cùng API nguồn sự kiện và liên kết tới đúng chỗ trong trang đợt. Đã triển khai P4 (2026-12-06, nhánh `phuc`, chưa commit; OQ-041(a) dùng phương án tạm): `OverviewStatisticsDto.feed` trong `GET /api/statistics/overview` (chỉ Giáo vụ), bốn loại `LecturerSubmitted` (gom theo GV, đợt, ngày), `RegistrationCancelled`, `ProposalRejected` lấy từ `TopicHistoryEntry` 7 ngày qua (hằng `TopicHistoryActions`, giữ nguyên chuỗi đã lưu) và `ScoresComplete` (trạng thái hiệu lực Đã cho điểm, hết khi xác nhận), chỉ đợt đang diễn ra, tối đa 10 dòng mới nhất; dòng mở `?tab=de-tai&topic={id}` hoặc `?tab=sinh-vien`. Bằng chứng: `OverviewAlertsTests.FeedListsTheFourEventKindsOfTheLastSevenDaysNewestFirst`, `FeedKeepsAtMostTenRowsAndSkipsDraftRounds`, `TopicApiTests` (401/403, có `feed`), `RoundHomePage.test.tsx` (2 ca).
- [x] Trang đợt Giáo vụ: tab "Thông báo" (danh sách thông báo của đợt, soạn gửi toàn đợt, ẩn phía người gửi theo PDR-038) và API thông báo theo đợt. Đã triển khai P5 (2026-12-06, nhánh `phuc`, chưa commit): `NoticePanel` (`mode="staff"`, gửi `audience: "all"`, khóa kèm lý do ở đợt Nháp/Kết thúc) trong tab `?tab=thong-bao` của `RoundDetailPage`; danh sách "Thông báo của đợt" lọc Tất cả (mọi bài của đợt, người gửi, ngày `dd/mm/yyyy`) / Tôi đã gửi (nút Ẩn); `GET /api/notifications/posts` trả mọi bài của đợt cho Giáo vụ khi `source` khác `mine` (G5). Bằng chứng: `NoticePanel.test.tsx`, `RoundDetailPage.test.tsx`, `NoticeWorkflowTests.StaffBroadcastReachesEveryStudentAndLecturerOnlyWhileTheRoundRuns`, `NoticeWorkflowTests.StaffSeesEveryNoticeOfTheRoundButHidesOnlyTheirOwn`. Phần Giảng viên ở P7.
- [x] Trang đợt Giáo vụ: nút "Xuất hồ sơ đợt" mở popup chọn nội dung xuất bằng ô tick (đề xuất tạm: sheet Đề tài, Điểm chi tiết, Hội đồng, Giảng viên, thư mục PDF; mặc định tick tất cả; chỉ sheet thì tải `.xlsx`; chọn ít nhất một mục) và tải `.zip` gồm Excel bốn sheet (Đề tài, Điểm chi tiết, Hội đồng, Giảng viên) và thư mục bản khóa luận cuối mỗi đề tài; gộp thay `topics.csv`, `registrations.csv`, `grades.csv`; chỉ Giáo vụ; kiểm thử xuất khi đợt chưa kết thúc (phần không điểm). Phần backend đã triển khai ở P6a (2026-12-06, nhánh `phuc`, chưa commit): `GET /api/rounds/{id}/export?sections=topics,scores,councils,lecturers,files` (chỉ Giáo vụ), Excel bốn sheet tự ghi bằng `System.IO.Compression` (không thêm gói NuGet), `.zip` gồm `ho-so-dot.xlsx` và `tep/{mã}/{tên tệp}` bản khóa luận đã chốt; tên `ho-so-dot-{slug}.xlsx|.zip`; ghi `RoundAuditEntry` "DossierExported". Còn popup và nút ở trang đợt (P6b). Đã triển khai đủ ở P6b (2026-12-06): nút "Xuất hồ sơ đợt" ở đầu trang đợt mọi trạng thái, popup `ExportDossierDialog` (5 ô tick, mặc định tick hết, tên tệp và mô tả theo lựa chọn, `.xlsx`/`.zip`), tải qua `rounds/dossierExport.ts`; `?xuat=1` mở sẵn popup (liên kết từ Thống kê). Bằng chứng: `ExportDossierDialog.test.tsx` (6 ca), `RoundDetailPage.test.tsx` (2 ca).
- [x] Xuất hồ sơ đợt, chặn điểm khi chưa xác nhận hết (quyết định 2026-12-06 14:41, đóng OQ-041(h); giả định tạm OQ-042): Đủ cả backend (P6a) và frontend (P6b).
  - [x] Backend: API xuất trả **409** kèm số và danh sách đề tài chưa xác nhận khi yêu cầu có sheet Điểm chi tiết, điểm trong sheet Đề tài hoặc thư mục PDF mà đợt còn đề tài chưa Đã xác nhận/Đã hoàn tất (không tính "Không có nhóm", "Không đủ điều kiện công bố"); yêu cầu chỉ gồm Hội đồng, Giảng viên, Đề tài không điểm vẫn thành công; sheet Đề tài bỏ cột điểm khi chưa đủ. Đã triển khai P6a: `ApiResponse<ExportBlockedDto>.FailWithData` (`unconfirmedCount`, tối đa 50 đề tài), luật ở `ExportRules` (OQ-042 tạm); `RoundExportTests.UnconfirmedTopicsBlockScoresAndFilesButNotTheOtherSheets`, `TopicApiTests.RoundDossierExportOverHttp`.
  - [x] Frontend: popup khóa ô *Điểm chi tiết* và *PDF bản khóa luận cuối* (mờ, ghi lý do kèm số đề tài chưa xác nhận, liên kết sang tab Đề tài lọc sẵn); nút Xuất khóa khi không chọn mục nào; bắt 409 và hiện lại lý do. Đã triển khai P6b: ô Điểm chi tiết và PDF mờ, bỏ chọn, lý do "Còn N đề tài chưa xác nhận…" và liên kết "Xem N đề tài chưa xác nhận" tới `?tab=de-tai&loc=chua-xac-nhan` (bộ lọc dùng cùng `UNCONFIRMED_STATUSES` với `ExportRules` nên N khớp); chưa có đề tài nào xác nhận cũng khóa; nút Xuất khóa khi không chọn mục nào; 409 giữ popup, hiện lý do và khóa lại.
  - [x] Kiểm thử: đủ xác nhận (xuất đủ), còn đề tài chưa xác nhận (409 cho yêu cầu có điểm/PDF, 200 cho mục không điểm), đề tài Không có nhóm/Không đủ điều kiện không chặn, gọi API trực tiếp không qua giao diện vẫn bị chặn, chỉ Giáo vụ. Phần backend đạt ở P6a: `RoundExportTests` (đủ xác nhận xuất đủ bốn sheet + PDF bản cuối, NoGroup/Ineligible không chặn, 409 cho scores/files, 200 cho mục không điểm, tệp mất ghi danh sách, chặn công thức, tên tệp độc hại) và `TopicApiTests.RoundDossierExportOverHttp` (401, 403 Giảng viên/Sinh viên gọi trực tiếp, 404, 400, 409 `unconfirmedCount = 0`, 200 `.xlsx`). Kiểm thử popup ở P6b.
- [x] Bỏ nút "Xuất danh sách" ở tab Đề tài (PDR-048) và hai nút xuất bảng điểm CSV/Excel ở Thống kê (PDR-078), thay bằng dòng chỉ dẫn "Xuất ở trang đợt › Xuất hồ sơ đợt"; cập nhật test tương ứng (quyết định 2026-12-06, phần gộp của OQ-041(e) đã chốt). Đã triển khai P6b: bỏ "Xuất danh sách" (`ExportTopicsDialog`, `topicExport` + test) ở tab Đề tài và mọi nút CSV/Excel ở Thống kê (bảng điểm, đề tài, đăng ký), thay bằng dòng "Muốn xuất bảng điểm? Xuất ở trang đợt › Xuất hồ sơ đợt" như canvas GiaoVu-ThongKe; xóa `topics.csv`, `registrations.csv`, `grades.csv` ở `StatisticsController` và `StatisticsExport` (test CSV chuyển thành test ExcelCell/RoundExport). Bằng chứng: `StatisticsPage.test.tsx`, `RoundTopicsTab.test.tsx`, `TopicApiTests` (grades.csv trả 404).
- [x] Giáo vụ: bỏ "Giảng viên phản biện", "Hội đồng bảo vệ", "Kết quả", "Gửi thông báo" khỏi sidebar và route; phân công phản biện, hội đồng, xác nhận/công bố kết quả chỉ ở trang đợt; chuyển hướng liên kết cũ. Đã triển khai P1 + P5 (2026-12-06, nhánh `phuc`): sidebar 6 mục (`Sidebar.test.tsx`), bốn route cũ chỉ còn chuyển hướng (`legacyRedirects.test.ts`, kể cả `/giao-vu/thong-bao/gui?dot=` → `?tab=thong-bao`). Còn dọn (không ảnh hưởng tiêu chí): `ReviewerAssignmentPage`/`CouncilBoardPage` không còn route nào dùng nhưng test của chúng đang phủ `ReviewerPanel`/`CouncilPanel` ở chế độ không nhúng (`?dot=`). P10 (2026-12-07): đã gỡ `ReviewerAssignmentPage`/`CouncilBoardPage` (test chuyển sang `ReviewerPanel.test.tsx`/`CouncilPanel.test.tsx`) và chế độ `?dot=` của hai Panel.
- [x] Giảng viên: trang `/gv/dot/{id}` năm tab (Tổng quan, Đề tài của tôi, Sinh viên, Đề xuất từ SV, Thông báo); thẻ đợt ở Trang chủ Giảng viên mở trang này; API danh sách Sinh viên của đợt kèm trạng thái nhóm/giữ chỗ cho Giảng viên; API Giảng viên gửi thông báo cho mọi nhóm mình hướng dẫn trong đợt hoặc nhóm chọn (máy chủ chặn nhóm không thuộc mình). Đã triển khai P7 (2026-12-06/07, nhánh `phuc`): `LecturerRoundPage` (5 tab qua `?tab=`, Tổng quan có hạn gửi đề tài, số đề tài so với mức, vai trò; Đề tài của tôi và Đề xuất từ SV nhúng trang cũ với đợt gắn sẵn; Thông báo dùng `NoticePanel mode="lecturer"`), thẻ đợt ở Trang chủ GV mở `/gv/dot/{id}`, `/gv?dot=` chuyển hướng; `GET /api/rounds/{id}/students/status` (chỉ GV hướng dẫn, G2 mặc định; nhóm của GV khác chỉ "Đã có nhóm"); thông báo backend cho GV trỏ `/gv/dot/{id}`; bỏ `SendNoticePage`, `/gv/thong-bao/gui` chuyển về `/gv`. Bằng chứng: `RoundStudentBoardTests` (3 ca), `TopicApiTests.LecturerRoundStudentsOverHttp` (401/403/404), `LecturerRoundPage.test.tsx` (5 ca), `RoundHomePage.test.tsx`, `RoundWorkflowTests` (Href).
- [x] Giảng viên: form gửi đề tài có ô chọn Sinh viên (tìm theo mã/tên, chỉ Sinh viên của đợt, ba trạng thái chưa có nhóm / đang giữ chỗ ở đề tài khác kèm cảnh báo / đã có nhóm không chọn được, tối đa theo số Sinh viên mỗi nhóm); giữ xác nhận giữ chỗ PDR-068. Đã triển khai P9d (2026-12-07): `StudentPicker` trong form của tab Đề tài của tôi (chỉ trong mốc gửi đề tài): tìm theo mã/tên qua `GET /api/rounds/{id}/students/status`, chip Chưa có nhóm / Đang được giữ chỗ ở đề tài khác (chọn được, cảnh báo) / Đã có nhóm (không chọn được), tối đa `maxGroupSize` (k/n), SV đã xác nhận không gỡ được; cảnh báo từ máy chủ hiện toast. Bằng chứng: `StudentPicker.test.tsx` (3 ca), `LecturerTopicsPage.test.tsx`.
- [x] Giảng viên: trang "Đề tài đang hướng dẫn" (`/gv/dang-huong-dan`) lọc chương trình/đợt, các chặng nộp có màu và ngày, huy hiệu Mới và số yêu cầu chờ, side panel nhóm (tiến độ, yêu cầu mở, ~5 sự kiện mới nhất, Mở không gian đề tài, Gửi thông báo cho nhóm); bộ đếm chưa xem theo Giảng viên. Đã triển khai P8 (2026-12-07, nhánh `phuc`): `GET /api/topics/supervised`, `GET /api/topics/{id}/supervision`, `POST /api/topics/{id}/seen` (chỉ Giảng viên, đề tài của GV khác 404), bảng `TopicSeenMarkers` (migration `AddTopicSeenMarkers`, chỉ tạo, chưa áp lên DB dùng chung); trang `SupervisedTopicsPage` (lọc chương trình/đợt/chỉ nhóm có việc mới, tìm kiếm, bốn chặng có màu và ngày, Mới N, N yêu cầu chờ, điểm KL khi đã xác nhận) và side panel (tiến độ, yêu cầu mở, 5 sự kiện, Mở không gian đề tài, Gửi thông báo cho nhóm); đánh dấu đã xem khi mở panel hoặc không gian đề tài (OQ-041(b) tạm). Bằng chứng: `SupervisedTopicsTests` (2 ca), `TopicApiTests.SupervisedTopicsOverHttp`, `SupervisedTopicsPage.test.tsx` (3 ca), `WorkspacePage.test.tsx`.
- [x] Giảng viên: bỏ "Đề tài của tôi" tổng hợp, "Hướng dẫn", "Lịch sử đề tài", "Gửi thông báo" khỏi sidebar và route; sidebar còn Trang chủ, Đề tài đang hướng dẫn, Đề xuất từ SV, Phản biện, Hội đồng; giữ nguyên luồng RevisionRequest. Đã triển khai P7–P8: sidebar GV hai nhóm theo canvas TrangChu (Đề tài: Trang chủ, Đề tài đang hướng dẫn, Đề xuất từ SV; Đánh giá: Phản biện, Hội đồng); `/gv/de-tai`, `/gv/huong-dan`, `/gv/lich-su` chuyển tới `/gv/dang-huong-dan`, `/gv/thong-bao/gui` về `/gv`; xóa `SupervisionPage`, `SendNoticePage`; `LecturerTopicsPage` giữ làm tab Đề tài của tôi ở trang đợt. RevisionRequest giữ nguyên.
- [x] Đổi định dạng điểm sang dấu chấm thập phân ở FE/BE/xuất Excel (quyết định 2026-12-06 15:06, DESIGN 02): FE hiện đang dùng dấu phẩy ở `topics/topicUtils.ts` (`.toFixed(2).replace('.', ',')`), `statistics/statisticsData.ts`, `rounds/components/TopicResultPanel.tsx`, `evaluations/templateValidation.ts` (`formatInput`, `toLocaleString('vi-VN')`), `scores/scoreSheet.ts` (`Intl.NumberFormat('vi-VN')`); rà thêm BE và file xuất Excel; cập nhật test định dạng tương ứng (không đổi số có dấu phẩy là phân tách nghìn). Đã triển khai P2 (2026-12-06, nhánh `phuc`, chưa commit): hàm chung `src/lib/number.ts` (`formatScore` hai chữ số cho điểm tổng, `formatDecimal`, `normalizeDecimalInput` nhận cả `7,5`), `src/lib/date.ts` (`formatVnDate`, `formatVnDateTime` dd/MM/yyyy HH:mm giờ Việt Nam) thay `toLocale*('vi-VN')`; BE `ResultRules.Format`/`FormatTotal`, `ScoreRules.Format`, `EvaluationTemplateRequests.Format` dùng `InvariantCulture`, `grades.csv` ghi Điểm KL `0.00`. Bằng chứng: `npm test` 696/696, `dotnet test` 558 đạt/41 bỏ qua; grep không còn `replace('.', ',')` hay `vi-VN` cho số/ngày (trừ `legacy-products/ProductCard`).
- [x] Cập nhật test (quyền theo đợt, xuất hồ sơ, chọn Sinh viên, huy hiệu Mới) và đồng bộ `docs/DESIGN/03` với canvas khi người dùng dựng canvas mới (ngày `dd/mm/yyyy`, không khung lồng nhau, chevron select). Đã làm cùng P1–P10 (2026-12-07, nhánh `phuc`): test quyền theo đợt (`RoundStudentBoardTests`, `TopicApiTests` các ca `*OverHttp`), xuất hồ sơ (`RoundExportTests`, `ExportDossierDialog.test.tsx`), chọn Sinh viên (`StudentPicker.test.tsx`, `TopicReservationTests`), huy hiệu Mới (`SupervisedTopicsTests`, `SupervisedTopicsPage.test.tsx`); `DESIGN/03` có ghi chú triển khai từng màn đối chiếu canvas (ngày `dd/mm/yyyy`, danh sách gọn không khung lồng).

#### G8.6 — Thay đổi 2026-12-19 ([PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md)): luồng Sinh viên landing, trang đợt, không gian đề tài

Plan code: [sinh-vien-19-12.md](sinh-vien-19-12.md). Các checkbox thêm sau lượt đếm G0–G8; số liệu lịch sử giữ nguyên. Câu hỏi còn mở: OQ-045.

- [x] Backend: Href thông báo gửi Sinh viên trỏ `/sv/dot/{id}`, `/de-tai/{id}` (không còn `/sv`, `/sv/dang-ky`, `/sv/don-dang-ky`); test assert Href của mở đợt, đề xuất chấp nhận/từ chối, lời mời giữ chỗ, ghi danh. Đã triển khai 2026-12-19 (nhánh `phuc`): `RoundMapping.StudentRoundHref`; `dotnet test` đạt (867/867 trên PostgreSQL local).
- [x] Backend: `GET /api/rounds/{id}/members` cho Sinh viên của đợt (Giảng viên kèm bộ môn, học hàm, vai trò; Sinh viên kèm lớp; không email). Test `RoundMembersTests` (SQLite) và `StudentRoundMembersOverHttp` (401/403/404/200).
- [x] Frontend: trang đợt `/sv/dot/{id}` bốn tab, tab Thành viên, dải "Đề tài của nhóm", tab mặc định theo `registrationOpen`. Test `StudentRoundPage.test.tsx`, `RoundMembersTab.test.tsx`.
- [x] Frontend: sidebar Sinh viên động (Đợt khóa luận, Không gian đề tài), Sinh viên về `/` sau đăng nhập, liên kết quay lại trang đợt. Test `AppShell.test.tsx`, `Sidebar.test.tsx`, `LoginPage.test.tsx`, `WorkspacePage.test.tsx`.
- [x] Frontend: landing `/` có khối "Khóa luận của bạn" (nút chính, việc cần làm, thông báo mới nhất), Giảng viên/Giáo vụ có nút "Vào trang làm việc". Test `PublicHome.test.tsx`, `studentActions.test.ts`, `studentHome.test.ts`.
- [x] Frontend: `/sv`, `/sv/dang-ky`, `/sv/don-dang-ky`, `/sv/de-tai`, `/sv/dot` chuyển hướng; bỏ `StudentMyTopicPage`; `RoundHomePage` chỉ còn Giảng viên/Giáo vụ. Test `legacyStudentTarget.test.ts`, `StudentLegacyRedirect.test.tsx`.
- [ ] Nghiệm thu thao tác thật trên trình duyệt (đăng nhập Sinh viên, bấm qua landing, trang đợt, ghi danh, đề xuất, mở không gian đề tài) trên môi trường test cô lập, và duyệt canvas cho các màn mới (OQ-045(e)). Chưa làm; chưa tick.

**Checkpoint G8 / Definition of Done:** Mọi tiêu chí tại mục 2 có bằng chứng test hoặc thao tác thực tế trên môi trường test cô lập; không còn lỗi Critical/High chưa có quyết định chấp nhận rủi ro bằng văn bản.

### Rà soát codebase ngày 2026-11-29 — tiến độ và điều kiện nghiệm thu

**Đối chiếu 09/12/2026 sau merge `origin/main` `da441f6` vào `fix/audit-2026-11-29` (`96d8259`):** G0–G8 hiện có **46/81** ô đã tick, còn 35 (lần lượt G0 2/6, G1 3/9, G2 4/10, G3 5/10, G4 2/6, G5 1/4, G6 1/4, G7 6/6, G8 22/26); bốn ô phê duyệt mục 9 vẫn mở, tổng 46/85. Phase 00–08 là 121/222, còn 101. Đây là số checkbox hiện hành, chưa phải nghiệm thu; các mục đang mở giữ nguyên do thiếu E2E, kiểm chứng PostgreSQL độc lập hoặc quyết định nghiệp vụ. Trang `/` công khai PDR-081 sau khi PDR-080 gỡ Products; không tick G8.3 vì luồng này chưa được nghiệm thu E2E.

**Đồng bộ hiện hành 02/12/2026:** sau fast-forward lên `main` `9476c1c` và review Phase 00/01, G0–G8 có **23/64 (35,9%)** ô triển khai đã tick (41 mở); gồm bốn ô phê duyệt mục 9 là **23/68 (33,8%)** (45 mở). G0–G8 lần lượt 2/6, 3/9, 4/10, 3/10, 2/6, 0/4, 1/4, 6/6, 2/9. G7 đã tick cả sáu lát cắt nhưng checkpoint G7 và G8 vẫn chưa đạt; Phase 07 là 21/25, Phase 08 là 6/20. Xem [audit 02/12](AUDIT-2026-12-02.md) để biết bằng chứng và giới hạn trước lượt review Phase 00/01. Phần dưới giữ các mốc lịch sử theo ngày ghi cạnh số liệu.

Đếm **64 checkbox triển khai** ở G0–G8 (không tính bốn checkbox phê duyệt ở mục 9): **22/64 = 34,4%** (cập nhật 2026-12-01 sau P07 và P08-S01; trước đó 14/64 theo audit 29/11). Tính cả phê duyệt: **22/68 = 32,4%**. Tỷ lệ chỉ phản ánh checkbox có bằng chứng hiện hành; các tiêu chí bị mâu thuẫn PDR hoặc còn thiếu tích hợp được mở lại. Checkpoint E2E và release chưa đạt. Xem [báo cáo audit](AUDIT-2026-11-29.md).

| Nhóm | Đã đánh dấu / tổng | Phần có thể chứng minh | Phần chưa đủ để nghiệm thu |
| --- | ---: | --- | --- |
| G0 | 2/6 (review 02/12) | Quy trình test DB cô lập; ma trận PDR và ca giấy T01–T49 | DESIGN/REPORT_SPEC, câu hỏi mở, hợp đồng API và migration SQL |
| G1 | 3/9 | Profile, nền avatar; audit tài khoản có code; R28 và T01 đã có test PostgreSQL | Race dọn avatar, quản trị, OTP/CSV/E2E, email delivery |
| G2 | 4/10 | Mốc và người tham gia có API/test | PDR-065/067/069/070: cấu hình điểm, mốc, nhóm, vai trò; xóa đợt để lại gán mẫu |
| G3 | 3/10 | Luồng chính đề tài, nhóm, hủy và đề xuất lại có code | Deadline/công bố, lifecycle lưu DB, reservation, test đồng thời và UI nhóm động |
| G4 | 2/6 | Version đề cương và ngoại lệ có nền tảng | Race chốt bản, PDF thực, mốc thiếu, storage và E2E |
| G5 | 1/4 | API/UI mẫu, lịch sử và phân công có nền tảng | Tổng điểm 10, version/legacy, snapshot, đúng vai trò và khóa phiếu thật |
| G6 | 1/4 | Ràng buộc lịch và kiểm tra xung đột đã có test | PDR-070, khóa theo phiếu đầu tiên, E2E |
| G7 | 6/6 | Bốn phiếu, tính điểm/lệch theo đợt, xác nhận/hủy/công bố theo lô có API, test SQLite/PostgreSQL/HTTP và UI (2026-12-01) | Checkpoint G7 (E2E 1 SV/2 SV qua giao diện), nhất quán với xuất bảng điểm (P08-S02) |
| G8 | 2/9 | Thông báo thủ công, sự kiện nghiệp vụ, ẩn phía người gửi (P08-S01, 2026-12-01) | Báo cáo/export bảng điểm, E2E, migration, tải, release gate |

**Ghi nhận lịch sử từ lượt rà soát trước — xem [audit hiện hành](AUDIT-2026-11-29.md) để biết các lỗi còn mở, cổng kiểm chứng và kết quả test mới.**

1. **Ưu tiên cao — trùng SV khi mở đợt đồng thời.** `OpenRoundHandler` kiểm tra xung đột trước khi cập nhật trạng thái, nhưng chưa có khóa/ràng buộc DB bảo vệ hai yêu cầu mở cùng lúc (`RoundHandlers.cs`, đoạn TODO tại 337–338). Cần thử bằng PostgreSQL concurrency test.
2. **Ưu tiên cao — tiến độ bài nộp có thể sai.** `TopicDetailPage.progressSteps` lấy Giữa kỳ/Cuối kỳ từ `topic.submissions`, trong khi `GetTopicHandler` hiện chỉ điền các phiên bản Đề cương vào mảng này; báo cáo thật được lấy riêng qua API bài nộp. Sau khi nộp báo cáo, dòng tiến độ có thể vẫn hiện `Chưa nộp`.
3. **Ưu tiên cao — thao tác kết thúc ngoại lệ thiếu xác nhận.** Nút `Không đủ điều kiện công bố` trong `SubmissionPanel` gọi trực tiếp `decide('ineligible')`. Cần xác nhận rõ đề tài/lý do trước khi chuyển trạng thái cuối, nhất là khi trình diễn.
4. **Ưu tiên vừa — quyền hủy ghi danh hiển thị sai.** `RegistrationMapping.BuildAsync` còn báo `canCancel=true` dù nhóm đã nộp Đề cương; `CancelRegistrationHandler` từ chối hành động này. Giữ G3.2 chưa đánh dấu.
5. **Ưu tiên vừa — điều kiện công bố trên UI dùng thiếu dữ liệu.** `publishResultBlocker` đọc `topic.submissions` dù danh sách đề tài từ API chỉ cung cấp số phiên bản/chốt bản cuối. Đồng thời các lệnh xác nhận, hủy xác nhận, công bố và nhắc lệch điểm ở `topicApiService` còn là stub; giữ G7 chưa đánh dấu.
6. **Ưu tiên vừa — điều kiện cấp hạn bổ sung.** `SubmissionRequests.ToDto` có thể bật `CanGrantExtension` khi đề tài chưa có nhóm, trong khi `GrantThesisExtensionCommand` từ chối đề tài không có `GroupId`. Đồng bộ điều kiện hiển thị để tránh thao tác 409.
7. **Ưu tiên vừa — phạm vi dữ liệu người tham gia đợt.** `RoundMapping.ToDto` luôn trả `LecturerIds`, `StudentIds`, `LockedStudentIds` qua cả API GET danh sách/chi tiết cho GV/SV đã tham gia (`RoundHandlers.cs`, `RoundsController.cs`). Đối chiếu `docs/product/ROLES.md` về nguyên tắc SV chỉ xem dữ liệu thuộc về mình hoặc thông tin công bố chung; cần xác nhận danh sách ID này có được công bố cho toàn đợt hay phải giới hạn theo vai trò. Thêm kiểm thử phân quyền phản hồi API sau khi chốt quy tắc.

8. **Đã sửa 2026-11-17 — ghi danh bấm đúp (P03-S02).** Chạy `RegistrationConcurrencyTests` trên PostgreSQL lộ hai lỗi có sẵn khi đại diện ghi danh hai đề tài cùng lúc: (a) PostgreSQL báo deadlock `40P01` khi hai giao dịch chèn thành viên nhóm theo thứ tự khác nhau, request thua ném ngoại lệ (500) thay vì 409; (b) request thua đọc "chưa có nhóm" rồi thấy bạn cùng nhóm "đã có nhóm" và trả 400 sai. Đã sửa `GroupRepository` (deadlock → `MemberTaken`, 409) và `RegisterTopicHandler` (nhóm vừa tạo bởi chính người đó → 409 "Nhóm của bạn đã ghi danh một đề tài…"). Bản gốc lỗi 2/60 lần; sau sửa 0/40 lần chạy cả lớp test.

**Điều kiện chạy demo:** Dùng **database test cô lập**, backend, PostgreSQL, MinIO và frontend cùng hoạt động; cập nhật các migration đã review trên **DB test**; chuẩn bị tài khoản đủ ba vai trò, một đợt với chín mốc, 1 nhóm một SV, 1 nhóm hai SV, giảng viên hướng dẫn và vài PDF hợp lệ. Bật `NEXT_PUBLIC_ROUNDS_API=true` khi chạy frontend để các màn đợt/đề tài dùng API thật. Chọn ngày mốc phù hợp với từng hành động; không sửa đồng hồ/migration của DB dùng chung. Luôn reload sau thao tác để xác nhận dữ liệu thật được lưu.

1. **Giáo vụ — tài khoản và hồ sơ:** `/login` → `/giao-vu/nguoi-dung` (tìm, tạo/import CSV, khóa/mở, reset) → `/ho-so` (sửa hồ sơ/avatar, đổi mật khẩu). Kiểm tra bằng tài khoản SV không truy cập trang Giáo vụ được.
2. **Giáo vụ — đợt:** `/giao-vu/dot` → tạo Nháp, sao chép đợt mẫu (chỉ sao chép khung cấu hình), nhập đủ chín mốc và hạn nộp trễ, thêm SV/GV, thử mở khi thiếu mốc để thấy lỗi rồi sửa và mở thành công. Kiểm tra cảnh báo thiếu người không khóa mở. Tải lại trang, mở chi tiết đợt và xem Gantt từ dữ liệu vừa lưu. Thử xóa một đợt Nháp riêng; xác nhận đợt đang diễn ra không cho xóa. Không thử mở song song hai đợt cùng một SV vì còn lỗi đồng thời.
3. **Giảng viên → Giáo vụ → Sinh viên — đề tài:** `/gv/de-tai` tạo/sửa đề tài → `/giao-vu/de-tai` công bố → tab Đề tài của `/sv/dot/{id}` và `/sv/dang-ky/[id]` (PDR-089; trước đây `/sv/dang-ky`) xem và ghi danh nhóm 1/2 SV. Xác nhận nhóm thứ hai không ghi danh được đề tài vừa bị nhận; hủy/ghi danh lại khi hợp lệ và xem lịch sử.
4. **Sinh viên ↔ Giảng viên — đề xuất:** tab Đề xuất của tôi ở `/sv/dot/{id}` (PDR-089; trước đây `/sv/don-dang-ky`) tạo/sửa/hủy đề xuất chờ → `/gv/de-xuat` từ chối có lý do hoặc chấp nhận → SV kiểm tra lịch sử và đề xuất lại bằng **cùng nhóm**. Dùng hai đề xuất để demo cả nhánh chấp nhận và từ chối.
5. **Sinh viên ↔ GVHD — đề cương:** `/de-tai/[id]` (vào từ landing `/`, PDR-089; `/sv/de-tai` chuyển hướng) nộp PDF đề cương nhiều phiên bản → `/gv/huong-dan` vào không gian đề tài, nhận xét/yêu cầu sửa/duyệt → SV tải lại các bản và thấy trạng thái; kiểm tra không duyệt khi còn yêu cầu mở.
6. **Nhóm → Giáo vụ — tài liệu và bản khóa luận:** `/de-tai/[id]` nộp báo cáo giữa kỳ/cuối kỳ và `Bản khóa luận`, tải các phiên bản, tự chốt một bản. Xem lịch sử/phiên bản ngay trong panel bài nộp; phần tiến độ tổng quan đang có lỗi đồng bộ dữ liệu nêu trên. Trên **nhóm thử riêng** đã quá hạn và chưa nộp bản khóa luận, Giáo vụ cấp hạn bổ sung một lần hoặc kết thúc `Không đủ điều kiện công bố` với lý do; thao tác kết thúc này hiện thiếu hộp xác nhận nên phải kiểm tra kỹ trước khi nhấn trên DB thử. Job chốt tự động chỉ demo sau khi đã xác thực trên DB test.
7. **Giáo vụ — mẫu đánh giá:** `/giao-vu/phieu-danh-gia` xem danh mục/tạo mẫu ở mức hiện có. **Không demo** phân công phản biện, hội đồng, bốn điểm, xác nhận/công bố kết quả như tính năng thật vì thiếu API end-to-end G5–G7.

**Điểm kiểm chứng trực tiếp trong buổi demo:**

| Chặng | Kết quả cần quan sát | Cách xác minh |
| --- | --- | --- |
| Tài khoản | Tài khoản mới đăng nhập đúng vai trò; tài khoản SV không vào được màn Giáo vụ | Đăng xuất, đăng nhập lại, mở URL role bị cấm |
| Tạo/sao chép đợt | Bản sao chỉ mang khung, không mang người/ngày; đợt gốc vẫn nguyên | Mở hai bản ghi song song, tải lại trang |
| Mốc/mở đợt | Thiếu mốc bị chặn; đủ mốc mở được dù thiếu người, có cảnh báo | Thử lỗi trước khi sửa, reload và xem Gantt |
| Ghi danh nhóm | Một đề tài chỉ nhận được một nhóm hợp lệ, nhóm 1/2 SV hiện đúng | Đăng nhập hai nhóm lần lượt, kiểm tra lịch sử đề tài |
| Đề xuất GVHD | Đề xuất được từ chối có lý do hoặc duyệt, nhóm giữ nguyên khi đề xuất lại | Đổi vai trò SV/GV, tải lại lịch sử |
| Đề cương | Có nhiều phiên bản, GVHD yêu cầu sửa và duyệt sau khi đóng yêu cầu | SV nộp lần hai, GV duyệt, reload |
| Báo cáo/bản khóa luận | API bài nộp trả đúng phiên bản và tệp, bản đã chốt hiển thị đúng | Tải lại tệp, kiểm tra panel sau reload |
| Ngoại lệ không nộp | Chỉ Giáo vụ xử lý hạn bổ sung và lý do kết thúc; không sinh điểm | Dùng nhóm thử riêng trên DB test |
| Mẫu phiếu đánh giá | Tạo hoặc xem mẫu đã lưu, làm rõ giới hạn hiện tại của G5 | Tải lại danh mục và kiểm tra thông tin mẫu |

**Bằng chứng lịch sử (trước lượt audit hiện hành):** `dotnet test Backend.sln --no-restore` **329 pass, 7 skip** (các ca PostgreSQL cần môi trường); frontend `npm.cmd run typecheck` **pass**, `npm.cmd run lint` **pass** (1 cảnh báo unused import), `npm.cmd test` **471 pass / 48 files**. `npm.cmd run build` **không thành công do mạng không tải được** Be Vietnam Pro/JetBrains Mono từ Google Fonts qua `next/font`. Đã phát hiện lệch `canCancel` so với quy tắc hủy sau khi nộp đề cương, nguy cơ race condition khi mở đồng thời hai đợt có chung SV, và các thao tác kết quả G7 còn stub. Đã sửa mô tả backlog G7 theo PDR-049/050. Chưa thực hiện E2E đầy đủ với PostgreSQL/MinIO/SMTP thật, migration lên DB test hoặc đánh giá an toàn triển khai; vì vậy **chưa đạt G8**.

### Đồng bộ tiến độ ngày 2026-12-01 (ảnh chụp nhánh `phuc` trước merge, số liệu lịch sử; số liệu hiện hành ở mục kế tiếp)

Phạm vi: HEAD `ea20b0f` cùng thay đổi chưa commit (kết quả P07-S03, nhắc hạn PDR-077), so với audit 29/11 tại `fe57c8f`. Đối chiếu mã, test và hợp đồng bằng cách đọc; số lượt chạy dùng của phiên chính: `dotnet test` 544 đạt, 39 ca PostgreSQL bỏ qua; frontend 670/670, typecheck, lint, build đạt. Hai migration `AddRoundGradeBounds`, `AddMilestoneReminders` chưa áp database nào; chưa thử trên trình duyệt với backend thật. Phần mã không đổi từ audit chỉ kiểm lại chọn lọc, giữ trạng thái cũ.

| Phase | Đã tick/tổng | Còn mở |
| --- | ---: | ---: |
| 00 | 12/18 | 6 |
| 01 | 5/22 | 17 |
| 02 | 9/25 | 16 |
| 03 | 12/22 | 10 |
| 04 | 14/23 | 9 |
| 05 | 12/20 | 8 |
| 06 | 14/21 | 7 |
| 07 | 13/25 | 12 |
| 08 | 0/20 | 20 |

Phase 00–08: **91/196**. MVP G0–G8: **18/64** (G0 1/6, G1 3/9, G2 4/10, G3 3/10, G4 2/6, G5 1/4, G6 1/4, G7 3/6, G8 0/9). Chưa checkpoint nào mới đạt.

**Ưu tiên P1 mới:** sinh viên đọc được Điểm khóa luận của cả nhóm trước khi công bố qua lịch sử đề tài ([Phase 07](phase-07-cham-diem-va-ket-qua.md)). P1 cũ còn thấy trong mã: R02, R03, R05, R07, R08, R13, R30, R41, R50. **Đã sửa 01/12: mục xác nhận/hủy xác nhận thuộc loại `Điểm`, API không trả loại này cho sinh viên; test `StudentsNeverSeeScoreHistoryOfTheirOwnProposal` (backend 545 đạt, 39 test PostgreSQL bỏ qua).** Mục vẫn mở vì chưa kiểm chứng UI→API→DB.

### Đồng bộ tiến độ sau merge `main` ngày 2026-12-02 (số liệu hiện hành)

Phạm vi: nhánh `phuc` (HEAD `ce11f44`) merge `origin/main` (`9476c1c`, gồm PR #55 chấm điểm/kết quả, PR #56 thông báo, #54, #57), chưa commit. Quy tắc: phần cả hai nhánh cùng làm (xác nhận, hủy xác nhận, công bố, nhắc lệch điểm, tổng hợp điểm, kết quả của Sinh viên) lấy cài đặt của `main` làm gốc; cài đặt `ResultsController`/`ResultRepository`/`results/mine` của nhánh `phuc` bị bỏ, chỉ giữ phần `main` còn thiếu: xếp loại theo cận của đợt (PDR-065), ẩn mục lịch sử loại `Điểm` khỏi Sinh viên, nhắc lệch điểm tối đa một lần mỗi người, mỗi đề tài, mỗi ngày, cô lập lỗi ngoài dự kiến trong lô. Các mục chỉ có ở `phuc` (nhắc hạn PDR-077, cận xếp loại, khóa gán mẫu của đợt đã kết thúc, giao diện Chi tiết đợt theo canvas) giữ nguyên. Số lượt chạy dùng: `dotnet test` 554 đạt, 41 ca PostgreSQL bỏ qua; frontend 677/677 (77 file), typecheck, lint, build đạt; `dotnet ef migrations has-pending-model-changes` không có thay đổi. Không áp migration lên database nào; chưa thử trên trình duyệt với backend thật.

| Phase | Đã tick/tổng | Còn mở |
| --- | ---: | ---: |
| 00 | 12/18 | 6 |
| 01 | 5/22 | 17 |
| 02 | 9/25 | 16 |
| 03 | 12/22 | 10 |
| 04 | 14/23 | 9 |
| 05 | 10/20 | 10 |
| 06 | 14/21 | 7 |
| 07 | 21/25 | 4 |
| 08 | 6/20 | 14 |

Phase 00–08: **103/196**. MVP G0–G8: **23/64** (G0 1/6, G1 3/9, G2 4/10, G3 3/10, G4 2/6, G5 1/4, G6 1/4, G7 6/6, G8 2/9). Chưa checkpoint nào đạt.

Hai mục Phase 05 (HD/PB dùng đúng mẫu; không sửa trực tiếp tiêu chí mẫu đã gán) giữ chưa tick theo trạng thái của `main` dù nhánh `phuc` có bằng chứng test (ghi cạnh mục); các mục Phase 07 do `main` đã tick được giữ vì lý do chưa tick của `phuc` (thiếu cảnh báo/chặn lưu lệch, lộ điểm qua lịch sử) đã hết sau merge và có test.

## 6. Chuẩn kiểm thử bắt buộc cho từng lát cắt

| Lớp | Phải chứng minh |
| --- | --- |
| Domain/Application | Chuyển trạng thái, công thức, deadline, điều kiện nghiệp vụ và idempotency bằng unit tests. |
| Infrastructure | Mapping, migration mới, ràng buộc/transaction, storage failure và truy vết bằng integration tests với DB/storage test. |
| API | Contract thành công/lỗi, 401/403/404/409, validation, quyền ngang hàng và dữ liệu xuyên đợt. |
| Frontend | Service map đúng contract; loading/error/empty; component interaction, điều hướng theo role và accessibility cơ bản. |
| End-to-end | Ba role đi qua UI → API → DB; reload/restart không mất dữ liệu; file và notification kiểm tra đúng quyền. |

Trước khi merge một lát cắt, chạy tối thiểu các lệnh phù hợp trong `AGENTS.md`: `dotnet restore Backend.sln --locked-mode`, `dotnet test Backend.sln --no-restore`, `npm ci`, `npm run typecheck`, `npm run lint`, `npm test` và `npm run build` khi phần frontend bị ảnh hưởng. Lỗi không thể chạy phải ghi nguyên nhân và rủi ro, không đánh dấu task hoàn tất.

## 7. Rủi ro và cách kiểm soát

| Rủi ro | Mức | Kiểm soát |
| --- | --- | --- |
| UI demo bị hiểu nhầm là chức năng thật | Cao | Chỉ nghiệm thu khi request thực đến backend/database; gắn checklist loại demo ở G8. |
| Hợp đồng API thay đổi lệch hai phía | Cao | Chốt contract trước, cập nhật service/type/controller cùng task, test contract và lỗi. |
| Sai quyền hoặc lộ dữ liệu liên đợt | Cao | `[Authorize]`/role policy ở backend, query scoping, test gọi API trực tiếp bằng role sai. |
| Migration/storage gây mất hoặc mồ côi dữ liệu | Cao | Review SQL, DB test cô lập, transaction/compensation, không sửa migration đã áp dụng. |
| Quy tắc điểm/lịch phức tạp bị làm muộn | Cao | Giữ đúng thứ tự G4→G5→G6→G7 và viết test biên trước implementation. |
| Cấu hình/secret local lẫn với Neon | Vừa | `.env` nằm backend, chỉ commit `.env.example`; không log secret; xác minh target DB trước migrate/seed. |
| NFR chưa định lượng | Vừa, hậu MVP | Ghi giới hạn trung thực; sau G8 xử lý OQ-007/PDR-046 thay vì tự tuyên bố SLA. |

## 8. Cách quản lý tiến độ

- Các file `phase-00` đến `phase-08` là checklist chi tiết. Chỉ tick khi có link PR/commit, test hoặc bằng chứng thao tác tương ứng.
- Mỗi task Gx phải ghi: contract thay đổi, migration (nếu có), test đã chạy, known limitation và tài liệu/PDR bị ảnh hưởng.
- Chỉ bắt đầu phase sau khi checkpoint trước đạt. Ngoại lệ song song phải nêu rõ dependency không dùng chung.
- Bất cứ thay đổi nào đụng quy tắc nghiệp vụ phải cập nhật `requirements/`, PDR hoặc `OPEN_QUESTIONS.md` trước khi coi code hoàn tất.

## 9. Phê duyệt trước khi triển khai

- [ ] Người phụ trách sản phẩm xác nhận mục 2 là ranh giới MVP.
- [ ] Nhóm kỹ thuật xác nhận thứ tự G0→G8 và môi trường test tách biệt.
- [ ] Người phụ trách xác nhận MinIO là storage local/test cho avatar và tài liệu trong MVP; chiến lược production/retention nằm ngoài phần chưa chốt.
- [ ] Bắt đầu từ G0/G1; không triển khai đồng loạt toàn bộ backlog.
