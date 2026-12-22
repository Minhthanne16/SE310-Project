import {
  cleanup,
  fireEvent,
  render,
  screen,
  within,
} from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import type { AuthService } from '@/features/auth/services/authService';
import type { StudentHomeData } from '@/features/student-home/studentHome';
import type { CurrentUser, UserRole } from '@/types/auth';
import type { Round } from '@/types/round';
import type { MyRegistration, MyReservation } from '@/types/topic';
import { PublicHome } from './PublicHome';

const apiRequest = vi.hoisted(() => vi.fn());
vi.mock('@/api/request', () => ({ apiRequest }));
vi.mock('@/features/navigation/components/NotificationBell', () => ({
  NotificationBell: () => <button type="button">Thông báo</button>,
}));

beforeEach(() => {
  apiRequest.mockResolvedValue([
    {
      id: 'a1',
      title: 'Hệ thống gợi ý khóa học',
      field: 'AI',
      period: 'HK1 2025',
    },
  ]);
});
afterEach(() => {
  cleanup();
  apiRequest.mockReset();
});

const user = (
  role: UserRole,
  extra: Partial<CurrentUser> = {},
): CurrentUser => ({
  id: 'u1',
  userCode: 'X001',
  fullName: 'Nguyễn Văn An',
  email: 'an@truong.edu.vn',
  role,
  mustChangePassword: false,
  ...extra,
});

const auth = (
  getCurrentUser: AuthService['getCurrentUser'],
  logout: AuthService['logout'] = vi.fn().mockResolvedValue(undefined),
): AuthService => ({
  login: vi.fn(),
  getCurrentUser,
  sendActivationCode: vi.fn(),
  changeInitialPassword: vi.fn(),
  changePassword: vi.fn(),
  logout,
});

const TODAY = '2026-12-01';

const round = {
  id: 'r1',
  name: 'Văn bằng 1 · HK1 2026',
  status: 'Đang diễn ra',
  milestones: [
    {
      key: 'topicRegistration',
      name: 'Công bố đề tài · SV đăng ký',
      startDate: '2026-11-20',
      endDate: '2026-12-05',
    },
  ],
} as unknown as Round;

const registration = (
  topic: { id: string; status: string } | null,
  open = true,
): MyRegistration =>
  ({
    round: { registrationEnd: '2026-12-05' },
    registrationOpen: open,
    group: null,
    topic: topic ? { code: 'DT-001', title: 'Đề tài', ...topic } : null,
    canCancel: false,
    history: [],
  }) as unknown as MyRegistration;

const home = (over: Partial<StudentHomeData> = {}): StudentHomeData => ({
  rounds: [round],
  current: round,
  registration: registration(null),
  topic: null,
  reservations: { ok: true, value: [] },
  notifications: {
    ok: true,
    value: {
      total: 1,
      items: [
        {
          id: 'n1',
          roundId: 'r1',
          title: 'Mở đăng ký đề tài',
          sender: 'Giáo vụ',
          source: 'Từ giáo vụ',
          mine: false,
          createdAt: '2026-11-25T03:00:00Z',
          body: 'Nội dung',
        },
      ],
    },
  },
  workspace: { ok: true, value: null },
  ...over,
});

const renderHome = (
  getCurrentUser: AuthService['getCurrentUser'],
  loadStudent: () => Promise<StudentHomeData> = () => Promise.resolve(home()),
) =>
  render(
    <PublicHome
      authService={auth(getCurrentUser)}
      loadStudent={loadStudent}
      today={TODAY}
    />,
  );

it('shows the public hero and the login button to a visitor', async () => {
  renderHome(vi.fn().mockResolvedValue(null));

  expect(
    await screen.findByText('Hệ thống gợi ý khóa học'),
  ).toBeInTheDocument();
  expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(
    /Mỗi khóa luận/,
  );
  expect(screen.getByRole('link', { name: /Đăng nhập/ })).toHaveAttribute(
    'href',
    '/login',
  );
  expect(screen.queryByText('Khóa luận của bạn')).not.toBeInTheDocument();
});

it('stays in visitor mode when the session check fails', async () => {
  renderHome(vi.fn().mockRejectedValue(new Error('offline')));

  expect(
    await screen.findByText('Hệ thống gợi ý khóa học'),
  ).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /Đăng nhập/ })).toBeInTheDocument();
  expect(screen.queryByText('Khóa luận của bạn')).not.toBeInTheDocument();
});

it.each([
  ['Lecturer', '/gv'],
  ['AcademicAffairs', '/giao-vu'],
] as const)(
  'gives a %s the way back to the dashboard and keeps the hero',
  async (role, href) => {
    const loadStudent = vi.fn();
    renderHome(vi.fn().mockResolvedValue(user(role)), loadStudent);

    expect(
      await screen.findByRole('link', { name: /Vào trang làm việc/ }),
    ).toHaveAttribute('href', href);
    expect(
      screen.queryByRole('link', { name: /Đăng nhập/ }),
    ).not.toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(
      /Mỗi khóa luận/,
    );
    expect(screen.queryByText('Khóa luận của bạn')).not.toBeInTheDocument();
    expect(loadStudent).not.toHaveBeenCalled();
  },
);

