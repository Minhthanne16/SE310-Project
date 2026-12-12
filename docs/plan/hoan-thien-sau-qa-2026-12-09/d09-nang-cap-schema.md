# D09 — Nâng cấp schema và khôi phục

**Ngày diễn tập:** 11/12/2026, PostgreSQL 17 trong container tạm trên máy phát triển. Chưa áp lên Neon hay môi trường dùng chung.

## Chuỗi migration từ mốc cũ

Mốc so sánh: `9476c1c` (migration cuối `20261201081852_AddNotificationPosts` và các migration trước đó).

| Migration | Thay đổi | Mất dữ liệu |
| --- | --- | --- |
| `AddRoundGradeBounds` | Thêm 4 cột cận xếp loại vào `ThesisRounds`, `ProgramRoundDefaults`, mặc định 5/7/8/9. | Không. Đợt cũ nhận cận mặc định. |
| `AddMilestoneReminders` | Thêm `RoundMilestones.RemindDaysBefore` (mặc định 0), bảng `ReminderDispatches`, chỉ mục duy nhất theo đợt, khóa, hạn, người nhận. | Không. |
| `20261206173822_AddTopicSeenMarkers` | Bảng `TopicSeenMarkers`, khóa chính (đề tài, người dùng), xóa theo đề tài hoặc người dùng. | Không. |
| `20261206175352_AddTopicReservations` | Bảng `TopicReservations`, chỉ mục duy nhất lời mời `Pending` theo (đề tài, sinh viên). | Không. |
| `20261207100541_RemoveProducts` | `DROP TABLE "Products"`. | **Có: toàn bộ bảng mẫu `Products`.** |
| `20261210041337_AddEvaluationTemplateStatusHistory` | Bảng `EvaluationTemplateStatusChanges`. | Không. Không dựng lại lịch sử của lần đổi trạng thái trước đó. |

`Down` của `RemoveProducts` chỉ tạo lại bảng rỗng, không khôi phục dữ liệu.

## Trước khi áp lên database thật

1. Xác định đúng branch/database, rồi đếm dữ liệu sắp mất: `SELECT count(*) FROM "Products";`. Nếu có dòng cần giữ thì dừng lại hỏi team.
2. Sinh và đọc SQL, từ `app/backend/`:

```powershell
dotnet ef migrations script --idempotent --project src/Backend.Infrastructure --startup-project src/Backend.API -o upgrade.sql
```

3. Sao lưu bằng kết nối trực tiếp (không qua pooler): `pg_dump -Fc -f before.dump <chuỗi kết nối>`. Trên Neon có thể tạo thêm branch làm điểm khôi phục ([NEON.md](../../NEON.md)).
4. Áp script, chạy ứng dụng, kiểm đăng nhập, danh sách đợt, đề tài, bài nộp, kết quả.

## Khôi phục

Không chạy `Down`. Tạo database trống, `pg_restore --exit-on-error -d <database mới> before.dump`, chạy lại phiên bản ứng dụng cũ hoặc sửa rồi nâng cấp lại. Dữ liệu ghi sau thời điểm sao lưu sẽ mất, nên khóa ghi (tắt API) từ lúc dump đến lúc kiểm xong.

## Kết quả diễn tập

| Bước | Kết quả |
| --- | --- |
| Database ở `AddMilestoneReminders`, thêm 3 dòng `Products` | 31 migration |
| `pg_dump -Fc`, rồi `database update` | 35 migration, không còn bảng `Products` |
| `pg_restore` vào database mới | 3 dòng `Products`, 31 migration |
| Script idempotent chạy 2 lần trên bản khôi phục | Không lỗi, 35 migration |

Giữ nguyên dữ liệu nghiệp vụ qua nâng cấp được kiểm bằng `MigrationUpgradeTests` (so số dòng và giá trị từng bảng). Test này chưa có dữ liệu ở bảng lịch sử gán mẫu và bản xác nhận kết quả.
