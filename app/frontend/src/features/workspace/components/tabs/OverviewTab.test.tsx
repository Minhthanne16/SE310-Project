import { cleanup, render, screen, within } from '@testing-library/react';
import { afterEach, expect, it } from 'vitest';
import { OverviewTab } from './OverviewTab';

afterEach(cleanup);

it('shows invited lecturers and the proposal history (PDR-092)', () => {
  render(
    <OverviewTab
      topic={
        {
          id: 't1',
          source: 'SV đề xuất',
          field: 'Web',
          description: 'Mô tả',
          requirements: null,
          group: [],
          invitations: [
            {
              lecturer: { id: 'a', code: 'GV1', name: 'Cô A' },
              status: 'Rejected',
              reason: 'Đủ nhóm',
              respondedAt: '2026-12-27T03:00:00Z',
            },
            {
              lecturer: { id: 'b', code: 'GV2', name: 'Thầy B' },
              status: 'Pending',
            },
          ],
          history: [
            {
              id: 'h1',
              at: '2026-12-27T02:00:00Z',
              actor: 'SV',
              category: 'Đề tài',
              action: 'Gửi đề xuất',
            },
          ],
        } as never
      }
    />,
  );
  const invites = screen.getByRole('list', { name: 'Giảng viên được mời' });
  expect(within(invites).getByText('Từ chối')).toBeInTheDocument();
  expect(within(invites).queryByText(/Đủ nhóm/)).toBeNull(); // lý do chỉ ở Lịch sử xử lý
  expect(within(invites).getByText('Chờ trả lời')).toBeInTheDocument();
  expect(
    within(screen.getByRole('list', { name: 'Lịch sử xử lý' })).getByText(
      'Gửi đề xuất',
    ),
  ).toBeInTheDocument();
});
