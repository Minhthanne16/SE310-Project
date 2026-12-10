# PDR-080 · Gỡ bỏ mã mẫu Products

- Trạng thái: đã chốt (2026-12-07); quyết định về route `/` được thay thế ngày 2026-12-09 theo [PDR-081](PDR-081-trang-chu-cong-khai-uit-dkkltn.md). Người dùng (Trọng Phúc) yêu cầu xóa trang quản lý sản phẩm, đưa `/` thẳng tới đăng nhập, rồi "dọn nốt" phần còn lại.
- Thay một phần: [PDR-002](PDR-002-xac-thuc-va-lo-trinh-ma-nguon.md) mục 2 (giữ Products cho tới khi có quyết định gỡ bỏ) và phần hệ quả "Products vẫn ẩn danh". Đóng [OQ-026](../OPEN_QUESTIONS.md).

## Quyết định

1. **Trang `/`** ban đầu chuyển sang `/login`; ngày 2026-12-09 người dùng chọn trang chủ công khai UIT-ĐKKLTN theo [PDR-081](PDR-081-trang-chu-cong-khai-uit-dkkltn.md). Trang đăng nhập vẫn tự đưa người đã có phiên về trang chủ theo vai trò.
2. **Frontend:** xóa route `(legacy-products)`, `src/features/products/`, các class mẫu (`btn-*`, `container`, `product-grid`, `search-box`, `error-banner`, `empty-state`) và token bí danh của Products (`--primary`, `--bg-main`, `--text-*`, `--border`, `--radius-sm/md/lg`, `--shadow-*`, `--legacy-*`). `input:focus` toàn cục dùng chung kiểu với `textarea:focus` (`--field-line-focus`, `--field-focus-ring`).
3. **Backend:** xóa `ProductsController` (5 endpoint `/api/Products` ẩn danh), `Backend.Application/Products`, entity `Product`, `IProductRepository`, `ProductRepository`, seed `SeedSampleProducts` và test Products. `ValidationBehavior` chuyển sang `Backend.Application/Common`. Bỏ gói AutoMapper vì chỉ Products dùng.
4. **Database:** migration `RemoveProducts` xóa bảng `Products` (chỉ chứa dữ liệu mẫu). Migration này chạy khi API khởi động với `InitializeDatabase=true` hoặc khi cập nhật thủ công. Trước khi áp lên database có người dùng, kiểm tra bảng `Products` không chứa dữ liệu cần giữ. `Down` tạo lại bảng rỗng.
