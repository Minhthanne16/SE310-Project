import { nameKey } from '@/features/rounds/roundValidation';
import type { TopicStatus } from '@/types/round';
import {
  SCORE_ROLES,
  type LecturerLoad,
  type LoadLevel,
  type RoleScores,
  type ScoreRole,
  type ScoreDeviation,
  type StudentScore,
  type Topic,
  type TopicFilters,
} from '@/types/topic';

// Mặc định khi không truyền mức của đợt: 0 = CHƯA ĐẶT MỨC nên không cảnh báo
// (0 ở mức tối đa là không giới hạn). Mức thật đặt theo từng đợt ở tab Cấu hình
// (Round.lecturerLoadMin/Max), chỉ để cảnh báo, không chặn.
export const LECTURER_LOAD_MIN = 0;
export const LECTURER_LOAD_MAX = 0;

// Số đề tài của GV = đề tài GV gửi + đề xuất SV đã chấp nhận (03: Đề tài của
// tôi). Đề xuất đang Chờ GV duyệt hoặc Bị từ chối chưa được tính.
export function countsTowardLoad(topic: Topic): boolean {
  if (topic.source === 'GV công bố') return true;
  return (
    topic.status !== 'Chờ GV duyệt' &&
    topic.status !== 'Bị từ chối' &&
    topic.status !== 'Đã hủy'
  );
}

export function loadLevel(
  count: number,
  min = LECTURER_LOAD_MIN,
  max = LECTURER_LOAD_MAX,
): LoadLevel {
  if (max > 0 && count > max) return 'over';
  if (count < min) return 'below';
  return 'ok';
}

export function lecturerLoads(
  topics: Topic[],
  lecturerIds: string[],
  limits: { min: number; max: number } = {
    min: LECTURER_LOAD_MIN,
    max: LECTURER_LOAD_MAX,
  },
): Record<string, LecturerLoad> {
  const loads: Record<string, LecturerLoad> = {};
  for (const id of lecturerIds) {
    const count = topics.filter(
      (t) => t.supervisor.id === id && countsTowardLoad(t),
    ).length;
    loads[id] = {
      lecturerId: id,
      count,
      min: limits.min,
      max: limits.max,
      level: loadLevel(count, limits.min, limits.max),
    };
  }
  return loads;
}

// Hệ số và ngưỡng lệch của đợt (PDR-065); mặc định 1 : 1 : 2 : 2, ngưỡng 2.
export interface GradingConfig {
  chair: number;
  secretary: number;
  supervisor: number;
  reviewer: number;
  deviationThreshold: number;
}

export const DEFAULT_GRADING: GradingConfig = {
  chair: 1,
  secretary: 1,
  supervisor: 2,
  reviewer: 2,
  deviationThreshold: 2,
};

const WEIGHT_OF: Record<ScoreRole, keyof GradingConfig> = {
  CTHĐ: 'chair',
  TKHĐ: 'secretary',
  CBHD: 'supervisor',
  CBPB: 'reviewer',
};

// Tính bằng phần trăm điểm nguyên để tránh sai số nhị phân; hệ số là số nguyên (PDR-065).
const cents = (value: number) => Math.round(value * 100);

// Tổng có hệ số (đơn vị phần trăm điểm) và tổng hệ số; null khi thiếu điểm.
function weighted(
  scores: RoleScores,
  cfg: GradingConfig,
): { sum: number; weight: number } | null {
  if (SCORE_ROLES.some((role) => scores[role] === null)) return null;
  let sum = 0;
  let weight = 0;
  for (const role of SCORE_ROLES) {
    sum += cfg[WEIGHT_OF[role]] * cents(scores[role] as number);
    weight += cfg[WEIGHT_OF[role]];
  }
  return weight > 0 ? { sum, weight } : null;
}

