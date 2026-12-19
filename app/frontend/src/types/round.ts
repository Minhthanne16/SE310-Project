// Đợt khóa luận (docs/DESIGN/03: Danh sách đợt, Chi tiết đợt, Gantt). Hợp đồng
// /api/rounds (features/rounds/services/roundApiService.ts).

export const ROUND_PROGRAMS = ['Văn bằng 1', 'Văn bằng 2', 'Thạc sĩ'] as const;
export type RoundProgram = (typeof ROUND_PROGRAMS)[number];

export const ROUND_STATUSES = ['Nháp', 'Đang diễn ra', 'Đã kết thúc'] as const;
export type RoundStatus = (typeof ROUND_STATUSES)[number];

export const TOPIC_STATUSES = [
  'Chưa đăng ký',
  'Chờ GV duyệt',
  'Đã đăng ký',
  'Bị từ chối',
  // Chỉ thuộc lịch sử đề xuất của SV theo PDR-012, không tính vào tổng hợp vòng đời đề tài.
  'Đã hủy',
  'Đang thực hiện',
  // Trạng thái chấm điểm suy ra từ phiếu điểm của cả nhóm (PDR-049).
  'Đang cho điểm',
  'Đã cho điểm',
  'Có lệch điểm',
  // Giáo vụ đã xác nhận kết quả cả nhóm, chưa công bố; chưa tính là kết thúc.
  'Đã xác nhận',
  'Đã hoàn tất',
  // Trạng thái kết thúc (PDR-011): Giáo vụ kết thúc đề tài mà nhóm không nộp
  // khóa luận. Đề tài đã công bố nhưng không có nhóm khi đăng ký tự đóng chuyển
  // sang "Không có nhóm".
  'Không đủ điều kiện công bố',
  'Không có nhóm',
] as const;
export type TopicStatus = (typeof TOPIC_STATUSES)[number];

// Đề tài ở các trạng thái này không còn chờ công bố kết quả, nên không chặn
// kết thúc đợt (PDR-031). "Bị từ chối" là đề xuất sinh viên không được nhận.
export const SETTLED_TOPIC_STATUSES: readonly TopicStatus[] = [
  'Đã hoàn tất',
  'Không đủ điều kiện công bố',
  'Không có nhóm',
  'Bị từ chối',
  'Đã hủy',
];

export const isSettledTopicStatus = (status: TopicStatus): boolean =>
  SETTLED_TOPIC_STATUSES.includes(status);

export type MilestoneKey =
  | 'topicSubmission'
  | 'topicRegistration'
  | 'outline'
  | 'midterm'
  | 'final'
  | 'reviewSchedule'
  | 'defenseSchedule'
  | 'grading'
  | 'finalize';

export const NOTIFY_AUDIENCES = ['Sinh viên', 'Giảng viên', 'Tất cả'] as const;
export type NotifyAudience = (typeof NOTIFY_AUDIENCES)[number];

// 9 mốc theo thứ tự trong 03-dac-ta-man-hinh.md. Dấu "·" nối các phần của MỘT
// mốc. Ba mốc báo cáo và mốc khóa luận có công tắc "Cho nộp trễ".
export const MILESTONE_DEFS: {
  key: MilestoneKey;
  name: string;
  hasLateToggle: boolean;
}[] = [
  { key: 'topicSubmission', name: 'GV gửi đề tài', hasLateToggle: false },
  {
    key: 'topicRegistration',
    name: 'Công bố đề tài · SV đăng ký',
    hasLateToggle: false,
  },
  { key: 'outline', name: 'Đề cương', hasLateToggle: true },
  { key: 'midterm', name: 'Báo cáo giữa kỳ', hasLateToggle: true },
  { key: 'final', name: 'Báo cáo cuối kỳ', hasLateToggle: true },
  { key: 'reviewSchedule', name: 'Lịch phản biện', hasLateToggle: false },
  { key: 'defenseSchedule', name: 'Lịch bảo vệ', hasLateToggle: false },
  // Chỉ để nhắc, không khóa phiếu chấm.
  { key: 'grading', name: 'Thời gian cho điểm', hasLateToggle: false },
  {
    key: 'finalize',
    name: 'Chốt bản cuối · công bố',
    hasLateToggle: true,
  },
];

