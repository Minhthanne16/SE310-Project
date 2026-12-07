import { describe, expect, it } from 'vitest';
import { seedTopics } from '@/features/topics/services/topicSeed';
import type { TopicDto } from '@/types/topic';
import {
  bucketRange,
  filterStatistics,
  formatScore,
  type TopicStatisticsRow,
} from './statisticsData';

// Xuất bảng điểm/đề tài/đăng ký chuyển sang "Xuất hồ sơ đợt" (PDR-079, P6b);
// Thống kê chỉ còn xem: định dạng điểm, cận xếp loại và bộ lọc danh sách.
describe('grade distribution (PDR-078)', () => {
  it('formats scores and grade ranges with a decimal point', () => {
    expect(formatScore(null)).toBe('');
    expect(formatScore(7.125)).toBe('7.13');
    expect(formatScore(10)).toBe('10');
    expect(
      bucketRange({ grade: 'Xuất sắc', from: 9, to: null, count: 0 }),
    ).toBe('≥ 9');
    expect(bucketRange({ grade: 'Khá', from: 6.5, to: 8, count: 0 })).toBe(
      '6.5 – < 8',
    );
    expect(
      bucketRange({ grade: 'Không đạt', from: null, to: 5, count: 0 }),
    ).toBe('< 5');
  });
});

const topics = seedTopics();
const row = (code: string): TopicStatisticsRow => {
  const topic = topics.find((candidate) => candidate.code === code);
  if (!topic) throw new Error(code);
  return {
    topic: topic as unknown as TopicDto,
    stages: [topic.group.length > 0, false, false, false, false, false],
    progress: 'Chờ nộp đề cương',
  };
};

describe('statistics filters', () => {
  it('filters the detailed topic list by status and search', () => {
    const rows = [row('VB1-01'), row('VB1-03')];
    const selected = filterStatistics(rows, {
      status: 'Đã đăng ký',
      search: 'thể thao',
      supervisorId: '',
    });
    expect(selected).toHaveLength(1);
    expect(selected[0].topic.code).toBe('VB1-03');
    expect(
      filterStatistics(rows, {
        status: '',
        search: 'không tồn tại',
        supervisorId: '',
      }),
    ).toEqual([]);
  });
});
