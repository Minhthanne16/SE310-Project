# PDR-079 · Trang đợt là trung tâm và luồng Giảng viên, Giáo vụ theo mô hình lớp học

- Trạng thái: đã chốt (2026-12-06). Người dùng (Trọng Phúc) rà luồng Giảng viên và Giáo vụ rồi xác nhận "chốt". Phần còn mở nằm ở [OQ-041](../OPEN_QUESTIONS.md) và [OQ-042](../OPEN_QUESTIONS.md) (điều kiện "xác nhận hết" khi xuất điểm).
- Thay một phần: [PDR-071](PDR-071-trang-chu-giao-vu-va-giang-vien.md) (cấu trúc Trang chủ, thẻ đợt mở trang nào); [PDR-070](PDR-070-vai-tro-giang-vien-trong-dot.md) mục 6 và quyết định 2026-11-23 giữ "Giảng viên phản biện", "Hội đồng bảo vệ" của Giáo vụ làm trang chỉ xem; [PDR-068](PDR-068-gv-gui-de-tai-kem-sinh-vien-giu-cho.md) mục 1 (cách Giảng viên chọn Sinh viên giữ chỗ: từ ô nhập mã sang ô chọn trong danh sách của đợt; các mục 2–5 giữ nguyên); [PDR-048](PDR-048-cong-bo-de-tai-o-chi-tiet-dot.md) mục 1 và 9 phần xuất (nút "Xuất danh sách" ở tab Đề tài, gộp vào "Xuất hồ sơ đợt" từ 2026-12-06); [PDR-078](PDR-078-bang-diem-va-phan-bo-diem.md) phần hai nút xuất bảng điểm ở Thống kê (gộp vào "Xuất hồ sơ đợt" từ 2026-12-06).
- Bổ sung: [PDR-038](PDR-038-an-thong-bao-da-gui-chi-voi-nguoi-gui.md) (thông báo của đợt vẫn ẩn phía người gửi), [PDR-048](PDR-048-cong-bo-de-tai-o-chi-tiet-dot.md) (công bố danh sách ở tab Đề tài giữ nguyên; cách chặn công thức), [PDR-078](PDR-078-bang-diem-va-phan-bo-diem.md) (cách ghi số, ngày, chặn công thức; phân bố điểm ở Thống kê giữ nguyên), [PDR-077](PDR-077-nhac-han-va-nhac-thu-cong-trong-dot.md) (nút nhắc thủ công), [PDR-056](PDR-056-thong-bao-thao-tac-bang-toast.md), [PDR-075](PDR-075-che-do-chi-xem-va-chinh-sua.md).
- Giữ nguyên: luồng yêu cầu chỉnh sửa ([PDR-057](PDR-057-de-cuong-va-yeu-cau-chinh-sua.md), [PDR-060](PDR-060-nhan-xet-va-yeu-cau-chinh-sua-giua-ky-cuoi-ky.md)).

## Bối cảnh

Người dùng chưa ưng năm điểm ở luồng hiện tại:

1. Thẻ đợt ở Trang chủ Giáo vụ mở `/giao-vu?dot={id}`: trang đơn sơ, trùng với Chi tiết đợt `/giao-vu/dot/{id}` và đường dẫn dễ nhầm.
2. Chi tiết đợt chưa có mục Thông báo của đợt, chưa tạo được thông báo trong đợt.
3. Giảng viên chưa xem được chi tiết đợt như Giáo vụ nên việc gửi đề tài thiếu tự nhiên.
4. Các trang con "Giảng viên phản biện", "Hội đồng bảo vệ", "Kết quả" của Giáo vụ thừa vì không có tương tác riêng.
5. Form gửi đề tài của Giảng viên chưa cho điền Sinh viên; Giảng viên không biết Sinh viên nào thuộc đợt.

## Mô hình chung

Như một lớp học: Giáo vụ quản lý các đợt khóa luận; Giảng viên hướng dẫn các nhóm đề tài trong đợt. Mọi thao tác gắn với một đợt cụ thể, và mỗi đợt có đúng một trang cho mỗi vai trò (`/giao-vu/dot/{id}` cho Giáo vụ, `/gv/dot/{id}` cho Giảng viên).

