import React from 'react';
import '@/features/topics/topics.css';
import type { TopicSource, TopicStatus } from '@/types/topic';

const STATUS_CLASS: Record<TopicStatus, string> = {
  'Chưa đăng ký': '',
  'Chờ GV duyệt': 'tpc-chip-pending',
  'Bị từ chối': 'tpc-chip-rejected',
  'Đã hủy': 'tpc-chip-nogroup',
  'Đã đăng ký': 'tpc-chip-registered',
  'Đang thực hiện': 'tpc-chip-active',
  'Đang cho điểm': 'tpc-chip-grading',
  'Đã cho điểm': 'tpc-chip-graded',
  'Có lệch điểm': 'tpc-chip-deviation-status',
  'Đã xác nhận': 'tpc-chip-confirmed',
  'Đã hoàn tất': 'tpc-chip-done',
  'Không đủ điều kiện công bố': 'tpc-chip-rejected',
  'Không có nhóm': 'tpc-chip-nogroup',
};

// Đề xuất của SV (PDR-092): nói rõ đang chờ GV nhận hay đã có GV nhận.
const PROPOSAL_LABEL: Partial<Record<TopicStatus, string>> = {
  'Chờ GV duyệt': 'Chờ GV nhận',
  'Đã đăng ký': 'GV đã nhận',
};

export const TopicStatusChip: React.FC<{
  status: TopicStatus;
  source?: TopicSource;
}> = ({ status, source }) => (
  <span className={`tpc-chip ${STATUS_CLASS[status]}`}>
    {(source === 'SV đề xuất' && PROPOSAL_LABEL[status]) || status}
  </span>
);

export const TopicSourceChip: React.FC<{ source: TopicSource }> = ({
  source,
}) => <span className="tpc-chip">{source}</span>;
