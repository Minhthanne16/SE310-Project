import { apiRequest } from '@/api/request';
import type {
  ScoreBoard,
  ScoreRole,
  ScoreSheetInput,
  TopicResult,
} from '@/types/score';

export interface ScoreService {
  // 404 khi người xem không liên quan đề tài, 403 với Sinh viên (chỉ xem sau công bố).
  get(topicId: string): Promise<ScoreBoard>;
  // Trả bảng phiếu mới sau khi lưu. 400 thiếu/vượt hạng mục, 403 sai vai trò, 409 đã khóa hoặc phiếu vừa đổi.
  save(
    topicId: string,
    studentId: string,
    role: ScoreRole,
    input: ScoreSheetInput,
  ): Promise<ScoreBoard>;
  // Kết quả đề tài; Sinh viên chỉ nhận dòng của mình sau công bố. 404 khi không liên quan.
  getResult(topicId: string): Promise<TopicResult>;
}

const seg = encodeURIComponent;

export function createScoreService(): ScoreService {
  return {
    get: (topicId) =>
      apiRequest<ScoreBoard>(`/topics/${seg(topicId)}/score-sheets`),
    save: (topicId, studentId, role, input) =>
      apiRequest<ScoreBoard>(
        `/topics/${seg(topicId)}/score-sheets/${seg(studentId)}/${role}`,
        { method: 'PUT', body: JSON.stringify(input) },
      ),
    getResult: (topicId) =>
      apiRequest<TopicResult>(`/topics/${seg(topicId)}/results`),
  };
}

export const scoreService = createScoreService();
