'use client';

import React, { useRef, useState } from 'react';
import toast from 'react-hot-toast';
import { DateInput } from '@/components/ui/DateInput';
import { RoundModal } from '@/features/rounds/components/RoundModal';
import { formatDate, registrationEnd } from '@/features/rounds/roundUtils';
import type { RoundService } from '@/features/rounds/services/roundService';
import type { Round } from '@/types/round';

// Khớp RoundRules.MaxExtensionReasonLength phía backend.
const MAX_REASON_LENGTH = 800;

interface ExtendRegistrationDialogProps {
  round: Round;
  roundService: RoundService;
  onClose: () => void;
  onDone: (round: Round) => void;
}

// PDR-085 câu 16: Giáo vụ lỡ công bố thì dời ngày kết thúc mốc đăng ký, kèm lý
// do, rồi công bố thủ công theo hạn mới. Không mở lại dữ liệu đã đóng theo hạn cũ.
export const ExtendRegistrationDialog: React.FC<
  ExtendRegistrationDialogProps
> = ({ round, roundService, onClose, onDone }) => {
  const oldEnd = registrationEnd(round);
  const [newEnd, setNewEnd] = useState('');
  const [reason, setReason] = useState('');
  const [submitted, setSubmitted] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const busyRef = useRef(false);
  const dateRef = useRef<HTMLInputElement>(null);

  const dateError = !newEnd
    ? 'Nhập hạn đăng ký mới.'
    : newEnd <= oldEnd
      ? `Hạn mới phải sau hạn hiện tại (${formatDate(oldEnd)}).`
      : null;
  const reasonError = !reason.trim()
    ? 'Nhập lý do gia hạn.'
    : reason.trim().length > MAX_REASON_LENGTH
      ? `Lý do tối đa ${MAX_REASON_LENGTH} ký tự.`
      : null;

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (busyRef.current) return;
    setSubmitted(true);
    if (dateError || reasonError) return;
    busyRef.current = true;
    setBusy(true);
    setError(null);
    try {
      const updated = await roundService.extendRegistration(
        round.id,
        newEnd,
        reason.trim(),
      );
      toast.success(
        `Đã gia hạn đăng ký đến hết ngày ${formatDate(newEnd)}. Công bố danh sách đề tài theo hạn mới.`,
      );
      onDone(updated);
    } catch (err: unknown) {
      setError(
        err instanceof Error && err.message
          ? err.message
          : 'Gia hạn thất bại. Thử lại sau.',
      );
    } finally {
      busyRef.current = false;
      setBusy(false);
    }
  };

  const titleId = 'extend-registration-title';
  return (
    <RoundModal
      titleId={titleId}
      size="md"
      busy={busy}
      onClose={onClose}
      initialFocusRef={dateRef}
    >
      <form onSubmit={submit} noValidate>
        <h2 id={titleId}>Gia hạn đăng ký đề tài</h2>
        <p className="rnd-modal-text">
          Chỉ dời ngày kết thúc mốc “Công bố đề tài · SV đăng ký” (hiện là{' '}
          {formatDate(oldEnd)}) khi đề tài của đợt chưa công bố. Dữ liệu đã đóng
          theo hạn cũ không tự mở lại.
        </p>
        {error && (
          <p role="alert" className="rnd-note rnd-note-bad">
            {error}
          </p>
        )}
        <div className="rnd-label">
          <label htmlFor="extend-end-date">Hạn đăng ký mới</label>
          <DateInput
            id="extend-end-date"
            className="rnd-input"
            inputRef={dateRef}
            value={newEnd}
            min={oldEnd}
            aria-invalid={submitted && !!dateError}
            aria-describedby={
              submitted && dateError ? 'extend-date-error' : undefined
            }
            onChange={setNewEnd}
          />
          {submitted && dateError && (
            <span id="extend-date-error" className="rnd-field-err">
              {dateError}
            </span>
          )}
        </div>
        <div className="rnd-label">
          <label htmlFor="extend-reason">Lý do gia hạn</label>
          <textarea
            id="extend-reason"
            className="rnd-input"
            rows={3}
            value={reason}
            maxLength={MAX_REASON_LENGTH + 100}
            aria-invalid={submitted && !!reasonError}
            aria-describedby={
              submitted && reasonError ? 'extend-reason-error' : undefined
            }
            onChange={(e) => setReason(e.target.value)}
          />
          {submitted && reasonError && (
            <span id="extend-reason-error" className="rnd-field-err">
              {reasonError}
            </span>
          )}
        </div>
        <div className="rnd-modal-actions">
          <button
            type="button"
            className="app-button"
            disabled={busy}
            onClick={onClose}
          >
            Hủy
          </button>
          <button
            type="submit"
            className="app-button app-button-primary"
            disabled={busy}
            aria-busy={busy}
          >
            {busy ? 'Đang gia hạn...' : 'Gia hạn'}
          </button>
        </div>
      </form>
    </RoundModal>
  );
};
