# PDR-090 · Chốt bản cuối nằm trong Báo cáo cuối kỳ

- Trạng thái: đã chốt (2026-12-20). Người dùng (Trọng Phúc) phát hiện Sinh viên không có chỗ chốt bản cuối: Không gian đề tài chỉ hiện Đề cương, Giữa kỳ, Cuối kỳ nên loại nộp `Thesis` riêng của PDR-059 không có cửa vào.
- Thay một phần [PDR-059](PDR-059-chot-ban-khoa-luan-cuoi.md): bỏ loại nộp `Thesis` riêng và mốc 9 làm hạn nộp. Giữ cơ chế con trỏ bản cuối, job tự chốt, hạn bổ sung một lần và `Không đủ điều kiện công bố` (PDR-011).
- Khôi phục ý Q1 trong [khong-gian-de-tai.md](../plan/khong-gian-de-tai.md) (chốt bản cuối bằng một phiên bản Báo cáo cuối kỳ).

## Quy tắc (người dùng chốt)

1. Sinh viên nộp bản báo cáo cuối kỳ cuối cùng rồi bấm **Chốt bản cuối**: hệ thống ghi nhận bản đó là bản cuối.
2. Nếu nhóm không bấm, hết hạn nộp báo cáo cuối kỳ thì hệ thống **tự lấy bản báo cáo cuối kỳ mới nhất** làm bản cuối.
3. Giáo vụ chỉ **xác nhận kết quả** được khi nhóm đã có bản cuối (do nhóm chốt hoặc hệ thống tự chốt).

## Cách làm

- Chỉ chốt được **phiên bản mới nhất** của Báo cáo cuối kỳ; nút "Chốt bản cuối" nằm trên dòng phiên bản đó, chỉ thành viên nhóm thấy. Chốt xong không nộp thêm báo cáo cuối kỳ. Yêu cầu chỉnh sửa Cuối kỳ còn mở vẫn chặn nhóm tự chốt (PDR-060); job hệ thống không bị chặn.
- Hạn có hiệu lực là hạn trễ của mốc 5 "Cuối kỳ" nếu đợt bật nộp trễ, ngược lại hạn thường; hạn bổ sung riêng của Giáo vụ ưu tiên hơn (PDR-011/059 giữ nguyên, nay áp cho Báo cáo cuối kỳ).
- Nhóm không có bản báo cáo cuối kỳ nào khi hết hạn: chờ Giáo vụ cấp hạn bổ sung một lần hoặc kết thúc `Không đủ điều kiện công bố`, như PDR-011.
- Xác nhận kết quả: `ConfirmBlocker` thêm điều kiện bản cuối; thông báo "Nhóm chưa chốt bản cuối. Chờ nhóm bấm Chốt bản cuối hoặc hệ thống tự chốt bản báo cáo cuối kỳ mới nhất khi hết hạn nộp." Công bố giữ điều kiện cũ (đã xác nhận nên đã có bản cuối).
- Mốc 9 "Chốt bản cuối · công bố" không còn là hạn nộp; vẫn là mốc công bố. Bảng GVHD bỏ cột chặng "Bản cuối".

## Hợp đồng API

- Không đổi route: `POST /api/topics/{id}/thesis/lock` `{ submissionId }`, `/thesis/extension`, `/thesis/ineligible`. `submissionId` phải là phiên bản Báo cáo cuối kỳ mới nhất, khác thì 400.
- `GET|POST /api/topics/{id}/submissions`: `kind` chỉ còn `midterm`, `final`. Các trường `isFinal`, `canLock`, `lockBlockedReason`, `extensionDeadline`, `extensionReason`, `waitingException`, `canGrantExtension`, `canMarkIneligible`, `ineligibleReason` nay nằm ở `kind=final`.
- `thesisVersionCount`, `finalLockedVersionNo`, `thesisWaitingException` trên đề tài nay đếm Báo cáo cuối kỳ.
- `GET /api/topics/{id}/results`: `confirmBlocker` có thể là thông báo chưa chốt bản cuối.

## Dữ liệu

Không có migration. Bài nộp `Thesis` cũ vẫn đọc và tải được; con trỏ `FinalThesisSubmissionId` đã trỏ tới bản `Thesis` cũ vẫn được coi là bản cuối.
