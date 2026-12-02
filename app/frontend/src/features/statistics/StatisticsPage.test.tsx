import { cleanup, render, screen, within } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import type { Round } from '@/types/round';
import type { GradeRow, RoundStatistics } from './statisticsData';
import { StatisticsPage } from './StatisticsPage';

const apiRequest = vi.fn();
vi.mock('@/api/request', () => ({
  apiRequest: (...args: unknown[]) => apiRequest(...args),
}));
vi.mock('@/features/rounds/services/roundService', () => ({
  roundService: {
    list: () =>
      Promise.resolve([
        { id: 'r1', name: 'Đợt 1', periodLabel: 'HK1', status: 'Đang diễn ra' },
      ] as Round[]),
  },
}));
vi.mock('next/navigation', async () => {
  const mod = await import('@/test/navigationMock');
  return mod.navigationModule;
});

afterEach(cleanup);

const grade = (id: string, total: number, gradeName: string): GradeRow => ({
  studentId: id,
  studentCode: id,
  studentName: `SV ${id}`,
  className: 'K1',
  topicId: 't1',
  topicCode: 'DT-01',
  topicTitle: 'Đề tài',
  supervisor: 'GV A',
  reviewer: 'GV B',
  council: 'HĐ 1',
  chair: total,
  secretary: total,
  supervisorScore: total,
  reviewerScore: total,
  total,
  grade: gradeName,
  status: 'Đã xác nhận',
  confirmedAt: '2026-12-01T03:00:00Z',
  publishedAt: null,
});

const stats = (grades: GradeRow[]): RoundStatistics => ({
  roundId: 'r1',
  roundName: 'Đợt 1',
  roundStatus: 'Đang diễn ra',
  snapshotAt: '2026-12-01T03:00:00Z',
  items: [],
  loads: [],
  students: [],
  grades,
  gradeDistribution: {
    topics: grades.length ? 1 : 0,
    students: grades.length,
    average: grades.length ? 7.5 : null,
    highest: grades.length ? 9 : null,
    lowest: grades.length ? 6 : null,
    buckets: [
      {
        grade: 'Xuất sắc',
        from: 9,
        to: null,
        count: grades.filter((g) => g.grade === 'Xuất sắc').length,
      },
      { grade: 'Giỏi', from: 8, to: 9, count: 0 },
      { grade: 'Khá', from: 6.5, to: 8, count: 0 },
      {
        grade: 'Trung bình',
        from: 5,
        to: 6.5,
        count: grades.filter((g) => g.grade === 'Trung bình').length,
      },
      { grade: 'Không đạt', from: null, to: 5, count: 0 },
    ],
  },
});

beforeEach(() => apiRequest.mockReset());

it('shows the grade distribution of confirmed results and enables the gradebook export', async () => {
  apiRequest.mockResolvedValue(
    stats([grade('01', 9, 'Xuất sắc'), grade('02', 6, 'Trung bình')]),
  );
  render(<StatisticsPage />);

  const section = (
    await screen.findByRole('heading', { name: 'Phân bố điểm khóa luận' })
  ).closest('section')!;
  const card = within(section);
  expect(card.getByText(/2 sinh viên · 1 đề tài/)).toBeTruthy();
  expect(card.getByLabelText('Xuất sắc: 1 / 2 sinh viên')).toBeTruthy();
  expect(card.getByLabelText('Trung bình: 1 / 2 sinh viên')).toBeTruthy();
  expect(
    card.getByText(/Trung bình 7,5, cao nhất 9, thấp nhất 6/),
  ).toBeTruthy();
  expect(
    (card.getByRole('button', { name: /Excel bảng điểm/ }) as HTMLButtonElement)
      .disabled,
  ).toBe(false);
  expect(
    (card.getByRole('button', { name: /CSV bảng điểm/ }) as HTMLButtonElement)
      .disabled,
  ).toBe(false);
});

it('explains an empty gradebook and disables export when nothing is confirmed', async () => {
  apiRequest.mockResolvedValue(stats([]));
  render(<StatisticsPage />);

  const section = (
    await screen.findByRole('heading', { name: 'Phân bố điểm khóa luận' })
  ).closest('section')!;
  const card = within(section);
  expect(card.getByRole('note').textContent).toContain(
    'Chưa có kết quả được xác nhận',
  );
  expect(
    (card.getByRole('button', { name: /Excel bảng điểm/ }) as HTMLButtonElement)
      .disabled,
  ).toBe(true);
  expect(
    (card.getByRole('button', { name: /CSV bảng điểm/ }) as HTMLButtonElement)
      .disabled,
  ).toBe(true);
});
