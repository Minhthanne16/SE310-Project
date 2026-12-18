# PDR-087 — Làm tròn một chữ số và điểm thành phần lẻ đến 0,5

Ngày: 2026-12-17. Trạng thái: áp dụng. Nguồn: [Quy định KLTN của UIT, QĐ 159/QĐ-ĐHCNTT, Điều 13](https://daa.uit.edu.vn/sites/daa/files/202410/159-qd-dhcntt_05-03-2024_ban_hanh_quy_dinh_kltn.pdf). Người quyết định: người phụ trách sản phẩm, 2026-12-17 (OQ-044 a, b).

## Quyết định

1. Điểm tổng (Điểm KL) làm tròn nửa lên **một chữ số thập phân** (`ThesisScore.Calculate`, `ResultRules.Final`), hiển thị luôn đủ một chữ số (`9.0`, `7.1`). Thay phần làm tròn hai chữ số của PDR-008.
2. Điểm thành phần của một phiếu (thang 10) **làm tròn nửa lên về bội số của 0,5** khi lưu (`ScoreRules.ToHalfPoint`); giao diện xem trước dùng cùng quy tắc (`toHalfPoint`).
3. Lệch điểm vẫn xét trên trung bình có hệ số chưa làm tròn (PDR-066, PDR-007 giữ nguyên).
4. Độ lệch hiển thị vẫn hai chữ số (`2.33`); điểm trung bình thống kê giữ hai chữ số.

5. Điểm CBPB **dưới 5** chỉ gửi thông báo trong hệ thống cho Giáo vụ (một lần khi điểm vừa xuống dưới 5), không chặn luồng chấm (OQ-044 c). Xử lý tiếp theo QĐ 159 Điều 13 do Khoa thực hiện ngoài hệ thống.
6. Điểm lệch: giữ PDR-007 (chặn xác nhận tới khi sửa phiếu) (OQ-044 d).
7. Đợt tạo mới mặc định mức tối đa **10 đề tài mỗi GVHD** (`RoundRules.DefaultLecturerLoadMax`, QĐ 159 Điều 4); vẫn chỉ cảnh báo như BUSINESS_RULES, Giáo vụ đổi được theo đợt. Không thêm trường học vị và quy tắc 1/3 thành viên ngoài (OQ-044 e, f).

## Hệ quả

- Điểm biên đổi: ví dụ 4,96 trước đây là Không đạt, nay làm tròn thành 5,0 (Trung bình). Cận xếp loại của đợt (PDR-065) so với điểm đã làm tròn.
- Điểm đã lưu trước đây không được ghi lại; phép làm tròn áp dụng khi tính Điểm KL lúc đọc.
- Hạng mục con của mẫu phiếu vẫn nhận tối đa hai chữ số thập phân; chỉ điểm thành phần quy về 0,5.
