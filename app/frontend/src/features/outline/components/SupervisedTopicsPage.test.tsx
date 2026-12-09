import React from 'react';
import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { resetNavigation } from '@/test/navigationMock';
import type { NoticeService } from '@/features/notices/services/noticeService';
import type {
  SupervisedTopic,
  SupervisionService,
} from '@/features/outline/services/supervisionService';
import { SupervisedTopicsPage } from './SupervisedTopicsPage';

vi.mock('next/navigation', async () => {
  const mod = await import('@/test/navigationMock');
  return mod.navigationModule;
});

beforeEach(() => resetNavigation('/gv/dang-huong-dan'));
afterEach(cleanup);

const topic = (over: Partial<SupervisedTopic>): SupervisedTopic => ({
  topicId: 't1',
  code: 'DT-001',
  title: 'Hệ thống đặt lịch khám bệnh',
  status: 'Đang thực hiện',
  roundId: 'r1',
  roundName: 'HK1 2026–2027',
  program: 'Văn bằng 1',
  members: [{ id: 's1', code: '22520001', name: 'Nguyễn Văn An', total: null }],
  stages: [
    {
      kind: 'Outline',
      state: 'Submitted',
      submittedAt: '2026-10-12T02:00:00Z',
      dueDate: '2026-10-18',
    },
    {
      kind: 'Midterm',
      state: 'Late',
      submittedAt: '2026-11-12T02:00:00Z',
      dueDate: '2026-11-10',
    },
    { kind: 'Final', state: 'NotSubmitted', dueDate: '2026-12-21' },
    { kind: 'Thesis', state: 'NotOpen', dueDate: '2027-01-18' },
  ],
  unseenCount: 2,
  openRequestCount: 1,
  ...over,
});

const service = (): SupervisionService => ({
  list: vi.fn(async () => ({
    items: [
      topic({}),
      topic({
        topicId: 't2',
        code: 'TS-001',
        title: 'Phân tích dữ liệu y tế',
        program: 'Thạc sĩ',
        roundId: 'r2',
        roundName: 'Đợt 1/2026',
        unseenCount: 0,
        openRequestCount: 0,
        members: [{ id: 's2', code: 'HV01', name: 'Lê Thị Bình', total: 8.5 }],
      }),
    ],
    programs: ['Thạc sĩ', 'Văn bằng 1'],
    rounds: [
      { id: 'r1', name: 'HK1 2026–2027', program: 'Văn bằng 1' },
      { id: 'r2', name: 'Đợt 1/2026', program: 'Thạc sĩ' },
    ],
  })),
  detail: vi.fn(async () => ({
    topic: topic({}),
    openRequests: [
      {
        id: 'q1',
        kind: 'Midterm' as const,
        content: 'Bổ sung sơ đồ',
        createdAt: '2026-11-13T02:00:00Z',
      },
    ],
    events: [
      {
        category: 'Bài nộp',
        action: 'Nộp báo cáo giữa kỳ',
        actor: 'Nguyễn Văn An',
        at: '2026-11-12T02:00:00Z',
      },
    ],
  })),
  markSeen: vi.fn(async () => undefined),
});

const notices = (): NoticeService => ({
  list: vi.fn(),
  send: vi.fn(async (input) => ({
    id: input.id,
    roundId: input.roundId,
    title: input.title,
    body: input.body,
    sender: 'GV',
    source: 'Từ giảng viên' as const,
    mine: true,
    createdAt: '2026-12-01T00:00:00Z',
  })),
  hide: vi.fn(),
  forTopic: vi.fn(),
});

it('lists supervised topics with stage chips, badges and filters', async () => {
  render(
    <SupervisedTopicsPage service={service()} noticeService={notices()} />,
  );
  const table = await screen.findByRole('table', {
    name: 'Đề tài đang hướng dẫn',
  });
  const row = within(table)
    .getByRole('button', { name: /Xem nhanh DT-001/ })
    .closest('tr')!;
  expect(row).toHaveTextContent('Mới 2');
  expect(row).toHaveTextContent('1 yêu cầu chờ');
  expect(row).toHaveTextContent('Đã nộp12/10/2026');
  expect(row).toHaveTextContent('Nộp trễ12/11/2026');
  expect(row).toHaveTextContent('Chưa nộpHạn 21/12/2026');
  expect(row).toHaveTextContent('Chưa mở');
  expect(within(table).getByText('8.50')).toBeInTheDocument();

  fireEvent.change(
    screen.getByRole('combobox', { name: 'Lọc theo chương trình' }),
    {
      target: { value: 'Thạc sĩ' },
    },
  );
  expect(within(table).queryByText('Hệ thống đặt lịch khám bệnh')).toBeNull();
  expect(within(table).getByText('Phân tích dữ liệu y tế')).toBeInTheDocument();
});

it('shows only groups with news when asked and searches by student name', async () => {
  render(
    <SupervisedTopicsPage service={service()} noticeService={notices()} />,
  );
  const table = await screen.findByRole('table', {
    name: 'Đề tài đang hướng dẫn',
  });
  fireEvent.click(screen.getByRole('button', { name: 'Chỉ nhóm có việc mới' }));
  expect(within(table).queryByText('Phân tích dữ liệu y tế')).toBeNull();
  fireEvent.click(screen.getByRole('button', { name: 'Chỉ nhóm có việc mới' }));
  fireEvent.change(screen.getByLabelText('Tìm đề tài hoặc sinh viên'), {
    target: { value: 'le thi binh' },
  });
  expect(within(table).getByText('Phân tích dữ liệu y tế')).toBeInTheDocument();
  expect(within(table).queryByText('Hệ thống đặt lịch khám bệnh')).toBeNull();
});

it('opens the side panel, marks the topic as seen and sends a notice to the group', async () => {
  const svc = service();
  const noticeService = notices();
  render(<SupervisedTopicsPage service={svc} noticeService={noticeService} />);
  fireEvent.click(
    await screen.findByRole('button', { name: /Xem nhanh DT-001/ }),
  );
  const panel = await screen.findByRole('dialog');
  expect(await within(panel).findByText('Bổ sung sơ đồ')).toBeInTheDocument();
  expect(panel).toHaveTextContent('Nguyễn Văn An: Nộp báo cáo giữa kỳ');
  expect(
    within(panel).getByRole('link', { name: 'Mở không gian đề tài' }),
  ).toHaveAttribute('href', '/de-tai/t1');
  expect(svc.markSeen).toHaveBeenCalledWith('t1');
  await waitFor(() => expect(screen.queryByText('Mới 2')).toBeNull());

  fireEvent.click(
    within(panel).getByRole('button', { name: 'Gửi thông báo cho nhóm' }),
  );
  fireEvent.change(within(panel).getByLabelText('Thông báo gửi DT-001'), {
    target: { value: 'Họp nhóm thứ Hai.' },
  });
  fireEvent.click(within(panel).getByRole('button', { name: 'Gửi' }));
  expect(
    await screen.findByText('Đã gửi thông báo cho nhóm DT-001.'),
  ).toBeInTheDocument();
  expect(vi.mocked(noticeService.send).mock.calls[0][0]).toMatchObject({
    roundId: 'r1',
    topicIds: ['t1'],
    body: 'Họp nhóm thứ Hai.',
  });
});