## Quyết định: Giáo vụ

1. **Mỗi đợt một trang duy nhất `/giao-vu/dot/{id}`.** Bấm thẻ đợt ở Trang chủ đi thẳng vào đó. Bỏ hẳn `/giao-vu?dot=` (trang "Chi tiết đợt" kiểu Trang chủ cũ). Mục "Đợt khóa luận" dùng để tạo, sao chép và quản lý đợt.
2. **Trang chủ Giáo vụ là lối vào, gồm ba khối:**
   - **Cần xử lý:** bất thường của mọi đợt. Giữ bảy loại của PDR-071 (`LecturerBelowMin`, `LecturerAboveMax`, `StudentsWithoutGroup`, `TopicsWithoutReviewer`, `TopicsWithoutCouncil`, `CouncilConflicts`, `MilestoneMissing`), thêm ba loại: nộp trễ, lệch điểm, giữ chỗ sắp hết hạn (ba loại này có trong danh sách tạm ở PDR-071 mục 2 nhưng chưa làm). Bấm dòng mở trang đợt đúng tab, đã lọc sẵn. Việc chỉ cần một nút (Gửi nhắc Giảng viên dưới mức tối thiểu, nhắc Sinh viên chưa có nhóm) làm ngay trên dòng ở Trang chủ, theo quy tắc nhắc thủ công của PDR-077 mục 5.
   - **Mới cập nhật:** khoảng 10 dòng, chỉ gồm sự kiện có thể dẫn tới việc của Giáo vụ (Giảng viên gửi xong đề tài, nhóm hủy đăng ký, hội đồng nhập đủ điểm tức sẵn sàng xác nhận, đề xuất bị từ chối…). Đây không phải dòng thời gian của mọi sự kiện. Bấm dòng mở đúng chỗ trong trang đợt. Danh sách sự kiện chính xác còn mở ở OQ-041.
   - **Thẻ đợt:** số liệu nhanh như PDR-071; ô "đã có điểm" và "có lệch" phải là số thật lấy từ dữ liệu.
