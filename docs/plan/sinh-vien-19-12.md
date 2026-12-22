# Plan code: luồng Sinh viên, landing, trang đợt, không gian đề tài (PDR-089, 19/12)

**Nguồn:** [PDR-089](../decisions/PDR-089-luong-sinh-vien-landing-trang-dot.md), [OQ-045](../OPEN_QUESTIONS.md), checkbox G8.6 ở [MVP-COMPLETION-PLAN](MVP-COMPLETION-PLAN.md), [DESIGN/01](../DESIGN/01-sitemap.md), [DESIGN/03](../DESIGN/03-dac-ta-man-hinh.md) (mục "Thay đổi 2026-12-19").
**Phạm vi:** bỏ Trang chủ và ba mục sidebar của Sinh viên; landing `/` làm không gian làm việc; trang đợt `/sv/dot/{id}` bốn tab; sidebar còn hai mục; giữ mọi quy tắc nghiệp vụ. Không đổi dashboard Giảng viên, Giáo vụ hay nội bộ không gian đề tài.

## Checklist

Tick khi có bằng chứng test hiện hành (xem G8.6 để biết bằng chứng).

- [x] **P1 Backend Href.** `RoundMapping.StudentRoundHref`; đổi Href ở mở đợt, đổi mốc, nhắc hạn, bài thông báo đợt, ghi danh, đề xuất chấp nhận/từ chối, lời mời giữ chỗ, đề tài bị xóa; test assert Href.
- [x] **P2 Backend Thành viên.** `GET /api/rounds/{id}/members` (`[Authorize(Roles = Student)]`, 404 khi không thuộc đợt hoặc đợt Nháp), không email, không migration; test handler và HTTP.
- [x] **P3 Frontend nền** (`features/student-home/`): `studentContextData.ts` (đợt hiện tại, đề tài dùng được; đổi tên từ `studentContext.ts` vì trùng `StudentContext.tsx` trên Windows), `StudentContext.tsx` (provider và hook), `studentActions.ts` (nút chính, việc cần làm), `legacyStudentTarget.ts`, `studentHome.ts` (tải các khối của landing); test.
- [x] **P4 Tái dùng.** `NoticeBoard` (`showMine`, `title`); `StudentTopicsPage` (`round`, `embedded`, `onPropose`, `reloadKey`); `StudentProposalsPage` (`round`, `embedded`, `openCreate`, `showInvites`); `StudentTopicDetailPage` (quay lại tab Đề tài, làm mới ngữ cảnh); test.
- [x] **P5 Tab Thành viên.** `RoundMembersTab`, `roundMemberService`, kiểu `RoundMembers`; tìm không dấu, chọn Giảng viên/Sinh viên, lọc bộ môn; test.
- [x] **P6 Trang đợt.** `StudentRoundPage`, route `/sv/dot/[id]` và `/sv/dot`; test.
- [x] **P7 Menu.** `ROLE_HOME.Student = '/'`, `studentMenu`, `Sidebar` nhận `sections`, `AppShell` bọc `StudentContextProvider`; liên kết quay lại, hủy ghi danh về tab Đề tài; cập nhật test.
- [x] **P8 Landing.** `PublicHome` nhận `authService`, `loadStudent`, `today`; `StudentWorkspaceBlock`; nút "Vào trang làm việc" cho Giảng viên/Giáo vụ; CSS `public-workspace*`; test.
- [x] **P9 Chuyển hướng và dọn.** `/sv`, `/sv/dang-ky`, `/sv/don-dang-ky`, `/sv/de-tai` chuyển hướng; bỏ `StudentMyTopicPage`; `RoundHomePage` bỏ nhánh Sinh viên. `TopicWorkspacePage` giữ lại (mã chết, chờ duyệt xóa, OQ-045(f)).
- [x] **P10 Tài liệu.** PDR-089, OQ-045, DESIGN/01, DESIGN/03, DESIGN.md, ghi chú PDR-061/079/081, plan này, MVP-COMPLETION-PLAN G8.6, ghi chú phase 03/04/08.
- [ ] **P11 Nghiệm thu.** Thao tác thật trên trình duyệt với PostgreSQL/Mailpit cô lập; duyệt canvas các màn mới (OQ-045(e)). Chưa làm.

## Lệnh kiểm chứng

- Frontend (`app/frontend`): `npm run typecheck && npm run lint && npm run format:check && npm test && npm run build`; các lệnh grep cuối `docs/DESIGN.md`; `grep -rn "'/sv\|\"/sv\|/sv/" src app --include=*.ts --include=*.tsx` chỉ còn `/sv/dot`, `/sv/dang-ky/{id}` và dữ liệu test.
- Backend (`app/backend`): `dotnet build Backend.sln -c Release`; `QLKLTN_TEST_POSTGRES=… QLKLTN_REQUIRE_POSTGRES=true dotnet test Backend.sln --no-build -c Release`; `grep -rn '"/sv\|/sv/\|sv?dot' src` chỉ còn `StudentRoundHref`.

## Điểm tạm (OQ-045)

(a) `/` có chế độ đã đăng nhập cho Sinh viên; (b) ngưỡng việc cần làm 7 ngày; (c) tab Thành viên không email, số điện thoại, trạng thái nhóm, "khoa" hiểu là bộ môn; (d) Kho đề tài không thêm tệp báo cáo cuối; (e) header landing của Sinh viên và "Các đợt khác" chưa có canvas; (f) `TopicWorkspacePage` thành mã chết; (g) giữ `/sv/dang-ky/[id]`; (h) chưa thuộc đợt thì sidebar rỗng; (i) tab mặc định theo `registrationOpen`.
