import { apiRequest } from '@/api/request';
import type { SaveScoreInput, TopicScores } from '@/types/score';

// Phiếu điểm của một đề tài (P07): xem theo quyền và nhập/sửa phiếu của vai trò mình đảm nhận.
// Lỗi 400/403/409 là ApiError mang câu báo của máy chủ (thiếu tiêu chí, lệch điểm, đã xác nhận…).
export interface ScoreService {
  get(topicId: string): Promise<TopicScores>;
  save(topicId: string, input: SaveScoreInput): Promise<TopicScores>;
}

export function createScoreService(): ScoreService {
  const path = (topicId: string) =>
    `/topics/${encodeURIComponent(topicId)}/scores`;
  return {
    get: (topicId) => apiRequest<TopicScores>(path(topicId)),
    save: (topicId, input) =>
      apiRequest<TopicScores>(path(topicId), {
        method: 'PUT',
        body: JSON.stringify(input),
      }),
  };
}

export const scoreService: ScoreService = createScoreService();