3. **Trang đợt thêm tab "Thông báo":** danh sách thông báo của đợt và ô soạn. Giáo vụ gửi cho **toàn bộ đợt** (mọi Sinh viên và Giảng viên của đợt), kiểu "loa phường"; không chọn nhóm hay cá nhân. Quy tắc ẩn phía người gửi theo PDR-038.
4. **Nút "Xuất hồ sơ đợt"** ở trang đợt, bấm được bất cứ lúc nào, nhưng phần điểm và báo cáo cuối kỳ chỉ xuất khi đã xác nhận hết đề tài của đợt (quyết định 14:41 ngày 2026-12-06, xem dưới; thay ý "Excel ghi rõ điểm chưa công bố"). Tải về một tệp `.zip` (hoặc `.xlsx` khi chỉ chọn sheet, xem bên dưới) gồm các phần được chọn:
   - **Một tệp Excel, bốn sheet:**
     1. *Đề tài:* mỗi dòng một đề tài: mã, tên đề tài, thành viên (mã và họ tên SV1, SV2… theo số Sinh viên tối đa mỗi nhóm của đợt, PDR-069), GVHD, GVPB, tên hội đồng, trạng thái, tên tệp bản cuối, điểm khóa luận và xếp loại của từng Sinh viên.
     2. *Điểm chi tiết:* mỗi dòng một Sinh viên: mã đề tài, mã và tên Sinh viên, điểm HD, PB, CT, TK, điểm KL, xếp loại, đã công bố hay chưa.
     3. *Hội đồng:* mỗi dòng một hội đồng: tên, Chủ tịch, Thư ký, ngày, giờ, phòng, số đề tài, danh sách mã đề tài.
     4. *Giảng viên:* mỗi dòng một Giảng viên của đợt: mã, họ tên, vai trò HD/PB/HĐ (tick), số đề tài hướng dẫn, số đề tài phản biện, các hội đồng tham gia.
   - **Thư mục tệp:** mỗi đề tài một thư mục con, chỉ chứa bản khóa luận cuối đã chốt (PDF).
   - Gộp và thay các tệp CSV lẻ hiện có (`topics.csv`, `registrations.csv`, `grades.csv`). Cách ghi số, ngày và chặn công thức `=`, `+`, `-`, `@` theo PDR-078 và PDR-048.
   - **Gộp mọi chức năng xuất (cập nhật 2026-12-06):** bỏ nút "Xuất danh sách" ở tab Đề tài (PDR-048) và nút xuất bảng điểm CSV/Excel ở Thống kê (PDR-078); Thống kê chỉ còn dòng chỉ dẫn "Xuất ở trang đợt › Xuất hồ sơ đợt". Giáo vụ **chọn nội dung xuất**. Popup "Xuất hồ sơ đợt" (đề xuất tạm, chưa có trong quyết định của người dùng): các ô tick *Sheet Đề tài*, *Sheet Điểm chi tiết*, *Sheet Hội đồng*, *Sheet Giảng viên*, *Thư mục PDF bản khóa luận cuối*; mặc định tick tất cả; phải chọn ít nhất một mục (không chọn thì nút Xuất bị khóa); chỉ chọn sheet mà không chọn PDF thì tải thẳng `ho-so-dot-{ten-dot}.xlsx`, có chọn PDF thì tải `ho-so-dot-{ten-dot}.zip`.
   - **Điều kiện khóa (quyết định 14:41 ngày 2026-12-06, đóng OQ-041(h)):** mục *Sheet Điểm chi tiết* (kéo theo phần điểm trong sheet Đề tài) và mục *Thư mục PDF bản khóa luận cuối* (báo cáo cuối kỳ) **chỉ xuất khi MỌI đề tài của đợt đã Đã xác nhận hoặc Đã hoàn tất**. Còn đề tài chưa xác nhận thì hai mục bị khóa: ô tick mờ, ghi lý do kèm số đề tài chưa xác nhận và liên kết sang tab Đề tài lọc đúng các đề tài đó. Sheet Hội đồng, sheet Giảng viên và sheet Đề tài phần không điểm vẫn xuất được; không chọn mục nào thì nút Xuất vẫn khóa. Bỏ khả năng xuất điểm "tạm"; không ghi điểm đề tài chưa xác nhận vào Excel.
   - **Backend chặn thật:** API xuất trả **409 Conflict** kèm số và danh sách đề tài chưa xác nhận khi yêu cầu có điểm hoặc PDF mà đợt chưa xác nhận hết; không chỉ ẩn nút ở giao diện. Yêu cầu chỉ gồm các mục không điểm vẫn thành công.
   - **Giả định tạm, chưa chốt (OQ-042):** đề tài "Không có nhóm" và "Không đủ điều kiện công bố" không tính là chưa xác nhận vì không có điểm để xác nhận. Các chi tiết khác (đề tài đã hủy, đợt không còn đề tài có điểm, nội dung 409) cũng còn mở ở OQ-042.
   - **Quan hệ với PDR-078:** phân bố điểm ở Thống kê (PDR-078 mục 1, mục 7) vẫn chỉ tính đề tài Đã xác nhận hoặc Đã hoàn tất; phần điểm của hồ sơ đợt cùng nguyên tắc nhưng chặt hơn (phải xác nhận hết mới xuất).
5. **Sidebar Giáo vụ còn:** Trang chủ, Đợt khóa luận, Phiếu đánh giá, Người dùng, Đề tài, Thống kê. Bỏ "Giảng viên phản biện", "Hội đồng bảo vệ", "Kết quả", "Gửi thông báo". Việc phân công phản biện, xếp hội đồng, xác nhận và công bố kết quả làm trong trang đợt (tab Đánh giá, tab Đề tài). Các route `/giao-vu/phan-bien`, `/giao-vu/hoi-dong`, `/giao-vu/ket-qua`, `/giao-vu/thong-bao/gui` bỏ; liên kết cũ chuyển hướng về đâu còn mở ở OQ-041(g).

## Quyết định: Giảng viên

