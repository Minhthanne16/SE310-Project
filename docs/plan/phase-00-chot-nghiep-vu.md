# Phase 00 — Chốt quy tắc nghiệp vụ trước khi triển khai

## Mục tiêu

**Đối chiếu A01–A03 ngày 12/12/2026 tại `ffe5b99` + working tree có sẵn:** giữ **15/24, 9 mở; CP00 1/3**. Không tick/bỏ tick trong lượt đọc tài liệu/code này. [MINH-IMPLEMENTATION](MINH-IMPLEMENTATION-2026-12-10.md) ghi baseline, từng AC, quyết định và owner còn chờ. [PDR-082](../decisions/PDR-082-chot-quyet-dinh-nen-tang-va-dot-khoa-luan.md) chốt miền hệ số 0..100, throttle login, copy cấu hình điểm/nhóm và tài khoản trắng/thu hồi phiên; không đóng toàn OQ-025/033 hoặc CP00.

**Bổ sung A02/A03 ngày 12/12:** người dùng xác nhận xóa tài khoản bỏ qua riêng audit `Created`, mọi audit liên quan khác ở vai trò target/actor vẫn chặn; Darwin triển khai và đồng bộ PDR-082, không còn chờ quyết định này. Đã đồng bộ SCOPE theo nhóm động PDR-069, WORKFLOWS copy theo PDR-082, README bỏ mô tả Products/seed mẫu đã gỡ và ma trận tham chiếu PDR-076–082. Đây là phần tài liệu đã làm; không tick AC đồng bộ toàn bộ REPORT_SPEC/DESIGN hoặc phê duyệt CP00 vì các nguồn/nhánh OQ khác còn mở.

**Tiến độ rà soát 02/12/2026:** 15/24 checkbox (9 mở), CP00 1/3. Các tick mới thuộc đặc tả và truy vết nghiệp vụ; nghiệm thu vẫn mở.

Biến câu hỏi mở và các điểm bất nhất trong [REVIEW.md](REVIEW.md) thành quyết định có thể kiểm thử. Phase này không tự chọn kết quả thay người có thẩm quyền nghiệp vụ.

**Bằng chứng rà soát 2026-11-17:** [Ma trận quy tắc, quyền, trạng thái và ca giấy T01–T40](PHASE-00-RULE-MATRIX.md). Dấu `[x]` ở công việc thể hiện đã **đối chiếu và lập đặc tả**, chưa xác nhận hành vi chạy thật. Những mục nghiệm thu hoặc checkpoint chưa được đánh dấu còn phụ thuộc quyết định chủ nghiệp vụ, kiểm chứng tích hợp hoặc phê duyệt.

## Step P00-S01 — Chốt vòng đời đợt, nhóm và đề tài

**Tham chiếu:** [OPEN_QUESTIONS](../OPEN_QUESTIONS.md); [BUSINESS_RULES](../requirements/BUSINESS_RULES.md); [WORKFLOWS](../requirements/WORKFLOWS.md); PDR-012/029–034/047–049/053–054; R07, R12, R15.

**Công việc:**
- [x] Vẽ bảng trạng thái và chuyển trạng thái của đợt, đề tài công bố, đề xuất và nhóm; xác định người thao tác, hạn, dữ liệu cần giữ.
- [x] Giữ PDR-012 cho hủy/đề xuất lại, PDR-047 cho hủy ghi danh/giữ nhóm và PDR-029–034 cho tham gia, gỡ người, mở/kết thúc và sao chép đợt.
- [x] Ghi ví dụ tranh chấp hai nhóm cùng ghi danh một đề tài và quy tắc thắng/thua.

**Acceptance criteria:**
- [ ] Mỗi chuyển trạng thái có tiền điều kiện, kết quả, quyền, lịch sử và cách xử lý thao tác lặp/đồng thời; quy tắc gỡ người theo PDR-030 được đối chiếu với cả hai vai trò.

**Verification (cập nhật 2026-11-18):** Đã đối chiếu bảng trạng thái với tài liệu màn SV/GV/Giáo vụ và các tình huống T01–T12 trên giấy. OQ-028/029/030 **đã chốt** ở PDR-064. **Chưa đạt acceptance criteria** cho đến khi kiểm chứng tác vụ đóng hạn, transaction, chống cạnh tranh và lịch sử thật ở G2/G3, cùng quy tắc còn mở thuộc OQ-020/025.

**Dependencies:** Không.

## Step P00-S02 — Chốt tài liệu, phân công và lịch

**Tham chiếu:** PDR-011/013/014–023/039–043/057–060; R01, R05, R06, R11, R13; [DESIGN/03](../DESIGN/03-dac-ta-man-hinh.md).

