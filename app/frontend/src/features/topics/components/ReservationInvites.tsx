'use client';

import React, { useCallback, useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import { apiRequest } from '@/api/request';
import { formatDateOrDash } from '@/lib/date';
import type { MyReservation, TopicReservationStatus } from '@/types/topic';

// Lời mời giữ chỗ của Sinh viên (PDR-068, P9b): GET /api/topics/reservations/mine,
// POST /api/topics/reservations/{id}/confirm|decline. Email xác nhận chờ OQ-033(c).
export interface ReservationService {
  listMine(roundId: string): Promise<MyReservation[]>;
  confirm(id: string): Promise<MyReservation[]>;
  decline(id: string): Promise<MyReservation[]>;
}

export const reservationService: ReservationService = {
  listMine: (roundId) =>
    apiRequest<MyReservation[]>(
      `/topics/reservations/mine?roundId=${encodeURIComponent(roundId)}`,
    ),
  confirm: (id) =>
    apiRequest<MyReservation[]>(
      `/topics/reservations/${encodeURIComponent(id)}/confirm`,
      { method: 'POST' },
    ),
  decline: (id) =>
    apiRequest<MyReservation[]>(
      `/topics/reservations/${encodeURIComponent(id)}/decline`,
      { method: 'POST' },
    ),
};

const STATUS: Record<TopicReservationStatus, { label: string; chip: string }> =
  {
    Pending: { label: 'Chờ bạn xác nhận', chip: 'app-chip-pending' },
    Confirmed: { label: 'Đã xác nhận', chip: 'app-chip-active' },
    Declined: { label: 'Đã từ chối', chip: 'app-chip-disabled' },
    Expired: { label: 'Hết hạn', chip: 'app-chip-disabled' },
    Cancelled: { label: 'Giảng viên đã hủy', chip: 'app-chip-disabled' },
    Superseded: { label: 'Đã giữ chỗ đề tài khác', chip: 'app-chip-disabled' },
  };

interface ReservationInvitesProps {
  roundId: string;
  service?: ReservationService;
  // Gọi lại sau khi xác nhận để trang tải lại nhóm/đơn.
  onChanged?: () => void;
}

export const ReservationInvites: React.FC<ReservationInvitesProps> = ({
  roundId,
  service = reservationService,
  onChanged,
}) => {
  const [items, setItems] = useState<MyReservation[] | null>(null);
  const [busy, setBusy] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      setItems(await service.listMine(roundId));
    } catch {
      setItems([]);
    }
  }, [service, roundId]);

  useEffect(() => {
    void load();
  }, [load]);

  const act = async (id: string, kind: 'confirm' | 'decline') => {
    if (busy) return;
    setBusy(id);
    try {
      setItems(await service[kind](id));
      toast.success(
        kind === 'confirm'
          ? 'Đã xác nhận giữ chỗ. Bạn đã vào nhóm của đề tài.'
          : 'Đã từ chối giữ chỗ; chỗ đã trả lại.',
      );
      onChanged?.();
    } catch (err: unknown) {
      toast.error(
        err instanceof Error && err.message
          ? err.message
          : 'Không xử lý được lời mời.',
      );
      await load();
    } finally {
      setBusy(null);
    }
  };

  if (!items || items.length === 0) return null;
  return (
    <section
      className="app-card tpc-invites"
      aria-labelledby="sv-invites-title"
    >
      <h2 id="sv-invites-title">Lời mời giữ chỗ</h2>
      <ul>
        {items.map((r) => (
          <li key={r.id} className="tpc-invite">
            <div>
              <b>
                {r.topicCode} · {r.topicTitle}
              </b>
              <p className="app-muted">
                Giảng viên {r.supervisor}
                {r.deadline
                  ? ` · hạn xác nhận ${formatDateOrDash(r.deadline)}`
                  : ''}
              </p>
            </div>
            <span className={`app-chip ${STATUS[r.status].chip}`}>
              {STATUS[r.status].label}
            </span>
            {r.canRespond && (
              <span className="tpc-actions">
                <button
                  type="button"
                  className="tpc-btn"
                  disabled={busy !== null}
                  onClick={() => void act(r.id, 'decline')}
                >
                  Từ chối
                </button>
                <button
                  type="button"
                  className="tpc-btn tpc-btn-primary"
                  disabled={busy !== null}
                  aria-busy={busy === r.id}
                  onClick={() => void act(r.id, 'confirm')}
                >
                  Xác nhận
                </button>
              </span>
            )}
          </li>
        ))}
      </ul>
    </section>
  );
};
