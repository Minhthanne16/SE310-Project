// Hợp đồng `GET/PUT /api/topics/{topicId}/score-sheets` (P07-S01), khớp ScoreSheetDtos.cs ở backend,
// và `GET /api/topics/{topicId}/results` (P07-S03), khớp ScoreDtos.cs.
import type { GradingConfig } from '@/features/topics/topicUtils';
import type { RoleScores, ScoreDeviation } from '@/types/topic';

export type ScoreRole = 'Supervisor' | 'Reviewer' | 'Chair' | 'Secretary';

export interface ScorePerson {
  id: string;
  code: string;
  name: string;
}

export interface ScoreItemDefinition {
  id: string;
  name: string;
  maxScore: number;
}

export interface ScoreCriterion {
  id: string;
  name: string;
  description: string | null;
  maxScore: number;
  // Hạng mục cấp cuối, nơi nhập điểm (PDR-035).
  items: ScoreItemDefinition[];
}

export interface ScoreTemplate {
  id: string;
  name: string;
  maxScore: number;
  criteria: ScoreCriterion[];
}

export interface ScoreLog {
  at: string;
  actor: ScorePerson;
  action: string;
  previousScore: number | null;
  newScore: number;
  detail: string | null;
}

export interface ScoreSheet {
  id: string;
  version: number;
  templateId: string;
  templateName: string;
  total: number;
  maxScore: number;
  // Điểm thang 10.
  score: number;
  grader: ScorePerson;
  enteredBy: ScorePerson;
  createdAt: string;
  updatedAt: string | null;
  items: { itemId: string; score: number }[];
  // Mới nhất trước.
  history: ScoreLog[];
}

export interface ScoreEntry {
  studentId: string;
  role: ScoreRole;
  grader: ScorePerson | null;
  templateId: string | null;
  canSave: boolean;
  // Lý do người xem (đang giữ vai trò này) chưa nhập/sửa được.
  blocker: string | null;
  sheet: ScoreSheet | null;
}

export interface ScoreStudent {
  id: string;
  code: string;
  name: string;
  // Vai trò có điểm lệch theo PDR-066 khi đã đủ bốn điểm.
  deviatedRoles: ScoreRole[];
}

export interface ScoreBoard {
  topicId: string;
  topicCode: string;
  topicStatus: string;
  // Phiếu của đề tài đã khóa (đã xác nhận, công bố...) hoặc chưa tới giai đoạn chấm.
  lockedReason: string | null;
  council: {
    id: string;
    name: string;
    chair: ScorePerson;
    secretary: ScorePerson;
  } | null;
  // Hệ số và ngưỡng lệch của đợt (PDR-065).
  grading: GradingConfig;
  students: ScoreStudent[];
  templates: ScoreTemplate[];
  entries: ScoreEntry[];
}

export interface ScoreSheetInput {
  // Phiên bản đang sửa; null khi nhập phiếu mới.
  version: number | null;
  items: { itemId: string; score: number | null }[];
}

// Một dòng kết quả: bốn điểm thành phần, Điểm KL đã làm tròn, xếp loại, cờ lệch.
export interface StudentResult {
  studentId: string;
  code: string;
  name: string;
  scores: RoleScores;
  total: number | null;
  grade: string | null;
  deviations: ScoreDeviation[];
}

export interface TopicResult {
  topicId: string;
  status: string;
  config: GradingConfig;
  // Sinh viên chỉ nhận dòng của mình và chỉ sau khi công bố.
  students: StudentResult[];
  confirmedAt: string | null;
  publishedAt: string | null;
  confirmBlocker: string | null;
  publishBlocker: string | null;
}