export type MilestoneStatus = 'Đã qua' | 'Đang diễn ra' | 'Sắp tới';

export interface Milestone {
  key: MilestoneKey;
  name: string;
  // yyyy-MM-dd; chuỗi rỗng nghĩa là chưa đặt ngày.
  startDate: string;
  endDate: string;
  notifyAudience: NotifyAudience;
  // Chỉ có ý nghĩa với Đề cương, Giữa kỳ, Cuối kỳ và Chốt bản cuối (mặc định true trừ Chốt bản cuối, theo
  // period_milestones.allow_late); null với các mốc còn lại.
  allowLate: boolean | null;
  // Hạn nộp trễ riêng của mốc (PDR-041), yyyy-MM-dd, sau endDate; rỗng hoặc
  // thiếu nghĩa là chưa đặt. Chỉ mở quyền nộp khi allowLate = true.
  lateEndDate?: string;
  // Nhắc trước hạn (PDR-077): 1, 3, 7 ngày; 0 hoặc thiếu = không nhắc.
  remindDaysBefore?: number;
}

export const REMIND_OPTIONS = [
  { value: 1, label: '1 ngày' },
  { value: 3, label: '3 ngày' },
  { value: 7, label: '7 ngày' },
  { value: 0, label: 'Không nhắc' },
] as const;

// POST /api/rounds/{id}/reminders/*: số người được nhắc và số người đã được
// nhắc trong hôm nay nên không gửi lại.
export interface ReminderResult {
  sent: number;
  alreadyRemindedToday: number;
}

export type MilestoneErrors = Partial<Record<MilestoneKey, string>>;

export type ParticipantKind = 'lecturer' | 'student';

export const ACCOUNT_STATUSES = [
  'Đang hoạt động',
  'Chưa đăng nhập',
  'Vô hiệu hóa',
] as const;
export type AccountStatus = (typeof ACCOUNT_STATUSES)[number];

export interface Participant {
  id: string;
  code: string;
  name: string;
  // Lớp (sinh viên) hoặc bộ môn (giảng viên).
  unit: string;
  email: string;
  accountStatus: AccountStatus;
}

export interface TopicSummary {
  total: number;
  pendingTopics?: { id: string; title: string; status: TopicStatus }[];
  // Số đề tài chưa ở trạng thái kết thúc (isSettledTopicStatus): còn chờ công
  // bố kết quả. Chặn kết thúc đợt khi > 0 (PDR-031).
  pendingResultCount: number;
  byStatus: Record<TopicStatus, number>;
}

// PDR-065: cận dưới của từng mức xếp loại; dưới averageMin là Không đạt.
export interface GradeBounds {
  excellentMin: number;
  goodMin: number;
  fairMin: number;
  averageMin: number;
}

export interface RoundGrading extends GradeBounds {
  weightChair: number;
  weightSecretary: number;
  weightSupervisor: number;
  weightReviewer: number;
  deviationThreshold: number;
}

export interface UpdateRoundGradingInput extends RoundGrading {
  saveAsProgramDefault?: boolean;
}

export const DEFAULT_GRADE_BOUNDS: GradeBounds = {
  excellentMin: 9,
  goodMin: 8,
  fairMin: 7,
  averageMin: 5,
};

// Tên mức cố định, xếp từ cao xuống thấp; chỉ cận dưới là cấu hình được.
export const GRADE_BANDS = [
  { key: 'excellentMin', label: 'Xuất sắc' },
  { key: 'goodMin', label: 'Giỏi' },
  { key: 'fairMin', label: 'Khá' },
  { key: 'averageMin', label: 'Trung bình' },
] as const;

