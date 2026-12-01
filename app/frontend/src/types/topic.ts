// Đề tài khóa luận (docs/DESIGN/03: Quản lý đề tài, Chi tiết đề tài của giáo
// vụ, Đề tài của tôi). API thật /api/topics (PDR-053) trả TopicDto, được chuyển
// sang Topic ở topicApiService.ts; kho demo dùng thẳng Topic.
import type { OutlineSummary } from '@/types/outline';
import type { RoundStatus, TopicStatus } from '@/types/round';

export { TOPIC_STATUSES, type TopicStatus } from '@/types/round';

export const TOPIC_SOURCES = ['GV công bố', 'SV đề xuất'] as const;
export type TopicSource = (typeof TOPIC_SOURCES)[number];

export const SUBMISSION_KINDS = [
  'Đề cương',
  'Giữa kỳ',
  'Cuối kỳ',
  'Bản khóa luận',
] as const;
export type SubmissionKind = (typeof SUBMISSION_KINDS)[number];

// Bốn phiếu điểm: chủ tịch HĐ, thư ký HĐ, GV hướng dẫn, GV phản biện.
export const SCORE_ROLES = ['CTHĐ', 'TKHĐ', 'CBHD', 'CBPB'] as const;
export type ScoreRole = (typeof SCORE_ROLES)[number];

export const HISTORY_CATEGORIES = [
  'Trạng thái',
  // Sửa tên, lĩnh vực, mô tả, yêu cầu của đề tài (PDR-053).
  'Nội dung',
  'Nhóm',
  'Bài nộp',
  'Phân công',
  // Công bố, đổi, hủy, đính chính lịch bảo vệ (P06).
  'Lịch bảo vệ',
  'Điểm',
] as const;
export type HistoryCategory = (typeof HISTORY_CATEGORIES)[number];

export interface TopicPerson {
  id: string;
  code: string;
  name: string;
  email?: string | null;
}

export interface TopicMember extends TopicPerson {
  // Mỗi nhóm có đúng một đại diện.
  representative: boolean;
  // Lớp, ví dụ "KTPM2022.1".
  className: string;
}

export interface TopicSubmission {
  // Id bài nộp ở API thật (tải tệp); kho demo không có.
  id?: string;
  versionNo: number;
  kind: SubmissionKind;
  submittedBy: string;
  // yyyy-MM-ddTHH:mm:ss
  submittedAt: string;
  late: boolean;
  fileName: string;
  // Ghi chú thay đổi của phiên bản (03: bắt buộc khi nộp).
  note: string;
}

// Hội đồng và lịch bảo vệ của một đề tài.
export interface TopicDefense {
  councilId?: string;
  council: string;
  councilPublished: boolean;
  chair: string;
  secretary: string;
  // yyyy-MM-dd
  date?: string;
  // yyyy-MM-ddTHH:mm:ss (giờ Việt Nam); giờ bắt đầu và kết thúc của lượt (PDR-017).
  start: string;
  end?: string;
  room: string;
  // Thứ tự bảo vệ trong buổi.
  order: number;
  // Đính chính sau khi hội đồng có điểm (PDR-018); lịch gốc giữ nguyên.
  corrections?: {
    at: string;
    by: string;
    content: string;
    reason: string | null;
  }[];
}

export type RoleScores = Record<ScoreRole, number | null>;

export interface ScoreDeviation {
  role: ScoreRole;
  // |điểm thành phần − Điểm KL chưa làm tròn|, hai chữ số.
  diff: number;
}

export interface StudentScore {
  studentId: string;
  code: string;
  name: string;
  scores: RoleScores;
  // Máy chủ tính theo cấu hình đợt; kho demo bỏ trống và tính ở topicUtils.
  total?: number | null;
  grade?: string | null;
  deviations?: ScoreDeviation[];
}

// Hệ số và ngưỡng lệch của đợt (PDR-065, PDR-066).
export interface GradingRules {
  weightChair: number;
  weightSecretary: number;
  weightSupervisor: number;
  weightReviewer: number;
  deviationThreshold: number;
}

// Điều kiện xác nhận/công bố/nhắc do máy chủ tính; null = làm được.
export interface TopicResultState {
  confirmBlocker: string | null;
  publishBlocker: string | null;
  remindBlocker: string | null;
  reminderRecipients: string[];
  chair: string | null;
  secretary: string | null;
}

