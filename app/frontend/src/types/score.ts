// Hợp đồng GET/PUT /api/topics/{id}/scores (P07, ScoreDtos.cs ở backend).
import type { Criterion } from '@/types/evaluation';
import type { ScoreDeviation, ScoreRole } from '@/types/topic';

export interface ScoreItem {
  criterionId: string;
  score: number | null;
}

export interface ScoreSheet {
  role: ScoreRole;
  score: number;
  items: ScoreItem[];
  comment: string | null;
  // Người mang vai trò chấm và người bấm lưu (Thư ký nhập hộ Chủ tịch, PDR-050).
  grader: string;
  enteredBy: string;
  templateId: string;
  templateName: string;
  updatedAt: string;
  deviated: boolean;
}

export interface StudentScores {
  studentId: string;
  code: string;
  name: string;
  sheets: ScoreSheet[];
  total: number | null;
  grade: string | null;
  deviations: ScoreDeviation[];
}

// Phiếu một vai trò với người xem: mẫu để nhập (chỉ vai trò người xem đảm nhận) và lý do khóa.
export interface ScoreRoleInfo {
  role: ScoreRole;
  grader: string;
  canEdit: boolean;
  blocker: string | null;
  templateId: string | null;
  templateName: string | null;
  templateMaxScore: number | null;
  criteria: Criterion[];
}

export interface GradingWeights {
  chair: number;
  secretary: number;
  supervisor: number;
  reviewer: number;
  deviationThreshold: number;
}

export interface TopicScores {
  topicId: string;
  status: string;
  config: GradingWeights;
  // Sinh viên chỉ nhận dòng của mình và chỉ sau công bố.
  students: StudentScores[];
  // Chỉ giảng viên nhận.
  roles: ScoreRoleInfo[];
  confirmedAt: string | null;
  publishedAt: string | null;
  // Chỉ Giáo vụ nhận.
  confirmBlocker: string | null;
  publishBlocker: string | null;
}

export interface SaveScoreInput {
  studentId: string;
  role: ScoreRole;
  items: ScoreItem[];
  comment: string | null;
}