export const FAILED_GRADE = 'Không đạt';

export function classifyScore(score: number, bounds: GradeBounds): string {
  return (
    GRADE_BANDS.find((band) => score >= bounds[band.key])?.label ?? FAILED_GRADE
  );
}

// Cùng quy tắc với backend: 0..10, tối đa 2 chữ số thập phân, giảm dần.
export function gradeBoundErrors(
  bounds: GradeBounds,
): Partial<Record<keyof GradeBounds, string>> {
  const inRange = (v: number) =>
    v >= 0 && v <= 10 && Math.abs(v * 100 - Math.round(v * 100)) < 1e-7;
  const errors: Partial<Record<keyof GradeBounds, string>> = {};
  GRADE_BANDS.forEach((band, i) => {
    const value = bounds[band.key];
    const next = GRADE_BANDS[i + 1];
    if (!inRange(value)) {
      errors[band.key] = 'Nhập từ 0 đến 10, tối đa 2 chữ số thập phân.';
    } else if (next && value <= bounds[next.key]) {
      errors[band.key] = `Phải lớn hơn cận ${next.label}.`;
    }
  });
  return errors;
}

export function calculateWeightedScore(
  scores: {
    chair: number;
    secretary: number;
    supervisor: number;
    reviewer: number;
  },
  weights: {
    weightChair: number;
    weightSecretary: number;
    weightSupervisor: number;
    weightReviewer: number;
  },
): number {
  const sumWeights =
    weights.weightChair +
    weights.weightSecretary +
    weights.weightSupervisor +
    weights.weightReviewer;
  if (sumWeights <= 0) return 0;
  const weighted =
    scores.chair * weights.weightChair +
    scores.secretary * weights.weightSecretary +
    scores.supervisor * weights.weightSupervisor +
    scores.reviewer * weights.weightReviewer;
  const raw = weighted / sumWeights;
  return Math.round((raw + Number.EPSILON) * 10) / 10;
}

export interface RoundLecturerRole {
  userId: string;
  code: string;
  name: string;
  email: string;
  unit: string;
  isSupervisor: boolean;
  isReviewer: boolean;
  isCommittee: boolean;
}

export interface LecturerRoleImportRow {
  code: string;
  isSupervisor: boolean;
  isReviewer: boolean;
  isCommittee: boolean;
}

export interface LecturerRolePreviewItem {
  userId: string;
  code: string;
  name: string;
  email: string;
  unit: string;
  isSupervisor: boolean;
  isReviewer: boolean;
  isCommittee: boolean;
  isNew: boolean;
}

export interface LecturerRolePreviewError {
  code: string;
  reason: string;
}

export interface LecturerRolesPreviewResult {
  valid: LecturerRolePreviewItem[];
  errors: LecturerRolePreviewError[];
}

export interface LecturerRolesImportResult {
  updatedCount: number;
  addedCount: number;
  roles: RoundLecturerRole[];
}

export interface Round {
  id: string;
  name: string;
  program: RoundProgram;
  // Học kỳ hoặc khóa, ví dụ "HK1 2026–2027", "Đợt 1/2026".
  periodLabel: string;
  status: RoundStatus;
  // Số đề tài mỗi giảng viên nhận hướng dẫn, chỉ để cảnh báo. 0 = chưa đặt mức.
  lecturerLoadMin: number;
  lecturerLoadMax: number;
  // PDR-069: Số SV tối đa mỗi nhóm (1..10, mặc định 2).
  maxGroupSize: number;
  // PDR-065: Cấu hình điểm đợt (hệ số và ngưỡng lệch).
  grading: RoundGrading;
  // Thời điểm công bố danh sách đề tài cho sinh viên (ISO 8601); null = chưa
  // công bố. Công bố không hoàn tác được.
  topicsPublishedAt: string | null;
  milestones: Milestone[];
  lecturerIds: string[];
  studentIds: string[];
  // Sinh viên đã có dữ liệu TRONG ĐỢT NÀY (đề tài, điểm...): không gỡ được khỏi
  // đợt (PDR-030); backend kiểm tra lại tham chiếu tại thời điểm gỡ.
  lockedStudentIds: string[];
  lockedLecturerIds?: string[];
  // Lý do cụ thể từ backend cho người đã có tham chiếu nghiệp vụ trong đợt.
  removalBlockers?: Record<string, string>;
  // PDR-070: Vai trò cụ thể của giảng viên trong đợt (HD, PB, HĐ).
  lecturerRoles?: RoundLecturerRole[];
  topicSummary: TopicSummary;
}