1. **Thẻ đợt ở Trang chủ Giảng viên mở trang đợt của Giảng viên `/gv/dot/{id}`**, gồm năm tab:
   1. *Tổng quan:* mốc và Gantt của đợt, hạn gửi đề tài, số đề tài của mình so với mức tối thiểu–tối đa, vai trò của mình trong đợt (HD/PB/HĐ).
   2. *Đề tài của tôi:* đề tài mình gửi trong đợt và nút "Gửi đề tài" (đợt gắn sẵn).
   3. *Sinh viên:* danh sách Sinh viên của đợt, ai đã có nhóm, ai chưa, ai đang được giữ chỗ.
   4. *Đề xuất từ SV:* đề xuất của đợt này gửi tới mình.
   5. *Thông báo:* đọc thông báo của đợt; Giảng viên gửi thông báo cho tất cả nhóm mình hướng dẫn trong đợt, hoặc chọn một vài nhóm.
2. **Trang "Đề tài đang hướng dẫn"** (route `/gv/dang-huong-dan`) thay "Đề tài của tôi" và "Hướng dẫn" trên sidebar, thay bảng tính Giảng viên tự lập để theo dõi nhiều chương trình (Đồ án 1, Đồ án 2, NCKH, KLTN…):
   - Gom mọi đợt và chương trình đang tham gia; lọc theo chương trình và theo đợt.
   - Mỗi dòng một nhóm/đề tài. Cột: chương trình, đợt, đề tài, thành viên, các chặng nộp (đề cương, giữa kỳ, cuối kỳ, bản cuối) với trạng thái đã nộp / trễ / chưa nộp có màu và ngày, điểm.
   - Mỗi dòng có huy hiệu **"Mới"** (số sự kiện Giảng viên chưa xem: nộp bản mới, nộp lại theo yêu cầu, gửi đề xuất) và số yêu cầu chỉnh sửa đang mở (ví dụ "2 yêu cầu chờ").
   - Bấm dòng mở **side panel bên phải:** tiến độ các chặng, yêu cầu chỉnh sửa đang mở, khoảng 5 sự kiện mới nhất, nút "Mở không gian đề tài" và "Gửi thông báo cho nhóm". Việc thật (duyệt đề cương, đóng yêu cầu, chấm điểm) vẫn làm ở không gian đề tài.
3. **Luồng yêu cầu chỉnh sửa (RevisionRequest) đã code giữ nguyên:** Giảng viên ghi yêu cầu; Sinh viên nộp bản mới gắn với yêu cầu; chỉ Giảng viên đóng yêu cầu. Không thêm nút Sinh viên tự tick hoàn thành.
4. **Form gửi đề tài có ô chọn Sinh viên** (thay ô nhập mã của PDR-068 mục 1):
   - Tìm theo mã hoặc tên, chỉ gợi ý Sinh viên thuộc đợt.
   - Mỗi dòng gợi ý hiện trạng thái: *chưa có nhóm* (chọn được); *đang được giữ chỗ ở đề tài khác* (chọn được, kèm cảnh báo); *đã có nhóm* (không chọn được).
   - Tối đa bằng số Sinh viên mỗi nhóm của đợt (PDR-069).
   - Sinh viên vẫn phải xác nhận giữ chỗ theo PDR-068 mục 2–5 (email hoặc trong ứng dụng; từ chối hoặc hết hạn thì trả chỗ, Giảng viên được báo).
5. **Sidebar Giảng viên:** Trang chủ, Đề tài đang hướng dẫn, Đề xuất từ SV, Phản biện, Hội đồng. Bỏ "Đề tài của tôi", "Hướng dẫn" (gộp vào Đề tài đang hướng dẫn), "Lịch sử đề tài" (trang trống), "Gửi thông báo" (đã vào trang đợt và side panel). Route `/gv/de-tai`, `/gv/huong-dan`, `/gv/lich-su`, `/gv/thong-bao/gui` bỏ; đích chuyển hướng còn mở ở OQ-041(g).

## Ngoài phạm vi

