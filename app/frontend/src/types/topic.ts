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
  // yyyy-MM-ddTHH:mm:ss (giờ Việt Nam); giờ bắt đầu và kết thúc của lượt (PDR-017), null nếu Nháp chưa xếp giờ.
  start: string | null;
  end?: string | null;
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
  // |điểm − Điểm KL chưa làm tròn| (PDR-066), làm tròn hai chữ số.
  diff: number;
}

export interface StudentScore {
  studentId: string;
  code: string;
  name: string;
  scores: RoleScores;
  // Do máy chủ tính theo hệ số và ngưỡng của đợt (PDR-065/066); kho demo bỏ trống thì tự tính theo mặc định.
  total?: number | null;
  deviations?: ScoreDeviation[];
}

// Hàng điểm trong TopicDto (P07): khóa CTHĐ | TKHĐ | CBHD | CBPB.
export interface StudentScoreRowDto {
  studentId: string;
  code: string;
  name: string;
  scores: Partial<Record<ScoreRole, number | null>>;
  total: number | null;
  deviations: ScoreDeviation[];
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
  // PDR-079: bản mới nhất của một chặng nộp trễ, GVHD chưa nhận xét (chỉ danh sách đề tài của đợt).
  lateUnreviewed?: boolean;
  // Lời mời giữ chỗ còn hiệu lực hoặc đã xác nhận (PDR-068), cho bộ lọc loc=giu-cho.
  reservations?: TopicReservation[];
  // QA-13: đề tài đang được giữ chỗ, sinh viên tạm không ghi danh được.
  reserved?: boolean;
  // Phiên bản cũ trước, mới sau.
  submissions: TopicSubmission[];
  scores: StudentScore[];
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
export type TopicEditScope = 'all' | 'none';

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
  lateUnreviewed?: boolean;
  // PDR-068 mục 5: chỗ đang giữ chờ xác nhận và chỗ còn trống.
  reservedCount?: number;
  openSeats?: number;
  // QA-13: còn lời mời giữ chỗ hiệu lực nên tạm không nhận ghi danh (danh sách công bố, chi tiết cho SV).
  reserved?: boolean;
  // Chỉ GVHD: sinh viên được mời giữ chỗ.
  reservations?: TopicReservation[] | null;
  // Cảnh báo không chặn khi lưu (đang giữ chỗ ở đề tài khác...).
  warnings?: string[] | null;
  // Chỉ có ở /api/topics/mine (đề tài có nhóm của GVHD); null ở nơi khác.
  outline?: OutlineSummary | null;
  // Tên hội đồng; chỉ có ở danh sách đề tài của đợt (Giáo vụ).
  council?: string | null;
  // Chỉ Giáo vụ nhận (danh sách đề tài của đợt, chi tiết đề tài).
  scores?: StudentScoreRowDto[] | null;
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
  // Đề xuất của SV (PDR-092): nhóm thấy mọi lời mời, GV chỉ thấy lời mời của mình.
  invitations?: ProposalInvitation[];
}

export type ProposalInvitationStatus =
  'Pending' | 'Accepted' | 'Rejected' | 'Cancelled';

export interface ProposalInvitation {
  lecturer: TopicPerson;
  status: ProposalInvitationStatus;
  reason?: string | null;
  respondedAt?: string | null;
}

// Nhập đề tài từ Excel (PDR-092): một dòng của tệp mẫu, Row là số dòng trong Excel.
export interface TopicImportRow {
  row: number;
  title: string;
  field: string;
  description: string;
  requirements: string;
  studentCodes: string[];
}

export interface TopicImportRowResult {
  row: number;
  title: string;
  students: TopicPerson[];
  errors: string[];
  warnings: string[];
}

export interface TopicImportResult {
  items: TopicImportRowResult[];
  created: number;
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
  // PDR-069: số sinh viên tối đa mỗi nhóm.
  maxGroupSize?: number;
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
  // PDR-068 (P9d): sinh viên giữ chỗ khi GV gửi/sửa đề tài; bỏ trống = không đổi.
  reservedStudentIds?: string[];
}

export type TopicReservationStatus =
  'Pending' | 'Confirmed' | 'Declined' | 'Expired' | 'Cancelled' | 'Superseded';

export interface TopicReservation {
  id: string;
  studentId: string;
  code: string;
  name: string;
  status: TopicReservationStatus;
}

// Lời mời giữ chỗ của chính sinh viên (GET /api/topics/reservations/mine).
export interface MyReservation {
  id: string;
  topicId: string;
  topicCode: string;
  topicTitle: string;
  supervisor: string;
  status: TopicReservationStatus;
  createdAt: string;
  deadline?: string | null;
  canRespond: boolean;
}

// Hợp đồng P03-S03. Người gửi là đại diện khi tạo/sửa; bất kỳ thành viên nào hủy khi đơn còn chờ (PDR-012; riêng hủy ghi danh đề tài công bố chỉ đại diện, PDR-047).
// PDR-092: gửi tới một hoặc nhiều GV; GV nhận trước sẽ hướng dẫn.
export interface ProposalInput extends TopicInput {
  roundId: string;
  supervisorIds: string[];
  memberCodes: string[];
}

export interface ProposalUpdateInput extends TopicInput {
  supervisorIds: string[];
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
  // Các đề xuất có lời mời gửi GV này (PDR-092), kể cả lời mời đã xử lý hoặc đã hủy.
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