// Điểm thang 10; null = chưa có phiếu.
export interface StudentScoresDto {
  chair: number | null;
  secretary: number | null;
  supervisor: number | null;
  reviewer: number | null;
  total: number | null;
  grade: string | null;
}

export type ApiScoreRole = 'Chair' | 'Secretary' | 'Supervisor' | 'Reviewer';

// TopicDto.result (chỉ Giáo vụ, đề tài đã có nhóm).
export interface TopicResultDto extends GradingRules {
  chair: TopicPerson | null;
  secretary: TopicPerson | null;
  students: (StudentScoresDto & {
    studentId: string;
    code: string;
    name: string;
    deviations: { role: ApiScoreRole; difference: number }[];
  })[];
  reminderRecipients: string[];
  confirmBlocker: string | null;
  publishBlocker: string | null;
  remindBlocker: string | null;
}

// GET /api/topics/{id}/results/mine.
export interface MyResultDto {
  topicId: string;
  published: boolean;
  result: StudentScoresDto | null;
}

export interface TopicHistoryEntry {
  id: string;
  at: string;
  // Tên người thực hiện hoặc "Hệ thống".
  actor: string;
  category: HistoryCategory;
  action: string;
  detail?: string;
}

export interface Topic {
  id: string;
  roundId: string;
  code: string;
  title: string;
  description: string;
  requirements: string;
  field: string;
  supervisor: TopicPerson;
  source: TopicSource;
  status: TopicStatus;
  // Rỗng = chưa có nhóm; 1–2 sinh viên, đúng một đại diện.
  group: TopicMember[];
  reviewer: TopicPerson | null;
  council: string | null;
  // Chủ tịch, thư ký và lịch bảo vệ; null khi chưa xếp lịch.
  defense: TopicDefense | null;
  // Thời điểm duyệt đề cương (yyyy-MM-ddTHH:mm:ss); null khi chưa duyệt.
  outlineApprovedAt: string | null;
  // versionNo của bản khóa luận đã chốt; null khi chưa chốt.
  finalLockedVersionNo: number | null;
  thesisVersionCount?: number;
  thesisWaitingException?: boolean;
  // Phiên bản cũ trước, mới sau.
  submissions: TopicSubmission[];
  scores: StudentScore[];
  grading?: GradingRules;
  result?: TopicResultState;
  // Mới nhất trước.
  history: TopicHistoryEntry[];
  // Thời điểm tạo (ISO, UTC); kho demo có thể bỏ trống.
  createdAt?: string;
}

export interface TopicFilters {
  roundId: string;
  supervisorId?: string;
  status?: TopicStatus | 'Tất cả';
  search?: string;
}

export type LoadLevel = 'below' | 'ok' | 'over';

export interface LecturerLoad {
  lecturerId: string;
  // Đề tài GV gửi + đề xuất SV đã chấp nhận.
  count: number;
  min: number;
  max: number;
  level: LoadLevel;
}

// Tên và trạng thái của đợt chứa đề tài (breadcrumb, tiêu đề). Việc công bố
// danh sách đề tài nằm ở Round.topicsPublishedAt (roundService).
export interface TopicRoundState {
  roundId: string;
  roundName: string;
  roundStatus: RoundStatus;
}

export interface TopicList {
  round: TopicRoundState;
  // Đã lọc, theo mã đề tài.
  items: Topic[];
  // Tổng đề tài của đợt (không lọc), để phân biệt "chưa có đề tài" với "lọc không có kết quả".
  roundTotal: number;
  loads: Record<string, LecturerLoad>;
}

// --- Hợp đồng /api/topics (PDR-053) ---

// all: sửa mọi trường; content: chỉ mô tả và yêu cầu (sau công bố); none.
export type TopicEditScope = 'all' | 'content' | 'none';

export interface TopicDto {
  id: string;
  roundId: string;
  code: string;
  title: string;
  field: string;
  description: string;
  requirements: string | null;
  supervisor: TopicPerson;
  // Giảng viên phản biện (PDR-062); null/thiếu khi chưa phân công.
  reviewer?: TopicPerson | null;
  source: TopicSource;
  status: TopicStatus;
  createdAt: string;
  updatedAt: string | null;
  canEdit: TopicEditScope;
  canDelete: boolean;
  // Nhóm đang nhận đề tài, đại diện trước (PDR-054); rỗng khi chưa có nhóm.
  group: TopicMember[];
  // GVHD duyệt đề cương (PDR-013); không đổi trạng thái đề tài (PDR-049).
  outlineApprovedAt: string | null;
  thesisVersionCount?: number;
  finalLockedVersionNo?: number | null;
  thesisWaitingException?: boolean;
  // Chỉ có ở /api/topics/mine (đề tài có nhóm của GVHD); null ở nơi khác.
  outline?: OutlineSummary | null;
  // Tên hội đồng; chỉ có ở danh sách đề tài của đợt (Giáo vụ).
  council?: string | null;
  // Điểm và điều kiện xử lý kết quả; chỉ Giáo vụ nhận.
  result?: TopicResultDto | null;
}