**Công việc:**
- [x] Kiểm chứng PDR-013 về yêu cầu sửa đề cương, quyền GVHD, cách nộp lại và điều kiện duyệt; đối chiếu PDR-057 và PDR-060 về yêu cầu sửa từng loại.
- [x] Kiểm chứng PDR-011 cho trường hợp không có bản cuối và tự chốt bản bổ sung; đối chiếu PDF 20 MB, hạn trễ từng mốc, giữ mọi phiên bản và giới hạn ảnh theo PDR-039–043/057–060; phân biệt chốt Thesis thủ công (bị chặn khi có yêu cầu sửa Cuối kỳ mở) với tự chốt khi hết hạn (vẫn diễn ra).
- [x] Giữ mốc phân công phản biện sau duyệt đề cương theo PDR-021, nhập điểm sau báo cáo cuối kỳ theo PDR-022 và khóa thay phản biện từ phiếu đầu tiên theo PDR-023. Giữ các quy tắc xung đột, thời lượng, sửa/đính chính/hủy lịch và khóa thay thành viên sau điểm tại PDR-014–020.

**Acceptance criteria:**
- [ ] Với mỗi ngoại lệ có người xử lý, trạng thái sau xử lý và bằng chứng lịch sử; không còn hai điều kiện công bố đối nghịch giữa yêu cầu và thiết kế.

**Verification:** Đã lập ca giấy T13–T23/T35–T37/T40 cho không có bản cuối, nộp trễ, trùng phòng, đổi Thư ký sau điểm, chốt Thesis và công bố. OQ-031 đã chốt theo PDR-011, bao gồm chuyển trực tiếp từ `Đã xác nhận` sang `Không đủ điều kiện công bố`; kết quả kỳ vọng đã ghi tại T40. **Acceptance criteria còn mở** do OQ-020/025 và cần kiểm chứng hành vi API/DB, lịch sử và xử lý đồng thời.

**Dependencies:** `P00-S01` cho trạng thái đề tài.

## Step P00-S03 — Chốt chấm điểm, xác nhận và quyền tài khoản

**Tham chiếu:** PDR-005–010/024–028/035–038/044/045/049/050; R02–R05, R08–R10, R14; [ROLES](../product/ROLES.md).

**Công việc:**
- [x] Giữ làm tròn theo PDR-008; áp dụng công thức có hệ số theo PDR-065 và xét từng điểm thành phần so với trung bình chưa làm tròn theo PDR-066 (thay PDR-007). Điểm hội đồng theo PDR-050/066; phạm vi quyền Chủ tịch còn OQ-034(a). *(2026-12-17: quy tắc làm tròn đổi sang một chữ số, điểm thành phần lẻ 0,5 theo [PDR-087](../decisions/PDR-087-lam-tron-mot-chu-so-va-diem-le-nua.md); kiểm chứng `dotnet test` 855 qua với PostgreSQL tạm, Vitest 770 qua.)*
- [x] Giữ PDR-024–028/035: Chủ tịch/Thư ký chung mẫu hội đồng nhưng phiếu riêng; mẫu đã gán đổi tiêu chí bằng phiên bản mới, khóa bản đang dùng từ phiếu đầu tiên, chỉ xóa Nháp chưa từng gán, Đóng chỉ ngăn gán mới; điểm phiếu cộng các tiêu chí cấp cuối có tổng tối đa 10.
- [x] Giữ PDR-005 về mở lại trước công bố; áp dụng PDR-049 **thay PDR-009/010**: mỗi SV có bốn điểm riêng, nhưng chỉ xác nhận/công bố **cả đề tài** khi tất cả SV đủ điều kiện; xử lý lô và báo lý do theo **từng đề tài**.
- [x] Đối chiếu quyền sửa họ tên theo PDR-036, phản hồi khôi phục mật khẩu theo PDR-037, thao tác ẩn thông báo theo PDR-038, giới hạn yêu cầu khôi phục theo PDR-044 và điều kiện tài khoản nhận thư theo PDR-045.
- [ ] Cập nhật `OPEN_QUESTIONS.md`, `requirements/`, `decisions/` và `DESIGN/` ở các chỗ thay đổi. *(Audit 29/11: còn sai lệch PDR-065–071 trong ma trận, DESIGN và WORKFLOWS; xem báo cáo audit.)* *(Đồng bộ 01/12 (working tree trên `ea20b0f`, chưa commit): còn lệch: WORKFLOWS (nhắc "cặp lệch"), `product/SCOPE.md` (nhóm 1–2 SV, trái PDR-069), DESIGN/03 (Chủ tịch chỉ xem, trái PDR-066), ca giấy T26/T27.)*

**Acceptance criteria:**
- [ ] Các tình huống một SV thiếu điểm, điểm thành phần lệch đúng ngưỡng của đợt, điểm tổng ở giá trị làm tròn giữa, hủy xác nhận và nhóm không có bản cuối đều có kết quả xác định và được kiểm chứng.
- [x] Mọi OQ còn mở liên quan đến phase được đóng hoặc gắn rõ vào bước phụ thuộc; không ghi “đã chốt” cho nhận định chưa được xác nhận.

**Verification:** Đã review chéo tài liệu và lập ca giấy T24–T34/T39/T40. Tập trạng thái nguồn và kết quả kỳ vọng của nhóm không có Thesis đã chốt theo OQ-031/PDR-011. **Acceptance criteria còn mở** đến khi kiểm chứng thực tế và có xác nhận của người phụ trách sản phẩm/kỹ thuật.

