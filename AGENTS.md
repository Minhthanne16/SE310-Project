# Hướng dẫn cho agent làm việc trong SE310-Project

## Bắt buộc đọc tài liệu trước khi code

- Trước khi viết, sửa, đánh giá hoặc đề xuất thay đổi **code** trong repository, phải đọc toàn bộ tệp trong `docs/` theo cách đệ quy. Bắt đầu tại `docs/CONTENT.md`, sau đó đọc tất cả tài liệu Markdown/text và mở kiểm tra tài nguyên hình ảnh hỗ trợ trong `docs/`.
- `docs/` là nguồn chuẩn của sản phẩm QLKLTN. Mã nguồn mẫu hiện có, tên file, route, giao diện mẫu hoặc dữ liệu giả không được dùng để suy diễn yêu cầu chưa được tài liệu xác nhận.
- Đọc `docs/OPEN_QUESTIONS.md` trước khi code phần liên quan. Nếu còn câu hỏi mở hoặc tài liệu nghiệp vụ và `docs/DESIGN/` mâu thuẫn, dừng việc code để làm rõ/ghi nhận quyết định; không tự chọn một quy tắc.
- Khi thay đổi làm ảnh hưởng yêu cầu, quy tắc, vai trò, mô hình miền hoặc quyết định đã chốt, cập nhật tài liệu liên quan trong cùng tác vụ trước khi xem thay đổi mã là hoàn thành.

## Đồng bộ tiến độ theo Phase (bắt buộc sau khi pull code và hoàn thành task)

- Sau mỗi lần `git pull`, merge, rebase, chuyển branch có thay đổi code, hoặc khi bắt đầu phiên làm việc với code mới được thành viên khác pull về, agent phải đối chiếu tiến độ trước khi triển khai task tiếp theo. Kiểm tra `git status`, HEAD và các commit/file thay đổi từ lần đồng bộ trước (dùng `git diff`, `git log`, `git reflog` khi phù hợp). Nếu không xác định được mốc trước đó, rà soát toàn bộ checklist Phase 00–08 dựa trên codebase hiện tại. Không tự pull, reset hay ghi đè thay đổi local của thành viên khác.
- Đọc `docs/plan/README.md`, `docs/plan/MVP-COMPLETION-PLAN.md` và lần lượt kiểm tra các file `docs/plan/phase-00-*.md` đến `docs/plan/phase-08-*.md`. Xác định những bước `Pxx-Syy`, checkpoint `CPxx` và backlog `G0`–`G8` chịu ảnh hưởng trực tiếp hoặc gián tiếp; đối chiếu cả các plan bổ sung liên quan. Các file phase là checklist chi tiết dùng chung của team; báo cáo audit theo ngày chỉ là ảnh chụp tiến độ tại thời điểm audit.
- Với từng đầu việc liên quan, đối chiếu PRD/PDR, tiêu chí nghiệm thu, code backend/frontend, hợp đồng API, migration và kiểm thử tương ứng theo phạm vi của đầu việc. Phải kiểm tra cả luồng thực tế, phân quyền, trạng thái lỗi và edge case nếu tiêu chí yêu cầu. Không suy ra hoàn thành từ tên commit, màn hình/API mẫu, mock data hoặc checkbox đã tick sẵn.
- Chuyển `- [ ]` thành `- [x]` ngay trong file phase tương ứng khi toàn bộ tiêu chí của đầu việc đã đạt và có bằng chứng kiểm chứng hiện hành. Ghi tham chiếu PR/commit (nếu có), file/test hoặc thao tác thực tế và kết quả kiểm chứng ngay cạnh mục hoặc trong ghi chú của bước. Nếu mới hoàn thành một phần, còn bug, thiếu bằng chứng hoặc test cần thiết chưa chạy/không đạt, giữ `- [ ]` và ghi rõ phần còn thiếu. Nếu xác nhận một mục đã tick bị regression hoặc không còn đáp ứng tiêu chí, chuyển lại `- [ ]` và ghi lý do; không bỏ tick chỉ vì chưa có thời gian kiểm tra lại.
- Đồng bộ các checkbox backlog MVP và checkpoint tương ứng theo đúng tiêu chí riêng của chúng; chỉ tick checkpoint khi đủ toàn bộ điều kiện nghiệm thu, phụ thuộc và phê duyệt cần thiết. Cập nhật số liệu tiến độ hiện hành trong plan nếu có, giữ nguyên số liệu lịch sử có ghi ngày. Khi gặp mâu thuẫn tài liệu hoặc câu hỏi nghiệp vụ chưa chốt, ghi nhận vào nơi phù hợp và giữ mục liên quan chưa hoàn tất; không tự quyết định nghiệp vụ.
- Sau mỗi task code, trước khi báo hoàn thành hoặc đề xuất merge, lặp lại việc đối chiếu và cập nhật checklist của tất cả phase bị ảnh hưởng, kể cả phase đã hoàn tất nếu có regression. Đưa các thay đổi plan liên quan vào cùng bộ thay đổi của task để team có thể review và đồng bộ qua Git; không tự commit/push nếu chưa được yêu cầu. Không sửa code ngoài phạm vi khi chỉ được giao đồng bộ tiến độ.
- Báo cáo cuối phiên phải nêu HEAD/phạm vi đã kiểm tra, các phase và file plan đã cập nhật, số mục đã tick/tổng và còn mở theo phase, các mục vừa tick hoặc bỏ tick kèm bằng chứng, bug/câu hỏi còn mở và phần chưa kiểm chứng. Chỉ báo hoàn thành việc đồng bộ khi đã đối chiếu checklist liên quan; nếu bị chặn, ghi rõ lý do và phạm vi chưa xác minh. Mọi kiểm thử phải dùng môi trường phù hợp, không tự tác động database dùng chung hoặc production.

