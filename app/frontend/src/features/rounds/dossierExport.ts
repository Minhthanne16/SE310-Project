import { ApiError } from '@/api/request';
import type { TopicStatus, TopicSummary } from '@/types/round';

// Xuất hồ sơ đợt (PDR-079 mục 4): GET /api/rounds/{id}/export?sections=…
export type DossierSection =
  'topics' | 'scores' | 'councils' | 'lecturers' | 'files';

// Cùng luật với ExportRules ở backend (OQ-042: tạm): các trạng thái này là
// "chưa xác nhận"; Không có nhóm, Không đủ điều kiện công bố và đề tài chưa
// từng có nhóm không tính.
export const UNCONFIRMED_STATUSES: readonly TopicStatus[] = [
  'Đã đăng ký',
  'Đang thực hiện',
  'Đang cho điểm',
  'Đã cho điểm',
  'Có lệch điểm',
];
export const CONFIRMED_STATUSES: readonly TopicStatus[] = [
  'Đã xác nhận',
  'Đã hoàn tất',
];

const sum = (summary: TopicSummary, statuses: readonly TopicStatus[]) =>
  statuses.reduce((n, s) => n + (summary.byStatus?.[s] ?? 0), 0);

// Số đề tài chưa xác nhận và đã xác nhận, đếm theo trạng thái hiệu lực.
export function confirmationCounts(summary: TopicSummary) {
  return {
    unconfirmed: sum(summary, UNCONFIRMED_STATUSES),
    confirmed: sum(summary, CONFIRMED_STATUSES),
  };
}

export interface ExportBlocked {
  unconfirmedCount: number;
  topics: { id: string; code: string; title: string; status: string }[];
}

export interface DossierFile {
  blob: Blob;
  fileName: string;
}

// Tên tệp từ Content-Disposition (filename*=UTF-8'' hoặc filename=).
export function fileNameFrom(header: string | null, fallback: string): string {
  if (!header) return fallback;
  const star = /filename\*=UTF-8''([^;]+)/i.exec(header);
  if (star) return decodeURIComponent(star[1].trim().replace(/"/g, ''));
  const plain = /filename="?([^";]+)"?/i.exec(header);
  return plain ? plain[1].trim() : fallback;
}

// Tải thân nhị phân bằng fetch (apiRequest chỉ đọc JSON); lỗi đọc ApiResponse
// JSON, 409 mang data ExportBlocked.
export async function exportDossier(
  roundId: string,
  sections: DossierSection[],
): Promise<DossierFile> {
  let response: Response;
  try {
    response = await fetch(
      `/api/rounds/${encodeURIComponent(roundId)}/export?sections=${sections.join(',')}`,
      { cache: 'no-store' },
    );
  } catch {
    throw new ApiError(
      'Không kết nối được máy chủ. Kiểm tra mạng rồi thử lại.',
      0,
    );
  }
  if (!response.ok) {
    let message = `Không xuất được hồ sơ đợt (HTTP ${response.status}).`;
    let data: unknown = null;
    try {
      const body = (await response.json()) as {
        message?: string;
        data?: unknown;
      };
      if (body.message) message = body.message;
      data = body.data ?? null;
    } catch {
      if (response.status === 401)
        message = 'Phiên đăng nhập đã hết hạn. Tải lại trang và đăng nhập lại.';
      else if (response.status === 403)
        message = 'Bạn không có quyền xuất hồ sơ đợt.';
    }
    throw new ApiError(message, response.status, data);
  }
  const fallback = `ho-so-dot.${sections.includes('files') ? 'zip' : 'xlsx'}`;
  return {
    blob: await response.blob(),
    fileName: fileNameFrom(
      response.headers.get('Content-Disposition'),
      fallback,
    ),
  };
}

export function saveBlob(file: DossierFile): void {
  const url = URL.createObjectURL(file.blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = file.fileName;
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 0);
}