- Giáo vụ gửi thông báo cho cá nhân hoặc nhóm nhỏ.
- Sinh viên tự tick hoàn thành yêu cầu chỉnh sửa.
- Dòng thời gian mọi sự kiện; thống kê đầy đủ trên Trang chủ.
- Phía Sinh viên (làm ở vòng sau).
- Đưa đề cương và báo cáo giữa kỳ vào tệp zip (chỉ bản khóa luận cuối).

## Lưu ý thiết kế cho canvas (người dùng dặn 2026-12-06)

- Ngày dùng định dạng `dd/mm/yyyy` ở mọi nơi.
- Hạn chế khung lồng nhau: ví dụ card "Danh sách hội đồng" có viền mà bên trong lại có ô trạng thái trống viền đứt khúc là thừa một lớp khung. Empty state, danh sách, khối con trong card không thêm viền hay khung riêng.
- Sửa padding của combobox/select để mũi tên chevron không lệch: đủ `padding-right`, chevron canh giữa dọc, cách mép phải đều.
- Giữ quy tắc 2026-11-23: danh sách gọn; chi tiết và sửa mở trong pop-up, expand card hoặc side panel; dùng chung component giữa trang lẻ và tab.

## Quyết định áp dụng khi ghi tài liệu (không có trong lời chốt, cần xác nhận nếu muốn đổi)

- Route trang mới là `/gv/dang-huong-dan` (không tái dùng `/gv/de-tai`, để không lẫn với trang tổng hợp cũ).
- Phần xuất hồ sơ đợt ghi chung trong PDR này, không tách PDR riêng.
- Tên tệp `ho-so-dot-{ten-dot}.zip` (chỉ chọn sheet thì `ho-so-dot-{ten-dot}.xlsx`), trong zip có `ho-so-dot.xlsx` và thư mục `tep/{ma-de-tai}/` (tạm, OQ-041(d)).

## Hệ quả

- Backend: API xuất hồ sơ đợt (zip hoặc xlsx, Excel bốn sheet; trả 409 kèm số và danh sách đề tài chưa xác nhận khi yêu cầu có điểm hoặc PDF mà đợt chưa xác nhận hết); API thông báo theo đợt (Giáo vụ gửi toàn đợt, Giảng viên gửi theo nhóm trong đợt); API nguồn dữ liệu "Mới cập nhật" và bộ đếm "chưa xem" theo Giảng viên; thêm ba loại bất thường; API danh sách Sinh viên của đợt cho Giảng viên kèm trạng thái nhóm/giữ chỗ.
- Frontend: Trang chủ Giáo vụ, trang đợt (tab Thông báo, nút xuất), `/gv/dot/{id}`, `/gv/dang-huong-dan` và side panel, form gửi đề tài có ô chọn Sinh viên; gỡ trang và route cũ nêu trên. Danh sách việc ở [MVP-COMPLETION-PLAN](../plan/MVP-COMPLETION-PLAN.md).
- Kiểm thử: quyền (Giảng viên chỉ thấy đợt mình tham gia và nhóm mình hướng dẫn; chỉ Giáo vụ xuất hồ sơ và gửi toàn đợt); xuất khi đợt còn đề tài chưa xác nhận (mục không điểm thành công; yêu cầu có điểm hoặc PDF trả 409, kể cả gọi API trực tiếp; đề tài Không có nhóm/Không đủ điều kiện công bố không chặn theo giả định tạm OQ-042); chọn Sinh viên theo ba trạng thái; huy hiệu Mới tăng và giảm đúng.

**Đã triển khai 2026-12-06 (P1, nhánh `phuc`):** sidebar Giáo vụ còn Trang chủ, Đợt khóa luận, Phiếu đánh giá, Người dùng, Đề tài, Thống kê; thẻ đợt ở Trang chủ Giáo vụ là liên kết tới `/giao-vu/dot/{id}`; `/giao-vu?dot=` và các route `phan-bien`, `hoi-dong`, `ket-qua`, `thong-bao/gui` chuyển hướng bằng `legacyGiaoVuTarget` (OQ-041(g): tạm dùng bảng mặc định). Kiểm chứng: typecheck, lint, format:check, build đạt; `npm test` 688/689 (timeout `xlsx.test.ts` do tải máy, chạy riêng đạt); `dotnet test` 556 đạt, 41 bỏ qua. Đã tick dòng 1 G8.5; dòng "bỏ … khỏi sidebar" chờ P5.

