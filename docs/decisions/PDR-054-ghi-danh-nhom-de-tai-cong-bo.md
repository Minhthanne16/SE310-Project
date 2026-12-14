# PDR-054: Ghi danh nhóm vào đề tài công bố (P03-S02, backend)

## Trạng thái

Đã chấp nhận ngày 2026-11-07. Hai điểm DESIGN chưa nói đã được người dùng chốt trực tiếp cùng ngày (mục "Quyết định của người dùng"). Quy tắc còn lại lấy từ [BUSINESS_RULES](../requirements/BUSINESS_RULES.md), DESIGN 03 · Chi tiết đề tài và ghi danh, [PDR-030](PDR-030-khoa-go-nguoi-tham-gia-da-co-du-lieu.md), [PDR-047](PDR-047-huy-ghi-danh-de-tai-cong-bo.md), [PDR-048](PDR-048-cong-bo-de-tai-o-chi-tiet-dot.md), [PDR-049](PDR-049-vong-doi-ket-qua-theo-nhom-de-tai.md). **Ngày 2026-11-23, số Sinh viên tối đa mỗi nhóm cấu hình theo đợt ([PDR-069](PDR-069-so-sinh-vien-toi-da-moi-nhom.md)) thay giới hạn cố định hai, và Giảng viên có thể giữ chỗ trước cho Sinh viên ([PDR-068](PDR-068-gv-gui-de-tai-kem-sinh-vien-giu-cho.md)).**

## Bối cảnh

Người dùng yêu cầu làm backend ghi danh nhóm trước; màn sinh viên (`/sv/dang-ky`, `/sv/dang-ky/[id]`) sẽ nối sau theo hợp đồng dưới đây. DESIGN chỉ nêu "Ghi danh: nhập thành viên bằng MSSV (kiểm tra hợp lệ)" và "ghi danh (đại diện nhóm)".

## Quyết định của người dùng

1. **Thành viên thứ hai vào nhóm ngay**, không cần xác nhận, khi đại diện nhập mã hợp lệ: cùng đợt, là sinh viên đang hoạt động, chưa có nhóm. Thành viên đó nhận thông báo trên chuông.
2. **Người bấm ghi danh là đại diện.** Nhóm đã có từ lần ghi danh trước (nhóm giữ nguyên sau khi hủy theo PDR-047) thì chỉ đại diện được ghi danh lại, với đúng thành viên cũ.

## Hợp đồng API

Ba endpoint chỉ dành cho vai trò `Student`; lỗi dùng `ApiResponse`.

| Method + route | Body | Thành công | Lỗi |
| --- | --- | --- | --- |
| `GET /api/topics/my-registration?roundId=` | — | 200 `MyRegistrationDto` | 403 không thuộc đợt, 404 |
| `POST /api/topics/{id}/registration` | `{ memberCodes: string[] }` (0 hoặc 1 mã; nhận cả email) | 200 `MyRegistrationDto` | 400 thành viên không hợp lệ, 403, 404, 409 |
| `DELETE /api/topics/{id}/registration` | — | 200 `MyRegistrationDto` | 403, 404, 409 |

- **`MyRegistrationDto`:** `{ round, registrationOpen, group, topic, canCancel, history[] }`.
  - `round`: như PDR-053.
  - `group`: `{ id, representativeId, members[{ id, code, name, className, representative }] }` hoặc `null`.
  - `topic`: `TopicDto` hoặc `null`.
  - `history`: `{ topicId, topicCode, topicTitle, registeredAt, registeredBy, cancelledAt, cancelledBy }`, mới nhất trước.
- **`TopicDto.group`:** thêm trường thành viên nhóm, đại diện đứng trước.
  - Giáo vụ và GVHD thấy nhóm.
  - Sinh viên chỉ thấy nhóm của chính mình; với đề tài của nhóm khác nhận mảng rỗng.
- **Thông điệp lỗi** (theo các trạng thái lỗi trong DESIGN):

