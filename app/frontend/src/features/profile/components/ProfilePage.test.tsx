import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { ApiError } from '@/api/request';
import { SessionProvider } from '@/features/auth/session/SessionProvider';
import type { AuthService } from '@/features/auth/services/authService';
import { createFakeProfileService } from '@/features/profile/services/fakeProfileService';
import type { ProfileService } from '@/features/profile/services/profileService';
import type { CurrentUser, UserRole } from '@/types/auth';
import { ProfilePage } from './ProfilePage';

afterEach(cleanup);

const userFor = (role: UserRole): CurrentUser => ({
  id: `id-${role}`,
  userCode: 'U001',
  fullName: 'Nguyễn Văn An',
  email: 'an.nv@truong.edu.vn',
  role,
  mustChangePassword: false,
});

const fakeAuth = (
  role: UserRole,
  changePassword: AuthService['changePassword'] = vi.fn(),
): AuthService => ({
  login: vi.fn(),
  getCurrentUser: vi.fn().mockResolvedValue(userFor(role)),
  sendActivationCode: vi.fn(),
  changeInitialPassword: vi.fn(),
  changePassword,
  logout: vi.fn(),
});

const renderPage = async (
  role: UserRole = 'Student',
  options: {
    service?: ProfileService;
    changePassword?: AuthService['changePassword'];
  } = {},
) => {
  const service = options.service ?? createFakeProfileService(role);
  render(
    <SessionProvider authService={fakeAuth(role, options.changePassword)}>
      <ProfilePage profileService={service} />
    </SessionProvider>,
  );
  await screen.findByRole('heading', { name: 'Thông tin cá nhân' });
  return service;
};

const type = (label: string, value: string) =>
  fireEvent.change(screen.getByLabelText(label), { target: { value } });

const file = (name: string, type: string, size = 1024) => {
  const f = new File(['x'], name, { type });
  Object.defineProperty(f, 'size', { value: size });
  return f;
};

it('shows the class for a student and no lecturer fields', async () => {
  await renderPage('Student');
  expect(screen.getByText('Lớp')).toBeInTheDocument();
  expect(screen.getByText('KTPM2022')).toBeInTheDocument();
  expect(screen.queryByText('Bộ môn')).not.toBeInTheDocument();
  expect(screen.getByText('12/03/2004')).toBeInTheDocument();
  expect(screen.getByText('Mã sinh viên')).toBeInTheDocument();
  expect(screen.getByText('Truy cập gần nhất')).toBeInTheDocument();
  expect(screen.getByText('HOẠT ĐỘNG ĐĂNG NHẬP')).toBeInTheDocument();
});

it('shows department and academic title for a lecturer', async () => {
  await renderPage('Lecturer');
  expect(screen.getByText('Bộ môn')).toBeInTheDocument();
  expect(screen.getByText('Học hàm, học vị')).toBeInTheDocument();
  expect(screen.queryByText('Lớp')).not.toBeInTheDocument();
});

it('shows no unit fields for academic affairs staff', async () => {
  await renderPage('AcademicAffairs');
  for (const label of ['Lớp', 'Bộ môn', 'Học hàm, học vị'])
    expect(screen.queryByText(label)).not.toBeInTheDocument();
  expect(screen.getByText('Mã người dùng')).toBeInTheDocument();
});

it('edits and saves the profile', async () => {
  const service = await renderPage();
  const update = vi.spyOn(service, 'updateProfile');
  fireEvent.click(screen.getByRole('button', { name: 'Sửa hồ sơ' }));
  expect(screen.getByLabelText('Họ tên')).toHaveFocus();

  type('Số điện thoại', '0912 345.678');
  type('Email liên hệ phụ', 'Binh@Gmail.com');
  fireEvent.click(screen.getByRole('button', { name: 'Lưu thay đổi' }));

  await waitFor(() =>
    expect(screen.getByText('0912345678')).toBeInTheDocument(),
  );
  expect(update).toHaveBeenCalledWith(
    expect.objectContaining({ phone: '0912 345.678' }),
  );
  expect(screen.getByText('0912345678')).toBeInTheDocument();
  expect(screen.getByText('binh@gmail.com')).toBeInTheDocument();
  expect(
    screen.queryByRole('button', { name: 'Lưu thay đổi' }),
  ).not.toBeInTheDocument();
  expect(await screen.findByRole('status')).toHaveTextContent(
    'Đã lưu thông tin cá nhân.',
  );
});

