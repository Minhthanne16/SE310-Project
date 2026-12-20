import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import type { AuthService } from '@/features/auth/services/authService';
import type { StudentContextDeps } from '@/features/student-home/studentContextData';
import type { Round } from '@/types/round';
import type { CurrentUser } from '@/types/auth';
import type { MyRegistration } from '@/types/topic';
import { AppShell } from './AppShell';

const replace = vi.fn();
let pathname = '/sv/dot/r1';
vi.mock('next/navigation', () => ({
  useRouter: () => ({ replace, push: vi.fn() }),
  usePathname: () => pathname,
}));

afterEach(() => {
  cleanup();
  replace.mockReset();
  pathname = '/sv/dot/r1';
});

const student: CurrentUser = {
  id: '1',
  userCode: '22520001',
  fullName: 'Nguyễn Văn An',
  email: 'an.nv@truong.edu.vn',
  role: 'Student',
  mustChangePassword: false,
};

const fakeAuth = (
  getCurrentUser: AuthService['getCurrentUser'],
): AuthService => ({
  login: vi.fn(),
  getCurrentUser,
  sendActivationCode: vi.fn(),
  changeInitialPassword: vi.fn(),
  changePassword: vi.fn(),
  logout: vi.fn().mockResolvedValue(undefined),
});

const runningRound = {
  id: 'r1',
  name: 'Đợt 1',
  status: 'Đang diễn ra',
  milestones: [],
} as unknown as Round;

const registration = (
  topic: { id: string; status: string } | null,
): MyRegistration =>
  ({
    registrationOpen: true,
    group: null,
    topic,
    canCancel: false,
    history: [],
  }) as unknown as MyRegistration;

// Một đối tượng ổn định cho mỗi test: ngữ cảnh Sinh viên tải lại khi deps đổi.
const studentDeps = (topic: { id: string; status: string } | null = null) =>
  ({
    listRounds: vi.fn().mockResolvedValue([runningRound]),
    myRegistration: vi.fn().mockResolvedValue(registration(topic)),
  }) satisfies StudentContextDeps;

const renderShell = (
  auth: AuthService,
  area?: CurrentUser['role'],
  deps: StudentContextDeps = studentDeps(),
) =>
  render(
    <AppShell authService={auth} area={area} studentDeps={deps}>
      <p>Nội dung trang</p>
    </AppShell>,
  );

it('shows no menu while the session is loading', () => {
  renderShell(
    fakeAuth(() => new Promise(() => {})),
    'Student',
  );
  expect(screen.getByRole('status')).toHaveTextContent(
    'Đang kiểm tra phiên đăng nhập',
  );
  expect(screen.queryByRole('navigation')).not.toBeInTheDocument();
  expect(screen.queryByText('Nội dung trang')).not.toBeInTheDocument();
});

it('sends visitors without a session to the login page', async () => {
  renderShell(fakeAuth(vi.fn().mockResolvedValue(null)), 'Student');
  await vi.waitFor(() => expect(replace).toHaveBeenCalledWith('/login'));
  expect(screen.queryByRole('navigation')).not.toBeInTheDocument();
});

it('sends accounts that still must change their password to login', async () => {
  renderShell(
    fakeAuth(
      vi.fn().mockResolvedValue({ ...student, mustChangePassword: true }),
    ),
    'Student',
  );
  await vi.waitFor(() => expect(replace).toHaveBeenCalledWith('/login'));
  expect(screen.queryByRole('navigation')).not.toBeInTheDocument();
});

it('moves a user out of another role area without showing its menu', async () => {
  pathname = '/giao-vu/nguoi-dung';
  renderShell(fakeAuth(vi.fn().mockResolvedValue(student)), 'AcademicAffairs');
  await vi.waitFor(() => expect(replace).toHaveBeenCalledWith('/'));
  expect(
    screen.queryByRole('link', { name: 'Người dùng' }),
  ).not.toBeInTheDocument();
});

it('builds the student menu from the current round and topic', async () => {
  pathname = '/sv/dot/r1';
  renderShell(
    fakeAuth(vi.fn().mockResolvedValue(student)),
    'Student',
    studentDeps({ id: 't1', status: 'Đang thực hiện' }),
  );

  const round = await screen.findByRole('link', { name: 'Đợt khóa luận' });
  expect(round).toHaveAttribute('href', '/sv/dot/r1');
  expect(round).toHaveAttribute('aria-current', 'page');
  expect(
    await screen.findByRole('link', { name: 'Không gian đề tài' }),
  ).toHaveAttribute('href', '/de-tai/t1');
  expect(
    screen.queryByRole('link', { name: 'Đăng ký đề tài' }),
  ).not.toBeInTheDocument();
  expect(screen.getByText('Nội dung trang')).toBeInTheDocument();
  expect(
    screen.queryByRole('link', { name: 'Đề xuất từ SV' }),
  ).not.toBeInTheDocument();
  expect(replace).not.toHaveBeenCalled();
});

