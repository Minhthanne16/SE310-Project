# PDR-065: Cấu hình điểm theo đợt (hệ số, ngưỡng lệch, xếp loại)

## Trạng thái

Đã chấp nhận theo xác nhận trực tiếp của người dùng ngày 2026-11-23. Thay công thức cố định `(CTHĐ + TKHĐ + 2 × CBHD + 2 × CBPB) / 6` (quyết định 07/10, BUSINESS_RULES, [PDR-008](PDR-008-lam-tron-diem-tong.md) phần bối cảnh). Quy tắc làm tròn của PDR-008 giữ nguyên.

Cập nhật 2026-12-01 theo yêu cầu trực tiếp của người dùng (canvas đã duyệt, tab Đánh giá > Cấu hình điểm): **cận dưới các mức xếp loại cấu hình được** theo đợt (trước đây màn hình chỉ hiển thị bảng cố định); tên mức giữ cố định.

## Bối cảnh

Công thức điểm khóa luận đang cố định cho mọi đợt và mọi chương trình (VB1, VB2, Thạc sĩ). Quy định của khoa có thể thay đổi theo chương trình hoặc theo năm, nên Giáo vụ cần đặt hệ số, ngưỡng lệch và bảng xếp loại cho từng đợt.

## Quyết định

1. **Nơi cấu hình:** tab Đánh giá của Chi tiết đợt. Cấu hình gồm:
   - bốn hệ số `hCT`, `hTK`, `hHD`, `hPB`: số nguyên từ 0 trở lên, tổng lớn hơn 0;
   - ngưỡng lệch điểm (thang 10, dùng ở [PDR-066](PDR-066-lech-diem-so-voi-diem-khoa-luan.md));
   - cận dưới của bốn mức xếp loại Xuất sắc, Giỏi, Khá, Trung bình (mục 4).
   Màn hình hiện công thức xem trước, ví dụ `(CTHĐ + TKHĐ + CBHD×2 + CBPB×2) / 6`.
2. **Giá trị điền sẵn khi tạo đợt:** nếu chương trình của đợt đã có cấu hình mặc định (mục 5) thì dùng cấu hình đó; nếu chưa, dùng mặc định hệ thống: hệ số 1 : 1 : 2 : 2, ngưỡng lệch 2,00, xếp loại ở mục 4.
3. **Công thức:** `Điểm KL = (hCT×CTHĐ + hTK×TKHĐ + hHD×CBHD + hPB×CBPB) / (hCT + hTK + hHD + hPB)`, tính từ điểm thành phần gốc rồi làm tròn hai chữ số theo PDR-008 (không cấu hình). Chỉ tính khi đủ bốn điểm.
4. **Xếp loại** so với Điểm KL đã làm tròn, theo cận của đợt, mỗi mức từ cận dưới của nó đến dưới cận dưới của mức cao hơn kế tiếp. Tên mức cố định, Giáo vụ chỉ sửa cận dưới; `Không đạt` là mọi điểm dưới cận Trung bình. Mặc định:

   | Mức | Mặc định |
   | --- | --- |
   | Xuất sắc | 9,00 – 10,00 |
   | Giỏi | 8,00 – dưới 9,00 |
   | Khá | 7,00 – dưới 8,00 |
   | Trung bình | 5,00 – dưới 7,00 |
   | Không đạt | dưới 5,00 (phải bảo vệ lại hoặc làm lại đề tài) |

   Điểm đạt là từ cận Trung bình trở lên (mặc định 5,00); ví dụ với cận mặc định, 6,95 là Trung bình. Mỗi cận nằm trong 0–10, tối đa hai chữ số thập phân, và giảm dần nghiêm ngặt: Xuất sắc > Giỏi > Khá > Trung bình. Giao diện và máy chủ cùng kiểm tra.
5. **Khóa và mặc định theo chương trình:** chỉ sửa được khi đợt còn `Nháp`; mở đợt thì khóa toàn bộ cấu hình điểm. Khi Giáo vụ lưu cấu hình, hệ thống hỏi có lưu làm mặc định cho chương trình của đợt không. Mặc định chương trình chỉ áp cho đợt tạo sau, không đổi đợt đã có. Cận xếp loại theo đúng vòng đời này; đợt và mặc định chương trình có từ trước nhận 9 / 8 / 7 / 5. `PUT /api/rounds/{id}/grading` nhận `excellentMin`, `goodMin`, `fairMin`, `averageMin` là trường tùy chọn: không gửi thì giữ giá trị đang lưu; thứ tự giảm dần được kiểm trên bộ đã gộp (400 nếu sai).

## Hệ quả

- Đợt lưu bản sao cấu hình riêng; điểm, kết quả và file xuất của đợt luôn dùng cấu hình của đợt đó. Không có tính lại điểm vì cấu hình bị khóa trước khi có phiếu.
- Kiểm thử: tổng hệ số bằng 0, hệ số âm hoặc lẻ, cận xếp loại không giảm dần, ngoài 0–10 hoặc quá hai chữ số thập phân, sửa sau khi mở đợt (409), lưu và không lưu mặc định chương trình, đợt mới của chương trình có và chưa có mặc định, biên 4,99/5,00/6,95/7,00/8,99/9,00.
- Quy trình "bảo vệ lại hoặc làm lại đề tài" khi Không đạt chưa được đặc tả; xem [OQ-033](../OPEN_QUESTIONS.md).

## Trạng thái triển khai

- **2026-11-23:** Đã triển khai hoàn chỉnh trên nhánh `feat/giao-vu-23-11`:
  - Backend (A1): entity `RoundGradingConfig`, `ProgramRoundDefaults`, `ThesisScore.Calculate` có hệ số, `ThesisGrade.Classify`, API cấu hình điểm và mặc định chương trình, migration `AddRoundGradingConfigAndGroupSize`, 14 tests đạt.
  - Frontend (A5): `RoundEvaluationTab` với 4 mục con lưu URL qua param `muc`, `GradingConfigSection` gồm 4 hệ số, ngưỡng lệch, ví dụ tính điểm động, quy định làm tròn và bảng xếp loại chỉ đọc, checkbox lưu làm mặc định theo chương trình, banner khóa khi đợt không Nháp.
- **2026-12-01:** cận xếp loại cấu hình được: cột mới trên `ThesisRounds` và `ProgramRoundDefaults` (migration `AddRoundGradeBounds`, chưa áp lên database nào), `ThesisGrade.Classify` nhận cấu hình của đợt, bốn ô cận trong khối Cấu hình điểm. Sau khi nhập main (P07), kết quả đề tài và thẻ điểm của sinh viên đã dùng cận của đợt (`ThesisGrade.Classify(điểm, cấu hình đợt)`); thống kê và file xuất xếp loại khi làm cũng phải dùng cận của đợt.

> Ghi chú 2026-12-06: các số điểm ở trên viết dấu phẩy theo văn bản gốc; hiển thị trên giao diện và file xuất bằng dấu chấm (`9.00`) theo [DESIGN 02](../DESIGN/02-thiet-ke-dung-chung.md).