## Quy tắc giao diện (bắt buộc khi sửa frontend)

- Trước khi viết hoặc sửa CSS, class, component giao diện, đọc [docs/DESIGN.md](docs/DESIGN.md) rồi mới tới `docs/DESIGN/02` và `docs/DESIGN/03`. Nguồn giá trị là khối `:root` trong `app/frontend/src/index.css`.
- Không viết mã hex hay `rgb()` mới trong CSS, không dùng `style={{…}}` cho màu/cỡ chữ/bo góc: dùng `var(--…)` và class. Cần màu hay kích thước mới thì thêm token vào `:root` và cập nhật `docs/DESIGN.md` cùng thay đổi.
- Tái dùng thành phần `app-*` (nút, chip, bảng, popup, ngăn kéo, trạng thái trống) thay vì tạo bộ lớp mới. Vùng bấm tối thiểu 40px, chip luôn có chữ, popup/lỗi theo ô/thông báo có `role` và `aria-*` như `docs/DESIGN.md` nêu.
- Sau khi sửa giao diện, chạy các lệnh kiểm tra ở mục cuối `docs/DESIGN.md` (hex còn sót, cỡ chữ ngoài thang, vùng bấm nhỏ) cùng `npm run typecheck`, `npm run lint`, `npm test`.
- Thông báo kết quả sau thao tác thêm, sửa, xóa, gửi dùng toast (`toast.success/error`); banner `role="note"` chỉ cho ghi chú cần ở lại; lỗi theo ô và lỗi trong form giữ tại chỗ (PDR-058). Không tự dựng kiểu báo thứ ba.

- **Mọi thao tác sửa dữ liệu đã có (CRUD) theo chế độ chỉ xem trước, chỉnh sửa sau** (PDR-075): mở ở chỉ xem với chip "Chỉ xem" cạnh tiêu đề; nút Chỉnh sửa, Hủy, Lưu cùng dòng tiêu đề; thay đổi chỉ gửi khi bấm Lưu, không lưu tự động; rời mục đang sửa dở thì hỏi lưu. Dùng `useEditMode`, `ReadOnlyChip`, `EditActions` trong `app/frontend/src/components/ui/EditMode.tsx`; chi tiết ở `docs/DESIGN.md`.

## Phạm vi và cấu trúc

- File này áp dụng cho toàn bộ repository. Đọc `README.md` và file liên quan trước khi sửa.
- `app/frontend/`: Next.js App Router, React, TypeScript. Client API ở `app/frontend/src/api/request.ts` và `app/frontend/src/features/*/services/`; kiểu dữ liệu ở `app/frontend/src/types/`. `app/frontend/next.config.ts` chuyển `/api/*` sang backend.
- `app/backend/src/Backend.API/`: controller, middleware, cấu hình HTTP. `app/backend/src/Backend.Application/`: DTO, command/query, validation, response. `app/backend/src/Backend.Domain/`: entity và interface. `app/backend/src/Backend.Infrastructure/`: EF Core, migration, repository, tích hợp ngoài.
- `app/backend/tests/Backend.Tests/` và các file `*.test.ts(x)` là nơi kiểm tra hành vi.
- PostgreSQL local được cấu hình trong `app/compose.yaml`. Cách dùng Neon nằm ở [docs/NEON.md](docs/NEON.md).

## Skills cần chọn theo công việc

Chỉ dùng skill thực sự phù hợp với tác vụ, theo hướng dẫn của môi trường agent:

