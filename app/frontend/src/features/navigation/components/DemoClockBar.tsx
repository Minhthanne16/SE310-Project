'use client';

import React, {
  useEffect,
  useRef,
  useState,
  useSyncExternalStore,
} from 'react';
import { Clock } from 'lucide-react';
import { DateInput } from '@/components/ui/DateInput';
import { addDays, formatDate } from '@/features/rounds/roundUtils';
import { roundService } from '@/features/rounds/services/roundService';
import {
  getDemoClock,
  resetDemoClock,
  setDemoClockDate,
  subscribeDemoClock,
} from '@/lib/demoClock';
import { useDialogFocus } from '@/lib/useDialogFocus';
import type { Round } from '@/types/round';

export function useDemoClock() {
  return useSyncExternalStore(subscribeDemoClock, getDemoClock, () => null);
}

// Đổi ngày xong tải lại trang để mọi màn hình lấy lại dữ liệu theo giờ mới.
const reload = () => window.location.reload();

// Chỉ hiện khi backend bật giờ giả lập (máy dev). Mọi vai trò thấy ngày đang chạy và chỉnh giờ được,
// nên người demo không phải đổi tài khoản chỉ để tua giờ.
export const DemoClockBar: React.FC = () => {
  const clock = useDemoClock();
  const [open, setOpen] = useState(false);
  if (!clock) return null;
  return (
    <div className="demo-clock-bar" role="status">
      <Clock size={16} aria-hidden="true" />
      <span>
        {clock.date
          ? `Đang chạy giờ giả lập: ngày ${formatDate(clock.date)}`
          : 'Giờ giả lập đang tắt (đang dùng giờ thật)'}
      </span>
      <button
        type="button"
        className="app-button app-button-small"
        onClick={() => setOpen(true)}
      >
        Chỉnh giờ
      </button>
      {open && <DemoClockDialog onClose={() => setOpen(false)} />}
    </div>
  );
};

const DemoClockDialog: React.FC<{ onClose: () => void }> = ({ onClose }) => {
  const clock = useDemoClock();
  const closeRef = useRef<HTMLButtonElement>(null);
  const dialogRef = useDialogFocus<HTMLDivElement>({
    initialFocusRef: closeRef,
  });
  const [rounds, setRounds] = useState<Round[]>([]);
  const [roundId, setRoundId] = useState('');
  const [custom, setCustom] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const today = clock?.today ?? '';

  useEffect(() => {
    let cancelled = false;
    roundService
      .list({ status: 'Đang diễn ra' })
      .then((list) => {
        if (cancelled) return;
        setRounds(list);
        setRoundId((current) => current || list[0]?.id || '');
      })
      .catch(() => {
        if (!cancelled) setError('Không tải được danh sách đợt.');
      });
    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [onClose]);

  const round = rounds.find((r) => r.id === roundId);
  const current = round?.milestones.find(
    (m) =>
      m.startDate && m.endDate && m.startDate <= today && today <= m.endDate,
  );

  const run = async (action: () => Promise<unknown>) => {
    setBusy(true);
    setError('');
    try {
      await action();
      reload();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Không đổi được giờ giả lập.');
      setBusy(false);
    }
  };
  const goTo = (date: string) => void run(() => setDemoClockDate(date));

  return (
    <div className="dialog-backdrop">
      <div
        ref={dialogRef}
        role="dialog"
        aria-modal="true"
        aria-labelledby="demo-clock-title"
        className="dialog dialog-medium"
      >
        <div className="login-form">
          <div className="login-heading">
            <h2 id="demo-clock-title">Chỉnh giờ giả lập</h2>
            <p>
              Ngày hiện tại: {today ? formatDate(today) : '—'}. Giờ giả lập dùng
              chung cho mọi tài khoản; chỉ nên tua tới.
            </p>
          </div>
          {error && (
            <div role="alert" className="login-error">
              <span>{error}</span>
            </div>
          )}
          {rounds.length > 1 && (
            <label className="demo-clock-field">
              Đợt
              <select
                className="rnd-select"
                value={roundId}
                onChange={(e) => setRoundId(e.target.value)}
              >
                {rounds.map((r) => (
                  <option key={r.id} value={r.id}>
                    {r.name}
                  </option>
                ))}
              </select>
            </label>
          )}
          {round ? (
            <ol className="demo-clock-milestones">
              {round.milestones.map((m, i) => {
                const active = m === current;
                return (
                  <li key={m.key} className={active ? 'is-current' : undefined}>
                    <span className="demo-clock-name">
                      {i + 1}. {m.name}
                      {active && ' (đang diễn ra)'}
                    </span>
                    <span className="demo-clock-range">
                      {m.startDate
                        ? `${formatDate(m.startDate)} – ${formatDate(m.endDate)}`
                        : 'Chưa đặt ngày'}
                    </span>
                    <button
                      type="button"
                      className="app-button app-button-small"
                      disabled={busy || !m.startDate}
                      onClick={() => goTo(m.startDate)}
                    >
                      Tới mốc này
                    </button>
                  </li>
                );
              })}
            </ol>
          ) : (
            <p>Chưa có đợt nào đang diễn ra.</p>
          )}
          <div className="demo-clock-actions">
            <button
              type="button"
              className="app-button app-button-small"
              disabled={busy || !today}
              onClick={() => goTo(addDays(today, 1))}
            >
              +1 ngày
            </button>
            <button
              type="button"
              className="app-button app-button-small"
              disabled={busy || !current?.endDate}
              onClick={() => current && goTo(current.endDate)}
            >
              Tới hạn của mốc hiện tại
            </button>
          </div>
          <div className="demo-clock-actions">
            <DateInput
              value={custom}
              onChange={setCustom}
              aria-label="Ngày tùy chọn"
            />
            <button
              type="button"
              className="app-button app-button-small"
              disabled={busy || !custom}
              onClick={() => goTo(custom)}
            >
              Đặt ngày này
            </button>
          </div>
          <div className="dialog-actions dialog-actions-split">
            <button
              ref={closeRef}
              type="button"
              className="app-button"
              onClick={onClose}
              disabled={busy}
            >
              Đóng
            </button>
            <button
              type="button"
              className="app-button app-button-danger"
              disabled={busy || !clock?.date}
              onClick={() => void run(resetDemoClock)}
            >
              Về giờ thật
            </button>
          </div>
        </div>
      </div>
    </div>
  );
};