// Điểm KL = Σ hệ số × điểm / Σ hệ số, làm tròn nửa lên một chữ số (QĐ 159 Đ13, PDR-087);
// chỉ tính khi đủ bốn phiếu.
export function totalScore(
  scores: RoleScores,
  cfg: GradingConfig = DEFAULT_GRADING,
): number | null {
  const w = weighted(scores, cfg);
  if (w === null) return null;
  return Math.floor((2 * w.sum + 10 * w.weight) / (20 * w.weight)) / 10;
}

// PDR-066: một điểm lệch khi |điểm − Điểm KL chưa làm tròn| ≥ ngưỡng của đợt;
// chỉ xét khi đủ bốn điểm. So bằng số nguyên: |điểm × Σh − Σ(h × điểm)| ≥ ngưỡng × Σh.
export function scoreDeviations(
  scores: RoleScores,
  cfg: GradingConfig = DEFAULT_GRADING,
): { items: ScoreDeviation[]; roles: Set<ScoreRole> } {
  const items: ScoreDeviation[] = [];
  const w = weighted(scores, cfg);
  if (w !== null)
    for (const role of SCORE_ROLES) {
      const gap = Math.abs(cents(scores[role] as number) * w.weight - w.sum);
      if (gap >= cents(cfg.deviationThreshold) * w.weight)
        items.push({
          role,
          diff: Math.floor((2 * gap + w.weight) / (2 * w.weight)) / 100,
        });
    }
  return { items, roles: new Set(items.map((d) => d.role)) };
}

// Ưu tiên kết quả máy chủ đã tính theo cấu hình của đợt; kho demo thì tính theo mặc định.
export function studentTotal(s: StudentScore): number | null {
  return s.total !== undefined ? s.total : totalScore(s.scores);
}

export function studentDeviations(s: StudentScore): ScoreDeviation[] {
  return s.deviations ?? scoreDeviations(s.scores).items;
}

// Trạng thái đã lưu thắng trạng thái suy ra từ điểm (PDR-049): đã xác nhận,
// đã công bố hoặc đã kết thúc thì phiếu điểm không đổi được trạng thái nữa.
const GRADING_DERIVABLE: readonly TopicStatus[] = [
  'Đang thực hiện',
  'Đang cho điểm',
  'Đã cho điểm',
  'Có lệch điểm',
];

// Phiếu điểm của từng sinh viên trong nhóm; sinh viên chưa có dòng điểm có đủ
// bốn ô trống. Nhóm chưa có thành viên thì lấy theo các dòng điểm hiện có.
export function groupScoreRows(topic: Topic): StudentScore[] {
  if (topic.group.length === 0) return topic.scores;
  const byId = new Map(topic.scores.map((s) => [s.studentId, s]));
  return topic.group.map(
    (m) =>
      byId.get(m.id) ?? {
        studentId: m.id,
        code: m.code,
        name: m.name,
        scores: { CTHĐ: null, TKHĐ: null, CBHD: null, CBPB: null },
      },
  );
}

// Sinh viên chưa đủ bốn phiếu và các vai trò còn thiếu của họ.
export function missingScores(
  topic: Topic,
): { name: string; roles: ScoreRole[] }[] {
  return groupScoreRows(topic)
    .map((s) => ({
      name: s.name,
      roles: SCORE_ROLES.filter((r) => s.scores[r] === null),
    }))
    .filter((s) => s.roles.length > 0);
}

// Có ít nhất một điểm lệch ở một sinh viên của nhóm (PDR-066).
export function hasScoreDeviation(topic: Topic): boolean {
  return topic.scores.some((s) => studentDeviations(s).length > 0);
}