it('lets every role edit their own full name (PDR-036)', async () => {
  for (const role of ['Student', 'Lecturer', 'AcademicAffairs'] as const) {
    await renderPage(role);
    fireEvent.click(screen.getByRole('button', { name: 'Sửa hồ sơ' }));
    type('Họ tên', '  Trần Thị Mới  ');
    fireEvent.click(screen.getByRole('button', { name: 'Lưu thay đổi' }));
    expect(
      await screen.findByRole('heading', { name: 'Trần Thị Mới' }),
    ).toBeInTheDocument();
    cleanup();
  }
});

it('requires a full name', async () => {
  await renderPage();
  fireEvent.click(screen.getByRole('button', { name: 'Sửa hồ sơ' }));
  type('Họ tên', '   ');
  fireEvent.click(screen.getByRole('button', { name: 'Lưu thay đổi' }));
  expect(screen.getByText('Nhập họ tên.')).toBeInTheDocument();
  expect(screen.getByLabelText('Họ tên')).toHaveAttribute(
    'aria-invalid',
    'true',
  );
});

it('keeps code, login email and unit read-only while editing', async () => {
  await renderPage('Student');
  fireEvent.click(screen.getByRole('button', { name: 'Sửa hồ sơ' }));
  expect(screen.queryByLabelText('Mã sinh viên')).not.toBeInTheDocument();
  expect(screen.queryByLabelText('Email đăng nhập')).not.toBeInTheDocument();
  expect(screen.queryByLabelText('Lớp')).not.toBeInTheDocument();
});

it('cancels editing without saving', async () => {
  await renderPage();
  fireEvent.click(screen.getByRole('button', { name: 'Sửa hồ sơ' }));
  type('Số điện thoại', '0999999999');
  fireEvent.click(screen.getByRole('button', { name: 'Hủy' }));
  expect(screen.queryByLabelText('Số điện thoại')).not.toBeInTheDocument();
  expect(screen.queryByText('0999999999')).not.toBeInTheDocument();
});

it('reports a bad phone and bad secondary email', async () => {
  await renderPage();
  fireEvent.click(screen.getByRole('button', { name: 'Sửa hồ sơ' }));
  type('Số điện thoại', '12345');
  type('Email liên hệ phụ', 'an.nv@truong.edu.vn');
  fireEvent.click(screen.getByRole('button', { name: 'Lưu thay đổi' }));

  expect(screen.getAllByRole('alert')[0]).toHaveTextContent(
    'Chưa lưu được. Sửa các mục báo đỏ bên dưới rồi bấm Lưu thay đổi.',
  );
  expect(
    screen.getByText(
      'Số điện thoại không đúng định dạng. Nhập 10 chữ số, bắt đầu bằng 0, ví dụ 0912345678.',
    ),
  ).toBeInTheDocument();
  expect(
    screen.getByText('Email phụ phải khác email tài khoản.'),
  ).toBeInTheDocument();
  expect(screen.getByLabelText('Số điện thoại')).toHaveAttribute(
    'aria-invalid',
    'true',
  );

  type('Email liên hệ phụ', 'khong-hop-le');
  fireEvent.click(screen.getByRole('button', { name: 'Lưu thay đổi' }));
  expect(
    screen.getByText('Email phụ không đúng định dạng. Ví dụ: ten@gmail.com.'),
  ).toBeInTheDocument();
});

