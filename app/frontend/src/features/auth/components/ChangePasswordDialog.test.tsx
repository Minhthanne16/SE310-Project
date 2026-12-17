import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { ApiError } from '@/api/request';
import type { AuthService } from '@/features/auth/services/authService';
import { ChangePasswordDialog } from './ChangePasswordDialog';

afterEach(cleanup);

const fakeAuth = (): AuthService => ({
  login: vi.fn(),
  getCurrentUser: vi.fn(),
  sendActivationCode: vi.fn(),
  changeInitialPassword: vi.fn(),
  changePassword: vi.fn().mockResolvedValue(undefined),
  logout: vi.fn(),
});

const renderDialog = (auth = fakeAuth(), student = false) => {
  const onChanged = vi.fn();
  const onClose = vi.fn();
  render(
    <ChangePasswordDialog
      authService={auth}
      onChanged={onChanged}
      onClose={onClose}
      requiresCode={student}
      email="an.nv@truong.edu.vn"
    />,
  );
  return { auth, onChanged, onClose };
};

const fill = (current: string, next: string, confirm: string) => {
  fireEvent.change(screen.getByLabelText('Mật khẩu hiện tại'), {
    target: { value: current },
  });
  fireEvent.change(screen.getByLabelText('Mật khẩu mới'), {
    target: { value: next },
  });
  fireEvent.change(screen.getByLabelText('Nhập lại mật khẩu mới'), {
    target: { value: confirm },
  });
};

const submit = () =>
  fireEvent.click(screen.getByRole('button', { name: 'Đổi mật khẩu' }));

it('is an accessible modal dialog focused on the first field', () => {
  renderDialog();
  expect(screen.getByRole('dialog', { name: 'Đổi mật khẩu' })).toHaveAttribute(
    'aria-modal',
    'true',
  );
  expect(screen.getByLabelText('Mật khẩu hiện tại')).toHaveFocus();
});

it('requires the current password', () => {
  const { auth } = renderDialog();
  fill('', 'matkhau123', 'matkhau123');
  submit();
  expect(screen.getByText('Nhập mật khẩu hiện tại.')).toBeInTheDocument();
  expect(auth.changePassword).not.toHaveBeenCalled();
});

it('does not submit a password that breaks the rules', () => {
  const { auth } = renderDialog();
  fill('demo1234', 'abcdefgh', 'abcdefgh');
  submit();
  expect(screen.getByLabelText('Mật khẩu mới')).toHaveAttribute(
    'aria-invalid',
    'true',
  );
  expect(auth.changePassword).not.toHaveBeenCalled();
});

it('reports a confirmation mismatch under the field', () => {
  const { auth } = renderDialog();
  fill('demo1234', 'matkhau123', 'matkhau124');
  submit();
  expect(screen.getByText('Mật khẩu nhập lại không khớp.')).toBeInTheDocument();
  expect(screen.getByLabelText('Nhập lại mật khẩu mới')).toHaveAttribute(
    'aria-invalid',
    'true',
  );
  expect(auth.changePassword).not.toHaveBeenCalled();
});

it('rejects a new password equal to the current one', () => {
  const { auth } = renderDialog();
  fill('matkhau123', 'matkhau123', 'matkhau123');
  submit();
  expect(auth.changePassword).not.toHaveBeenCalled();
});

it('shows the error when the current password is wrong', async () => {
  const auth = fakeAuth();
  auth.changePassword = vi
    .fn()
    .mockRejectedValue(new ApiError('Mật khẩu hiện tại không đúng', 400));
  const { onChanged } = renderDialog(auth);
  fill('sai12345', 'matkhau123', 'matkhau123');
  submit();

  expect(await screen.findByRole('alert')).toHaveTextContent(
    'Mật khẩu hiện tại không đúng',
  );
  expect(onChanged).not.toHaveBeenCalled();
});

it('changes the password through the regular endpoint only', async () => {
  const { auth, onChanged } = renderDialog();
  fill('demo1234', 'matkhau123', 'matkhau123');
  submit();

  await vi.waitFor(() => expect(onChanged).toHaveBeenCalled());
  expect(auth.changePassword).toHaveBeenCalledWith(
    'demo1234',
    'matkhau123',
    undefined,
  );
  expect(auth.changeInitialPassword).not.toHaveBeenCalled();
});

it('closes on Escape', () => {
  const { onClose } = renderDialog();
  fireEvent.keyDown(document, { key: 'Escape' });
  expect(onClose).toHaveBeenCalled();
});

