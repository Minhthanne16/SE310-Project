# PDR-089 · Luồng Sinh viên: landing làm không gian làm việc, trang đợt và không gian đề tài

- Trạng thái: đã chốt ý định (2026-12-19). Người dùng (Trọng Phúc) rà luồng Sinh viên cùng trợ lý và xác nhận các ý dưới đây. Các điểm còn mở nằm ở [OQ-045](../OPEN_QUESTIONS.md); code theo phương án tạm đã ghi.
- Thay một phần: [PDR-081](PDR-081-trang-chu-cong-khai-uit-dkkltn.md) (trang `/` có thêm chế độ đã đăng nhập cho Sinh viên; khách và Giảng viên/Giáo vụ vẫn thấy trang công khai), [PDR-061](PDR-061-khong-gian-de-tai-khung-va-tab.md) (liên kết quay lại của Sinh viên và route `/sv/de-tai`), `DESIGN/01-sitemap.md` mục "Trang chủ `/sv`" của Sinh viên.
- Bổ sung: [PDR-079](PDR-079-trang-dot-la-trung-tam-va-luong-gv-giao-vu.md) mục "Ngoài phạm vi › Phía Sinh viên (làm ở vòng sau)": đây là vòng sau đó.
- Giữ nguyên mọi quy tắc nghiệp vụ: mỗi Sinh viên tối đa một đợt đang diễn ra (PDR-029), một nhóm mỗi đợt, ghi danh đề tài công bố (PDR-054), đề xuất đề tài, xác nhận giữ chỗ (PDR-068), hủy ghi danh ở không gian đề tài (PDR-047).

## Bối cảnh

Phía Sinh viên còn theo sitemap cũ: Trang chủ `/sv` dùng chung `RoundHomePage` với Giảng viên, cùng ba mục sidebar riêng `/sv/dang-ky`, `/sv/don-dang-ky`, `/sv/de-tai`. Cùng một quá trình (chọn đợt, đăng ký, theo dõi đơn, làm đề tài) có ba cửa vào, khó hiểu; luồng Giảng viên và Giáo vụ đã gom về trang đợt (PDR-079).

## Quyết định

1. **Bỏ Trang chủ Sinh viên `/sv` và ba mục sidebar** Đăng ký đề tài, Đơn đăng ký của tôi, Đề tài của tôi.
2. **Landing `/` là không gian làm việc của Sinh viên sau đăng nhập.** Khách thấy như cũ. Sinh viên đăng nhập thấy khối "Khóa luận của bạn" thay hero: thẻ đợt hiện tại (tên, trạng thái, mốc đang chạy, ba thông báo mới nhất), một nút chính theo giai đoạn và khối "Việc cần làm". Kho đề tài các năm giữ nguyên bên dưới.
3. **Giảng viên và Giáo vụ** vẫn vào dashboard cũ (`/gv`, `/giao-vu`); trên landing, nút Đăng nhập đổi thành "Vào trang làm việc". Sau đăng nhập Sinh viên về `/`.
4. **Trang đợt Sinh viên `/sv/dot/{id}`** có bốn tab: Tổng quan (tiến độ và mốc, thông báo của đợt, không có "Tôi đã gửi"); Đề tài (lời mời giữ chỗ ở trên cùng, danh sách đề tài để ghi danh, nút "Gửi đề xuất"); Đề xuất của tôi; Thành viên (Giảng viên và Sinh viên trong một tab, tìm theo tên, lọc Giảng viên theo bộ môn). Tab mặc định là Đề tài khi đăng ký đang mở, ngược lại Tổng quan. Khi nhóm đã có đề tài, đầu trang có dải "Đề tài của nhóm: … · Mở không gian đề tài".
5. **Sidebar Sinh viên** chỉ còn "Đợt khóa luận" và "Không gian đề tài" (ẩn khi chưa có đề tài dùng được). Logo về landing. Hủy ghi danh vẫn ở không gian đề tài.
   - **Bổ sung 2026-12-19 (người dùng chốt):** trang chi tiết `/sv/dang-ky/{id}` của chính đề tài nhóm đang giữ trùng với Không gian đề tài và gây nhầm với nút "Không gian đề tài", nên bỏ. Mở đề tài của nhóm (dòng "Nhóm của bạn…", nút "Chi tiết" ở tab Đề tài, liên kết "Bạn đã có nhóm") và ghi danh xong đều vào thẳng `/de-tai/{id}`. Mục "Lịch sử ghi danh của nhóm" chuyển sang tab Tổng quan của Không gian đề tài (chỉ thành viên nhóm thấy). Trang `/sv/dang-ky/{id}` chỉ còn để xem và ghi danh đề tài chưa phải của nhóm.
