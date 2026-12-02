import { apiRequest } from '@/api/request';
import type {
  NotificationPage,
  NotificationQuery,
  RoundNotification,
} from '@/types/round';

// Bài thông báo thủ công (P08-S01). Người gửi nhận thêm phạm vi và số người nhận.
export interface Notice extends RoundNotification {
  audience?: string | null;
  recipientCount?: number | null;
}

export type NoticeAudience = 'students' | 'lecturers' | 'all';

export interface SendNoticeInput {
  // Sinh một lần cho mỗi lần soạn: bấm gửi lặp không tạo bản thứ hai.
  id: string;
  roundId: string;
  // Giáo vụ chọn phạm vi; giảng viên chọn nhóm mình hướng dẫn.
  audience?: NoticeAudience;
  topicIds?: string[];
  title: string;
  body: string;
}

export interface NoticeService {
  list(query: NotificationQuery): Promise<NotificationPage>;
  send(input: SendNoticeInput): Promise<Notice>;
  // Chỉ ẩn khỏi "Tôi đã gửi" của người gửi (PDR-038).
  hide(id: string): Promise<void>;
  forTopic(topicId: string): Promise<Notice[]>;
}

export function createNoticeService(): NoticeService {
  return {
    list: ({ roundId, source, search, limit, offset }) => {
      const q = new URLSearchParams({ roundId });
      if (source) q.set('source', source);
      if (search) q.set('search', search);
      if (limit) q.set('limit', String(limit));
      if (offset) q.set('offset', String(offset));
      return apiRequest<NotificationPage>(`/notifications/posts?${q}`);
    },
    send: (input) =>
      apiRequest<Notice>('/notifications/posts', {
        method: 'POST',
        body: JSON.stringify(input),
      }),
    async hide(id) {
      await apiRequest<boolean>(
        `/notifications/posts/${encodeURIComponent(id)}/hide`,
        { method: 'POST' },
      );
    },
    forTopic: (topicId) =>
      apiRequest<Notice[]>(`/topics/${encodeURIComponent(topicId)}/notices`),
  };
}

export const noticeService: NoticeService = createNoticeService();