it('hides the topic workspace link while the group only has a waiting proposal', async () => {
  renderShell(
    fakeAuth(vi.fn().mockResolvedValue(student)),
    'Student',
    studentDeps({ id: 't2', status: 'Chờ GV duyệt' }),
  );

  await screen.findByRole('link', { name: 'Đợt khóa luận' });
  expect(
    screen.queryByRole('link', { name: 'Không gian đề tài' }),
  ).not.toBeInTheDocument();
});

it('renders the menu of the role returned by the auth service', async () => {
  pathname = '/gv';
  renderShell(
    fakeAuth(vi.fn().mockResolvedValue({ ...student, role: 'Lecturer' })),
    'Lecturer',
  );

  expect(
    await screen.findByRole('link', { name: 'Đề xuất từ SV' }),
  ).toBeInTheDocument();
  expect(
    screen.queryByRole('link', { name: 'Đợt khóa luận' }),
  ).not.toBeInTheDocument();
  expect(replace).not.toHaveBeenCalled();
});

it('traps focus in the mobile menu and restores it after Escape', async () => {
  renderShell(fakeAuth(vi.fn().mockResolvedValue(student)), 'Student');
  const toggle = await screen.findByRole('button', { name: 'Mở menu' });
  fireEvent.click(toggle);

  const dialog = screen.getByRole('dialog', { name: 'Menu điều hướng' });
  const focusables = dialog.querySelectorAll('a[href], button:not([disabled])');
  expect(dialog).toHaveAttribute('aria-modal', 'true');
  expect(focusables[0]).toHaveFocus();
  expect(document.body.style.overflow).toBe('hidden');

  (focusables[focusables.length - 1] as HTMLElement).focus();
  fireEvent.keyDown(document, { key: 'Tab' });
  expect(focusables[0]).toHaveFocus();
  fireEvent.keyDown(document, { key: 'Tab', shiftKey: true });
  expect(focusables[focusables.length - 1]).toHaveFocus();

  fireEvent.keyDown(document, { key: 'Escape' });
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  expect(toggle).toHaveFocus();
  expect(document.body.style.overflow).toBe('');
});

it('offers a retry when the session check fails', async () => {
  const getCurrentUser = vi
    .fn()
    .mockRejectedValueOnce(new Error('Máy chủ lỗi'))
    .mockResolvedValue(student);
  renderShell(fakeAuth(getCurrentUser), 'Student');

  expect(await screen.findByRole('alert')).toHaveTextContent('Máy chủ lỗi');
  fireEvent.click(screen.getByRole('button', { name: 'Thử lại' }));
  expect(
    await screen.findByRole('link', { name: 'Đợt khóa luận' }),
  ).toBeInTheDocument();
});

it('logs out through the service and leaves the signed-in area', async () => {
  const auth = fakeAuth(vi.fn().mockResolvedValue(student));
  renderShell(auth, 'Student');

  fireEvent.click(
    await screen.findByRole('button', { name: /Tài khoản: Nguyễn Văn An/ }),
  );
  fireEvent.click(screen.getByRole('menuitem', { name: 'Đăng xuất' }));

  await vi.waitFor(() => expect(replace).toHaveBeenCalledWith('/login'));
  expect(auth.logout).toHaveBeenCalled();
  expect(screen.queryByRole('navigation')).not.toBeInTheDocument();
});

it('keeps the session when logout fails', async () => {
  const auth = fakeAuth(vi.fn().mockResolvedValue(student));
  auth.logout = vi.fn().mockRejectedValue(new Error('offline'));
  renderShell(auth, 'Student');

  fireEvent.click(
    await screen.findByRole('button', { name: /Tài khoản: Nguyễn Văn An/ }),
  );
  fireEvent.click(screen.getByRole('menuitem', { name: 'Đăng xuất' }));

  await vi.waitFor(() => expect(auth.logout).toHaveBeenCalled());
  expect(screen.getByRole('navigation')).toBeInTheDocument();
  expect(replace).not.toHaveBeenCalled();
});