6. **API mới:** `GET /api/rounds/{id}/members` (chỉ Sinh viên của đợt) trả Giảng viên (mã, tên, bộ môn, học hàm; không trả vai trò HD/PB/HĐ trong đợt, người dùng chốt 2026-12-19) và Sinh viên (mã, tên, lớp). Không trả email, số điện thoại hay trạng thái nhóm. Không có migration.
7. **Liên kết trong thông báo hệ thống gửi Sinh viên** trỏ về route mới (bảng Href bên dưới). Href đã lưu trong CSDL dựa vào bảng chuyển hướng.

### Bảng chuyển hướng (route cũ)

| Route cũ | Đích |
| --- | --- |
| `/sv` | `/` |
| `/sv?dot={id}` | `/sv/dot/{id}` |
| `/sv/dang-ky` | `/sv/dot/{hiện tại}?tab=de-tai` (không có đợt: `/`) |
| `/sv/don-dang-ky` | `/sv/dot/{hiện tại}?tab=de-xuat` (không có đợt: `/`) |
| `/sv/de-tai` | `/de-tai/{id}` nếu có đề tài dùng được, không thì `/sv/dot/{hiện tại}`, không thì `/` |
| `/sv/dang-ky/{topicId}` | giữ nguyên để xem và ghi danh đề tài khác; đề tài nhóm đang giữ thì chuyển sang `/de-tai/{topicId}` (bổ sung 2026-12-19) |
| `/sv/dot` | đợt hiện tại hoặc `/` |
| Đăng nhập, người dùng sai khu vực (Sinh viên) | `/` |

"Đợt hiện tại": đợt Đang diễn ra; không có thì đợt Đã kết thúc muộn nhất. "Đề tài dùng được": đề tài của nhóm có trạng thái khác "Chờ GV duyệt" và "Bị từ chối".

### Bảng Href thông báo Sinh viên

| Sự kiện | Href mới |
| --- | --- |
| Mở đợt, đổi mốc, nhắc hạn | `/sv/dot/{roundId}` |
| Bài thông báo của đợt (không gắn đề tài) | `/sv/dot/{roundId}?tab=tong-quan` |
| Được thêm vào nhóm, ghi danh lại | `/de-tai/{topicId}` |
| Đề xuất được chấp nhận | `/de-tai/{proposalId}` |
| Đề xuất bị từ chối | `/sv/dot/{roundId}?tab=de-xuat` |
| Lời mời giữ chỗ, Giảng viên hủy lời mời, đề tài bị xóa | `/sv/dot/{roundId}?tab=de-tai` |

## Ngoài phạm vi

- Tính năng mới cho Sinh viên; đổi dashboard Giảng viên, Giáo vụ; đổi nội bộ không gian đề tài.
- Tệp báo cáo cuối trong Kho đề tài (kho hiện không có tệp; giữ nguyên).
- Xóa `outline/components/TopicWorkspacePage.tsx`: sau thay đổi này là mã chết (không còn trang nào dùng), được giữ lại chờ duyệt xóa.

## Hệ quả

- Backend: `StudentRoundHref` trong `RoundMapping`, đổi Href ở các handler nêu trên, endpoint `members`, test.
- Frontend: `features/student-home/` (ngữ cảnh Sinh viên, hành động kế tiếp, chuyển hướng cũ), `StudentRoundPage`, tab Thành viên, menu Sinh viên động, khối Sinh viên ở `PublicHome`, các route cũ chuyển hướng.
- Kế hoạch triển khai: [plan/sinh-vien-19-12.md](../plan/sinh-vien-19-12.md).