| Công việc | Skill |
| --- | --- |
| Sửa lỗi hoặc gặp test lỗi, hành vi bất thường | `systematic-debugging` |
| Thay đổi logic/hành vi, thêm endpoint, sửa bug | `test-driven-development` |
| Nhận input, xác thực, lưu dữ liệu, tích hợp dịch vụ ngoài | `security-and-hardening` |
| Làm giao diện/trang/component mới | `frontend-design` |
| Refactor để dễ đọc mà giữ nguyên hành vi | `code-simplification` |
| Yêu cầu lớn cần chia thành các bước thực hiện | `planning-and-task-breakdown` |
| Thiết lập project Neon hoặc mở rộng backend trên Neon | `neon` |
| Kết nối PostgreSQL, schema, migration hoặc branch Neon | `neon-postgres` |

## Quy tắc bắt buộc khi sửa API

1. **Trước khi code backend**, kiểm tra frontend đang gọi endpoint nào và dùng hợp đồng nào: `app/frontend/src/api/request.ts`, `app/frontend/src/features/*/services/`, `app/frontend/src/types/`, các component gọi service, `app/frontend/next.config.ts` và test liên quan. Ghi lại method, URL, request body, response body, mã trạng thái, lỗi và trường hợp thiếu dữ liệu.
2. **Trước khi code frontend**, kiểm tra backend thực sự cung cấp gì: controller trong `app/backend/src/Backend.API/`, DTO/validator/handler trong `app/backend/src/Backend.Application/`, `ApiResponse<T>`, middleware lỗi và OpenAPI/Scalar khi API đang chạy. Không suy đoán endpoint từ tên file hoặc chỉ dựa vào type phía frontend.
3. Mỗi thay đổi hợp đồng API phải đối chiếu **cả hai phía trước khi sửa**, cập nhật cả hai phía trong cùng tác vụ nếu cần, rồi kiểm tra lại bằng test hoặc request thực tế. Không âm thầm đổi tên field, kiểu, nullability, route, status code, cấu trúc lỗi hay quy tắc xác thực.
4. Quy ước hiện tại: frontend gọi `/api/*` qua `apiRequest`; Next.js proxy đến backend; response thành công dùng `{ success, message, data, errors? }`. `apiRequest<T>` trả `data` và ném lỗi nếu HTTP lỗi hoặc `success=false`. Backend dùng `api/[controller]` (mã mẫu Products đã gỡ, xem `docs/decisions/PDR-080-…`). Xác thực dùng JWT trong cookie HttpOnly `qlkltn_access` qua `AuthController` (`/api/auth/*`); endpoint QLKLTN mới phải khai báo `[Authorize]` hoặc `[Authorize(Roles = AppRoles.…)]`, và 401/403 trả `ApiResponse` (xem `docs/decisions/PDR-002-…`). Tệp bài nộp đi qua backend bằng `multipart/form-data` (`/api/topics/{id}/submissions`, `/api/submissions/{id}/file`); frontend không nhận khóa hay URL của object storage (xem `docs/decisions/PDR-058-…`). Kiểm tra mã nguồn hiện tại vì quy ước có thể thay đổi.
5. Khi thay đổi entity hoặc DTO có ảnh hưởng database, kiểm tra mapping EF Core và migration; không sửa migration đã áp dụng chỉ để che sai lệch. Xem kỹ SQL/migration trước khi áp dụng lên dữ liệu có thật.

## Cách làm và kiểm tra

- Giữ ranh giới các tầng hiện có. Đặt logic nghiệp vụ ở Application, truy cập dữ liệu ở Infrastructure, HTTP ở API; frontend không kết nối trực tiếp PostgreSQL/Neon.
- Không commit mật khẩu, connection string thật, token hoặc file dump. Dùng biến môi trường/secrets; không in secret ra log hoặc kết quả kiểm tra.
- Không tự chạy migration, seed, restore hoặc xóa trên database dùng chung/production chỉ để kiểm tra code. Xác định đúng database/branch trước khi thao tác.
- Chỉ chạy kiểm tra phù hợp với phần đã sửa. Backend: từ `app/backend/` chạy `dotnet restore Backend.sln --locked-mode`, `dotnet test Backend.sln --no-restore`; frontend: từ `app/frontend/` chạy `npm ci`, `npm run typecheck`, `npm run lint`, `npm test`, `npm run build` khi tương ứng. Nếu không chạy được, nêu rõ lý do.
- **CI frontend chạy cả `npm run format:check` (Prettier).** Trước khi commit mã frontend, chạy `npm run format:check` ở `app/frontend/`; lỗi thì chạy `npx prettier --write <file>` rồi kiểm tra lại. Đừng chỉ chạy typecheck, lint, test, build. `.prettierrc.json` đặt `endOfLine: auto` để file CRLF trên Windows và LF trên CI đều qua. CI còn chạy `npm audit --omit=dev --audit-level=high`, `dotnet restore --locked-mode` và build Release backend.
- Tôn trọng thay đổi có sẵn trong working tree; không hoàn tác hoặc ghi đè thay đổi ngoài phạm vi tác vụ.
