# PDR-081 — Trang chủ công khai UIT-ĐKKLTN

**Chốt theo trao đổi với người phụ trách sản phẩm ngày 2026-12-02; xác nhận lại ngày 2026-12-09 sau khi nhập `main`.** Trang `/` công khai thay cho chuyển hướng đăng nhập của PDR-080; việc gỡ mã mẫu Products trong PDR-080 vẫn giữ nguyên.

**Xác nhận lại 2026-12-15:** giữ trang giới thiệu công khai có nút Đăng nhập theo [PDR-084](PDR-084-chot-gioi-han-nhom-va-cong-bo-luot-bao-ve.md).

Trang `/` là trang công khai để xem giới thiệu ngắn về Trường Đại học Công nghệ Thông tin (UIT), liên kết liên hệ chính thức, và tra cứu đề tài khóa luận các đợt trước. Các luồng QLKLTN theo vai trò không đổi. Giao diện tham khảo nhận diện UIT, dùng token và thành phần chung hiện có.

Kho tham khảo chỉ đọc đề tài có trạng thái lưu `Đã hoàn tất` (`TopicStatus.Completed`). API ẩn danh riêng `GET /api/topics/archive?search=` chỉ trả `id`, `title`, `field`, `period` và không trả tên sinh viên, giảng viên, điểm, nhóm, tệp, mô tả đầy đủ hay dữ liệu chỉnh sửa. Từ khóa tối đa 100 ký tự, tìm trong tên và lĩnh vực. Lĩnh vực lấy từ `Field` hiện có. Trang có trạng thái trống và lỗi rõ ràng; không dùng đề tài giả.

Phạm vi thông tin trường hiện là đoạn giới thiệu ngắn và liên kết tới `uit.edu.vn`, `daa.uit.edu.vn`; nội dung và logo chính thức sẽ được người dùng cung cấp/chốt sau. Chữ UIT hiện là dấu hiệu kiểu chữ của bản thử nghiệm, chưa dùng tệp logo chính thức.

Giới hạn bản đầu: API trả tối đa 100 kết quả cho mỗi từ khóa; chưa phân trang hay chuẩn hóa từ điển `Field`. Khi dữ liệu đủ lớn để vượt giới hạn thường xuyên, bổ sung phân trang. Products cũ và các endpoint ẩn danh đã được gỡ theo PDR-080; OQ-026 đã đóng.

**Cập nhật 2026-12-19 ([PDR-089](PDR-089-luong-sinh-vien-landing-trang-dot.md)):** trang `/` có thêm chế độ đã đăng nhập cho Sinh viên (khối "Khóa luận của bạn"); khách và Giảng viên/Giáo vụ giữ trang công khai, Giảng viên/Giáo vụ có nút "Vào trang làm việc".

**Cập nhật 2026-12-20 (người dùng chốt):** dùng logo UIT 20 năm (`app/frontend/public/uit-logo.png`, `uit-mark.png`) thống nhất ở trang `/`, đăng nhập, menu và favicon. Trang `/` lọc kho theo học kỳ và lĩnh vực, có danh sách website UIT. Để demo tra cứu, database bản demo có 4 đợt "(minh họa)" với 32 đề tài và 2 giảng viên minh họa bị vô hiệu hóa; điều này thay câu "không dùng đề tài giả" cho bản demo, và chân trang ghi rõ đây là dữ liệu minh họa.
