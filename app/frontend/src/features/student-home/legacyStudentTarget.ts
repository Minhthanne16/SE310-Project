// Chuyển hướng route Sinh viên cũ (PDR-089, bảng C). Đích tính từ ngữ cảnh Sinh viên:
// đợt hiện tại và đề tài dùng được của nhóm.
export type LegacyStudentKind = 'dang-ky' | 'don-dang-ky' | 'de-tai' | 'dot';

export interface LegacyStudentContext {
  currentRoundId: string | null;
  topicId: string | null;
}

export function legacyStudentTarget(
  kind: LegacyStudentKind,
  { currentRoundId, topicId }: LegacyStudentContext,
): string {
  if (kind === 'de-tai' && topicId)
    return `/de-tai/${encodeURIComponent(topicId)}`;
  if (!currentRoundId) return '/';
  const round = `/sv/dot/${encodeURIComponent(currentRoundId)}`;
  if (kind === 'dang-ky') return `${round}?tab=de-tai`;
  if (kind === 'don-dang-ky') return `${round}?tab=de-xuat`;
  return round;
}

// /sv?dot={id} → trang đợt; /sv không có dot → trang chủ (landing).
export function legacyStudentHomeTarget(
  dot: string | string[] | undefined,
): string {
  const id = (Array.isArray(dot) ? dot[0] : dot)?.trim();
  return id ? `/sv/dot/${encodeURIComponent(id)}` : '/';
}
