# 04 · Đặc tả thành phần dùng chung

Đặc tả các thành phần `app-*`, `dialog`, `status-state` và toast **đúng như CSS và TSX đang có** (đối chiếu ngày 2026-12-01, sau [PDR-074](../decisions/PDR-074-luoi-4px.md) và [PDR-076](../decisions/PDR-076-thang-co-chu-theo-canvas.md)). Tệp này không thiết kế thêm: trạng thái nào CSS chưa viết thì ghi **chưa định nghĩa**, và gom ở [mục Khoảng trống](#khoảng-trống). Khi lệch với mã, mã đúng; sửa tệp này trong cùng thay đổi.

Đọc [../DESIGN.md](../DESIGN.md) trước (quy tắc, token ba lớp). Lớp CSS nằm ở `app/frontend/src/index.css`; thành phần React ở `app/frontend/src/components/ui/`.

## Quy ước chung

- Giá trị ghi dạng `token` (giá trị giải ra). Chỗ chỉ có số là số viết thẳng trong CSS.
- **Focus bàn phím:** liên kết và nút trong `.app-shell`, `.dialog`, `.app-drawer`, `.app-gate`, `.login-page`, `.status-page`, `.status-page-shell` có viền `2px solid var(--link)`, cách 2px. Bảng trạng thái ghi "viền focus chung". Nút đặt ngoài các vùng này không được quy tắc đó phủ.
- **Ô nhập trong vùng ứng dụng** (`.app-shell input`, `.dialog input`, `.login-page input`, `.app-select`) khi `:focus`: viền `--field-line-focus`, bóng `--field-focus-ring`. Ghi là "vòng focus ô nhập". `textarea:focus` dùng cùng viền và vòng focus này; `textarea[aria-invalid]` viền `--field-line-error`, `textarea:disabled` dùng cặp `--field-disabled-*`.
- **Chuyển động:** các thành phần dưới đây không có transition, trừ khi ghi rõ.
- **Active (đang nhấn):** không thành phần dùng chung nào định nghĩa `:active`. Các bảng dưới ghi "chưa định nghĩa" một lần cho đủ.

## Nút: `app-button`

**Lớp:** `app-button` (nền, bắt buộc) + một biến thể `app-button-primary` hoặc `app-button-danger`; thêm `app-button-small` khi cần thấp hơn.

**Cấu tạo:** `<button type="button" class="app-button">` hoặc `<Link class="app-button">`; nội dung là chữ, có thể kèm biểu tượng `lucide-react` (khoảng cách 8px).

| Biến thể | Nền | Chữ | Viền 1px |
| --- | --- | --- | --- |
| Phụ (mặc định) | `--button-bg` (`--surface`) | `--button-ink` (`--ink`) | `--button-line` (`--line-input`) |
| Chính | `--button-primary-bg` (`--ink`) | `--button-primary-ink` (`--surface`) | `--button-primary-bg` |
| Nguy hiểm | như nút phụ | `--button-danger-ink` (`--danger-ink`) | `--button-danger-line` (`--danger-line`) |

**Kích thước:** cao tối thiểu `--btn-h` (44px), `small` là `--btn-h-sm` (40px); đệm ngang 16px (`small` 12px); bo `--button-radius` (`--radius-control-sm`, 8px); chữ 14px đậm 600.

| Trạng thái | Phụ | Chính | Nguy hiểm |
| --- | --- | --- | --- |
| Mặc định | bảng trên | bảng trên | bảng trên |
| Hover (không disabled) | nền `--button-bg-hover` (`--surface-2`) | nền `--button-primary-bg-hover` (`--ink-2`) | nền `--button-danger-bg-hover` (`--danger-bg-soft`) |
| Active | chưa định nghĩa | chưa định nghĩa | chưa định nghĩa |
| Focus-visible | viền focus chung | viền focus chung | viền focus chung |
| Disabled | `opacity: 0.6`, `cursor: not-allowed` | như bên | như bên |
| Đang xử lý | không có kiểu CSS riêng. Cách đang dùng (`ConfirmDialog`): `disabled`, `aria-busy`, đổi nhãn "Đang xử lý..." | như bên | như bên |

**Truy cập:** `type="button"` trừ khi nộp form; nhãn là động từ nói rõ hành động; nút mở hộp thoại dùng `aria-haspopup="dialog"`. Disabled vì quy tắc nghiệp vụ thì nêu lý do bằng chữ gần đó ([PDR-056](../decisions/PDR-056-thong-bao-thao-tac-bang-toast.md)). `:disabled` chỉ áp cho `<button>`, không áp cho `<Link>`.

**Dùng ở:** hầu hết màn: `ConfirmDialog`, `ChangePasswordDialog`, hội đồng, phản biện, mẫu phiếu, đề cương, bài nộp, thống kê, Trang chủ đợt, không gian đề tài, đề tài. Một số tính năng có họ nút riêng (xem Khoảng trống).

## Nút biểu tượng: `app-icon-button`

**Cấu tạo:** `<button class="app-icon-button" aria-label="…">` chứa một biểu tượng `aria-hidden`.

**Kích thước:** 40×40 (`--btn-h-sm`), bo `--button-radius` (8px), không viền, không nền.

| Trạng thái | Kiểu |
| --- | --- |
| Mặc định | màu `--button-ink` (`--ink`) |
| Hover (không disabled) | nền `--button-bg-hover` (`--surface-2`) |
| Active | chưa định nghĩa |
| Focus-visible | viền focus chung |
| Disabled | `opacity: 0.6`, `cursor: not-allowed` |

**Truy cập:** bắt buộc `aria-label`. **Dùng ở:** nút đóng ngăn kéo, nút lên/xuống/xóa trong `CouncilEditor`, hàng thao tác mẫu phiếu.

## Chip trạng thái: `app-chip`

**Cấu tạo:** `<span class="app-chip app-chip-…">Nhãn chữ</span>`. Không bấm được.

**Kích thước:** `inline-block`, đệm 4×12, bo `--chip-radius` (`--radius-pill`), 12px đậm 600, không xuống dòng.

| Biến thể | Nền / chữ (token thành phần) | Ý nghĩa đang dùng |
| --- | --- | --- |
| `app-chip` | `--chip-bg` / `--chip-ink` (`--surface-2` / `--ink-2`) | trung tính |
| `app-chip-active` | `--chip-ok-bg` / `--chip-ok-ink` | đang diễn ra, đã duyệt, đã công bố |
| `app-chip-pending` | `--chip-warn-bg` / `--chip-warn-ink` | chờ xử lý, Nháp |
| `app-chip-info` | `--chip-info-bg` / `--chip-info-ink` | thông tin |
| `app-chip-error` | `--chip-danger-bg` / `--chip-danger-ink` | lỗi, vượt mức, hủy |
| `app-chip-disabled` | `--chip-bg` / `--chip-muted-ink` (`--muted`) | đã kết thúc, chưa nộp; là **màu mờ**, không phải trạng thái tương tác |

**Trạng thái tương tác:** không áp dụng (hover, active, focus, disabled đều không có). Chip bấm được hoặc chip chọn: chưa định nghĩa.

**Truy cập:** luôn có nhãn chữ, không chỉ dựa vào màu. **Dùng ở:** `RoundChips`, `TemplateStatusChip`, hội đồng, phản biện, đề cương, bài nộp, thống kê, không gian đề tài. `app-chip-row` (hàng chip) chưa có nơi dùng.

## Bảng: `app-table-scroll` + `app-table`

**Cấu tạo:**

```html
<div class="app-table-scroll">
  <table class="app-table">
    <thead><tr><th scope="col">…</th></tr></thead>
    <tbody><tr><td>…</td></tr></tbody>
  </table>
</div>
```

**Token và kích thước:** khung cuộn ngang, viền 1px `--table-line` (`--line`), bo `--table-radius` (`--radius-card`, 12px), nền `--table-bg`. Bảng rộng 100%, chữ 14px; ô đệm 12×16 (`data-table`: ngang 12px, hai mép 16px), căn trái, `vertical-align: top`, kẻ dưới 1px `--table-line` (hàng cuối bỏ kẻ). Tiêu đề nền `--table-head-bg` (`--canvas`), chữ `--table-head-ink` (`--muted`) 14px đậm 600.

| Trạng thái | Kiểu |
| --- | --- |
| Hover hàng, hàng chọn, hàng bấm được | chưa định nghĩa |
| Focus-visible | chỉ phần tử bên trong (viền focus chung) |
| Sắp xếp cột | chưa định nghĩa |
| Rỗng | không có kiểu trong bảng; dùng `status-state app-empty` thay cho bảng hoặc dưới bảng |
| Đang tải, lỗi | không có kiểu trong bảng; xem "Đang tải và lỗi tải" |

**Truy cập:** `<th scope="col">`; cột thao tác có tiêu đề ẩn bằng `app-visually-hidden`; khung cuộn cần đặt tên khi đứng riêng (`role="region"` + `aria-label`, như `CouncilPanel`). **Dùng ở:** hội đồng, phản biện, mẫu phiếu, hướng dẫn, thống kê, cấu hình đợt.

## Thẻ: `app-card`, `app-card-header`

**Cấu tạo:** `<section class="app-card">` + tùy chọn `<div class="app-card-header"><h2>…</h2>…</div>`.

**Token và kích thước:** cột dọc cách 20px, đệm 24px, viền 1px `--card-line`, bo `--card-radius` (16px), nền `--card-bg`, **không bóng**. Header: xếp ngang, tự xuống dòng, hai đầu, cách 12px; `h2` 18px đậm 700.

**Biến thể:** không có. **Trạng thái:** hover, active, focus, disabled, chọn: chưa định nghĩa (thẻ không bấm được). Thẻ đợt ở Trang chủ là `round-card`, lớp riêng.

**Truy cập:** dùng thẻ ngữ nghĩa và `aria-label`/`aria-labelledby` khi là vùng độc lập. **Dùng ở:** hội đồng, mẫu phiếu, đề cương, đợt, thống kê, không gian đề tài.

## Hộp thoại: `dialog-backdrop` + `dialog`

**Cấu tạo:**

```html
<div class="dialog-backdrop">
  <div class="dialog" role="alertdialog" aria-modal="true" aria-labelledby="…" aria-describedby="…">
    <div class="login-form">
      <div class="login-heading"><h2>…</h2><p>…</p></div>
      <div role="alert" class="login-error">…</div>
      <div class="dialog-actions dialog-actions-split">
        <button class="app-button">Hủy</button>
        <button class="app-button app-button-primary">Xác nhận</button>
      </div>
    </div>
  </div>
</div>
```

Thành phần sẵn: `ConfirmDialog` (`components/ui/ConfirmDialog.tsx`). Nó mượn `login-form`, `login-heading`, `login-error` của trang đăng nhập.

| Biến thể | Hiệu lực |
| --- | --- |
| `dialog` | rộng tối đa `--dialog-w` (480px) |
| `dialog dialog-medium` | `--dialog-w-md` (560px) |
| `dialog dialog-wide` | `--dialog-w-wide` (880px); chưa có nơi dùng |
| `dialog-actions` | các nút dồn phải, cách 12px |
| `dialog-actions dialog-actions-split` | nút an toàn sát trái, nút hành động sát phải |

**Token và kích thước:** nền mờ `--overlay`, `z-index: 50`, đệm 16px, căn giữa. Hộp rộng 100%, cao tối đa `100vh - 32px` (cuộn trong hộp), đệm 24px, bo `--dialog-radius` (`--radius-card`, 12px), nền `--dialog-bg`, chữ `--dialog-ink`, bóng `--dialog-shadow` (`--shadow-popup`). Tiêu đề `.dialog .login-heading h2` 20px. `login-form` giới hạn nội dung 400px và cách khối 24px.

| Trạng thái | Kiểu |
| --- | --- |
| Mở / đóng | gắn hoặc gỡ khỏi DOM; không có hiệu ứng |
| Hover, active, disabled | không áp dụng cho hộp; nút bên trong theo `app-button` |
| Focus | `ConfirmDialog`: tiêu điểm đầu ở nút an toàn |
| Đang xử lý | `ConfirmDialog`: khóa cả hai nút, `aria-busy`, Esc bị bỏ qua |
| Lỗi | khối `login-error` `role="alert"` trong hộp (lỗi không chuyển thành toast) |

**Truy cập:** `role="dialog"` hoặc `alertdialog` (xác nhận), `aria-modal="true"`, `aria-labelledby`, `aria-describedby`; Esc đóng; giữ và trả tiêu điểm bằng `useDialogFocus` (`src/lib/useDialogFocus.ts`). CSS không tự làm các việc này. Bấm nền mờ không đóng `ConfirmDialog`.

**Dùng ở:** `ConfirmDialog` (hội đồng, mẫu phiếu, phản biện, cấu hình điểm, đợt, bài nộp, hủy ghi danh), `ChangePasswordDialog`, `CouncilReasonDialog`, hộp "Duyệt đề cương" trong `OutlineSection`. `ChangePasswordDialog` và hộp "Duyệt đề cương" cũng dùng `useDialogFocus`.

## Ngăn kéo: `app-drawer-backdrop` + `app-drawer`

**Cấu tạo:** `app-drawer-backdrop` > `<aside class="app-drawer" role="dialog" aria-modal="true" aria-labelledby="…">` > `app-drawer-header` (tiêu đề `h2` + nút đóng `app-icon-button`), `app-drawer-body`, `app-drawer-footer` (tùy chọn). Trong body có thể chia `app-drawer-section` (kẻ trên, `h3`) và `app-drawer-actions`; hai lớp này chưa có nơi dùng.

**Token và kích thước:** nền mờ `--overlay`, `z-index: 45`, dồn phải. Ngăn rộng 100% tối đa **480px** (viết thẳng, không dùng token), cao 100%, nền `--drawer-bg`, bóng `--drawer-shadow`. Header và footer đệm 20×24, hai đầu, kẻ `--drawer-line`; `h2` 20px đậm 700. Body chiếm phần còn lại, cuộn dọc, đệm 24px, khối cách 24px. `h3` trong section 16px đậm 700.

**Biến thể:** không có trong `app-*`; `eval-drawer` nới tối đa 760px.

**Trạng thái:** mở/đóng bằng gắn hoặc gỡ khỏi DOM, không hiệu ứng trượt. Đang tải, lỗi, disabled: chưa định nghĩa ở mức ngăn kéo (xử lý ở nội dung và nút).

**Truy cập:** như hộp thoại: `useDialogFocus`, Esc đóng (bỏ qua khi đang lưu), bấm nền mờ đóng khi không bận. Mỗi thành phần tự viết phần này, chưa có component ngăn kéo chung.

**Dùng ở:** `CouncilDrawer`, `TemplateDrawer`, ngăn gán mẫu ở `RoundAssignmentList` và `TemplateAssignmentSection`.

## Trạng thái trống: `status-state`, `app-empty`

**Cấu tạo:** `<section class="status-state app-empty">` gồm biểu tượng (tùy chọn, `aria-hidden`), `h2`, `p`, liên kết `status-state-action` (tùy chọn). Thành phần sẵn: `StatusState` (`variant="building" | "notFound"`, `fullPage` dựng bố cục Trang404 bằng lớp `status-page-*`).

**Token và kích thước:** cột dọc căn trái cách 8px, đệm 28px, viền **đứt** 1px `--empty-line` (`--line-input`), bo `--empty-radius` (16px), nền `--empty-bg`, chữ `--empty-ink` (`--muted`), rộng tối đa 560px; `app-empty` bỏ giới hạn rộng. `h2` 16px đậm 700 màu `--empty-title-ink`; `p` 14px.

| Phần | Trạng thái | Kiểu |
| --- | --- | --- |
| `status-state-action` | mặc định | 14px đậm 600, `--link`, không gạch chân, cách trên 8px |
| | hover | `--link-hover` |
| | focus-visible | viền focus chung |
| | active, disabled | chưa định nghĩa |
| Khung | lỗi | không có kiểu riêng; cùng khung, thêm `role="alert"` |
| Khung | đang tải | chưa định nghĩa |

**Truy cập:** tiêu đề nối bằng `aria-labelledby`; khung báo lỗi tải trang dùng `role="alert"`. **Dùng ở:** hầu hết danh sách; `StatusState` dùng ở `SectionPlaceholder`, chi tiết đợt, Trang chủ đợt, chi tiết đề tài, `not-found`.

## Toast: `app-toast` và `AppToaster`

**Cách dùng:** gọi `toast.success(...)` / `toast.error(...)` từ `react-hot-toast`; nơi hiện là `AppToaster` (gắn một lần trong `AppShell`), góc trên phải. Khi nào dùng toast xem [../DESIGN.md](../DESIGN.md#thông-báo-toast-banner-hay-tại-chỗ).

**Lớp:** `app-toast` + `app-toast-success` hoặc `app-toast-error` (CSS viết dạng `div.app-toast` để thắng kiểu mặc định của thư viện); `app-toast-action` cho nút trong toast.

| Biến thể | Nền / chữ / viền | Thời gian |
| --- | --- | --- |
| Mặc định | `--toast-bg` / `--toast-ink` / `--toast-line` | 5 giây |
| Thành công | `--toast-success-bg` / `-ink` / `-line` (`--ok-bg-soft`, `--ok-ink`, `--ok-line`); biểu tượng `--ok-ink` trên `--surface` | 5 giây |
| Lỗi | `--toast-error-bg` / `-ink` / `-line` (`--danger-bg`, `--danger-ink`, `--danger-line`); biểu tượng `--danger-ink` | 8 giây |
| Có nút kèm | thêm `app-toast-action` | nơi gọi đặt 15 giây |

**Kích thước:** rộng tối đa 440px, đệm 12×16, bo `--toast-radius` (12px), bóng `--toast-shadow` (`--shadow-menu`), 14px đậm 500.

| `app-toast-action` | Kiểu |
| --- | --- |
| Mặc định | khối riêng dưới chữ, cao tối thiểu 40px (`--btn-h-sm`), 14px đậm 600, `--toast-action-ink` (`--link`) |
| Hover | `--toast-action-ink-hover`, gạch chân |
| Focus-visible | viền focus chung (toast nằm trong `.app-shell`) |
| Active, disabled | chưa định nghĩa |

**Đang tải, cảnh báo, thông tin:** chưa định nghĩa kiểu. **Truy cập:** thư viện gắn `role="status"`, `aria-live="polite"` cho cả toast lỗi. Nút đóng: không có. **Dùng ở:** mọi thao tác thêm, sửa, xóa, gửi; `app-toast-action` ở nhập người dùng (`UserManagementPage`). Trang công khai chưa gắn `AppToaster`.

## Ô chọn: `app-select`

**Cấu tạo:** `<select class="app-select">` kèm `<label>` (nhìn thấy hoặc `app-visually-hidden`).

**Token và kích thước:** cao `--field-h` (44px), rộng 100%, đệm ngang 12px, viền 1px `--field-line`, bo `--field-radius` (`--radius-control`, 8px), nền `--field-bg`, chữ `--field-ink` 14px.

| Trạng thái | Kiểu |
| --- | --- |
| Mặc định | như trên |
| Hover, active | chưa định nghĩa |
| Focus | vòng focus ô nhập |
| Disabled | nền `--field-disabled-bg` (`--surface-2`), chữ `--field-disabled-ink` (`--muted`) |
| Lỗi (`aria-invalid`) | viền `--field-line-error` (`--danger-ink`) |
| Đang tải | chưa định nghĩa |

**Biến thể theo ngữ cảnh:** `eval-assign-card` hạ còn 40px; `app-filters` và trang thống kê chỉnh rộng/cao riêng. **Dùng ở:** `CouncilEditor`, gán mẫu cho đợt, thống kê.

## Ô ngày: `app-date` (`DateInput`)

**Thành phần:** `DateInput` (`components/ui/DateInput.tsx`): ô chữ `app-date-field` gõ `dd/mm/yyyy`, ô `date` ẩn `app-date-picker`, nút lịch `app-date-btn`. Giá trị vào ra là `yyyy-MM-dd`.

**Kiểu:** CSS dùng chung chỉ lo bố cục và nút. Khung ô chữ (cao, viền, bo) do lớp của nơi dùng truyền qua `className`. `app-date-has-picker` chừa 40px bên phải. Nút lịch 40×40, bo 8px, nền trong, màu `--muted`.

| Trạng thái | Kiểu |
| --- | --- |
| Nút: hover | màu `--ink` |
| Nút: focus-visible | viền 2px `--link`, nằm trong (`outline-offset: -2px`) |
| Nút: active | chưa định nghĩa |
| `disabled` / `readOnly` | không vẽ nút lịch và ô ẩn; kiểu ô chữ theo nơi dùng |
| Lỗi | gắn `aria-invalid` khi chữ gõ không phải ngày; ô chữ viền `--field-line-error` |

**Truy cập:** nút có `aria-label` "Chọn ngày" (hoặc "Chọn ngày: …"); ô ẩn `aria-hidden`, `tabIndex -1`. **Dùng ở:** `CouncilEditor`, hồ sơ, cấu hình đợt, bài nộp, form người dùng.

## Dải lọc: `app-segmented`

**Cấu tạo:** `<div class="app-segmented" role="group" aria-label="…">` chứa các `<button type="button" aria-pressed>`.

**Kiểu:** khung `--surface-2`, bo 12px, đệm 4px, cách 4px, tự xuống dòng. Nút cao 40px, đệm ngang 16px, bo 8px, viền trong suốt, 14px đậm 600, `--muted`. Chưa có token thành phần.

| Trạng thái | Kiểu |
| --- | --- |
| Đang chọn (`aria-pressed="true"`) | nền `--surface`, viền `--line`, chữ `--ink` |
| Hover (chưa chọn) | chữ `--ink` |
| Disabled | `opacity: 0.6`, `cursor: not-allowed` |
| Active | chưa định nghĩa |
| Focus-visible | viền focus chung |

**Dùng ở:** `SupervisionPage`, `ReviewerTopicsPage`.

## Liên kết và chữ phụ

| Lớp | Kiểu | Trạng thái | Dùng ở |
| --- | --- | --- | --- |
| `app-link` | đậm 600, `--link`, không gạch chân | hover: `--link-hover`, gạch chân; focus: viền chung; visited, active: chưa định nghĩa | `CouncilDetail` |
| `app-back-link` | liên kết quay lại, 14px đậm 600 `--link` | hover: chưa định nghĩa | chưa có nơi dùng |
| `app-muted` | 14px `--muted` | không áp dụng | rất nhiều màn |
| `app-config-hint` | khối, 12px thường, `--muted-2` | không áp dụng | mẫu phiếu |
| `app-visually-hidden` | ẩn khỏi mắt, trình đọc màn hình vẫn đọc | không áp dụng | nhãn ẩn, tiêu đề cột thao tác |

## Đang tải và lỗi tải

- Cả trang chưa có phiên: `app-gate` + `app-spinner` (28px, viền 3px, quay 0.8 giây; tắt khi `prefers-reduced-motion`), khung `role="status"`, spinner `aria-hidden`. Lỗi phiên: `app-gate` `role="alert"` + nút `app-button`. Chỉ `AppShell` dùng spinner.
- Trong trang: `<p role="status" class="app-muted">Đang tải …</p>`.
- Lỗi tải: `<section class="status-state" role="alert">`.
- Skeleton: `Skeleton` (`components/ui/Skeleton.tsx`, lớp `app-skeleton`, 16px cao, bo `--radius-control-sm`, ánh sáng chạy 1,2 giây, tắt khi `prefers-reduced-motion`), `aria-hidden`; vùng chứa đặt `aria-busy`.
- Bảng `DataTable` có sẵn ba trạng thái qua prop: `loading` (5 hàng skeleton, `aria-busy`), `error` + `onRetry` (`role="alert"`, nút Thử lại, thay cho các hàng) và `empty={{ title, description? }}` (khi không có hàng). Trang mới dùng các prop này thay cho dòng chữ "Đang tải" tự viết; trang Quản lý người dùng đã chuyển sang.
- Hàng bảng đổi nền khi rê chuột (`--table-head-bg`, 150ms).

## Giải thích: `InfoTip`

`<InfoTip label="Giải thích …">nội dung</InfoTip>`, đặt cạnh tiêu đề trong `<div class="app-title-row">` (không đặt bên trong thẻ tiêu đề).

| Phần | Kiểu |
| --- | --- |
| Nút | `app-icon-button` 40×40, biểu tượng `Info` 20, màu `--muted`; hover và focus theo `app-icon-button` |
| Ô nổi | rộng tối đa 360px, cách mép màn 16px, `position: fixed`; nền `--surface`, viền `--line`, bo `--radius-block`, bóng `--shadow-menu`, chữ 12px `--ink-2` |
| Mở | rê chuột, focus bàn phím, chạm |
| Đóng | rời chuột, mất focus, bấm ra ngoài, Escape, cuộn trang |

**Truy cập:** nút có `aria-label`, `aria-expanded`, `aria-describedby` trỏ tới nội dung `role="tooltip"`. Không dùng cho lỗi, cảnh báo hay lý do nút bị khóa.

## Chế độ chỉ xem: `useEditMode`, `ReadOnlyChip`, `EditActions`

`components/ui/EditMode.tsx`.

| Phần | Kiểu |
| --- | --- |
| Dòng tiêu đề | `app-edit-head`: trái `app-edit-title`, phải `app-edit-actions`; hẹp thì xuống dòng |
| `ReadOnlyChip` | `app-chip app-chip-info` "Chỉ xem", chỉ khi chưa sửa |
| `EditActions` | chỉ xem: `app-button` "Chỉnh sửa" có biểu tượng bút; đang sửa: thao tác phụ, `app-button` "Hủy", `app-button-primary` Lưu |
| Hộp hỏi khi rời | `alertdialog` "Lưu thay đổi?": Ở lại (nhận tiêu điểm đầu), Không lưu (`app-button-danger`), Lưu; Escape là Ở lại |

`useEditMode` giữ trạng thái, đưa tiêu điểm vào ô đầu khi vào sửa, trả về nút khi thoát, chặn click rời trang khi có thay đổi. Quy tắc dùng ở [../DESIGN.md](../DESIGN.md).

## Dòng lý do khóa: `app-lock-note`

14px `--warn-ink`, rộng tối đa 48rem, đặt ngay dưới `app-edit-head` (trong `app-card` được kéo sát lại 12px). Dùng ở chi tiết đợt (thông tin đợt, mốc thời gian, vai trò giảng viên, cấu hình điểm, mẫu phiếu, phân công phản biện); nút Chỉnh sửa tắt trỏ `aria-describedby` tới dòng này.

## Bộ lọc: `app-filter*`

Theo artboard `BoLoc`; thành phần React là `FilterPopover` (`components/ui/FilterPopover.tsx`, nhận `groups`, `onChange`, `onClear`; lựa chọn đầu mỗi nhóm là "không lọc"). Escape, "Xong" và gỡ chip trả tiêu điểm về nút; bấm ra ngoài hoặc rời tiêu điểm thì đóng. Dùng ở tab Giảng viên của chi tiết đợt. Cấu trúc: `app-filter` > `app-filter-anchor` > nút `app-button app-filter-button` (số đang lọc `app-filter-count`) và hộp `app-filter-popover` rộng `--filter-pop-w` chứa `fieldset.app-filter-group`, nhãn `app-filter-option`, `app-filter-footer` (`app-filter-clear` và nút chính); bên cạnh là các `app-filter-chip` cao 40px có nút gỡ 40×40. Hành vi và truy cập: [../DESIGN.md](../DESIGN.md#bộ-lọc).

## Thẻ số liệu: `app-stats`

`StatCards` (`components/ui/StatCards.tsx`): `dl.app-stats`, mỗi thẻ gồm `dt` (12px) và `dd` (20px đậm 700), viền `--line`, bo `--radius-block`; `data-tone` `info`, `warn`, `danger` đổi nền, nhãn vẫn nói rõ nghĩa. Dùng ở mục Phản biện và Hội đồng.

## Khung trang

| Lớp | Kiểu | Trạng thái |
| --- | --- | --- |
| `app-shell`, `app-main` | xếp ngang sidebar và phần chính, nền `--surface` | không áp dụng |
| `app-sidebar` | rộng 256px, dính đầu trang, cao 100vh, cuộn riêng, kẻ phải `--line`. Dưới 900px thành ngăn trượt từ trái (`.is-open`, 0.2 giây, tắt khi giảm chuyển động), `z-index: 40`, kèm `app-backdrop` (`--overlay`, 30) | mở: khóa cuộn trang, giữ tiêu điểm, Esc đóng |
| `app-logo` | ô chữ Q 36px nền `--accent` + tên | hover: chưa định nghĩa |
| `app-nav`, `app-nav-title` | nhóm menu; nhãn 12px hoa, `--muted-2` | không áp dụng |
| `app-nav-item` | cao 44px, bo 8px, 14px đậm 500 | hover: `--surface-2`; `.is-active`: `--surface-3`, đậm 600, kèm `aria-current="page"` |
| `app-topbar` | cao tối thiểu 64px, đệm 12×32 (hẹp 12×16), kẻ dưới | không áp dụng |
| `app-menu-toggle` | 40×40, bo 8px, viền `--line-input`; chỉ hiện dưới 900px; `aria-controls`, `aria-expanded`, `aria-label` | hover: `--button-bg-hover` |
| `app-content` | tối đa 1240px, đệm 32/40/56 (hẹp 24/16/40), khối cách 20px | không áp dụng |
| `app-page-heading` | `h1` 28px đậm 700 (hẹp 20px), `p` 14px `--muted` | không áp dụng |
| `app-heading-row` | tiêu đề và nút ở hai đầu, tự xuống dòng | không áp dụng |

## Lớp có trong CSS nhưng chưa có nơi dùng

Kiểm ngày 2026-12-01 (tìm trong `*.ts`, `*.tsx`, bỏ test), xem [OQ-023](../OPEN_QUESTIONS.md): `app-toolbar`, `app-toolbar-actions`, `app-filters`, `app-search`, `app-pagination`, `app-choice-group`, `app-choice`, `app-switch`, `app-back-link`, `app-chip-row`, `app-drawer-section`, `app-drawer-actions`, `dialog-wide`. Bốn lớp từng nằm trong OQ-023 nay đã được dùng: `app-link`, `app-chip-error`, `app-segmented`, `dialog-medium`.

Vì chưa có màn nào dùng, kiểu và truy cập của các lớp này chưa được kiểm chứng trên giao diện:

| Lớp | Kiểu đang có | Trạng thái đã định nghĩa |
| --- | --- | --- |
| `app-toolbar`, `app-toolbar-actions` | hàng công cụ, hai đầu, cách 12px; nhóm nút cách 12px | không có |
| `app-filters` | hàng ô lọc cách 12px; `app-select` bên trong rộng tự động, tối thiểu 172px, cao 40px | theo `app-select` |
| `app-search` | ô tìm 220–340px, biểu tượng trái, ô cao 40px, viền `--field-line`, bo `--field-radius` | vòng focus ô nhập |
| `app-pagination` | chỉ bố cục hai đầu; nút phân trang chưa định nghĩa | không có |
| `app-choice-group`, `app-choice`, `app-switch` | bố cục nhãn và ô chọn 20px; `app-switch` chưa vẽ kiểu công tắc | mặc định của trình duyệt |

## Khoảng trống

Ghi nhận, chưa quyết định cách xử lý. Câu hỏi thiết kế nằm ở [OQ-035](../OPEN_QUESTIONS.md).

**Trạng thái chưa định nghĩa** ([OQ-035](../OPEN_QUESTIONS.md))

1. Không thành phần nào có `:active`.
2. Chưa có lớp ô chữ dùng chung; `input` ngoài các vùng ứng dụng dùng kiểu focus chung với `textarea` (`--field-line-focus`, `--field-focus-ring`) từ khi gỡ Products ([PDR-080](../decisions/PDR-080-go-bo-ma-mau-products.md)).
3. Chưa có kiểu chung cho đang tải của nút, bảng, ngăn kéo; chưa có skeleton; toast chưa có kiểu đang tải hay cảnh báo.

**Lệch quy tắc hoặc chưa thống nhất**

4. Số viết thẳng trùng token: `app-drawer` 480px, `app-content` 1240px, `app-filters`/`app-search` 40px, nhiều bo 8/12px.
5. `ConfirmDialog` phụ thuộc lớp `login-*`; `StatusState` đặt `id` cố định nên hai khung trên một trang sẽ trùng `id`.
6. Nhiều tính năng còn họ nút, chip, popup, bảng riêng (`tpc-`, `usr-`, `rnd-`, `prf-`, `sub-`...) không đi qua token thành phần. Đặc tả này không bao gồm chúng.
