'use client';

import React from 'react';
import { formatDate, formatDateTime } from '@/features/rounds/roundUtils';
import type {
  ProposalInvitationStatus,
  RegistrationHistoryItem,
  TopicDetailDto,
} from '@/types/topic';

const INVITATION_LABEL: Record<
  ProposalInvitationStatus,
  { text: string; tone: string }
> = {
  Pending: { text: 'Chờ trả lời', tone: 'app-chip-pending' },
  Accepted: { text: 'Đã nhận', tone: 'app-chip-active' },
  Rejected: { text: 'Từ chối', tone: 'app-chip-error' },
  Cancelled: { text: 'Đã hủy', tone: 'app-chip-disabled' },
};

interface OverviewTabProps {
  topic: TopicDetailDto;
  // Lịch sử ghi danh của nhóm (mới nhất trước); rỗng khi người xem không phải thành viên.
  history?: RegistrationHistoryItem[];
}

export const OverviewTab: React.FC<OverviewTabProps> = ({
  topic,
  history = [],
}) => {
  const isProposal = topic.source === 'SV đề xuất';
  const invitations = topic.invitations ?? [];
  let sourceText = isProposal ? 'Sinh viên đề xuất' : 'Giảng viên gửi';
  if (topic.history && topic.history.length > 0) {
    if (isProposal) {
      const accepted = topic.history.find(
        (h) => h.action === 'Chấp nhận đề xuất',
      );
      if (accepted) {
        sourceText = `Sinh viên đề xuất · GVHD chấp nhận ${formatDate(accepted.at.slice(0, 10))}`;
      }
    } else {
      const reg = topic.history.find(
        (h) =>
          h.action === 'Ghi danh đề tài' ||
          (h.category === 'Nhóm' &&
            h.action.toLowerCase().includes('ghi danh')),
      );
      if (reg) {
        sourceText = `Giảng viên gửi · nhóm ghi danh ${formatDate(reg.at.slice(0, 10))}`;
      }
    }
  }

  const groupSizeText = `${topic.group ? topic.group.length : 0} sinh viên`;
  const outlineStatusText = topic.outlineApprovedAt
    ? `Đã duyệt ${formatDate(topic.outlineApprovedAt.slice(0, 10))}`
    : 'Chưa duyệt';

  const requirementsList = topic.requirements
    ? topic.requirements
        .split('\n')
        .map((line) => line.trim())
        .filter((line) => line.length > 0)
    : [];

  return (
    <div
      id="wsp-tabpanel-tong-quan"
      role="tabpanel"
      aria-labelledby="wsp-tab-tong-quan"
    >
      <div className="wsp-overview-grid">
        <div className="wsp-overview-cell">
          <div className="wsp-overview-cell-label">LĨNH VỰC</div>
          <div className="wsp-overview-cell-value">{topic.field}</div>
        </div>

        <div className="wsp-overview-cell">
          <div className="wsp-overview-cell-label">NGUỒN ĐỀ TÀI</div>
          <div className="wsp-overview-cell-value">{sourceText}</div>
        </div>

        <div className="wsp-overview-cell">
          <div className="wsp-overview-cell-label">QUY MÔ NHÓM</div>
          <div className="wsp-overview-cell-value">{groupSizeText}</div>
        </div>

        <div className="wsp-overview-cell">
          <div className="wsp-overview-cell-label">TRẠNG THÁI ĐỀ CƯƠNG</div>
          <div className="wsp-overview-cell-value">{outlineStatusText}</div>
        </div>
      </div>

      <section className="wsp-overview-section">
        <h2 className="wsp-overview-section-title">Mô tả đề tài</h2>
        <div className="wsp-overview-text">{topic.description}</div>
      </section>

      {requirementsList.length > 0 && (
        <section className="wsp-overview-section">
          <h2 className="wsp-overview-section-title">Yêu cầu</h2>
          <ul className="wsp-requirements-list">
            {requirementsList.map((req, idx) => (
              <li key={idx}>{req}</li>
            ))}
          </ul>
        </section>
      )}

      {invitations.length > 0 && (
        <section
          className="wsp-overview-section"
          aria-labelledby="wsp-invites-title"
        >
          <h2 id="wsp-invites-title" className="wsp-overview-section-title">
            Giảng viên được mời
          </h2>
          <ul className="wsp-reg-history" aria-label="Giảng viên được mời">
            {invitations.map((item) => (
              <li key={item.lecturer.id}>
                <span className="wsp-invite-head">
                  <strong>{`${item.lecturer.name} · ${item.lecturer.code}`}</strong>
                  <span
                    className={`app-chip ${INVITATION_LABEL[item.status].tone}`}
                  >
                    {INVITATION_LABEL[item.status].text}
                  </span>
                </span>
                {item.respondedAt && item.status !== 'Cancelled' && (
                  <span>{`Trả lời ${formatDateTime(item.respondedAt)}`}</span>
                )}
                {item.reason && <span>{`Lý do: ${item.reason}`}</span>}
              </li>
            ))}
          </ul>
        </section>
      )}

      {isProposal && (topic.history ?? []).length > 0 && (
        <section
          className="wsp-overview-section"
          aria-labelledby="wsp-proposal-history-title"
        >
          <h2
            id="wsp-proposal-history-title"
            className="wsp-overview-section-title"
          >
            Lịch sử xử lý
          </h2>
          <ul className="wsp-reg-history" aria-label="Lịch sử xử lý">
            {topic.history.map((entry) => (
              <li key={entry.id}>
                <strong>{entry.action}</strong>
                <span>{`${formatDateTime(entry.at)} · ${entry.actor}`}</span>
                {entry.detail && <span>{entry.detail}</span>}
              </li>
            ))}
          </ul>
        </section>
      )}

      {history.length > 0 && (
        <section
          className="wsp-overview-section"
          aria-labelledby="wsp-reg-history-title"
        >
          <h2 id="wsp-reg-history-title" className="wsp-overview-section-title">
            Lịch sử ghi danh của nhóm
          </h2>
          <ul className="wsp-reg-history" aria-label="Lịch sử ghi danh">
            {history.map((h) => (
              <li key={`${h.topicId}-${h.registeredAt}`}>
                <strong>{`${h.topicCode} · ${h.topicTitle}`}</strong>
                <span>{`Ghi danh ${formatDateTime(h.registeredAt)} bởi ${h.registeredBy}`}</span>
                <span className={h.cancelledAt ? undefined : 'wsp-reg-active'}>
                  {h.cancelledAt
                    ? `Đã hủy ${formatDateTime(h.cancelledAt)} bởi ${h.cancelledBy ?? ''}`
                    : 'Đang hiệu lực'}
                </span>
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  );
};