**Đã triển khai 2026-12-06 (P5, nhánh `phuc`):** tab Thông báo ở `/giao-vu/dot/{id}?tab=thong-bao` dùng `NoticePanel` chung (Giáo vụ gửi `audience: "all"`; `mode="lecturer"` gửi `topicIds`, đang dùng ở `/gv/thong-bao/gui` tới P7); ô soạn khóa kèm lý do ở đợt Nháp và Kết thúc (OQ-041(f): tạm theo phương án mặc định); `/giao-vu/thong-bao/gui?dot=` chuyển tới tab này. Không đổi API. Danh sách "Thông báo của đợt" lọc Tất cả (mọi bài của đợt kèm người gửi, ngày) / Tôi đã gửi (nút Ẩn theo PDR-038), chốt G5 06/12; `GET /api/notifications/posts` trả mọi bài của đợt cho Giáo vụ khi `source` khác `mine` (trước đây Giáo vụ chỉ thấy bài mình gửi).

**Đã triển khai 2026-12-06 (P3, nhánh `phuc`):** khối Cần xử lý thêm `LateSubmissions` (OQ-041(c): tạm, bản mới nhất của chặng nộp trễ mà GVHD chưa nhận xét/duyệt) và `ScoreDeviation`; khai báo `ReservationExpiring` (tính ở P9c). `AttentionAlertDto.action` (`RemindStudents`, `RemindLecturers`) cho nút nhắc trên dòng, gọi endpoint PDR-077 sẵn có. `RoundOverviewDto.topicsScored`/`topicsWithDeviation` là số thật. Tab Đề tài nhận `?loc=nop-tre|lech-diem|chua-xac-nhan` và `?topic={id}`; `TopicDto.lateUnreviewed` (danh sách đề tài của đợt) dùng chung cho dòng nộp trễ và bộ lọc.

**Đã triển khai 2026-12-06 (P4, nhánh `phuc`):** khối "Mới cập nhật" lấy từ `GET /api/statistics/overview` (trường `feed`), không thêm bảng hay endpoint. OQ-041(a) vẫn mở, đang dùng phương án tạm: bốn loại (Giảng viên gửi đề tài, gom theo giảng viên/đợt/ngày; Nhóm hủy ghi danh; Đề xuất bị từ chối; Đề tài đã nhập đủ điểm, sẵn sàng xác nhận), giữ 7 ngày (riêng "đủ điểm" còn tới khi xác nhận), tối đa 10 dòng, chỉ đợt đang diễn ra. Trang chủ hiện 5 dòng, nút "Xem thêm"; giờ `dd/mm/yyyy HH:mm` giờ Việt Nam.

**Đã triển khai 2026-12-06 (P6a backend, nhánh `phuc`):** `GET /api/rounds/{id}/export?sections=topics,scores,councils,lecturers,files`, chỉ Giáo vụ (401/403/404; 400 khi `sections` rỗng, sai hoặc trùng). Không có `files` trả `ho-so-dot-{slug}.xlsx`, có `files` trả `ho-so-dot-{slug}.zip` gồm `ho-so-dot.xlsx` (khi có chọn sheet) và `tep/{mã đề tài}/{tên tệp}` của bản khóa luận đã chốt; đề tài chưa có bản cuối không có thư mục, tệp không đọc được ghi vào `tep/_khong-doc-duoc.txt` (OQ-041(d): tạm). `scores` hoặc `files` khi đợt còn đề tài chưa xác nhận, hoặc chưa có đề tài nào xác nhận, trả 409 `{ success: false, message, data: { unconfirmedCount, topics[≤50] } }`; luật "chưa xác nhận" ở `ExportRules` (OQ-042: tạm). Sheet Đề tài chỉ có cột Điểm KL/Xếp loại khi đã xác nhận hết. Mọi ô ghi kiểu chuỗi, chặn công thức (`ExcelCell.Safe`), điểm dấu chấm (G3 mặc định), ngày `dd/MM/yyyy`. Excel tự ghi bằng `System.IO.Compression`, không thêm gói (G4). Mỗi lần xuất ghi `RoundAuditEntry` "DossierExported" kèm các mục. CSV cũ ở Thống kê còn giữ tới P6b.

