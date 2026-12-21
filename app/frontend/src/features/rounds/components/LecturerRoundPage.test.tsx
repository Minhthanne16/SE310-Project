import React from 'react';
import {
  act,
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { currentUrl, resetNavigation, setUrl } from '@/test/navigationMock';
import { SessionProvider } from '@/features/auth/session/SessionProvider';
import type { AuthService } from '@/features/auth/services/authService';
import type { NoticeService } from '@/features/notices/services/noticeService';
import { createRoundService } from '@/features/rounds/services/roundDemoService';
import type { RoundStudentService } from '@/features/rounds/services/roundStudentService';
import type { LecturerTopicService } from '@/features/topics/services/topicApiService';
import type { CurrentUser } from '@/types/auth';
import type { LecturerTopicList } from '@/types/topic';
import { LecturerRoundPage } from './LecturerRoundPage';

vi.mock('next/navigation', async () => {
  const mod = await import('@/test/navigationMock');
  return mod.navigationModule;
});

beforeEach(() => resetNavigation('/gv/dot/r-vb1-hk1'));
afterEach(cleanup);

const me: CurrentUser = {
  id: 'lecturer-guid',
  userCode: 'GV001',
  fullName: 'Trần Minh Khoa',
  email: 'gv@qlkltn.local',
  role: 'Lecturer',
  mustChangePassword: false,
};

const auth = (): AuthService => ({
  login: vi.fn(),
  getCurrentUser: vi.fn().mockResolvedValue(me),
  sendActivationCode: vi.fn(),
  changeInitialPassword: vi.fn(),
  changePassword: vi.fn(),
  logout: vi.fn(),
});

const topicService = (count: number): LecturerTopicService => ({
  listRounds: vi.fn(async () => []),
  listMine: vi.fn(
    async (roundId: string) =>
      ({
        round: { roundId },
        items: [],
        load: { lecturerId: me.id, count, min: 2, max: 5, level: 'ok' },
      }) as unknown as LecturerTopicList,
  ),
  create: vi.fn(),
  update: vi.fn(),
  remove: vi.fn(),
  importTopics: vi.fn(),
});

const studentService = (): RoundStudentService => ({
  list: vi.fn(async () => ({
    maxGroupSize: 2,
    total: 3,
    items: [
      {
        id: 's1',
        code: '22520001',
        name: 'Nguyễn Văn An',
        unit: 'KTPM2022',
        state: 'InGroup' as const,
        topicCode: 'DT-001',
      },
      {
        id: 's2',
        code: '22520002',
        name: 'Lê Thị Bình',
        unit: 'KTPM2022',
        state: 'InGroup' as const,
        topicCode: null,
      },
      {
        id: 's3',
        code: '22520003',
        name: 'Phạm Minh Châu',
        unit: 'KTPM2022',
        state: 'NoGroup' as const,
        topicCode: null,
      },
    ],
  })),
});

const noticeService = (): NoticeService => ({
  list: vi.fn(async () => ({ items: [], total: 0 })),
  send: vi.fn(),
  hide: vi.fn(),
  forTopic: vi.fn(async () => []),
});

const renderPage = async (
  roundId = 'r-vb1-hk1',
  roles = { isSupervisor: true, isReviewer: true, isCommittee: false },
) => {
  const source = createRoundService({ today: '2026-10-26' });
  const running = await source.get('r-vb1-hk1');
  const roundService = createRoundService({
    today: '2026-10-26',
    rounds: [
      {
        ...running,
        lecturerIds: [me.id],
        lecturerRoles: [
          {
            userId: me.id,
            code: me.userCode,
            name: me.fullName,
            email: me.email,
            unit: 'KTPM',
            ...roles,
          },
        ],
      },
    ],
  });
  const students = studentService();
  render(
    <SessionProvider authService={auth()}>
      <LecturerRoundPage
        roundId={roundId}
        roundService={roundService}
        topicService={topicService(3)}
        studentService={students}
        noticeService={noticeService()}
      />
    </SessionProvider>,
  );
  return { students };
};

const tab = (name: string) => screen.getByRole('tab', { name });

it('shows the overview with my topic count, the load range and my roles', async () => {
  await renderPage();
  expect(await screen.findByRole('heading', { level: 1 })).toHaveTextContent(
    /HK1 2026/,
  );
  expect(tab('Tổng quan')).toHaveAttribute('aria-selected', 'true');
  const summary = screen.getByRole('region', {
    name: 'Tóm tắt của bạn trong đợt',
  });
  expect(await within(summary).findByText('3 đề tài')).toBeInTheDocument();
  expect(summary).toHaveTextContent('Hướng dẫn, Phản biện');
  expect(screen.getAllByRole('tab').map((t) => t.textContent)).toEqual([
    'Tổng quan',
    'Đề tài của tôi',
    'Sinh viên',
    'Đề xuất từ SV',
    'Thông báo',
  ]);
});

it('keeps the tab in ?tab= and lists students with the three states', async () => {
  const { students } = await renderPage();
  await screen.findByRole('heading', { level: 1 });
  fireEvent.click(tab('Sinh viên'));
  expect(currentUrl()).toBe('/gv/dot/r-vb1-hk1?tab=sinh-vien');
  const table = await screen.findByRole('table', {
    name: 'Sinh viên của đợt',
  });
  expect(
    within(table).getByText('Nhóm bạn hướng dẫn · DT-001'),
  ).toBeInTheDocument();
  // Hai chip "Đã có nhóm" và một ô nhóm của giảng viên khác (không lộ đề tài).
  expect(within(table).getAllByText('Đã có nhóm')).toHaveLength(3);
  expect(within(table).getByText('Chưa có nhóm')).toBeInTheDocument();
  expect(students.list).toHaveBeenCalledWith('r-vb1-hk1', {
    search: '',
    limit: 50,
    offset: 0,
  });
});

it('opens on the tab named in the URL and shows the lecturer notice composer', async () => {
  setUrl('/gv/dot/r-vb1-hk1?tab=thong-bao');
  await renderPage();
  expect(await screen.findByRole('tab', { name: 'Thông báo' })).toHaveAttribute(
    'aria-selected',
    'true',
  );
  expect(
    await screen.findByRole('heading', { name: 'Soạn thông báo cho nhóm' }),
  ).toBeInTheDocument();
});

it.each([
  { isSupervisor: false, isReviewer: true, isCommittee: false },
  { isSupervisor: false, isReviewer: false, isCommittee: true },
])(
  'shows students to a reviewer or committee member in the round',
  async (roles) => {
    setUrl('/gv/dot/r-vb1-hk1?tab=sinh-vien');
    const { students } = await renderPage('r-vb1-hk1', roles);
    expect(
      await screen.findByRole('table', { name: 'Sinh viên của đợt' }),
    ).toBeInTheDocument();
    expect(students.list).toHaveBeenCalled();
  },
);

it('shows not found for a round the lecturer does not join', async () => {
  await renderPage('khong-co');
  expect(await screen.findByText('Không tìm thấy đợt')).toBeInTheDocument();
});

it('keeps the newest search when an older response arrives late (QA-06)', async () => {
  setUrl('/gv/dot/r-vb1-hk1?tab=sinh-vien');
  const { students } = await renderPage();
  await screen.findByRole('table', { name: 'Sinh viên của đợt' });

  const pending = new Map<string, (name: string) => void>();
  vi.mocked(students.list).mockImplementation(
    (_roundId, query) =>
      new Promise((resolve) => {
        pending.set(query?.search ?? '', (name) =>
          resolve({
            maxGroupSize: 2,
            total: 1,
            items: [
              {
                id: name,
                code: name,
                name,
                unit: 'K',
                state: 'NoGroup',
                topicCode: null,
              },
            ],
          }),
        );
      }),
  );
  const box = screen.getByRole('searchbox', { name: 'Tìm sinh viên' });
  fireEvent.change(box, { target: { value: 'a' } });
  await waitFor(() => expect(pending.has('a')).toBe(true));
  fireEvent.change(box, { target: { value: 'ab' } });
  await waitFor(() => expect(pending.has('ab')).toBe(true));

  await act(async () => pending.get('ab')!('Kết quả B'));
  await act(async () => pending.get('a')!('Kết quả A'));

  expect(screen.getByText('Kết quả B')).toBeInTheDocument();
  expect(screen.queryByText('Kết quả A')).not.toBeInTheDocument();
});

it('drops old results when a search fails and retries it (QA-06)', async () => {
  setUrl('/gv/dot/r-vb1-hk1?tab=sinh-vien');
  const { students } = await renderPage();
  await screen.findByRole('table', { name: 'Sinh viên của đợt' });

  vi.mocked(students.list).mockRejectedValueOnce(new Error('Mất kết nối'));
  const box = screen.getByRole('searchbox', { name: 'Tìm sinh viên' });
  fireEvent.change(box, { target: { value: 'zz' } });
  const retry = await screen.findByRole('button', { name: 'Thử lại' });
  expect(
    screen.queryByRole('table', { name: 'Sinh viên của đợt' }),
  ).not.toBeInTheDocument();

  const calls = vi.mocked(students.list).mock.calls.length;
  fireEvent.click(retry);
  await waitFor(() =>
    expect(vi.mocked(students.list).mock.calls.length).toBe(calls + 1),
  );
  expect(vi.mocked(students.list).mock.lastCall?.[1]).toMatchObject({
    search: 'zz',
  });
});
