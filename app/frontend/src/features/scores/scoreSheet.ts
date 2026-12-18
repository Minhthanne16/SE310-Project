import type {
  ScoreBoard,
  ScoreEntry,
  ScoreRole,
  ScoreSheetInput,
  ScoreTemplate,
} from '@/types/score';
import { scoreDeviations } from '@/features/topics/topicUtils';
import type { RoleScores } from '@/types/topic';
import { formatDecimal, normalizeDecimalInput } from '@/lib/number';

// Ô đang nhập theo hạng mục cấp cuối (chuỗi người dùng gõ).
export type SheetDraft = Record<string, string>;

export const ROLE_LABEL: Record<ScoreRole, string> = {
  Supervisor: 'CBHD',
  Reviewer: 'CBPB',
  Chair: 'CTHĐ',
  Secretary: 'TKHĐ',
};

// Điểm phiếu: tối đa hai chữ số, dấu chấm thập phân (DESIGN/02).
export function formatScore(value: number | null | undefined): string {
  return formatDecimal(value);
}

// Nhận cả "7,5" lẫn "7.5". null = bỏ trống, NaN = không phải số.
export function parseScore(raw: string): number | null {
  const text = normalizeDecimalInput(raw);
  if (text === '') return null;
  if (!/^\d+(\.\d+)?$/.test(text)) return Number.NaN;
  return Number(text);
}

export function leafItems(template: ScoreTemplate) {
  return template.criteria.flatMap((criterion) =>
    criterion.items.map((item) => ({ criterion, item })),
  );
}

export function draftFromEntry(entry: ScoreEntry | undefined): SheetDraft {
  const draft: SheetDraft = {};
  for (const value of entry?.sheet?.items ?? [])
    draft[value.itemId] = formatScore(value.score);
  return draft;
}

export interface SheetCheck {
  // Hạng mục bỏ trống, dạng "Tiêu chí › Hạng mục".
  missing: string[];
  // Mã hạng mục có giá trị sai (âm, vượt tối đa, không phải số, quá 2 chữ số thập phân).
  invalid: Record<string, string>;
  total: number;
}

// Cùng quy tắc với ScoreRules.Evaluate ở backend: điểm phiếu là tổng hạng mục cấp cuối, tiêu chí cha không cộng thêm.
export function checkSheet(
  template: ScoreTemplate,
  draft: SheetDraft,
): SheetCheck {
  const result: SheetCheck = { missing: [], invalid: {}, total: 0 };
  for (const { criterion, item } of leafItems(template)) {
    const value = parseScore(draft[item.id] ?? '');
    if (value === null) {
      result.missing.push(`${criterion.name} › ${item.name}`);
    } else if (Number.isNaN(value)) {
      result.invalid[item.id] = 'Nhập số, ví dụ 1,5.';
    } else if (value > item.maxScore) {
      result.invalid[item.id] = `Tối đa ${formatScore(item.maxScore)}.`;
    } else if (Math.round(value * 100) / 100 !== value) {
      result.invalid[item.id] = 'Tối đa hai chữ số thập phân.';
    } else {
      result.total += value;
    }
  }
  result.total = Math.round(result.total * 100) / 100;
  return result;
}

export function criterionTotal(
  template: ScoreTemplate,
  criterionId: string,
  draft: SheetDraft,
): number | null {
  const criterion = template.criteria.find((c) => c.id === criterionId);
  if (!criterion) return null;
  let sum = 0;
  let any = false;
  for (const item of criterion.items) {
    const value = parseScore(draft[item.id] ?? '');
    if (value === null || Number.isNaN(value)) continue;
    sum += value;
    any = true;
  }
  return any ? Math.round(sum * 100) / 100 : null;
}

// Điểm thành phần lẻ đến 0,5, làm tròn nửa lên như ScoreRules.ToHalfPoint ở backend (PDR-087).
export const toHalfPoint = (score: number) => Math.round(score * 2) / 2;

// Quy tổng về thang 10 như backend (mẫu có thang khác 10).
export function toScale10(total: number, maxScore: number): number {
  return maxScore === 10 ? total : (total * 10) / maxScore;
}

export function toInput(
  template: ScoreTemplate,
  draft: SheetDraft,
  version: number | null,
): ScoreSheetInput {
  return {
    version,
    items: leafItems(template).map(({ item }) => ({
      itemId: item.id,
      score: parseScore(draft[item.id] ?? ''),
    })),
  };
}

// Có đổi so với phiếu đã lưu không (chưa có phiếu thì luôn là đổi).
export function isDirty(entry: ScoreEntry, draft: SheetDraft): boolean {
  if (!entry.sheet) return true;
  return entry.sheet.items.some(
    (value) => parseScore(draft[value.itemId] ?? '') !== value.score,
  );
}

export function entryOf(
  board: ScoreBoard,
  studentId: string,
  role: ScoreRole,
): ScoreEntry | undefined {
  return board.entries.find(
    (e) => e.studentId === studentId && e.role === role,
  );
}

export function templateOf(
  board: ScoreBoard,
  entries: (ScoreEntry | undefined)[],
): ScoreTemplate | undefined {
  const id = entries.find((e) => e?.templateId)?.templateId;
  return board.templates.find((t) => t.id === id);
}

// PDR-066: điểm thang 10 đang nhập cho (sinh viên, vai trò) có lệch so với Điểm KL không, tính với ba điểm đã lưu
// của người khác và hệ số/ngưỡng của đợt. null = chưa đủ bốn điểm hoặc không lệch. Backend chặn lưu ở cùng điều kiện.
export function ownDeviation(
  board: ScoreBoard,
  studentId: string,
  role: ScoreRole,
  score10: number,
): number | null {
  const scores = {} as RoleScores;
  for (const r of Object.keys(ROLE_LABEL) as ScoreRole[])
    scores[ROLE_LABEL[r] as keyof RoleScores] =
      r === role
        ? score10
        : (entryOf(board, studentId, r)?.sheet?.score ?? null);
  const own = scoreDeviations(scores, board.grading).items.find(
    (d) => d.role === ROLE_LABEL[role],
  );
  return own ? own.diff : null;
}
