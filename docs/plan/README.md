# Kế hoạch hoàn thiện QLKLTN

**Đối chiếu 14/12/2026:** `bd66fb4` và bản sửa local B02/B06/B08. Phase 00–08 **136/222, còn 86**. Phase 03 **13/22, còn 9**, thêm một tiêu chí duyệt/từ chối đề xuất đã có chứng cứ. MVP **50/85, còn 35**. CP03 và G3.4 vẫn mở. [Bằng chứng QA](hoan-thien-sau-qa-2026-12-09/02-de-tai-giu-cho-va-tai-lieu.md#qa-2026-12-14-tại-bd66fb4-và-bản-sửa-local).

**Đối chiếu hiện hành 12/12/2026 — A01–A03/A11/A12:** HEAD `ffe5b99c6f6f13c494293bdae27aba901bc38c19` + working tree có sẵn của các agent. [MINH-IMPLEMENTATION](MINH-IMPLEMENTATION-2026-12-10.md) ghi từng AC, diff baseline, chủ xử lý và OQ còn chờ. Phase00–08 **121/222, 101 mở** (15/24, 15/42, 9/25, 12/22, 14/23, 10/20, 14/21, 21/25, 11/20); không đổi tick phase/CP. So QA 108/196: thêm chính xác **26 ô** (P00-S04: 6; Phase01: 20 tiêu chí/gap tách riêng), không là 26 chức năng mới. MVP **44/81, 37 mở** sau mở lại G3.4/QA-09 (sức chứa chưa kiểm lại dưới khóa) và G8.5/QA-03 (link giữ chỗ không lọc); bốn phê duyệt vẫn mở, tổng **44/85**. QA sau hiệu chỉnh 43/81 khác thêm một tick đặc tả G0.1 ở HEAD. Bảng diff 26 ô và bằng chứng hai finding nằm trong MINH-IMPLEMENTATION; các số theo ngày bên dưới giữ nguyên lịch sử.

Phiên chính báo full suite PostgreSQL container cô lập ban đầu **641/641 pass, 0 skip**; agent khác đang thêm test nên **lượt cuối còn chờ**. Browser do phiên chính nghiệm thu trên stack đang khởi động (BE55290, FE53000, MinIO59000, Mailpit58025). Lượt tài liệu này chỉ đọc code/tài liệu, không tự chạy runtime và không kết luận hạ tầng bị chặn. A11 R30/Gantt do McClintock sửa; A12 còn duplicate import/audit trước-sau/role×tab chưa đủ AC. PDR-082 chỉ chốt bốn nhánh, CP00/CP02 chưa đạt; phase01 do agent A06 cập nhật.

**Bổ sung evidence cùng ngày:** parent đã chạy browser login/reload ba role (`me` 200), Giáo vụ tạo Nháp và auto9 từ 14/12/2026→lưu→reload giữ dữ liệu/Gantt không rỗng. Diff A11 đã có cleanup assignment và gợi ý giữ độ dài, chờ regression/lượt cuối; A11/A12 chưa đủ toàn AC. Câu hỏi xóa tài khoản có audit Created đang chờ trả lời, không tự coi đề xuất bỏ qua Created đã được duyệt. Chi tiết và giới hạn ở MINH-IMPLEMENTATION.

Kế hoạch triển khai tổng hợp có thứ tự phụ thuộc, baseline hiện tại và cổng nghiệm thu MVP: [MVP-COMPLETION-PLAN.md](MVP-COMPLETION-PLAN.md). Các file phase bên dưới vẫn là checklist chi tiết theo từng luồng nghiệp vụ. Plan code cho agent theo từng đợt thay đổi: [khong-gian-de-tai.md](khong-gian-de-tai.md) (16/11), [giao-vu-23-11.md](giao-vu-23-11.md) (23/11, PDR-065–071, ưu tiên trang Giáo vụ).

Plan code Trang đợt là trung tâm, luồng Giảng viên và Giáo vụ (06/12, PDR-079, OQ-041/042): [dot-gv-giao-vu-06-12.md](dot-gv-giao-vu-06-12.md).

Plan code luồng Sinh viên landing, trang đợt, không gian đề tài (19/12, PDR-089, OQ-045): [sinh-vien-19-12.md](sinh-vien-19-12.md).

**Audit 02/12/2026:** [AUDIT-2026-12-02.md](AUDIT-2026-12-02.md) đối chiếu checklist Phase 00–08, MVP và PR #58. [AUDIT-2026-11-29.md](AUDIT-2026-11-29.md) và [AUDIT-REVIEW-2026-11-29.md](AUDIT-REVIEW-2026-11-29.md) giữ bằng chứng lịch sử.

**Đối chiếu sau merge 09/12/2026 (`96d8259`, `origin/main` `da441f6`):** Phase 00–08 có **121/222** checkbox đã tick, còn 101; lần lượt 15/24, 15/42, 9/25, 12/22, 14/23, 10/20, 14/21, 21/25, 11/20. Backlog MVP G0–G8 **46/81**, còn 35; bốn ô phê duyệt mục 9 vẫn mở. Không tick thêm chỉ do merge. Trang `/` công khai theo PDR-081 và phần gỡ Products của PDR-080; P08-S03/CP08 vẫn mở vì chưa nghiệm thu E2E ba vai trò. Chi tiết phát hiện cần xác minh nằm trong [QA 09/12](QA-2026-12-09.md).

## Cách dùng

**Đồng bộ Git 10/12/2026:** nhánh `fix/audit-2026-11-29` fast-forward từ `5acbda7` lên `origin/main` `a214d64`. `git diff 5acbda7 a214d64` rỗng: không có thay đổi code, API, migration hoặc test từ lần đồng bộ trước; `git ls-files -u` rỗng. Giữ nguyên các thay đổi local chưa commit. Đếm lại checklist Phase 00–08 vẫn là **121/222**, còn 101 (15/24, 15/42, 9/25, 12/22, 14/23, 10/20, 14/21, 21/25, 11/20); không tick/bỏ tick bước, checkpoint hoặc backlog nào. Đây là kiểm tra phạm vi merge, không phải nghiệm thu lại chức năng hoặc xác minh các thay đổi local; không chạy lại test vì hai commit có cùng cây nội dung.

**Tiến độ sau lượt review Phase 00–01 ngày 02/12 (HEAD `9476c1c`):** Phase 00 **15/24**, còn 9 (CP00 1/3); Phase 01 **15/42**, còn 27 (CP01 0/3). Tổng hai phase **30/66**, còn 36. Tổng checklist Phase 00–08 **109/222**, còn 113. Backlog MVP G0–G8 **23/64**, còn 41; tính cả phê duyệt **23/68**, còn 45. Các ô mới gồm đặc tả bổ sung và test độc lập đã có bằng chứng, không phải 13 chức năng mới triển khai. Số liệu audit trước lượt review giữ nguyên trong báo cáo lịch sử.

Đây là lộ trình **đề xuất**, không phải quyết định thay thế yêu cầu. Mỗi phase có bước, công việc, tiêu chí nghiệm thu, cách kiểm chứng và phụ thuộc theo cấu trúc tham khảo. `REVIEW.md` ghi các điểm cần thảo luận; kết luận trong đó chưa tự trở thành quy tắc nghiệp vụ. Trước khi làm một bước, đọc lại `docs/CONTENT.md`, `docs/OPEN_QUESTIONS.md` và nguồn được dẫn ở bước đó. Câu hỏi mở liên quan phải được chốt, cập nhật tài liệu yêu cầu/quyết định, rồi mới code hành vi phụ thuộc.

Ký hiệu: `Pxx-Syy` là bước; `CPxx` là điểm kiểm tra cuối phase; `Rxx` là phát hiện trong [REVIEW.md](REVIEW.md). Ô `[ ]` là việc chưa được xác nhận hoàn tất. Các chức năng đã có trong repo vẫn cần đối chiếu và kiểm chứng; không đánh dấu xong chỉ vì đã có màn hình hoặc API mẫu.

## Vì sao chia theo luồng nghiệp vụ

Đã cân nhắc các cách chia theo từng màn hình, theo từng vai trò, làm toàn bộ backend trước, làm phần dễ trước, và làm từng luồng hoàn chỉnh từ dữ liệu đến giao diện. Ba cách đầu dễ tạo màn hình/API rời rạc; cách “dễ trước” để lại các xung đột điểm số đến cuối. Lộ trình này chọn **chốt quy tắc có rủi ro cao trước, rồi làm từng luồng nghiệp vụ có thể nghiệm thu**. Những phần độc lập như xác thực đã có vẫn được kiểm chứng sớm. Mỗi Step là một nhóm việc có thể tách tiếp thành các thay đổi nhỏ khi triển khai; phase là mốc bàn giao sản phẩm, không phải một lần sửa code.

**Giả định lịch sử lúc lập plan, không dùng làm kiểm kê hiện hành:** backend khi đó chưa có API đợt/đề tài/điểm. Tại `ffe5b99` đã có các controller nghiệp vụ; kiểm kê lại contract/code và bằng chứng theo từng AC. Phạm vi một Khoa/ba vai trò theo PDR-001; quyết định nghiệp vụ mới vẫn cần người phụ trách sản phẩm xác nhận.

## Thứ tự phase

| Phase | Kết quả cần có | Phụ thuộc chính |
| --- | --- | --- |
| [00 — Chốt nghiệp vụ](phase-00-chot-nghiep-vu.md) | Quy tắc, trạng thái, quyền và ngoại lệ được chốt có truy vết | `OPEN_QUESTIONS.md`, `REVIEW.md` |
| [01 — Tài khoản và nền dùng chung](phase-01-tai-khoan-va-nen-dung-chung.md) | Tài khoản, hồ sơ, khôi phục truy cập và khung dùng chung nối dữ liệu thật | PDR-001–004/036/037/043–045 |
| [02 — Đợt khóa luận](phase-02-dot-khoa-luan.md) | Đợt, mốc, người tham gia và quyền nhìn thấy | P00; PDR-029–034/041 |
| [03 — Đề tài và đăng ký](phase-03-de-tai-va-dang-ky.md) | Công bố, ghi danh, đề xuất, duyệt và lịch sử nhất quán | P02; PDR-012/047 |
| [04 — Đề cương và tài liệu](phase-04-de-cuong-va-tai-lieu.md) | Phiên bản nộp, nhận xét, duyệt, bản cuối | P03; PDR-011/013/039–042 |
| [05 — Phiếu và phản biện](phase-05-phieu-va-phan-bien.md) | Mẫu đánh giá và phân công phản biện hợp lệ | P04-S01/S02; PDR-021–028/035 |
| [06 — Hội đồng và lịch bảo vệ](phase-06-hoi-dong-va-lich-bao-ve.md) | Hội đồng, lịch, công bố có kiểm soát | P05; PDR-014–020 |
| [07 — Chấm điểm và kết quả](phase-07-cham-diem-va-ket-qua.md) | Bốn điểm mỗi sinh viên, xác nhận, công bố đúng điều kiện | P04–06; PDR-005–010/022/023; R01–R04, R09 |
| [08 — Thông báo, báo cáo và hoàn thiện](phase-08-thong-bao-bao-cao-va-hoan-thien.md) | Luồng xuyên suốt, truy vết, xuất dữ liệu và nghiệm thu chức năng | P01–07 |

Các phase là **thứ tự phụ thuộc**, không phải cam kết lịch hay ước lượng. Có thể làm các bước độc lập song song sau khi đầu vào đã chốt. Mỗi lát cắt phải gồm backend, frontend và kiểm thử hành vi thực tế. API QLKLTN phải kiểm tra quyền ở backend theo PDR-002; không dùng dữ liệu demo làm nguồn chính khi nghiệm thu.

**Rủi ro cần xử lý sớm:** điều kiện công bố và mở lại xác nhận đã được chốt tại PDR-005/009/011; định dạng/dung lượng tài liệu, hạn trễ, lưu trữ và ảnh đại diện đã chốt tại PDR-039–043. Lịch/hội đồng sau điểm đã chốt tại PDR-018–020; mẫu phiếu và cách cộng điểm đã chốt tại PDR-024–028/035. Phản hồi, giới hạn và điều kiện nhận liên kết quên mật khẩu đã chốt tại PDR-037/044/045; hủy ghi danh/giữ nhóm đã chốt tại PDR-047.

**Sau khi hoàn thiện ứng dụng:** xem lại OQ-007, dùng mốc 100 người đồng thời trong PDR-046 để thiết kế bài kiểm thử chịu tải, rồi chốt chỉ tiêu thời gian đáp ứng, lưu trữ tổng và khôi phục. Các việc này không là phụ thuộc hoặc cổng nghiệm thu của Phase 00–08.

## Cổng nghiệm thu chung

- [ ] Mỗi tiêu chí có bằng chứng kiểm thử hoặc thao tác thực tế; dữ liệu test tách biệt database dùng chung.
- [ ] Thay đổi API được đối chiếu hai phía trước khi sửa, rồi kiểm tra request/response, lỗi, 401/403 và trường hợp thiếu dữ liệu.
- [ ] Migration mới được review SQL; không sửa migration đã áp dụng hoặc tự chạy migration/seed trên Neon hay production.
- [ ] Các lệnh phù hợp trong `README.md`/`AGENTS.md` đạt; lỗi còn lại được ghi cùng mức ảnh hưởng.
- [ ] Tài liệu nghiệp vụ và quyết định liên quan được cập nhật khi đã chốt quy tắc; mọi phase phụ thuộc câu hỏi mở chỉ được nghiệm thu sau khi câu hỏi đó đóng.

## Phạm vi không tự đưa vào kế hoạch

- Không thay ba vai trò tài khoản bằng User/Admin/Operator hoặc thêm Trưởng khoa; xem PDR-001/002.
- Products đã gỡ bằng migration mới theo PDR-080; giữ lịch sử PDR-002, không sửa `InitialCreate` đã áp dụng. PDR-081/PR #66 tại HEAD thay redirect `/` bằng trang công khai; kiểm hồi quy archive và quyền theo quyết định đó.
- Không coi route gợi ý, dữ liệu mẫu hoặc ngưỡng tạm trong `DESIGN/` là yêu cầu đã chốt; sao chép đợt theo PDR-034.
- Không hứa SLA, dung lượng, định dạng tài liệu hoặc cách xử lý ngoại lệ mà nguồn chưa quyết định.