export interface RoundInput {
  name: string;
  program: RoundProgram | '';
  periodLabel: string;
  // Sao chép khung 9 mốc (Thông báo cho, Cho nộp trễ) từ đợt cũ; không sao chép
  // ngày, giảng viên hay sinh viên (PDR-034).
  copyFromId?: string;
  // Chỉ dùng khi sửa đợt Nháp; bỏ trống thì giữ mức hiện có.
  lecturerLoadMin?: number;
  lecturerLoadMax?: number;
  maxGroupSize?: number;
  // Lưu số tối đa làm mặc định cho chương trình (đợt tạo sau).
  saveGroupSizeAsProgramDefault?: boolean;
}

export interface RoundFilters {
  status?: RoundStatus | 'Tất cả';
  program?: RoundProgram | '';
  search?: string;
}

export type ParticipantCheckStatus =
  'valid' | 'notFound' | 'alreadyInRound' | 'inOtherRound';

export interface ParticipantCheck {
  code: string;
  status: ParticipantCheckStatus;
  message: string;
  participant?: Participant;
}

export type Candidate = Participant & {
  // Có giá trị = không chọn được (ví dụ sinh viên đang ở đợt khác).
  blockedReason?: string;
};

export type NoticeSource = 'Từ giáo vụ' | 'Từ giảng viên';
export type NoticeFilter = 'all' | 'giaovu' | 'mine';

export interface RoundNotification {
  id: string;
  roundId: string;
  title: string;
  sender: string;
  source: NoticeSource;
  // Do người dùng hiện tại gửi (máy chủ quyết định theo phiên đăng nhập).
  mine: boolean;
  createdAt: string;
  body: string;
}

export interface NotificationQuery {
  roundId: string;
  source?: NoticeFilter;
  search?: string;
  limit?: number;
  // Bỏ qua n bài đầu ("Tải thêm").
  offset?: number;
}

export interface NotificationPage {
  items: RoundNotification[];
  total: number;
}

// Các tab có thể là đích của một việc cần làm ở Trang chủ.
export type RoundTaskTab =
  'tien-do' | 'cau-hinh' | 'giang-vien' | 'sinh-vien' | 'de-tai';

// Sáu tab của chi tiết đợt (artboard GiaoVu-DotKhoaLuan): thêm Đề tài và
// Đánh giá để giáo vụ xem đề tài và tóm tắt phiếu/phản biện/hội đồng của đợt.
export type RoundTab = RoundTaskTab | 'danh-gia' | 'thong-bao';

// Giai đoạn của đợt Đang diễn ra, suy ra từ ngày và việc công bố danh sách.
export const ROUND_STAGES = [
  'GV gửi đề tài',
  'Chờ công bố danh sách',
  'SV đăng ký',
  'Thực hiện',
  'Sẵn sàng kết thúc',
] as const;
export type RoundStage = (typeof ROUND_STAGES)[number];

export interface RoundTask {
  id: string;
  text: string;
  // Tab của chi tiết đợt để xử lý việc này.
  tab: RoundTaskTab;
}

export type AttentionAlertKind =
  | 'LecturerBelowMin'
  | 'LecturerAboveMax'
  | 'StudentsWithoutGroup'
  | 'TopicsWithoutReviewer'
  | 'TopicsWithoutCouncil'
  | 'CouncilConflicts'
  | 'MilestoneMissing'
  | 'LateSubmissions'
  | 'ScoreDeviation'
  // PDR-079: khai báo; máy chủ tính ở P9c khi có giữ chỗ.
  | 'ReservationExpiring';