it('rejects an avatar with the wrong format or that is too large', async () => {
  await renderPage();
  fireEvent.click(screen.getByRole('button', { name: 'Sửa hồ sơ' }));
  const input = screen.getByLabelText('Ảnh đại diện');

  fireEvent.change(input, {
    target: { files: [file('a.gif', 'image/gif')] },
  });
  expect(
    screen.getByText(
      'Ảnh "a.gif" không đúng định dạng. Chỉ nhận JPG, PNG hoặc WebP.',
    ),
  ).toBeVisible();
  expect(input).toHaveAttribute('aria-invalid', 'true');

  fireEvent.change(input, {
    target: { files: [file('b.png', 'image/png', 3 * 1024 * 1024)] },
  });
  expect(
    screen.getByText(
      'Ảnh "b.png" nặng 3.0 MB, vượt quá 2 MB. Chọn ảnh nhỏ hơn hoặc giảm kích thước ảnh rồi thử lại.',
    ),
  ).toBeVisible();

  fireEvent.change(input, {
    target: { files: [file('c.webp', 'image/webp')] },
  });
  expect(screen.queryByText(/vượt quá 2 MB/)).not.toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Gỡ ảnh' })).toBeInTheDocument();
});

it('opens the change-password dialog and shows the server message', async () => {
  const changePassword = vi
    .fn()
    .mockRejectedValue(new ApiError('Mật khẩu hiện tại không đúng.', 400));
  await renderPage('Lecturer', { changePassword });
  fireEvent.click(screen.getByRole('button', { name: 'Đổi mật khẩu' }));
  const dialog = screen.getByRole('dialog', { name: 'Đổi mật khẩu' });

  fireEvent.change(within(dialog).getByLabelText('Mật khẩu hiện tại'), {
    target: { value: 'sai-mat-khau1' },
  });
  fireEvent.change(within(dialog).getByLabelText('Mật khẩu mới'), {
    target: { value: 'matkhau-moi1' },
  });
  fireEvent.change(within(dialog).getByLabelText('Nhập lại mật khẩu mới'), {
    target: { value: 'matkhau-moi1' },
  });
  fireEvent.click(within(dialog).getByRole('button', { name: 'Đổi mật khẩu' }));
  expect(await within(dialog).findByRole('alert')).toHaveTextContent(
    'Mật khẩu hiện tại không đúng.',
  );

  fireEvent.click(within(dialog).getByRole('button', { name: 'Hủy' }));
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
});

it('confirms a password change on the page', async () => {
  const changePassword = vi.fn().mockResolvedValue(undefined);
  await renderPage('Lecturer', { changePassword });
  fireEvent.click(screen.getByRole('button', { name: 'Đổi mật khẩu' }));
  const dialog = screen.getByRole('dialog', { name: 'Đổi mật khẩu' });
  fireEvent.change(within(dialog).getByLabelText('Mật khẩu hiện tại'), {
    target: { value: 'cu-matkhau1' },
  });
  fireEvent.change(within(dialog).getByLabelText('Mật khẩu mới'), {
    target: { value: 'matkhau-moi1' },
  });
  fireEvent.change(within(dialog).getByLabelText('Nhập lại mật khẩu mới'), {
    target: { value: 'matkhau-moi1' },
  });
  fireEvent.click(within(dialog).getByRole('button', { name: 'Đổi mật khẩu' }));
  await waitFor(() =>
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument(),
  );
  // Toast được vẽ ở nhịp render sau khi hộp thoại đóng: chờ thay vì đọc ngay (tránh lỗi chập chờn trên CI).
  expect(await screen.findByRole('status')).toHaveTextContent(
    'Đã đổi mật khẩu. Lần đăng nhập sau dùng mật khẩu mới.',
  );
});

it('asks a student to request the emailed code before changing the password', async () => {
  await renderPage('Student');
  fireEvent.click(screen.getByRole('button', { name: 'Đổi mật khẩu' }));
  const dialog = screen.getByRole('dialog', { name: 'Đổi mật khẩu' });

  expect(
    within(dialog).getByRole('button', { name: 'Gửi mã xác thực' }),
  ).toBeInTheDocument();
  expect(
    within(dialog).queryByLabelText('Mật khẩu hiện tại'),
  ).not.toBeInTheDocument();
});
