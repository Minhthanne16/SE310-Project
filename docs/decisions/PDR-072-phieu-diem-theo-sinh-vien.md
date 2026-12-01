# PDR-072: Phiếu điểm theo từng Sinh viên: nhập, sửa, khóa và truy vết (P07-S01)

## Trạng thái

Đã triển khai ngày 2026-12-01 trên nhánh `feat/phieu-cham-diem`. Bổ sung chi tiết thực thi cho [PDR-022](PDR-022-dieu-kien-nhap-diem-phan-bien.md), [PDR-023](PDR-023-khoa-thay-giang-vien-phan-bien-sau-phieu.md), [PDR-024](PDR-024-mau-hoi-dong-chung-phieu-diem-rieng.md), [PDR-026](PDR-026-khoa-phien-ban-mau-trong-dot-sau-diem.md), [PDR-035](PDR-035-cong-diem-tieu-chi-cap-cuoi.md), [PDR-050](PDR-050-bo-buoc-chu-tich-xac-nhan-diem.md), [PDR-062](PDR-062-phan-cong-phan-bien-mot-gvpb-moi-de-tai.md) mục 7–8 và [PDR-066](PDR-066-lech-diem-so-voi-diem-khoa-luan.md) mục 6. Không đổi các quyết định đó. Mục 5 là cách đọc khi các tài liệu nói khác nhau, cần người dùng xác nhận ([OQ-034](../OPEN_QUESTIONS.md)).

## Quyết định

1. **Mô hình.** Mỗi (đề tài, Sinh viên, vai trò chấm) có tối đa một phiếu, với vai trò `Supervisor` (CBHD), `Reviewer` (CBPB), `Chair` (CTHĐ) hoặc `Secretary` (TKHĐ). Phiếu lưu người chấm, người nhập lần gần nhất, thời điểm tạo và sửa, phiên bản mẫu đã dùng, hội đồng (chỉ với hai phiếu hội đồng), điểm từng hạng mục cấp cuối, tổng theo thang của mẫu và điểm quy về thang 10. Hai phiếu CTHĐ và TKHĐ là hai bản ghi riêng, cùng tham chiếu mẫu Hội đồng đang gán cho đợt. Hai Sinh viên cùng nhóm có phiếu riêng nên có thể khác điểm.
2. **Điểm phiếu.** Điểm phiếu bằng tổng điểm các hạng mục con, tiêu chí cha không cộng thêm. Phiếu chỉ lưu khi mọi hạng mục con đều có điểm từ 0 đến điểm tối đa của hạng mục, tối đa hai chữ số thập phân. Không có phiếu nháp: thiếu hạng mục thì không lưu và báo từng hạng mục còn thiếu. Mẫu có thang khác 10 (module mẫu phiếu hiện cho tới 100) thì quy về thang 10 trước khi dùng, để điểm phiếu luôn nằm trong 0–10.
3. **Ai nhập.** GVHD nhập phiếu CBHD. GVPB hiện tại nhập phiếu CBPB sau khi nhóm có báo cáo cuối kỳ, kiểm tra bằng `ReviewerRules.ScoreBlocker`; thiếu báo cáo giữa kỳ hoặc chưa chốt bản cuối vẫn nhập được. Thư ký của hội đồng đã công bố, có lượt bảo vệ hiệu lực của đề tài, nhập cả hai phiếu CTHĐ và TKHĐ. Người không được phân công nhận 404 nếu không liên quan đề tài, 403 nếu liên quan nhưng không giữ vai trò đó. Giáo vụ xem mọi phiếu và không sửa. Sinh viên nhận 403 vì chỉ xem điểm sau khi công bố (P07-S03).
4. **Khi nào sửa được.** Chỉ nhập và sửa khi đề tài đang `Đang thực hiện`, `Đang cho điểm`, `Đã cho điểm` hoặc `Có lệch điểm`. Ở `Đã xác nhận`, `Đã hoàn tất` hay `Không đủ điều kiện công bố`, mọi phiếu khóa và chỉ còn xem. Sửa phiếu phải gửi kèm phiên bản đang thấy; phiếu đã bị người khác lưu trước thì trả 409.
5. **Chủ tịch sửa phiếu hội đồng khi điểm hội đồng lệch.** Chủ tịch không nhập phiếu mới và không có bước xác nhận hay trả lại. Chủ tịch chỉ sửa phiếu CTHĐ hoặc TKHĐ đã có của một Sinh viên khi Sinh viên đó đủ bốn điểm và CTHĐ hoặc TKHĐ lệch so với Điểm KL theo PDR-066 (ngưỡng và hệ số của đợt). Cách đọc này theo phần Trạng thái của PDR-050, plan P07-S01 và ghi chú Verification ("quyền Chủ tịch sửa phiếu hội đồng khi lệch"). PDR-066 mục 6 viết không kèm điều kiện, xem OQ-034.
6. **Dấu khóa cùng transaction.** Lưu phiếu chạy trong một transaction gồm các bước sau:
   - khóa chia sẻ gán mẫu của (đợt, loại mẫu), là khóa mà thao tác đổi hoặc gỡ mẫu giữ độc quyền;
   - một câu `UPDATE` có điều kiện trên đề tài: đề tài còn ở giai đoạn chấm và người nhập đúng là GVHD hoặc GVPB hiện tại. Với phiếu phản biện, câu này đặt `ReviewerFirstScoredAt` khi còn rỗng, điều kiện `ReviewerId = @me` (dấu khóa PDR-023);
   - với phiếu hội đồng, một câu `UPDATE` có điều kiện trên hội đồng: đã công bố, người nhập đúng là Thư ký (hoặc Chủ tịch khi đang sửa phiếu lệch), lượt bảo vệ của đề tài còn hiệu lực. Câu này đặt `FirstScoredAt` khi còn rỗng (dấu khóa PDR-018/019/020);
   - phiếu đầu tiên chuyển đề tài từ `Đang thực hiện` sang `Đang cho điểm` và ghi lịch sử (PDR-049);
   - lưu phiếu, hạng mục và nhật ký.
   Đổi GVPB, đổi thành viên hội đồng hay đổi mẫu chạy song song với phiếu đầu tiên thì chỉ một bên thắng.