// Thao tác một nút trên dòng (PDR-077, PDR-079), gọi endpoint nhắc đã có.
export type AttentionAlertAction = 'RemindStudents' | 'RemindLecturers';

export interface AttentionAlert {
  kind: AttentionAlertKind;
  roundId: string;
  roundName: string;
  count: number;
  target: string;
  message: string;
  action?: AttentionAlertAction | null;
}

export interface RoundOverview {
  roundId: string;
  name: string;
  status: RoundStatus;
  currentMilestoneKey: MilestoneKey | string | null;
  topicCount: number;
  studentsWithGroup: number;
  studentCount: number;
  topicsWithReviewer: number;
  topicsScored: number | null;
  topicsWithDeviation: number | null;
}

// Khối "Mới cập nhật" (PDR-079, OQ-041(a): tạm bốn loại, 7 ngày, tối đa 10).
export type OverviewFeedKind =
  | 'LecturerSubmitted'
  | 'RegistrationCancelled'
  | 'ScoresComplete'
  | 'ProposalRejected';

export interface OverviewFeedItem {
  kind: OverviewFeedKind;
  roundId: string;
  roundName: string;
  topicId?: string | null;
  text: string;
  // ISO UTC
  at: string;
  target: string;
}

// Trang chủ Giảng viên (PDR-071): một danh sách gộp theo đợt đang diễn ra, mỗi dòng gắn nhãn vai trò.
export type LecturerHomeRole = 'HD' | 'PB' | 'HĐ';

export type LecturerHomeTaskKind =
  | 'OutlinePending'
  | 'ProposalPending'
  | 'BelowMin'
  | 'ScoreMissing'
  | 'ScoreDeviation';

export interface LecturerHomeRound {
  roundId: string;
  name: string;
  program: string;
  currentMilestoneKey: string | null;
  roles: LecturerHomeRole[];
  topicCount: number;
  loadMin: number;
  loadMax: number;
}

export interface LecturerHomeTask {
  kind: LecturerHomeTaskKind;
  roundId: string;
  roundName: string;
  role: LecturerHomeRole | null;
  text: string;
  // yyyy-MM-dd; null khi việc không có hạn riêng.
  dueDate: string | null;
  target: string;
}

export interface LecturerHomeChange {
  roundId: string;
  roundName: string;
  topicId: string;
  text: string;
  // ISO UTC
  at: string;
  target: string;
}

export interface LecturerHomeCouncil {
  councilId: string;
  roundId: string;
  roundName: string;
  name: string;
  myRole: 'chair' | 'secretary';
  // yyyy-MM-dd
  date: string;
  room: string;
  topicCount: number;
  target: string;
}

export interface LecturerHome {
  rounds: LecturerHomeRound[];
  tasks: LecturerHomeTask[];
  changes: LecturerHomeChange[];
  councils: LecturerHomeCouncil[];
}

export interface OverviewStatistics {
  rounds: RoundOverview[];
  alerts: AttentionAlert[];
  // Mới nhất trước; bản cũ của API có thể chưa có.
  feed?: OverviewFeedItem[];
}

// Tab Thành viên của trang đợt Sinh viên (PDR-089): GET /api/rounds/{id}/members.
// Không có email, số điện thoại hay trạng thái nhóm.
export interface RoundMemberLecturer {
  id: string;
  code: string;
  name: string;
  department: string;
  academicTitle: string;
  isSupervisor: boolean;
  isReviewer: boolean;
  isCommittee: boolean;
}

export interface RoundMemberStudent {
  id: string;
  code: string;
  name: string;
  className: string;
}

export interface RoundMembers {
  lecturers: RoundMemberLecturer[];
  students: RoundMemberStudent[];
}
