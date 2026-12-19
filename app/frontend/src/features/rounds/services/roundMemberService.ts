import { apiRequest } from '@/api/request';
import type { RoundMembers } from '@/types/round';

// Tab Thành viên ở trang đợt của Sinh viên (PDR-089):
// GET /api/rounds/{id}/members (chỉ Sinh viên của đợt; đợt khác trả 404).
export interface RoundMemberService {
  list(roundId: string): Promise<RoundMembers>;
}

export const roundMemberService: RoundMemberService = {
  list: (roundId) =>
    apiRequest<RoundMembers>(`/rounds/${encodeURIComponent(roundId)}/members`),
};
