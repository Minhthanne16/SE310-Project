'use client';

import React, { useRef } from 'react';
import toast from 'react-hot-toast';
import { useDialogFocus } from '@/lib/useDialogFocus';

interface IssuedPasswordDialogProps {
  fullName: string;
  userCode: string;
  password: string;
  onClose: () => void;
}

// Mật khẩu ngẫu nhiên chỉ hiện một lần cho Giáo vụ để báo lại người dùng (PDR-088).
export const IssuedPasswordDialog: React.FC<IssuedPasswordDialogProps> = ({
  fullName,
  userCode,
  password,
  onClose,
}) => {
  const closeRef = useRef<HTMLButtonElement>(null);
  const dialogRef = useDialogFocus<HTMLDivElement>({
    initialFocusRef: closeRef,
  });

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(password);
      toast.success('Đã sao chép mật khẩu.');
    } catch {
      toast.error('Không sao chép được. Hãy chép tay mật khẩu.');
    }
  };

  return (
    <div className="usr-overlay usr-overlay-center usr-overlay-top">
      <div
        ref={dialogRef}
        role="dialog"
        aria-modal="true"
        aria-labelledby="issued-password-title"
        className="usr-modal usr-modal-md"
      >
        <div className="usr-dialog-title usr-dialog-title-tight">
          <h2 id="issued-password-title" className="usr-h2-sm">
            Mật khẩu ban đầu
          </h2>
          <span>
            {fullName} · {userCode}
          </span>
        </div>
        <code className="usr-issued-password">{password}</code>
        <div className="usr-note usr-note-soft" role="note">
          Mật khẩu chỉ hiện một lần. Hãy báo cho người dùng ngay; nếu mất, đặt
          lại mật khẩu hoặc để họ dùng &quot;Quên mật khẩu&quot; bằng Gmail.
        </div>
        <div className="usr-actions">
          <button type="button" className="usr-btn" onClick={copy}>
            Sao chép
          </button>
          <button
            ref={closeRef}
            type="button"
            className="usr-btn usr-btn-primary"
            onClick={onClose}
          >
            Đã báo cho người dùng
          </button>
        </div>
      </div>
    </div>
  );
};
