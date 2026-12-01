import { apiRequest } from '@/api/request';
import type { MyResultDto } from '@/types/topic';

export interface MyResultService {
  // Điểm của chính sinh viên; published=false khi Giáo vụ chưa công bố, 404 khi không thuộc nhóm.
  mine(topicId: string): Promise<MyResultDto>;
}

export const myResultService: MyResultService = {
  mine: (topicId) =>
    apiRequest<MyResultDto>(
      `/topics/${encodeURIComponent(topicId)}/results/mine`,
    ),
};
