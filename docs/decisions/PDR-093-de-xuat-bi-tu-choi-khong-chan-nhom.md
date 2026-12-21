# PDR-093 · Đề xuất bị từ chối không chặn nhóm

- Trạng thái: đã chốt (2026-12-21) theo xác nhận trực tiếp của người dùng.
- Liên quan: PDR-012 (đề xuất lại), PDR-047 (ghi danh lại), PDR-077, PDR-089, PDR-092 (nhiều giảng viên).

## Vấn đề

`DESIGN/03` xếp `Bị từ chối` vào danh sách đề xuất đang hoạt động, còn PDR-077 và PDR-089 coi nhóm đó là chưa có đề tài. Code theo cách đầu nên nhóm bị mọi giảng viên từ chối không đề xuất lại, ghi danh hay hủy được.

## Quyết định

1. Đề xuất `Bị từ chối` không tính là đề tài hay đơn đang hoạt động của nhóm.
2. Khi đợt còn mở đăng ký, nhóm giữ nguyên thành viên và đại diện, được gửi đề xuất mới hoặc ghi danh đề tài đã công bố.
3. Đề xuất bị từ chối vẫn được giữ và hiển thị cùng lý do, theo PDR-049.

## Thực hiện

`GetTopicOfGroupAsync` bỏ qua `Rejected`; chỉ mục duy nhất `IX_ThesisTopics_ActiveGroupId` chỉ còn `PendingApproval`, `Registered` (migration `AllowNewTopicAfterRejectedProposal`); trang Đề xuất bật lại nút "Đề xuất đề tài". Nhóm đang kẹt được mở ngay khi migration đã áp dụng.