// Trạng thái chấm điểm suy ra từ phiếu của mọi sinh viên trong nhóm (PDR-049):
// chưa có điểm nào thì giữ trạng thái đã lưu; có điểm nhưng chưa đủ bốn phiếu
// cho mọi sinh viên là Đang cho điểm; đủ bốn phiếu mà còn điểm lệch là Có
// lệch điểm; còn lại là Đã cho điểm. Backend phải tính lại khi xác nhận.
export function gradingStatus(topic: Topic): TopicStatus {
  if (!GRADING_DERIVABLE.includes(topic.status)) return topic.status;
  const any = topic.scores.some((s) =>
    SCORE_ROLES.some((r) => s.scores[r] !== null),
  );
  if (!any) return topic.status;
  const complete = missingScores(topic).length === 0;
  if (!complete) return 'Đang cho điểm';
  return hasScoreDeviation(topic) ? 'Có lệch điểm' : 'Đã cho điểm';
}

// Điểm tổng luôn hai chữ số, dấu chấm thập phân (DESIGN/02): dùng hàm chung.
export { formatScore } from '@/lib/number';

export function latestSubmission(topic: Topic) {
  return topic.submissions.length > 0
    ? topic.submissions[topic.submissions.length - 1]
    : undefined;
}

// Cột "Khóa luận": phiên bản nộp mới nhất, hoặc tiến độ khi chưa nộp.
export function thesisProgress(topic: Topic): string {
  const last = latestSubmission(topic);
  if (last) return `${last.kind} · v${last.versionNo}`;
  switch (topic.status) {
    case 'Chưa đăng ký':
    case 'Chờ GV duyệt':
    case 'Bị từ chối':
    case 'Đã hủy':
    case 'Không có nhóm':
      return '—';
    case 'Đã đăng ký':
      return 'Chờ nộp đề cương';
    default:
      return 'Chưa nộp';
  }
}

// Số hiển thị điểm thành phần: một chữ số thập phân (8.5), hai chữ số khi điểm
// có phần trăm (7.05) để không làm mất dữ liệu.
export function formatComponentScore(value: number | null): string {
  if (value === null) return '—';
  const digits = Math.round(value * 100) % 10 === 0 ? 1 : 2;
  return value.toFixed(digits);
}

export type ThesisTone = 'none' | 'submitted' | 'final';

// Ô "Khóa luận" của danh sách: Chưa nộp, Đã nộp hoặc Chốt bản cuối kèm số
// phiên bản. Đề tài Đã hoàn tất là đề tài đã chốt bản cuối.
export function thesisCell(topic: Topic): {
  label: string;
  sub: string;
  tone: ThesisTone;
} {
  const count =
    topic.thesisVersionCount ??
    topic.submissions.filter(
      (submission) => submission.kind === 'Bản khóa luận',
    ).length;
  if (count === 0)
    return {
      label: topic.thesisWaitingException ? 'Chờ ngoại lệ' : 'Chưa nộp',
      sub: 'Chưa có báo cáo cuối kỳ',
      tone: 'none',
    };
  const final = topic.finalLockedVersionNo !== null;
  return {
    label: final ? 'Chốt bản cuối' : 'Đã nộp',
    sub: `${count} phiên bản`,
    tone: final ? 'final' : 'submitted',
  };
}

// "Nguyễn Văn An" → "N.V. An"
export function shortName(name: string): string {
  const parts = name.trim().split(/\s+/);
  if (parts.length < 2) return name;
  const last = parts[parts.length - 1];
  return `${parts
    .slice(0, -1)
    .map((p) => `${p.charAt(0).toUpperCase()}.`)
    .join('')} ${last}`;
}

// Chữ viết tắt cho avatar, bỏ học hàm/học vị ("TS.", "ThS.", "PGS.TS.").
export function avatarInitials(name: string): string {
  const parts = name
    .trim()
    .split(/\s+/)
    .filter((p) => !p.endsWith('.'));
  if (parts.length === 0) return '';
  const first = parts[0].charAt(0);
  const last = parts.length > 1 ? parts[parts.length - 1].charAt(0) : '';
  return `${first}${last}`.toUpperCase();
}

