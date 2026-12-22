'use client';

import React, { useEffect, useRef, useState } from 'react';
import { AlertCircle, Check, Circle } from 'lucide-react';
import { getNewPasswordRules } from '@/features/auth/passwordRules';
import type { AuthService } from '@/features/auth/services/authService';
import { useDialogFocus } from '@/lib/useDialogFocus';

interface ChangePasswordDialogProps {
  authService: AuthService;
  onClose: () => void;
  onChanged: () => void;
  // Sinh viên xác nhận lần đổi bằng OTP gửi tới email tài khoản (PDR-083).
  requiresCode?: boolean;
  email?: string;
}

interface FieldErrors {
  current?: string;
  confirm?: string;
  code?: string;
}

const formatTime = (iso: string) =>
  new Date(iso).toLocaleTimeString('vi-VN', {
    hour: '2-digit',
    minute: '2-digit',
  });

// Popup đổi mật khẩu thông thường trong Hồ sơ cá nhân. Gọi changePassword,
// không dùng luồng change-initial-password của lần đăng nhập đầu.
export const ChangePasswordDialog: React.FC<ChangePasswordDialogProps> = ({
  authService,
  onClose,
  onChanged,
  requiresCode = false,
  email,
}) => {
  // Bước 1 (chỉ sinh viên): gửi mã tới email. Bước 2: nhập mã cùng mật khẩu.
  const [codeSent, setCodeSent] = useState(!requiresCode);
  const [code, setCode] = useState('');
  const [codeNotice, setCodeNotice] = useState<string | null>(null);
  const [resendAt, setResendAt] = useState<number | null>(null);
  const [now, setNow] = useState(() => Date.now());
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [confirm, setConfirm] = useState('');
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});
  const [error, setError] = useState<string | null>(null);
  const [submitted, setSubmitted] = useState(false);
  const [saving, setSaving] = useState(false);
  const savingRef = useRef(false);
  const firstFieldRef = useRef<HTMLInputElement>(null);

  const dialogRef = useDialogFocus<HTMLDivElement>({
    initialFocusRef: firstFieldRef,
  });

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape' && !savingRef.current) onClose();
    };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [onClose]);

  const resendSeconds =
    resendAt === null ? 0 : Math.max(0, Math.ceil((resendAt - now) / 1000));

  useEffect(() => {
    if (resendSeconds <= 0) return;
    const timer = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(timer);
  }, [resendSeconds]);

  const sendCode = async () => {
    if (savingRef.current) return;
    savingRef.current = true;
    setSaving(true);
    setError(null);
    try {
      const sent = await authService.sendActivationCode();
      setResendAt(new Date(sent.resendAvailableAt).getTime());
      setNow(Date.now());
      setCodeNotice(
        `Đã gửi mã 6 chữ số tới ${email ?? 'email của bạn'}. Mã có hiệu lực đến ${formatTime(sent.expiresAt)}.`,
      );
      setCodeSent(true);
    } catch (err: unknown) {
      setError(
        err instanceof Error && err.message
          ? err.message
          : 'Không gửi được mã. Thử lại sau.',
      );
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  };

  const rules = getNewPasswordRules(
    next,
    confirm,
    current,
    'Khác mật khẩu hiện tại',
  );

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (savingRef.current) return;
    setSubmitted(true);
    const errors: FieldErrors = {};
    if (!current) errors.current = 'Nhập mật khẩu hiện tại.';
    if (confirm !== next) errors.confirm = 'Mật khẩu nhập lại không khớp.';
    if (requiresCode && !/^[0-9]{6}$/.test(code))
      errors.code = 'Nhập mã gồm đúng 6 chữ số.';
    setFieldErrors(errors);
    if (errors.current || errors.code || !rules.every((r) => r.passed)) return;

    savingRef.current = true;
    setSaving(true);
    setError(null);
    try {
      await authService.changePassword(
        current,
        next,
        requiresCode ? code : undefined,
      );
      onChanged();
    } catch (err: unknown) {
      setError(
        err instanceof Error && err.message
          ? err.message
          : 'Đổi mật khẩu thất bại. Thử lại sau.',
      );
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  };

  return (
    <div className="dialog-backdrop">
      <div
        ref={dialogRef}
        role="dialog"
        aria-modal="true"
        aria-labelledby="change-password-title"
        className="dialog"
      >
        <form className="login-form" onSubmit={handleSubmit} noValidate>
          <div className="login-heading">
            <h2 id="change-password-title">Đổi mật khẩu</h2>
            <p>
              {requiresCode && !codeSent
                ? `Để xác nhận, hệ thống gửi mã 6 chữ số tới ${email ?? 'email của bạn'}.`
                : 'Sau khi đổi, dùng mật khẩu mới cho lần đăng nhập sau.'}
            </p>
          </div>

          {error && (
            <div
              id="change-password-error"
              role="alert"
              className="login-error"
            >
              <AlertCircle size={20} />
              <span>{error}</span>
            </div>
          )}

          {codeSent && requiresCode && (
            <div className="login-field">
              <div className="login-field-row">
                <label htmlFor="change-password-code">Mã xác thực</label>
                <button
                  type="button"
                  className="login-link-button"
                  onClick={sendCode}
                  disabled={resendSeconds > 0 || saving}
                >
                  {resendSeconds > 0
                    ? `Gửi lại mã (${resendSeconds}s)`
                    : 'Gửi lại mã'}
                </button>
              </div>
              <input
                id="change-password-code"
                inputMode="numeric"
                autoComplete="one-time-code"
                maxLength={6}
                placeholder="6 chữ số"
                value={code}
                aria-invalid={!!fieldErrors.code}
                aria-describedby={
                  fieldErrors.code
                    ? 'change-password-code-error'
                    : 'change-password-code-notice'
                }
                onChange={(e) => {
                  setCode(e.target.value.replace(/[^0-9]/g, ''));
                  setError(null);
                  setFieldErrors((f) => ({ ...f, code: undefined }));
                }}
              />
              {fieldErrors.code && (
                <p
                  id="change-password-code-error"
                  className="login-field-error"
                >
                  {fieldErrors.code}
                </p>
              )}
              {codeNotice && (
                <p
                  id="change-password-code-notice"
                  role="status"
                  className="login-hint"
                >
                  {codeNotice}
                </p>
              )}
            </div>
          )}

          {codeSent && (
            <>
              <div className="login-field">
                <label htmlFor="current-password">Mật khẩu hiện tại</label>
                <input
                  ref={firstFieldRef}
                  id="current-password"
                  type="password"
                  autoComplete="current-password"
                  value={current}
                  aria-invalid={!!fieldErrors.current || !!error}
                  aria-describedby={
                    fieldErrors.current ? 'current-password-error' : undefined
                  }
                  onChange={(e) => {
                    setCurrent(e.target.value);
                    setError(null);
                    setFieldErrors((f) => ({ ...f, current: undefined }));
                  }}
                />
                {fieldErrors.current && (
                  <p id="current-password-error" className="login-field-error">
                    {fieldErrors.current}
                  </p>
                )}
              </div>

              <div className="login-field">
                <label htmlFor="next-password">Mật khẩu mới</label>
                <input
                  id="next-password"
                  type="password"
                  autoComplete="new-password"
                  value={next}
                  aria-invalid={
                    submitted && !rules.slice(0, 3).every((r) => r.passed)
                      ? true
                      : undefined
                  }
                  aria-describedby="change-password-rules"
                  onChange={(e) => {
                    setNext(e.target.value);
                    setError(null);
                  }}
                />
              </div>

              <div className="login-field">
                <label htmlFor="confirm-next-password">
                  Nhập lại mật khẩu mới
                </label>
                <input
                  id="confirm-next-password"
                  type="password"
                  autoComplete="new-password"
                  value={confirm}
                  aria-invalid={!!fieldErrors.confirm}
                  aria-describedby={
                    fieldErrors.confirm
                      ? 'confirm-next-password-error'
                      : 'change-password-rules'
                  }
                  onChange={(e) => {
                    setConfirm(e.target.value);
                    setFieldErrors((f) => ({ ...f, confirm: undefined }));
                  }}
                />
                {fieldErrors.confirm && (
                  <p
                    id="confirm-next-password-error"
                    className="login-field-error"
                  >
                    {fieldErrors.confirm}
                  </p>
                )}
              </div>

              <ul
                id="change-password-rules"
                className="login-rules"
                aria-label="Quy tắc mật khẩu"
              >
                {rules.map((r) => (
                  <li key={r.label} className={r.passed ? 'passed' : undefined}>
                    {r.passed ? <Check size={16} /> : <Circle size={16} />}
                    {r.label}
                  </li>
                ))}
              </ul>
            </>
          )}

          <div className="dialog-actions">
            <button
              type="button"
              className="app-button"
              onClick={onClose}
              disabled={saving}
            >
              Hủy
            </button>
            {codeSent ? (
              <button
                type="submit"
                className="app-button app-button-primary"
                disabled={saving}
                aria-busy={saving}
              >
                {saving ? 'Đang lưu...' : 'Đổi mật khẩu'}
              </button>
            ) : (
              <button
                type="button"
                className="app-button app-button-primary"
                onClick={sendCode}
                disabled={saving}
                aria-busy={saving}
              >
                {saving ? 'Đang gửi...' : 'Gửi mã xác thực'}
              </button>
            )}
          </div>
        </form>
      </div>
    </div>
  );
};
