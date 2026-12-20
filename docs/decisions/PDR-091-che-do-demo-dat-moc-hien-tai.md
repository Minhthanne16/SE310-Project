# PDR-091 · Chế độ demo: đặt mốc hiện tại của đợt

- Trạng thái: đã chốt (2026-12-21). Người dùng (Minh) chọn cách này để demo trọn luồng của một đợt trên bản deploy Vercel khi bảo vệ.
- Không thay đổi quy tắc nghiệp vụ nào. Đây là công cụ demo, tắt mặc định.
- Liên quan: PR #81 (giờ giả lập dùng chung) chỉ chạy ở máy dev, không dùng được trên Vercel vì lưu ngày giả trong tệp của container và chặn Production/Neon.

## Bối cảnh

Chín mốc của đợt chạy theo ngày thật. Khi bảo vệ cần đi hết luồng trong một buổi: giảng viên gửi đề tài, sinh viên đăng ký, nộp đề cương, giữa kỳ, cuối kỳ, phản biện, bảo vệ, chấm điểm, chốt kết quả. Đợi từng mốc tới theo lịch thật thì không demo được.

## Quyết định

1. **Giáo vụ chọn một mốc và bấm "Đặt làm mốc hiện tại"** ở tab Cấu hình của đợt Đang diễn ra. Máy chủ dời mọi ngày theo lịch của đợt cùng một số ngày để mốc đó bắt đầu từ hôm nay. Tiến, lùi hay nhảy cách mốc đều được; khoảng cách và thứ tự các mốc giữ nguyên.
2. **Những ngày được dời:** ngày bắt đầu, kết thúc và hạn nộp trễ của 9 mốc; ngày bảo vệ của hội đồng trong đợt; hạn gia hạn chốt bản cuối của từng đề tài (`ThesisExtensionEnd`).
3. **Không hoàn tác dữ liệu:** bài nộp, điểm, giữ chỗ hết hạn, bài đã tự chốt giữ nguyên. Cờ "Nộp trễ" được lưu lúc nộp nên không đổi khi dời lịch. Muốn chạy lại từ đầu với dữ liệu sạch thì tạo lại đợt demo.
4. **Không gửi thông báo đổi lịch** (khác PDR-067 mục 5), vì người demo có thể nhảy qua lại nhiều lần. Vẫn ghi nhật ký `MilestonesUpdated` với `Demo = true`, số ngày dời và lịch trước/sau.
5. **Sau khi dời, máy chủ chạy ngay** các job theo ngày (chốt bản cuối, hết hạn giữ chỗ, đóng đăng ký) thay vì chờ chu kỳ 1–5 phút.
6. **Bật/tắt:**
   - Backend: biến môi trường `DEMO_MODE=true`. Tắt thì `POST /api/rounds/{id}/demo/current-milestone` trả 404 (ApiResponse) cho mọi người.
   - Frontend: `NEXT_PUBLIC_DEMO_MODE=true` lúc build thì mới hiện khối "Chế độ demo". Đây chỉ là chỗ hiện nút; quyền vẫn do backend chặn.
   - Chỉ Giáo vụ gọi được (`[Authorize(Roles = AcademicAffairs)]`).
   - Bản dùng thật của trường không đặt hai biến này.

## Hợp đồng API

`POST /api/rounds/{id}/demo/current-milestone`, thân `{ "key": "outline" }` (khóa camelCase như `RoundMilestoneDto.key`). Trả `ApiResponse<RoundDto>`.

| Mã | Khi nào |
| --- | --- |
| 200 | Đã dời, hoặc mốc đó đã bắt đầu hôm nay (không đổi gì) |
| 400 | Khóa mốc sai hoặc mốc chưa có ngày bắt đầu |
| 401 / 403 | Chưa đăng nhập / không phải Giáo vụ |
| 404 | Chế độ demo tắt hoặc không có đợt |
| 409 | Đợt không Đang diễn ra |

Không có migration.
