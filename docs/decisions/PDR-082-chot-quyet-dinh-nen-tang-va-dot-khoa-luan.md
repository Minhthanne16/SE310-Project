# PDR-082: Chốt 4 quy tắc nền tảng và đợt khóa luận (đợt QA 2026-12-11)

## Trạng thái

Đã chấp nhận theo xác nhận trực tiếp của người dùng ngày 2026-12-11 (phiên chốt A02/A05/A06/A09/A11). Bổ sung chi tiết thực thi cho [PDR-065](PDR-065-cau-hinh-diem-theo-dot.md), [PDR-034](PDR-034-sao-chep-khung-cau-hinh-dot.md), [PDR-002](PDR-002-xac-thuc-va-lo-trinh-ma-nguon.md) và [PDR-052](PDR-052-hop-dong-quen-mat-khau-va-lich-su-tai-khoan.md).

## Quyết định

1. **Miền giá trị hệ số điểm (A09 / QA-11, bổ sung PDR-065):**
   - Bốn hệ số `hCT`, `hTK`, `hHD`, `hPB` phải là **số nguyên trong đoạn `0..100`**, và **tổng 4 hệ số > 0**.
   - Từ chối số âm, số thập phân (ví dụ `1.5`), số lớn hơn `100` và bộ `(0, 0, 0, 0)` ở cả backend (400 Validation) lẫn frontend.
   - Cho phép một hoặc nhiều hệ số bằng `0` (ví dụ `(0, 1, 2, 2)`); quy tắc vẫn yêu cầu đủ 4 phiếu điểm trước khi tính tổng.

2. **Giới hạn tần suất đăng nhập `/api/auth/login` (A05):**
   - Áp dụng tương đồng tinh thần [PDR-044](PDR-044-gioi-han-yeu-cau-dat-lai-mat-khau.md):
     - Tối đa **5 lần đăng nhập thất bại trong 15 phút theo email** (tính cả email không tồn tại).
     - Tối đa **20 lần đăng nhập thất bại trong 15 phút theo IP nguồn**.
   - Vượt ngưỡng trả HTTP **429 Too Many Requests** kèm `ApiResponse` thông báo trung tính (không làm lộ email có tài khoản hay không).
   - Khi kiểm mật khẩu, lượt thử giữ suất theo cả email và IP trước khi xử lý; lượt đăng nhập thành công trả suất và xóa thất bại cũ của email. Compose chuyển `/api/*` qua ingress ghi đè `X-Forwarded-For` trước khi API đọc IP nguồn, không tin header do trình duyệt tự gửi.

3. **Sao chép cấu hình đợt (A11, mở rộng PDR-034):**
   - Khi Giáo vụ sao chép đợt nguồn để tạo đợt `Nháp` mới: sao chép **khung 9 mốc**, cờ **"Cho nộp trễ"** từng mốc, **cấu hình điểm** (4 hệ số, ngưỡng lệch điểm, 4 cận xếp loại) và **số sinh viên tối đa mỗi nhóm (`maxGroupSize`)** từ đợt nguồn.
   - Giữ nguyên nguyên tắc PDR-034: không sao chép ngày/giờ cụ thể, hạn nộp trễ, mẫu phiếu đã gán, người tham gia, đề tài, nhóm, phân công, hội đồng/lịch, bài nộp, phiếu điểm, kết quả, thông báo hay lịch sử nghiệp vụ.

4. **Điều kiện xóa tài khoản và thu hồi phiên (A06):**
   - Chỉ cho phép **xóa vĩnh viễn** tài khoản "trắng" — chưa phát sinh bất kỳ tham chiếu nghiệp vụ hay lịch sử audit nào (đợt, đề tài, nhóm, bài nộp, phiếu điểm, hội đồng, thông báo đã gửi/nhận, lịch sử quản trị/đợt/đề tài).
   - Tài khoản đã có bất kỳ tham chiếu nào bị chặn xóa (**409 Conflict**), chỉ cho phép **Vô hiệu hóa**.
   - **Làm rõ theo xác nhận người dùng 2026-12-12:** audit `Created` không chặn tài khoản vừa được tạo (`TargetUserId`), kể cả tạo qua import; các audit khác chặn cả đối tượng (`TargetUserId`) và người thực hiện (`ActorUserId`). Người tạo tài khoản khác vẫn có hoạt động quản trị nên `ActorUserId` của audit `Created` vẫn chặn xóa người tạo. Không xóa audit để làm tài khoản đủ điều kiện xóa.
   - `DELETE /api/users/{id}` bị chặn không được tự vô hiệu hóa, đổi `SecurityStamp` hay ghi audit thành công; UI phải gọi riêng `PATCH /api/users/{id}/status` khi người dùng xác nhận **Vô hiệu hóa**.
   - Cả thao tác **Vô hiệu hóa** lẫn **Đặt lại mật khẩu** tài khoản đều phải đổi `SecurityStamp` để thu hồi ngay toàn bộ phiên đăng nhập cũ.
