import { apiRequest } from '@/api/request';

// "Đề tài đang hướng dẫn" (PDR-079, P8): GET /api/topics/supervised,
// GET /api/topics/{id}/supervision, POST /api/topics/{id}/seen (chỉ Giảng viên).
export type SupervisionStageKind = 'Outline' | 'Midterm' | 'Final' | 'Thesis';
export type SupervisionStageState =
  'Submitted' | 'Late' | 'NotSubmitted' | 'NotOpen';

export interface SupervisionStage {
  kind: SupervisionStageKind;
  state: SupervisionStageState;
  submittedAt?: string | null;
  // yyyy-MM-dd
  dueDate?: string | null;
}

export interface SupervisedMember {
  id: string;
  code: string;
  name: string;
  total?: number | null;
}

export interface SupervisedTopic {
  topicId: string;
  code: string;
  title: string;
  status: string;
  roundId: string;
  roundName: string;
  program: string;
  members: SupervisedMember[];
  stages: SupervisionStage[];
  unseenCount: number;
  openRequestCount: number;
}

export interface SupervisedTopics {
  items: SupervisedTopic[];
  programs: string[];
  rounds: { id: string; name: string; program: string }[];
}

export interface SupervisionDetail {
  topic: SupervisedTopic;
  openRequests: {
    id: string;
    kind: SupervisionStageKind;
    content: string;
    createdAt: string;
  }[];
  events: {
    category: string;
    action: string;
    detail?: string | null;
    actor: string;
    at: string;
  }[];
}

export interface SupervisionService {
  list(): Promise<SupervisedTopics>;
  detail(topicId: string): Promise<SupervisionDetail>;
  markSeen(topicId: string): Promise<void>;
}

export const supervisionService: SupervisionService = {
  list: () => apiRequest<SupervisedTopics>('/topics/supervised'),
  detail: (topicId) =>
    apiRequest<SupervisionDetail>(
      `/topics/${encodeURIComponent(topicId)}/supervision`,
    ),
  async markSeen(topicId) {
    await apiRequest<boolean>(`/topics/${encodeURIComponent(topicId)}/seen`, {
      method: 'POST',
    });
  },
};

export const STAGE_NAME: Record<SupervisionStageKind, string> = {
  Outline: 'Đề cương',
  Midterm: 'Giữa kỳ',
  Final: 'Cuối kỳ',
  Thesis: 'Bản cuối',
};

export const STAGE_STATE: Record<
  SupervisionStageState,
  { label: string; chip: string }
> = {
  Submitted: { label: 'Đã nộp', chip: 'app-chip-active' },
  Late: { label: 'Nộp trễ', chip: 'app-chip-pending' },
  NotSubmitted: { label: 'Chưa nộp', chip: '' },
  NotOpen: { label: 'Chưa mở', chip: 'app-chip-disabled' },
};