// yyyy-MM-ddTHH:mm:ss → dd/MM/yyyy và HH:mm (không qua múi giờ).
export function dateOf(iso: string): string {
  const [y, m, d] = iso.slice(0, 10).split('-');
  return `${d}/${m}/${y}`;
}

export function timeOf(iso: string): string {
  return iso.slice(11, 16);
}

const WEEKDAYS = [
  'Chủ Nhật',
  'Thứ Hai',
  'Thứ Ba',
  'Thứ Tư',
  'Thứ Năm',
  'Thứ Sáu',
  'Thứ Bảy',
];

// "Thứ Hai 22/12/2026 · 08:45" từ yyyy-MM-ddTHH:mm:ss (thứ tính theo UTC để
// không lệch múi giờ).
export function formatDefenseStart(iso: string): string {
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number);
  const weekday = WEEKDAYS[new Date(Date.UTC(y, m - 1, d)).getUTCDay()];
  return `${weekday} ${dateOf(iso)} · ${timeOf(iso)}`;
}

export function groupLabel(topic: Topic): string {
  return topic.group.length > 0
    ? topic.group.map((m) => m.name).join(', ')
    : '—';
}

// Sau hạn đăng ký không còn đề tài Đã đăng ký hay Chờ GV duyệt trong đợt
// (PDR-049): đều hiển thị là Đang thực hiện.
export function displayStatus(
  status: TopicStatus,
  registrationOver: boolean,
): TopicStatus {
  return registrationOver &&
    (status === 'Đã đăng ký' || status === 'Chờ GV duyệt')
    ? 'Đang thực hiện'
    : status;
}

// Người có điểm lệch của đề tài (PDR-066): lệch điểm hội đồng thì gửi cả Chủ tịch
// và Thư ký. Mỗi người một lần, thứ tự CBHD, CBPB, CTHĐ, TKHĐ.
export function deviationRecipients(topic: Topic): string[] {
  const roles = new Set<ScoreRole>();
  for (const s of topic.scores)
    for (const d of studentDeviations(s)) {
      roles.add(d.role);
      if (d.role === 'CTHĐ' || d.role === 'TKHĐ') {
        roles.add('CTHĐ');
        roles.add('TKHĐ');
      }
    }
  const names: Record<ScoreRole, string> = {
    CBHD: topic.supervisor.name,
    CBPB: topic.reviewer?.name ?? 'GV phản biện (chưa phân công)',
    CTHĐ: topic.defense?.chair ?? 'Chủ tịch hội đồng (chưa gán)',
    TKHĐ: topic.defense?.secretary ?? 'Thư ký hội đồng (chưa gán)',
  };
  const out: string[] = [];
  for (const role of ['CBHD', 'CBPB', 'CTHĐ', 'TKHĐ'] as const)
    if (roles.has(role) && !out.includes(names[role])) out.push(names[role]);
  return out;
}

const joinRoles = (roles: ScoreRole[]) => roles.join(', ');

// "Thiếu CTHĐ, TKHĐ của Nguyễn Văn A; thiếu CBPB của Trần Thị B."
export function missingScoresText(topic: Topic): string {
  const missing = missingScores(topic);
  if (missing.length === 0) return '';
  return missing
    .map((m) => `Thiếu ${joinRoles(m.roles)} của ${m.name}`)
    .join('; ');
}

// Lý do không xác nhận được (null = xác nhận được). Suy lại từ phiếu điểm
// chứ không tin trạng thái đã lưu (PDR-049).
export const FINAL_NOT_LOCKED =
  'Nhóm chưa chốt bản cuối. Chờ nhóm bấm Chốt bản cuối hoặc hệ thống tự chốt bản báo cáo cuối kỳ mới nhất khi hết hạn nộp.';

