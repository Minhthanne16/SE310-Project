# PDR-092 · Nhập đề tài từ Excel và gửi đề xuất tới nhiều giảng viên

- Trạng thái: đã chốt (2026-12-21). Người dùng (Trọng Phúc) yêu cầu hai tính năng trong cùng tác vụ.
- Liên quan: PDR-012 (đề xuất của sinh viên), PDR-053 (đề tài giảng viên), PDR-064 (đóng đăng ký), PDR-068 (giữ chỗ), PDR-069 (số SV mỗi nhóm).

## 1. Giảng viên nhập đề tài từ Excel

1. Tab "Đề tài của tôi" (`/gv/dot/{id}`) có nút **Nhập từ Excel** cạnh "Thêm đề tài", cùng điều kiện mở (trong mốc GV gửi đề tài, chưa công bố).
2. Hộp thoại cho **tải tệp mẫu** `Mau_nhap_de_tai.xlsx`: cột Tên đề tài, Lĩnh vực, Mô tả (bắt buộc), Yêu cầu, MSSV giữ chỗ (nhiều mã cách nhau bằng dấu phẩy, chấm phẩy hoặc khoảng trắng). Dòng 1 là tiêu đề, dòng trống bỏ qua.
3. Tải tệp lên thì máy chủ **kiểm tra từng dòng** và trả kết quả xem trước: nội dung như form "Thêm đề tài"; **mỗi MSSV phải có trong danh sách sinh viên của đợt**, sai thì báo "MSSV … không có trong danh sách sinh viên của đợt."; số SV không vượt số SV tối đa mỗi nhóm; quy tắc giữ chỗ PDR-068 (SV đã có nhóm thì lỗi, đang được giữ chỗ nơi khác hoặc lặp ở nhiều dòng thì chỉ cảnh báo).
4. **Dòng lỗi bị bỏ qua, không gửi.** Bấm "Gửi N đề tài" thì gửi từng dòng hợp lệ như "Thêm đề tài" (lời mời giữ chỗ, cảnh báo vượt mức, lịch sử "Gửi đề tài" giữ nguyên). Kết quả báo bằng toast.

API: `POST /api/topics/import/preview` (chỉ kiểm tra) và `POST /api/topics/import` (gửi), quyền Giảng viên, thân `{ roundId, rows: [{ row, title, field, description, requirements, studentCodes }] }`, tối đa 200 dòng, trả `ApiResponse<{ items: [{ row, title, students, errors, warnings }], created }>`. Lỗi cả tệp (không thuộc đợt 403, hết hạn gửi/đã công bố 409) trả như `POST /api/topics`.

## 2. Sinh viên gửi đề xuất tới nhiều giảng viên

1. Form đề xuất cho **chọn một hoặc nhiều** giảng viên hướng dẫn của đợt (ô tìm theo tên hoặc mã, không phân biệt dấu, chọn thành chip; tối đa 10). Mỗi GV nhận **một lời mời** (bảng `ProposalInvitations`) và một thông báo.
2. **GV đồng ý trước thì nhận đề tài:** đề xuất chuyển Đã đăng ký, GV đó thành GVHD, **lời mời còn lại tự hủy**; nhóm nhận thông báo. GV khác bấm sau nhận 409 "Lời mời đã hủy".
3. **GV từ chối:** lý do **không bắt buộc**; nhóm nhận thông báo kèm lý do (nếu có). Đề xuất vẫn chờ khi còn GV chưa trả lời; GV cuối cùng từ chối thì đề xuất chuyển Bị từ chối.
4. Đề xuất được nhận là đề tài của đợt như trước (danh sách đề tài của Giáo vụ, "Đề tài của tôi" của GVHD, Không gian đề tài của nhóm). Đề xuất còn chờ hoặc bị từ chối **không** hiện ở "Đề tài của tôi" của GV nào, chỉ ở tab Đề xuất.
5. Sửa đề xuất còn chờ: đổi danh sách GV thì lời mời của GV bị bỏ chuyển Đã hủy, GV mới nhận lời mời; GV đã từ chối không mời lại được. Nhóm hủy đề xuất hoặc hết hạn đăng ký (PDR-064) thì mọi lời mời còn chờ chuyển Đã hủy.
6. Danh sách "Đề xuất của tôi" chỉ còn tên đề tài (mở Không gian đề tài), nhóm và trạng thái: **Chờ GV nhận** (kèm "x/y giảng viên chưa trả lời") hoặc **GV đã nhận** (kèm tên GVHD). Đầu Không gian đề tài dùng cùng nhãn.
7. Đề xuất còn chờ vẫn mở được **Không gian đề tài rỗng** (sửa 21/12 theo góp ý người dùng): tab Tổng quan có mục **Giảng viên được mời** (Chờ trả lời, Đã nhận, Từ chối kèm lý do, Đã hủy) và **Lịch sử xử lý**; ô Giảng viên hướng dẫn ghi "Chờ giảng viên nhận", tiến độ Đăng ký ở bước "Chờ giảng viên nhận". Nhóm, Giáo vụ và GVHD thấy danh sách lời mời; GV chỉ thấy lời mời của mình ở tab Đề xuất; tab "Chờ GV duyệt" chỉ gồm lời mời còn chờ của chính GV.

API: `ProposalInputDto`/`ProposalUpdateDto` thêm `supervisorIds` (có thì bỏ qua `supervisorId` cũ); `TopicDetailDto.invitations: [{ lecturer, status: Pending|Accepted|Rejected|Cancelled, reason, respondedAt }]`; `POST /api/topics/proposals/{id}/reject` nhận `reason` rỗng.

Migration `AddProposalInvitations`: tạo bảng và sinh một lời mời cho mỗi đề xuất cũ theo trạng thái hiện tại (Chờ → Pending, Bị từ chối → Rejected, Đã hủy → Cancelled, còn lại → Accepted).