7. **Khóa phiên bản mẫu (PDR-026).** Từ phiếu đầu tiên của một loại mẫu trong đợt, Giáo vụ không đổi hay gỡ mẫu đang gán cho loại đó (409). Hai loại mẫu còn lại vẫn đổi được nếu chưa có phiếu.
8. **Truy vết.** Mỗi lần nhập hoặc sửa ghi một dòng nhật ký, không xóa. Dòng nhật ký gồm người thao tác, thời điểm, điểm trước và sau, và danh sách hạng mục đổi điểm ("Tên: cũ → mới").
9. **Hợp đồng API.**
   - `GET /api/topics/{topicId}/score-sheets` trả bảng phiếu theo góc nhìn người xem: Sinh viên (kèm vai trò đang lệch), mẫu, và một dòng cho mỗi (Sinh viên, vai trò) gồm người chấm, mẫu, `canSave`, lý do chặn và phiếu đã lưu kèm lịch sử.
   - `PUT /api/topics/{topicId}/score-sheets/{studentId}/{role}` với body `{ version, items: [{ itemId, score }] }` nhập phiếu mới (`version = null`) hoặc sửa phiếu, rồi trả bảng mới.
   - Mã lỗi: 400 khi thiếu hoặc vượt hạng mục (danh sách lỗi trong `errors`), 403 khi sai vai trò, 404 khi không liên quan đề tài, 409 khi đã khóa, phiếu vừa đổi, mẫu vừa đổi hoặc hội đồng vừa đổi.
   - Cả hai endpoint có `[Authorize]`; PUT chỉ dành cho Giảng viên.

## Ngoài phạm vi (để P07-S02/S03 hoặc chưa chốt)

- Cảnh báo lệch trước khi lưu, chặn lưu khi điểm đang nhập lệch, gắn cờ và gửi thông báo cho người có điểm lệch (PDR-066 mục 2–4). P07-S01 chỉ dùng phép tính lệch để mở quyền sửa cho Chủ tịch và trả `deviatedRoles` để giao diện hiện.
- Chuyển `Đã cho điểm` / `Có lệch điểm`, điểm khóa luận, xếp loại, xác nhận và công bố.
- Nhận xét của GVHD, nhận xét phản biện (không bắt buộc, lưu riêng) và góp ý hội đồng; tải phiếu PDF.

## Hệ quả

- Migration `AddScoreSheets` tạo `ScoreSheets`, `ScoreSheetItems` và `ScoreSheetLogs`, kèm chỉ mục duy nhất (TopicId, StudentId, Role) và các ràng buộc điểm 0–10, tổng ≤ thang, phiếu hội đồng phải gắn hội đồng.
- Màn GVPB hiện `Đã chấm` khi mọi Sinh viên của nhóm có phiếu phản biện.
- Test:
  - unit: tổng hạng mục cấp cuối, biên 0/10, thiếu, vượt, quy thang, lệch PDR-066 ở đúng và dưới ngưỡng;
  - workflow SQLite: hai SV khác điểm, sai người, PB trước và sau báo cáo cuối kỳ, khóa đổi PB, hai phiếu hội đồng, Chủ tịch sửa khi lệch, sửa và phiên bản cũ, khóa sau xác nhận, Giáo vụ và Sinh viên, khóa mẫu;
  - đồng thời trên PostgreSQL: phiếu PB đầu tiên song song với đổi PB, hai người tạo cùng một phiếu, phiếu đầu tiên song song với đổi mẫu;
  - giao diện: phiếu nhiều SV, bỏ trống, PB chưa đủ điều kiện, hai phiếu hội đồng, đã xác nhận, lưu lỗi.