export function confirmResultBlocker(topic: Topic): string | null {
  switch (topic.status) {
    case 'Đã xác nhận':
      return 'Đã xác nhận rồi.';
    case 'Đã hoàn tất':
      return 'Đã công bố, không xác nhận lại được.';
    case 'Chờ GV duyệt':
    case 'Đã đăng ký':
      // Sau hạn đăng ký hai trạng thái này hiển thị là Đang thực hiện.
      return 'Chưa có điểm.';
    case 'Chưa đăng ký':
    case 'Bị từ chối':
    case 'Đã hủy':
    case 'Không đủ điều kiện công bố':
    case 'Không có nhóm':
      return `Đề tài đang ở trạng thái ${topic.status}, chưa có kết quả để xác nhận.`;
  }
  switch (gradingStatus(topic)) {
    case 'Đã cho điểm':
      // PDR-090: cần bản cuối (nhóm chốt hoặc hệ thống tự chốt khi hết hạn nộp cuối kỳ).
      return topic.finalLockedVersionNo == null ? FINAL_NOT_LOCKED : null;
    case 'Có lệch điểm':
      return 'Còn điểm lệch so với điểm khóa luận. Giảng viên sửa phiếu hết lệch mới xác nhận được.';
    case 'Đang cho điểm':
      return `Chưa đủ điểm. ${missingScoresText(topic)}.`;
    default:
      return 'Chưa có điểm.';
  }
}

// Lý do không công bố được (PDR-049/011/059): phải Đã xác nhận, có bản khóa luận
// và đã chốt bản cuối hoặc đã hết hạn chốt (finalLockClosed).
export function publishResultBlocker(
  topic: Topic,
  finalLockClosed: boolean,
): string | null {
  if (topic.status === 'Đã hoàn tất') return 'Đã công bố.';
  if (topic.status === 'Không đủ điều kiện công bố')
    return 'Đề tài đã kết thúc Không đủ điều kiện công bố.';
  if (topic.status !== 'Đã xác nhận') {
    const why = confirmResultBlocker(topic);
    return why === null
      ? 'Chưa xác nhận kết quả. Xác nhận trước rồi mới công bố.'
      : `Chưa xác nhận kết quả. ${why}`;
  }
  const theses =
    topic.thesisVersionCount ??
    topic.submissions.filter((x) => x.kind === 'Bản khóa luận').length;
  if (theses === 0)
    return 'Nhóm chưa nộp báo cáo cuối kỳ; chờ Giáo vụ xử lý ngoại lệ.';
  return topic.finalLockedVersionNo !== null || finalLockClosed
    ? null
    : 'Nhóm chưa chốt bản cuối và chưa hết hạn nộp báo cáo cuối kỳ.';
}

// Lý do không gửi nhắc được (null = gửi được): chỉ khi đủ điểm mà còn lệch.
export function remindDeviationBlocker(topic: Topic): string | null {
  return gradingStatus(topic) === 'Có lệch điểm' ? null : 'Không có điểm lệch.';
}

// Lọc theo đợt, GVHD, trạng thái và từ khóa (mã/tên đề tài, GV, SV), sắp theo mã.
// Dùng chung cho kho demo và API (lọc ở client).
export function filterTopics(topics: Topic[], f: TopicFilters): Topic[] {
  const keyword = nameKey(f.search ?? '');
  return topics
    .filter(
      (t) =>
        t.roundId === f.roundId &&
        (!f.supervisorId || t.supervisor.id === f.supervisorId) &&
        (!f.status || f.status === 'Tất cả' || t.status === f.status) &&
        (!keyword ||
          nameKey(t.title).includes(keyword) ||
          nameKey(t.code).includes(keyword) ||
          nameKey(t.supervisor.name).includes(keyword) ||
          (t.reviewer !== null && nameKey(t.reviewer.name).includes(keyword)) ||
          t.group.some(
            (m) =>
              nameKey(m.name).includes(keyword) ||
              nameKey(m.code).includes(keyword),
          )),
    )
    .sort((a, b) => a.code.localeCompare(b.code));
}
