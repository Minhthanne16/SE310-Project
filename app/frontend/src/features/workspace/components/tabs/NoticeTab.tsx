'use client';

import React, { useEffect, useState } from 'react';
import {
  noticeService as defaultNoticeService,
  type Notice,
  type NoticeService,
} from '@/features/notices/services/noticeService';
import { formatDateTime } from '@/features/rounds/roundUtils';
import type { OutlineViewerRole } from '@/types/outline';

export interface NoticeCardProps {
  id?: string;
  avatarText?: string;
  senderName: string;
  senderRole: string;
  scopeText: string;
  timeText: string;
  title: string;
  content: string;
}

export const NoticeCard: React.FC<NoticeCardProps> = ({
  avatarText,
  senderName,
  senderRole,
  scopeText,
  timeText,
  title,
  content,
}) => {
  const avatarInitials =
    avatarText || (senderName ? senderName.charAt(0).toUpperCase() : '?');

  return (
    <article className="app-card wsp-notice-card" aria-label={title}>
      <div className="wsp-notice-card-header">
        <div className="wsp-notice-avatar" aria-hidden="true">
          {avatarInitials}
        </div>
        <div className="wsp-notice-sender-group">
          <div className="wsp-notice-sender-row">
            <span className="wsp-notice-sender-name">{senderName}</span>
            <span className="app-chip app-chip-info">{senderRole}</span>
            <span className="wsp-notice-meta">gửi {scopeText}</span>
          </div>
          <div className="wsp-notice-meta">{timeText}</div>
        </div>
      </div>
      <h3 className="wsp-notice-card-title">{title}</h3>
      <p className="wsp-notice-content">{content}</p>
    </article>
  );
};

interface NoticeTabProps {
  viewerRole: OutlineViewerRole;
  // Có topicId thì tải bài gửi tới nhóm của đề tài (GET /api/topics/{id}/notices).
  topicId?: string;
  service?: NoticeService;
  notices?: NoticeCardProps[];
}

const toCard = (n: Notice): NoticeCardProps => ({
  id: n.id,
  senderName: n.sender,
  senderRole: n.source === 'Từ giáo vụ' ? 'Giáo vụ' : 'GV hướng dẫn',
  scopeText: 'nhóm',
  timeText: formatDateTime(n.createdAt),
  title: n.title,
  content: n.body,
});

export const NoticeTab: React.FC<NoticeTabProps> = ({
  viewerRole,
  topicId,
  service = defaultNoticeService,
  notices: given = [],
}) => {
  const [loaded, setLoaded] = useState<NoticeCardProps[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!topicId) return;
    let alive = true;
    service
      .forTopic(topicId)
      .then((items) => alive && setLoaded(items.map(toCard)))
      .catch(
        (err: unknown) =>
          alive &&
          setError(
            err instanceof Error ? err.message : 'Không tải được thông báo.',
          ),
      );
    return () => {
      alive = false;
    };
  }, [service, topicId]);

  const notices = loaded ?? given;
  const leadText =
    viewerRole === 'member'
      ? 'Thông báo gửi đến nhóm bạn, từ giảng viên hướng dẫn và giáo vụ. Mới nhất ở trên.'
      : 'Thông báo đã gửi đến nhóm này, từ giảng viên hướng dẫn và giáo vụ.';

  return (
    <div
      id="wsp-tabpanel-thong-bao"
      role="tabpanel"
      aria-labelledby="wsp-tab-thong-bao"
    >
      <p className="wsp-notice-lead">{leadText}</p>

      {error ? (
        <p role="alert">{error}</p>
      ) : topicId && loaded === null ? (
        <p className="app-muted" role="status">
          Đang tải thông báo…
        </p>
      ) : notices.length === 0 ? (
        <section className="status-state app-empty">
          <h2>Chưa có thông báo cho đề tài này</h2>
          <p>
            Thông báo của giảng viên hướng dẫn và giáo vụ gửi đến nhóm sẽ hiện ở
            đây.
          </p>
        </section>
      ) : (
        <div className="wsp-notice-list">
          {notices.map((notice, idx) => (
            <NoticeCard key={notice.id || idx} {...notice} />
          ))}
        </div>
      )}
    </div>
  );
};
