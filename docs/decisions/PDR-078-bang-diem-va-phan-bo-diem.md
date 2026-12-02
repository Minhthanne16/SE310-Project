# PDR-078 · Bảng điểm xuất và phân bố điểm ở Thống kê

- Trạng thái: đã chốt (2026-12-02). Người dùng chọn phạm vi, cột và cách chia phân bố khi làm P08-S02; không lấy từ canvas.
- Liên quan: [PDR-008](PDR-008-lam-tron-diem-tong.md), [PDR-049](PDR-049-vong-doi-ket-qua-theo-nhom-de-tai.md), [PDR-065](PDR-065-cau-hinh-diem-theo-dot.md), [PDR-072](PDR-072-phieu-diem-theo-sinh-vien.md), [DESIGN/03 · Thống kê](../DESIGN/03-dac-ta-man-hinh.md#thống-kê), [Phase 08](../plan/phase-08-thong-bao-bao-cao-va-hoan-thien.md).

## Quyết định

1. **Phạm vi:** bảng điểm và phân bố điểm chỉ gồm đề tài **Đã xác nhận** hoặc **Đã hoàn tất** của đợt đang chọn. Đề tài Đang cho điểm, Đã cho điểm, Có lệch điểm và Không đủ điều kiện công bố không được tính. Sau khi Giáo vụ xác nhận, phiếu bị khóa (PDR-072), nên điểm xuất ra trùng với kết quả đã xác nhận. Hủy xác nhận thì đề tài rời bảng điểm cho tới khi được xác nhận lại.
2. **Mỗi sinh viên một dòng**, sắp theo mã đề tài rồi theo thứ tự nhóm (đại diện trước). Cột: MSSV, Họ tên, Lớp, Mã đề tài, Tên đề tài, GV hướng dẫn, GV phản biện, Hội đồng, CTHĐ, TKHĐ, CBHD, CBPB, Điểm KL, Xếp loại, Trạng thái, Ngày xác nhận, Ngày công bố.
3. **Cách ghi:** điểm thành phần là điểm phiếu quy về thang 10, Điểm KL và xếp loại theo PDR-008/065; số ghi tối đa hai chữ số thập phân, dấu phẩy thập phân (`8,33`). Ngày giờ theo giờ Việt Nam `dd/MM/yyyy HH:mm`; chưa công bố thì để trống Ngày công bố.
4. **Quyền:** chỉ Giáo vụ xem `GET /api/statistics/{roundId}` và tải `grades.csv`, kể cả gọi API trực tiếp (401 khi chưa đăng nhập, 403 với Giảng viên và Sinh viên).
5. **Thời điểm dữ liệu:** Excel ghi đúng các dòng của lần tải trang gần nhất (thời điểm hiện ở "Dữ liệu tại …"); CSV truy vấn lại máy chủ tại lúc bấm xuất. Đợt chưa có đề tài được xác nhận: nút xuất bị vô hiệu hóa, API vẫn trả tệp chỉ có dòng tiêu đề.
6. **An toàn tệp:** ô văn bản bắt đầu bằng `=`, `+`, `-`, `@` (kể cả sau khoảng trắng, tab, xuống dòng) được thêm `'` phía trước, trong cả CSV và Excel, như hai danh sách đã có.
7. **Phân bố điểm:** đếm số sinh viên theo năm mức xếp loại của đợt (Xuất sắc, Giỏi, Khá, Trung bình, Không đạt) với cận lấy từ cấu hình điểm của đợt, kèm trung bình (làm tròn hai chữ số), cao nhất, thấp nhất. Phân bố dùng cùng tập dòng với bảng điểm nên tổng số sinh viên của phân bố bằng số dòng bảng điểm.

## Hệ quả

- API: `RoundStatisticsDto` bỏ `gradesAvailable`, thêm `grades` (danh sách dòng bảng điểm) và `gradeDistribution` (`topics`, `students`, `average`, `highest`, `lowest`, `buckets[{ grade, from, to, count }]`). `grades.csv` trả 200 thay cho 409.
- Frontend: khối "Phân bố điểm khóa luận" và hai nút "Excel bảng điểm", "CSV bảng điểm" ở `/giao-vu/thong-ke`.
- Chưa có nút xuất bảng điểm ở màn Kết quả (`/giao-vu/ket-qua`); màn đó vẫn là trang giữ chỗ.