| Mã | Trường hợp | Thông điệp |
| --- | --- | --- |
| 400 | Thành viên không hợp lệ | "Mã sinh viên … không tồn tại hoặc không thuộc đợt."; "Không nhập mã của chính bạn…"; "Sinh viên … đã có nhóm trong đợt."; "Nhóm có tối đa 2 sinh viên…"; "Nhóm đã có thành viên cố định…" |
| 409 | Đề tài vừa bị nhóm khác nhận | "Đề tài vừa có nhóm khác nhận. Tải lại danh sách và chọn đề tài khác." |
| 409 | Đợt đã đóng | "Đã hết thời gian đăng ký đề tài của đợt." |
| 409 | Nhóm đã có đề tài | "Nhóm của bạn đã ghi danh một đề tài. Hủy ghi danh trước khi chọn đề tài khác." |
| 409 | Hủy lặp / không còn ghi danh | "Nhóm không còn ghi danh đề tài này." |
| 403 | Không phải đại diện khi ghi danh lại | "Chỉ đại diện nhóm được ghi danh cho nhóm." |

## Quy tắc thực thi

- **Cửa sổ đăng ký:** mở từ lúc Giáo vụ công bố tới hết ngày kết thúc mốc "Công bố đề tài · SV đăng ký" (giờ Việt Nam), áp cho cả ghi danh và hủy. Hết hạn thì tác vụ đóng hạn lưu đề tài có nhóm thành `Đang thực hiện` kèm lịch sử, kể cả khi không có truy cập (PDR-049/064).
- **Chỉ ghi danh đề tài GV công bố đang trống.** Ghi danh thành công thì đề tài `Đã đăng ký`; GVHD không còn sửa được đề tài đó (PDR-053).
- **Không có hai nhóm cùng nhận một đề tài.**
  - Nhận đề tài bằng cập nhật có điều kiện (`GroupId IS NULL` và `Chưa đăng ký`) trong cùng transaction với việc tạo nhóm. Nhóm thua không lưu gì.
  - Chỉ mục duy nhất `GroupMembers(RoundId, StudentId)` chặn một sinh viên thuộc hai nhóm trong đợt.
  - Chỉ mục duy nhất `ThesisTopics(GroupId)` chặn một nhóm giữ hai đề tài, kể cả khi có thao tác đồng thời.
- **Hủy (PDR-047):**
  - Chỉ đại diện hủy được, cho cả nhóm (sửa 2026-12-12, PDR-047).
  - Đề tài về `Chưa đăng ký`; nhóm giữ nguyên thành viên và đại diện.
  - Lần ghi danh được giữ trong `TopicRegistrations` với người/thời điểm hủy.
  - Hủy lặp hoặc hủy đồng thời chỉ có một lần hiệu lực.
- **Lịch sử đề tài:** nhóm "Nhóm" ghi "Ghi danh" (kèm thành viên) và "Hủy ghi danh".
- **Ràng buộc với tài khoản và đợt:**
  - PDR-030: sinh viên đã có nhóm không gỡ được khỏi đợt (`RoundDto.lockedStudentIds`).
  - Tài khoản đã có nhóm tính là "đã có dữ liệu" nên chỉ bị vô hiệu hóa (PDR-004).

## Chưa làm

- ~~**Điều kiện "nhóm chưa nộp đề cương" của PDR-047:** chưa kiểm được vì chưa có mô-đun nộp bài (P04).~~ Đã chặn từ 2026-11-12 ([PDR-057](PDR-057-de-cuong-va-yeu-cau-chinh-sua.md)): hủy sau khi nộp đề cương trả 409 "Nhóm đã nộp đề cương nên không hủy ghi danh được."
- **Đề xuất đề tài (P03-S03)** dùng chung bảng nhóm này khi làm.

## Giao diện sinh viên (2026-11-08)