**Đã triển khai 2026-12-06 (P6b frontend, nhánh `phuc`):** nút "Xuất hồ sơ đợt" ở đầu trang đợt (mọi trạng thái), popup chọn năm mục theo canvas; khi còn đề tài chưa xác nhận (hoặc chưa có đề tài nào xác nhận) thì ô Điểm chi tiết và PDF bị khóa kèm lý do và liên kết tới tab Đề tài lọc `chua-xac-nhan`; 409 giữ popup và hiện lại lý do. Bỏ "Xuất danh sách" ở tab Đề tài và các nút CSV/Excel ở Thống kê (thay bằng dòng chỉ dẫn), xóa ba endpoint CSV lẻ ở `StatisticsController`.

**Đã triển khai 2026-12-07 (P7, nhánh `phuc`):** trang `/gv/dot/{id}` năm tab (Tổng quan, Đề tài của tôi, Sinh viên, Đề xuất từ SV, Thông báo); `GET /api/rounds/{id}/students/status` chỉ Giảng viên hướng dẫn của đợt (G2 mặc định: vai trò khác 403, không tham gia 404; nhóm của Giảng viên khác chỉ hiện "Đã có nhóm"); thẻ đợt ở Trang chủ Giảng viên mở trang này, `/gv?dot=` chuyển hướng; thông báo hệ thống gửi Giảng viên trỏ `/gv/dot/{id}`; bỏ trang `/gv/thong-bao/gui` (chuyển về `/gv`) và mục sidebar "Gửi thông báo". Trạng thái "Đang được giữ chỗ" chờ P9.

**Đã triển khai 2026-12-07 (P8, nhánh `phuc`):** trang "Đề tài đang hướng dẫn" `/gv/dang-huong-dan` và side panel; huy hiệu Mới đếm sự kiện nộp bản mới/nộp lại/gửi đề xuất của người khác sau lần xem cuối (bảng `TopicSeenMarkers`, migration `AddTopicSeenMarkers`); OQ-041(b) vẫn mở, đang dùng phương án tạm: theo đề tài và GVHD, đánh dấu khi mở side panel hoặc không gian đề tài. Sidebar Giảng viên theo canvas (hai nhóm), route cũ chuyển hướng (OQ-041(g) tạm).

**Đã triển khai 2026-12-07 (P9, nhánh `phuc`):** form gửi đề tài có ô chọn Sinh viên (ba trạng thái, tối đa số SV mỗi nhóm, cảnh báo khi SV đang được giữ chỗ ở đề tài khác), tab Sinh viên hiện "Đang được giữ chỗ"; giữ chỗ theo PDR-068 (xem ghi chú ở PDR-068); dòng Cần xử lý "giữ chỗ sắp hết hạn" có dữ liệu thật.

## Bổ sung quyền tab Sinh viên — 13/12/2026

Người dùng xác nhận: Giảng viên tham gia đợt với bất kỳ vai trò Hướng dẫn, Phản biện hoặc Hội đồng đều được xem tab Sinh viên và danh sách trạng thái nhóm của Sinh viên trong đợt. `GET /api/rounds/{id}/students/status` áp dụng cùng quyền đọc này. Mã đề tài trong danh sách chỉ hiện cho nhóm do chính Giảng viên đó hướng dẫn; nhóm khác chỉ hiện trạng thái, không mở thêm quyền gửi đề tài, duyệt đề xuất hoặc giữ chỗ cho vai trò Phản biện/Hội đồng. Giảng viên không tham gia đợt vẫn nhận 404; tài khoản không phải Giảng viên nhận 403.

**Cập nhật 2026-12-19 ([PDR-089](PDR-089-luong-sinh-vien-landing-trang-dot.md)):** phần "Phía Sinh viên (làm ở vòng sau)" nay nằm ở PDR-089 (landing làm không gian làm việc, trang đợt `/sv/dot/{id}`, sidebar còn hai mục).