it('replaces the hero with the student block, round card and the archive below', async () => {
  renderHome(vi.fn().mockResolvedValue(user('Student')));

  expect(
    await screen.findByRole('heading', { level: 1, name: 'Khóa luận của bạn' }),
  ).toBeInTheDocument();
  expect(await screen.findByText('Văn bằng 1 · HK1 2026')).toBeInTheDocument();
  expect(
    screen.getByText(
      /Đang chạy: Công bố đề tài · SV đăng ký, 20\/11\/2026 – 05\/12\/2026/,
    ),
  ).toBeInTheDocument();
  expect(screen.getByText('Mở đăng ký đề tài')).toBeInTheDocument();
  expect(screen.getByText('25/11/2026')).toBeInTheDocument();
  expect(screen.getByText('Hệ thống gợi ý khóa học')).toBeInTheDocument();
  expect(screen.queryByText(/Mỗi khóa luận/)).not.toBeInTheDocument();
  expect(screen.getByRole('link', { name: 'Hồ sơ' })).toHaveAttribute(
    'href',
    '/ho-so',
  );
  expect(screen.getByRole('button', { name: 'Đăng xuất' })).toBeInTheDocument();
});

it('offers "Đăng ký đề tài" with the registration deadline as a todo', async () => {
  renderHome(vi.fn().mockResolvedValue(user('Student')));

  const primary = await screen.findByRole('link', { name: 'Đăng ký đề tài' });
  expect(primary).toHaveAttribute('href', '/sv/dot/r1?tab=de-tai');
  expect(primary).toHaveClass('app-button-primary');
  const todos = screen.getByRole('region', { name: 'Việc cần làm' });
  expect(
    within(todos).getByText('Đăng ký đề tài trước 05/12'),
  ).toBeInTheDocument();
  expect(within(todos).getByText('Hạn 05/12/2026')).toBeInTheDocument();
});

it('points a pending invitation first, with its deadline', async () => {
  const invite: MyReservation = {
    id: 'v1',
    topicId: 't9',
    topicCode: 'DT-009',
    topicTitle: 'Đề tài mời',
    supervisor: 'GV A',
    status: 'Pending',
    createdAt: '2026-11-20T00:00:00Z',
    deadline: '2026-12-04',
    canRespond: true,
  };
  renderHome(vi.fn().mockResolvedValue(user('Student')), () =>
    Promise.resolve(home({ reservations: { ok: true, value: [invite] } })),
  );

  expect(
    await screen.findByRole('link', { name: 'Xác nhận lời mời' }),
  ).toHaveAttribute('href', '/sv/dot/r1?tab=de-tai');
  expect(screen.getByText('Hạn xác nhận 04/12/2026')).toBeInTheDocument();
});

it('opens the topic workspace once the group has a topic and shows the empty todo text', async () => {
  const topic = { id: 't1', status: 'Đang thực hiện' };
  renderHome(vi.fn().mockResolvedValue(user('Student')), () =>
    Promise.resolve(
      home({
        registration: registration(topic, false),
        topic: { id: 't1', code: 'DT-001', title: 'Đề tài' } as never,
      }),
    ),
  );

  expect(
    await screen.findByRole('link', { name: 'Vào không gian đề tài' }),
  ).toHaveAttribute('href', '/de-tai/t1');
  expect(
    screen.getByText('Không có việc nào sắp đến hạn trong 7 ngày tới.'),
  ).toBeInTheDocument();
});

it('says so when the student belongs to no round', async () => {
  renderHome(vi.fn().mockResolvedValue(user('Student')), () =>
    Promise.resolve(home({ rounds: [], current: null, registration: null })),
  );

  expect(
    await screen.findByText(
      'Bạn chưa thuộc đợt khóa luận nào đã mở. Liên hệ Giáo vụ Khoa.',
    ),
  ).toBeInTheDocument();
  expect(screen.getByText('Hệ thống gợi ý khóa học')).toBeInTheDocument();
});

it('keeps the rest of the block when only the notices fail, and retries a failed load', async () => {
  const load = vi
    .fn()
    .mockRejectedValueOnce(new Error('Máy chủ bận.'))
    .mockResolvedValue(
      home({
        notifications: { ok: false, message: 'Không tải được thông báo.' },
      }),
    );
  renderHome(vi.fn().mockResolvedValue(user('Student')), load);

  expect(await screen.findByRole('alert')).toHaveTextContent('Máy chủ bận.');
  fireEvent.click(screen.getByRole('button', { name: 'Thử lại' }));

  expect(
    await screen.findByText('Không tải được thông báo.'),
  ).toBeInTheDocument();
  expect(
    screen.getByRole('link', { name: 'Đăng ký đề tài' }),
  ).toBeInTheDocument();
});

it('logs out and returns to visitor mode, or reports a failure with a toast', async () => {
  const logout = vi
    .fn()
    .mockRejectedValueOnce(new Error('offline'))
    .mockResolvedValue(undefined);
  render(
    <PublicHome
      authService={auth(vi.fn().mockResolvedValue(user('Student')), logout)}
      loadStudent={() => Promise.resolve(home())}
      today={TODAY}
    />,
  );

  fireEvent.click(await screen.findByRole('button', { name: 'Đăng xuất' }));
  expect(
    (
      await screen.findAllByText(
        'Không đăng xuất được. Kiểm tra kết nối rồi thử lại.',
      )
    ).length,
  ).toBeGreaterThan(0);
  expect(screen.getByText('Khóa luận của bạn')).toBeInTheDocument();

  fireEvent.click(screen.getByRole('button', { name: 'Đăng xuất' }));
  expect(
    await screen.findByRole('link', { name: /Đăng nhập/ }),
  ).toBeInTheDocument();
  expect(screen.queryByText('Khóa luận của bạn')).not.toBeInTheDocument();
});