it('keeps Tab inside the dialog', () => {
  renderDialog();
  const last = screen.getByRole('button', { name: 'Đổi mật khẩu' });
  last.focus();
  fireEvent.keyDown(document, { key: 'Tab' });
  expect(screen.getByLabelText('Mật khẩu hiện tại')).toHaveFocus();
});

it('returns focus to the opener when it closes', () => {
  const opener = document.createElement('button');
  document.body.appendChild(opener);
  opener.focus();
  renderDialog();
  cleanup();
  expect(opener).toHaveFocus();
  opener.remove();
});

const studentAuth = () => {
  const auth = fakeAuth();
  auth.sendActivationCode = vi.fn().mockResolvedValue({
    expiresAt: '2099-01-01T00:10:00Z',
    resendAvailableAt: '2000-01-01T00:00:00Z',
  });
  return auth;
};

it('asks a student for the emailed code first, then changes the password with it', async () => {
  const auth = studentAuth();
  const { onChanged } = renderDialog(auth, true);

  // Bước 1: chưa có ô mật khẩu, chỉ có nút gửi mã.
  expect(screen.queryByLabelText('Mật khẩu hiện tại')).not.toBeInTheDocument();
  expect(screen.getByText(/an\.nv@truong\.edu\.vn/)).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Gửi mã xác thực' }));
  await screen.findByLabelText('Mã xác thực');
  expect(auth.sendActivationCode).toHaveBeenCalledTimes(1);

  fill('22520001', 'matkhau123', 'matkhau123');
  submit();
  expect(screen.getByText('Nhập mã gồm đúng 6 chữ số.')).toBeInTheDocument();
  expect(auth.changePassword).not.toHaveBeenCalled();

  fireEvent.change(screen.getByLabelText('Mã xác thực'), {
    target: { value: '12a456' },
  });
  expect(screen.getByLabelText('Mã xác thực')).toHaveValue('12456');
  fireEvent.change(screen.getByLabelText('Mã xác thực'), {
    target: { value: '123456' },
  });
  submit();

  await vi.waitFor(() => expect(onChanged).toHaveBeenCalled());
  expect(auth.changePassword).toHaveBeenCalledWith(
    '22520001',
    'matkhau123',
    '123456',
  );
});

it('shows the server message when the code cannot be sent (for example no email)', async () => {
  const auth = studentAuth();
  auth.sendActivationCode = vi
    .fn()
    .mockRejectedValue(new ApiError('Tài khoản chưa có Gmail', 400));
  renderDialog(auth, true);

  fireEvent.click(screen.getByRole('button', { name: 'Gửi mã xác thực' }));

  expect(await screen.findByRole('alert')).toHaveTextContent(
    'Tài khoản chưa có Gmail',
  );
  expect(screen.queryByLabelText('Mật khẩu hiện tại')).not.toBeInTheDocument();
});

it('shows a wrong or expired code error and keeps the dialog open', async () => {
  const auth = studentAuth();
  auth.changePassword = vi
    .fn()
    .mockRejectedValue(new ApiError('Mã xác thực không đúng', 400));
  const { onChanged } = renderDialog(auth, true);
  fireEvent.click(screen.getByRole('button', { name: 'Gửi mã xác thực' }));
  await screen.findByLabelText('Mã xác thực');
  fill('22520001', 'matkhau123', 'matkhau123');
  fireEvent.change(screen.getByLabelText('Mã xác thực'), {
    target: { value: '000000' },
  });
  submit();

  expect(await screen.findByRole('alert')).toHaveTextContent(
    'Mã xác thực không đúng',
  );
  expect(onChanged).not.toHaveBeenCalled();
});

it('blocks resending until the cooldown from the service ends', async () => {
  const auth = studentAuth();
  auth.sendActivationCode = vi.fn().mockResolvedValue({
    expiresAt: '2099-01-01T00:10:00Z',
    resendAvailableAt: new Date(Date.now() + 60_000).toISOString(),
  });
  renderDialog(auth, true);
  fireEvent.click(screen.getByRole('button', { name: 'Gửi mã xác thực' }));

  const resend = await screen.findByRole('button', { name: /Gửi lại mã/ });
  await vi.waitFor(() => expect(resend).toBeDisabled());
  fireEvent.click(resend);
  expect(auth.sendActivationCode).toHaveBeenCalledTimes(1);
});
