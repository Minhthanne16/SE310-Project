// Định dạng số chung (DESIGN/02, quyết định 2026-12-06 15:06): dấu chấm thập
// phân ở màn hình, bảng, thống kê và tệp xuất; không phân tách hàng nghìn.

const isMissing = (
  value: number | null | undefined,
): value is null | undefined =>
  value === null || value === undefined || Number.isNaN(value);

// Điểm tổng (Điểm KL): luôn đủ một chữ số thập phân, 9 → "9.0", 7.15 → "7.2" (QĐ 159 Đ13, PDR-087).
export function formatScore(
  value: number | null | undefined,
  empty = '—',
): string {
  return isMissing(value) ? empty : value.toFixed(1);
}

// Số lẻ khác (điểm thành phần, hệ số, ngưỡng, điểm tối đa): tối đa
// `maxDigits` chữ số, bỏ số 0 thừa, 8.5 → "8.5", 2 → "2".
export function formatDecimal(
  value: number | null | undefined,
  maxDigits = 2,
  empty = '—',
): string {
  if (isMissing(value)) return empty;
  const factor = 10 ** maxDigits;
  return String(Math.round(value * factor) / factor);
}

// Nhận cả "7,5" lẫn "7.5" từ ô nhập; hiển thị lại bằng dấu chấm.
export const normalizeDecimalInput = (raw: string) =>
  raw.trim().replace(',', '.');