// Phiên bản bài nộp trong chi tiết đề tài (hiện có Đề cương), cũ trước.
export interface SubmissionSummaryDto {
  id: string;
  kind: SubmissionKind;
  versionNo: number;
  submittedBy: string;
  submittedAt: string;
  late: boolean;
  fileName: string;
  note: string | null;
}

export interface TopicHistoryDto {
  id: string;
  at: string;
  actor: string;
  category: HistoryCategory;
  action: string;
  detail: string | null;
}

export interface TopicDetailRoundDto {
  id: string;
  name: string;
  status: RoundStatus;
}

export interface TopicDetailDto extends TopicDto {
  round: TopicDetailRoundDto;
  history: TopicHistoryDto[];
  // Giáo vụ, GVHD và thành viên nhóm; người khác nhận mảng rỗng.
  submissions: SubmissionSummaryDto[];
  // Lượt bảo vệ có hiệu lực (P06): người liên quan thấy khi đã công bố, Giáo vụ thấy cả Nháp; null khi chưa xếp.
  defense?: TopicDefense | null;
}

export interface TopicRoundInfo {
  roundId: string;
  roundName: string;
  roundStatus: RoundStatus;
  topicsPublishedAt: string | null;
  // yyyy-MM-dd hoặc rỗng.
  submissionStart: string;
  submissionEnd: string;
  registrationEnd: string;
  canSubmit: boolean;
  submitBlockedReason: string | null;
}

export interface LecturerLoadDto {
  lecturerId: string;
  count: number;
  min: number;
  max: number;
  level: LoadLevel;
}

export interface LecturerTopicList {
  round: TopicRoundInfo;
  items: TopicDto[];
  load: LecturerLoadDto;
}

export interface RoundTopicList {
  round: TopicRoundInfo;
  items: TopicDto[];
  loads: LecturerLoadDto[];
}

export interface TopicInput {
  title: string;
  field: string;
  description: string;
  requirements: string;
}

// Hợp đồng P03-S03. Người gửi là đại diện khi tạo/sửa; bất kỳ thành viên nào hủy khi đơn còn chờ.
export interface ProposalInput extends TopicInput {
  roundId: string;
  supervisorId: string;
  memberCodes: string[];
}

export interface ProposalUpdateInput extends TopicInput {
  supervisorId: string;
}

export interface StudentProposals {
  round: TopicRoundInfo;
  registrationOpen: boolean;
  group: RegistrationGroup | null;
  // Mới nhất trước, gồm cả đề xuất Đã hủy để tra cứu PDR-012.
  items: TopicDetailDto[];
}

export interface LecturerProposals {
  round: TopicRoundInfo;
  // Chờ xử lý và lịch sử xử lý của các đề xuất gửi đúng GVHD này.
  items: TopicDetailDto[];
  load: LecturerLoadDto;
}

// --- Ghi danh nhóm của sinh viên (PDR-054) ---

export interface RegistrationGroup {
  id: string;
  representativeId: string;
  // Đại diện đứng trước.
  members: TopicMember[];
}

// Một lần ghi danh của nhóm; lần đã hủy vẫn được giữ (PDR-047).
export interface RegistrationHistoryItem {
  topicId: string;
  topicCode: string;
  topicTitle: string;
  registeredAt: string;
  registeredBy: string;
  cancelledAt: string | null;
  cancelledBy: string | null;
}

// GET /api/topics/my-registration?roundId= và kết quả của ghi danh/hủy.
export interface MyRegistration {
  round: TopicRoundInfo;
  // Đã công bố và chưa qua 23:59 ngày kết thúc mốc "Công bố đề tài · SV đăng ký".
  registrationOpen: boolean;
  // null = sinh viên chưa có nhóm trong đợt.
  group: RegistrationGroup | null;
  // Đề tài nhóm đang giữ; null khi chưa ghi danh hoặc đã hủy.
  topic: TopicDto | null;
  canCancel: boolean;
  // Mới nhất trước.
  history: RegistrationHistoryItem[];
}
