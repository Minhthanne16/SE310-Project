'use client';

import React, { useEffect, useState } from 'react';
import { NoticePanel } from '@/features/notices/components/NoticePanel';
import type { NoticeService } from '@/features/notices/services/noticeService';
import { lecturerTopicService } from '@/features/topics/services/topicApiService';
import type { Round } from '@/types/round';
import type { TopicDto } from '@/types/topic';
import '@/features/notices/notices.css';

interface SendNoticePageProps {
  service?: NoticeService;
  loadRounds?: () => Promise<Round[]>;
  loadGroups?: (roundId: string) => Promise<TopicDto[]>;
}

// Trang gửi thông báo riêng của Giảng viên (/gv/thong-bao/gui). Giáo vụ đã
// chuyển sang tab Thông báo của trang đợt (PDR-079, P5); trang này còn tới P7,
// khi Giảng viên có trang đợt /gv/dot/{id} dùng cùng NoticePanel.
export const SendNoticePage: React.FC<SendNoticePageProps> = ({
  service,
  loadRounds = () => lecturerTopicService.listRounds(),
  loadGroups,
}) => {
  const [rounds, setRounds] = useState<Round[] | null>(null);
  const [roundId, setRoundId] = useState('');
  const [loadError, setLoadError] = useState<string | null>(null);

  useEffect(() => {
    loadRounds()
      .then((all) => {
        const running = all.filter((r) => r.status === 'Đang diễn ra');
        setRounds(running);
        setRoundId(running[0]?.id ?? '');
      })
      .catch((err: unknown) =>
        setLoadError(
          err instanceof Error ? err.message : 'Không tải được đợt.',
        ),
      );
    // Chỉ tải danh sách đợt một lần khi mở trang.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const round = rounds?.find((r) => r.id === roundId);

  return (
    <div className="ntc-page">
      <div className="app-page-heading">
        <h1>Gửi thông báo</h1>
        <p>
          Gửi cho một, nhiều hoặc tất cả nhóm bạn hướng dẫn. Thông báo hiện ở
          Bảng thông báo, tab Thông báo của đề tài và chuông.
        </p>
      </div>

      {loadError ? (
        <p role="alert">{loadError}</p>
      ) : rounds === null ? (
        <p className="app-muted" role="status">
          Đang tải…
        </p>
      ) : rounds.length === 0 || !round ? (
        <section className="status-state app-empty">
          <h2>Chưa có đợt đang diễn ra</h2>
          <p>Thông báo chỉ gửi được trong đợt đang diễn ra.</p>
        </section>
      ) : (
        <>
          <label className="ntc-field ntc-round">
            <span>Đợt</span>
            <select
              className="app-select"
              value={roundId}
              onChange={(e) => setRoundId(e.target.value)}
            >
              {rounds.map((r) => (
                <option key={r.id} value={r.id}>
                  {r.name}
                </option>
              ))}
            </select>
          </label>
          <NoticePanel
            key={round.id}
            round={round}
            mode="lecturer"
            service={service}
            loadGroups={loadGroups}
          />
        </>
      )}
    </div>
  );
};
