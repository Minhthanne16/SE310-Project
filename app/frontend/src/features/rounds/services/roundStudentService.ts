import { apiRequest } from '@/api/request';

// Tab Sinh viên ở trang đợt của Giảng viên (PDR-079, P7):
// GET /api/rounds/{id}/students/status?search=&limit=&offset= (chỉ GV hướng dẫn của đợt).
export type RoundStudentState = 'NoGroup' | 'Reserved' | 'InGroup';

export interface RoundStudentStatus {
  id: string;
  code: string;
  name: string;
  unit: string;
  state: RoundStudentState;
  // Chỉ có khi sinh viên ở nhóm do chính bạn hướng dẫn.
  topicCode?: string | null;
}

export interface RoundStudentBoard {
  maxGroupSize: number;
  total: number;
  items: RoundStudentStatus[];
}

export interface RoundStudentQuery {
  search?: string;
  limit?: number;
  offset?: number;
}

export interface RoundStudentService {
  list(roundId: string, query?: RoundStudentQuery): Promise<RoundStudentBoard>;
}

export const roundStudentService: RoundStudentService = {
  list: (roundId, { search, limit, offset } = {}) => {
    const q = new URLSearchParams();
    if (search?.trim()) q.set('search', search.trim());
    if (limit) q.set('limit', String(limit));
    if (offset) q.set('offset', String(offset));
    const qs = q.toString();
    return apiRequest<RoundStudentBoard>(
      `/rounds/${encodeURIComponent(roundId)}/students/status${qs ? `?${qs}` : ''}`,
    );
  },
};

export const STUDENT_STATE_LABEL: Record<RoundStudentState, string> = {
  NoGroup: 'Chưa có nhóm',
  Reserved: 'Đang được giữ chỗ',
  InGroup: 'Đã có nhóm',
};