- `/sv/dang-ky`: dòng "Nhóm của bạn" từ `my-registration` (chưa có nhóm / nhóm đang giữ đề tài nào / nhóm chưa giữ đề tài), cột "Chi tiết" mở `/sv/dang-ky/[id]`, nhãn "Nhóm bạn" ở dòng đề tài của nhóm. Không đọc được tình trạng nhóm thì danh sách vẫn hiện kèm ghi chú.
- `/sv/dang-ky/[id]` dựng các trạng thái của DESIGN: Chưa đăng ký (ô MSSV thành viên thứ hai, không bắt buộc; người bấm là đại diện), Đề tài đã có nhóm, Nhóm bạn đã ghi danh, Xác nhận hủy ghi danh ("Giữ ghi danh"/"Hủy ghi danh", nêu rõ hủy cho cả nhóm), Bạn đã có nhóm (liên kết tới đề tài của nhóm), Lỗi đề tài vừa có nhóm nhận, Lỗi MSSV không hợp lệ, Lỗi đợt đã đóng. Thêm hai trạng thái từ quyết định của người dùng ở trên: nhóm cũ có đại diện thì nút "Ghi danh bằng nhóm này" không cho đổi thành viên; thành viên không phải đại diện thấy "Chỉ đại diện nhóm (…) được ghi danh cho nhóm".
- Ghi danh có hộp "Xác nhận ghi danh". Lỗi 400 hiện dưới ô MSSV; lỗi 403/409 hiện đúng thông điệp máy chủ và màn tải lại đề tài và tình trạng nhóm (nhóm thua cuộc thấy ngay "Đề tài đã có nhóm" và nút "Về danh sách đề tài").
- Mục "Lịch sử ghi danh của nhóm" liệt kê mọi lần ghi danh (người/thời điểm ghi danh, người/thời điểm hủy hoặc "Đang hiệu lực"); chỉ thành viên nhóm thấy, theo `my-registration`.
- Chưa hiện "mức tối đa của GV" trên màn sinh viên: `GET /api/topics/published` trả `loads: []` cho sinh viên theo PDR-053; muốn hiện phải đổi hợp đồng đó.

## Sửa lỗi đồng thời (2026-11-17)

Khi chạy `RegistrationConcurrencyTests` trên PostgreSQL, ca "bấm đúp ghi danh hai đề tài" lỗi không đều do hai khe đua có sẵn:

- **Deadlock `40P01`:** hai giao dịch chèn hai thành viên nhóm theo thứ tự khác nhau (EF sắp lệnh chèn theo khóa ngẫu nhiên). PostgreSQL hủy một bên và request đó ném ngoại lệ (500). Nay `GroupRepository` coi deadlock như vi phạm chỉ mục `GroupMembers(RoundId, StudentId)`: trả `MemberTaken` (409), cả ở luồng ghi danh lẫn tạo đề xuất.
- **400 sai:** request thua đọc "chưa có nhóm" trước khi request kia commit, rồi thấy bạn cùng nhóm "đã có nhóm" và trả 400 "Sinh viên … đã có nhóm trong đợt". Nay handler kiểm tra lại: nếu chính người ghi danh vừa có nhóm thì trả 409 "Nhóm của bạn đã ghi danh một đề tài…".

Bất biến (một nhóm, một đề tài, một sinh viên một nhóm) vốn không bị phá; sửa này chỉ đưa mã lỗi về đúng hợp đồng 409 ở trên.

## Hệ quả

- Migration `AddTopicGroups`:
  - thêm bảng `ThesisGroups`, `GroupMembers`, `TopicRegistrations`;
  - thêm cột cho phép null `ThesisTopics.GroupId`.
  - Xóa đợt sẽ xóa theo nhóm, thành viên và lần ghi danh.
  - Không tự chạy trên Neon/dữ liệu dùng chung.
- **Kiểm thử:**
  - test handler trên SQLite;
  - test hợp đồng HTTP;
  - E2E trên PostgreSQL local: 4 nhóm tranh 1 đề tài, hai đại diện cùng kéo một sinh viên, hai thành viên cùng hủy, xóa đợt có nhóm.
  - Tự động trên PostgreSQL thật (2026-11-08, `RegistrationConcurrencyTests`, chạy bằng `app/scripts/test-ghi-danh.ps1`): 8 nhóm tranh 1 đề tài, hai đại diện cùng kéo một sinh viên, bấm đúp ghi danh hai đề tài, ba lần hủy đồng thời, hủy trong lúc nhóm khác ghi danh; mỗi ca kiểm bất biến một đề tài/một nhóm/một sinh viên một nhóm. Database tạm tạo bằng migration thật.