**Dependencies:** `P00-S01`, `P00-S02`.

## Step P00-S04 — Bổ sung truy vết các quyết định mới và xử lý sai lệch

**Tham chiếu:** PDR-055, 065–075; OQ-020/025/033/034; audit 29/11 và 02/12.

**Công việc:**
- [x] Sửa ca giấy T24–T28 và ma trận quyền/xác nhận theo PDR-035/065/066/072; ghi riêng OQ-034(a/c) chưa được chốt. Bằng chứng 02/12: [PHASE-00-RULE-MATRIX.md](PHASE-00-RULE-MATRIX.md), ca biên lệch đúng ngưỡng và ngay dưới ngưỡng.
- [x] Bổ sung ca giấy cho cấu hình hệ số, cận xếp loại, mặc định theo chương trình, ba mốc bắt buộc, giữ chỗ, số SV tối đa, vai trò GV và Trang chủ theo PDR-065–071; gắn ca với G2/G3/G5/G6/G7/G8 và ghi ngoại lệ chưa chốt. *(02/12: ma trận T41–T47.)*
- [x] Truy vết OQ-033(a–f), OQ-034(a–c), OQ-035, trạng thái OQ-025(b/k), quyết định PDR-051/052/055/056/073–075; sửa tác nhân GVHD ở T38. *(02/12: ma trận T38/T48–T49 và bảng OQ/R; đây là lập đặc tả.)*
- [ ] Chủ nghiệp vụ xác nhận phạm vi sửa phiếu CT, quyền xem nhận xét và thang mẫu legacy theo OQ-034; xử lý các xung đột mốc 8, giới hạn nhóm 10 và mặc định khi sao chép đợt. Gắn quyết định và test cho G2/G3/G5/G7.
- [ ] Đồng bộ DESIGN/WORKFLOWS/REPORT_SPEC theo các PDR đã có hiệu lực; lập danh sách khác biệt cần chủ nghiệp vụ xác nhận đối với OQ-020/025/033/034. Theo audit 29/11, R02/R07/R41/R50 được truy vết ở ma trận; cần test hồi quy tại phase thực thi.

**Acceptance criteria:**
- [ ] Ma trận, yêu cầu và checklist dẫn đúng quyết định hiện hành; mọi xung đột chưa được giải quyết có mã OQ, tác động và bước phụ thuộc. Có phê duyệt của chủ nghiệp vụ đối với nội dung cần quyết định.

**Verification:** Review chéo tài liệu, kiểm tra ca giấy và gắn kết quả kiểm chứng API/DB khi các phase thực thi hoàn thành.

**Đối chiếu 12/12 cho S04:** phần copy grading/maxGroupSize đã có PDR-082, không tiếp tục hỏi lại như một quyết định chưa chốt. Còn OQ-033(a) về độ dài mốc và MT05 về ngoại lệ mốc 8/9; MT06/R44 về trần nhóm 10 (không được PDR-082 chốt); OQ-033(e/f) về quyền defaults/vai trò sau mở; MT13 về quyền tab SV cho GV chỉ PB/HĐ. Chủ quyết định PO/BA + Tech lead; A11/A12 nhận ca nghiệm thu P02-S01–S03. OQ-034(a/b/c) còn quyền CT, quyền nhận xét/điểm và thang mẫu legacy cho C03/C07/C09/D09; OQ-033(c), OQ-039–042 còn cho D01/D03–D07. OQ-007 vẫn hậu MVP. P00-S03/S04 chưa đủ AC vì chưa đồng bộ toàn bộ SCOPE/WORKFLOWS/REPORT_SPEC/DESIGN/ma trận và chưa có phê duyệt đầy đủ; không biến code tạm thành quyết định.

**Dependencies:** P00-S01–S03, G0.1; OQ-020/025/033/034.

## Checkpoint CP00 — Cho phép triển khai nghiệp vụ phụ thuộc

- [ ] Quyết định được ghi bằng văn bản và có người chấp thuận.
- [x] Danh sách OQ/R ảnh hưởng từng phase đã được cập nhật.
- [ ] Không còn mâu thuẫn chưa giải quyết trong luồng chuẩn và các ngoại lệ chặn nghiệm thu.

**Kết luận checkpoint:** Rà soát 02/12 tại HEAD `9476c1c` bổ sung P00-S04, ca giấy T41–T49, sửa T24–T28/T38 và truy vết OQ. CP00 vẫn 1/3; OQ-020/025/033/034/035, phê duyệt owner và kiểm chứng API/DB các ca phụ thuộc còn mở. OQ-028/029/030 đã chốt tại PDR-064; OQ-031 đã chốt tại PDR-011. Xem [ma trận Phase 00](PHASE-00-RULE-MATRIX.md).

**Mốc lịch sử:** Audit 18/11 ghi nhận 11/11 công việc lập đặc tả; audit 29/11 mở lại công việc đồng bộ tài liệu, còn 12/18 checkbox. Các số liệu này giữ theo thời điểm audit.
