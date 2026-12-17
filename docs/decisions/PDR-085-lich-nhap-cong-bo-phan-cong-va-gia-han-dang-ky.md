# PDR-085 — Lịch Nháp, công bố phân công và gia hạn đăng ký

## Trạng thái

Người dùng xác nhận ngày 2026-12-15. Chốt câu 11 và 16–19 trong danh sách câu hỏi nghiệp vụ MVP. Quyết định này cập nhật [PDR-048](PDR-048-cong-bo-de-tai-o-chi-tiet-dot.md), [PDR-062](PDR-062-phan-cong-phan-bien-mot-gvpb-moi-de-tai.md), [PDR-063](PDR-063-hoi-dong-va-lich-bao-ve.md), [PDR-064](PDR-064-dong-dang-ky-va-luu-trang-thai-het-han.md) và [PDR-067](PDR-067-tu-dien-moc-va-mo-dot-khi-du-ba-moc-dau.md).

## Chuẩn bị và công bố lịch — Câu 19

- Giáo vụ được lưu hội đồng Nháp, thành viên, đề tài và phân công giảng viên phản biện để chuẩn bị. Ngày, giờ và phòng của lịch được phép để trống ở Nháp, kể cả khi mốc liên quan chưa được cấu hình. Bước công bố phải có đầy đủ nhân sự và thông tin lịch cần thiết, kiểm tra ngày bảo vệ theo mốc tương ứng, kiểm tra xung đột và áp dụng điều kiện công bố từng lượt của [PDR-084](PDR-084-chot-gioi-han-nhom-va-cong-bo-luot-bao-ve.md).
- Giảng viên được phân công xem được phần phân công của mình ngay khi Giáo vụ lưu, kể cả ở Nháp. Sinh viên chỉ thấy danh tính giảng viên phản biện sau khi Giáo vụ công bố phân công/lịch phản biện tương ứng. Lịch bảo vệ của nhóm vẫn chỉ hiển thị sau khi lượt bảo vệ được công bố theo PDR-084.

## Xóa hội đồng Nháp — Câu 11

- **Hạn xóa hội đồng Nháp:** nếu mốc Lịch bảo vệ của đợt chưa có ngày bắt đầu, Giáo vụ được xóa hội đồng Nháp bất cứ lúc nào. Khi đã có ngày bắt đầu, chỉ được xóa trước ngày đó theo giờ Việt Nam, kể cả khi hội đồng chưa có lịch riêng.
- Khi xóa, thông báo cho các giảng viên đã được phân vào hội đồng. Sinh viên chưa thấy hội đồng Nháp nên không nhận thông báo xóa. Ghi người thực hiện và thời điểm vào lịch sử có thể tra cứu sau khi xóa. Nếu hội đồng đã gán người, đề tài và có lịch, giữ yêu cầu ghi lý do xóa đã nêu ở câu 11.
- Xóa Nháp và hủy lịch đã công bố là hai thao tác riêng. Lịch đã công bố xử lý theo quy tắc hủy tại PDR-019.

## Gia hạn đăng ký nếu lỡ công bố — Câu 16

- Khi Giáo vụ bỏ lỡ cửa sổ công bố đề tài, Giáo vụ có thể dời ngày kết thúc mốc đăng ký để mở lại cửa sổ cần thiết và công bố thủ công theo hạn mới.
- Thao tác gia hạn chỉ dời ngày kết thúc mốc đăng ký. Phải có lý do, ghi người thực hiện, thời điểm, hạn cũ và hạn mới. Backend từ chối thay đổi làm sai thứ tự với các mốc đã diễn ra. Danh sách đề tài đã công bố không thể thu hồi.

### Theo dõi triển khai gia hạn (audit B08, 2026-12-15)

- Endpoint riêng cho Giáo vụ: `POST /api/rounds/{id}/extend-registration` với `{ newEndDate: "yyyy-MM-dd", reason }`; giao diện: nút “Gia hạn đăng ký” ở tab Đề tài của đợt.
- Chỉ dời ngày kết thúc mốc “Công bố đề tài · SV đăng ký”, chỉ khi đợt chưa kết thúc và đề tài chưa công bố (hạn cũ đã qua hay chưa không ảnh hưởng). Lý do bắt buộc, tối đa 800 ký tự (như các lý do khác).
- Hạn mới phải sau hạn cũ và qua quy tắc thứ tự mốc hiện có; thêm ràng buộc không vượt ngày bắt đầu của mốc kế tiếp (mốc kế được bắt đầu đúng ngày hạn mới, khớp mặc định mốc sau bắt đầu ngày mốc trước kết thúc). Ngày bắt đầu mốc kế là điều kiện suy từ câu “làm sai thứ tự với các mốc đã diễn ra”, cần người phụ trách sản phẩm xác nhận.
- Audit đợt `RegistrationExtended` ghi người thực hiện, thời điểm, hạn cũ, hạn mới, lý do. Đợt đang diễn ra gửi thông báo đổi mốc theo đối tượng của mốc như khi sửa mốc.
- Không đụng dữ liệu đã chuyển trạng thái theo hạn cũ; **chưa làm** “mở lại dữ liệu đã đóng theo hạn cũ”.

## Mặc định và kiểm tra thứ tự các mốc — Câu 17–18

- Khi tạo đợt, dãy thời lượng mặc định theo thứ tự mốc 1–9 là **2–2–2–4–4–2–2–4–2 tuần**. Tự điền mặc định cho mốc 8 bắt đầu cùng ngày bắt đầu mốc 6 và mốc 9 bắt đầu cùng ngày kết thúc mốc 7.
- Giáo vụ vẫn chỉnh từng mốc. Khi lưu, kiểm tra ngày bắt đầu không sau ngày kết thúc của từng mốc. Hai quy tắc riêng: ngày bắt đầu mốc 8 không trước ngày bắt đầu mốc 6, ngày bắt đầu mốc 9 không trước ngày kết thúc mốc 7. Các mốc còn lại kiểm tra đúng thứ tự theo PDR-067. Ngày gợi ý khi sửa lịch vẫn là lựa chọn để Giáo vụ xem và áp dụng.

## Chi tiết triển khai cần đối chiếu

- Kiểm thử cho phép xóa Nháp khi mốc Lịch bảo vệ chưa có ngày bắt đầu và trước ngày đã cấu hình. Từ ngày bắt đầu mốc, xóa Nháp phải bị chặn kể cả khi chưa có lượt được xếp giờ.
- Khi gia hạn do lỡ công bố, bảo toàn lịch sử của các chuyển trạng thái đã lưu. Nếu có dữ liệu cũ đã chuyển trạng thái theo hạn cũ, xác định cách mở lại dữ liệu đó trước khi thay đổi trạng thái.
- **2026-12-15 (S02):** ghi danh, hủy ghi danh và xác nhận giữ chỗ nạp lại các mốc đang theo dõi sau khi có khóa đề tài, nên hạn đăng ký bị sửa trong lúc request chờ khóa được áp dụng ngay (test PostgreSQL thật `*UsesTheDeadlineThatIsCurrentAfterTheWait`). Phần "mở lại dữ liệu đã đóng theo hạn cũ" vẫn chưa làm.
- Kiểm thử API và UI theo vai trò, quyền xem Nháp, xóa trước/đúng ngày bắt đầu mốc, nhật ký gia hạn và cả hai ngoại lệ thứ tự. Theo dõi tại Phase 02, 03, 05 và 06.
