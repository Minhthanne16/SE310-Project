'use client';

import React, { useCallback, useEffect, useId, useState } from 'react';
import toast from 'react-hot-toast';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import {
  noticeService as defaultNoticeService,
  type Notice,
  type NoticeService,
} from '@/features/notices/services/noticeService';
import { formatDateTime, studentNoun } from '@/features/rounds/roundUtils';
import { lecturerTopicService } from '@/features/topics/services/topicApiService';
import type { Round } from '@/types/round';
import type { TopicDto } from '@/types/topic';
import '@/features/notices/notices.css';

export type NoticePanelMode = 'staff' | 'lecturer';

type NoticeView = 'all' | 'mine';

const VIEWS: { id: NoticeView; label: string }[] = [
  { id: 'all', label: 'Tất cả' },
  { id: 'mine', label: 'Tôi đã gửi' },
];

export interface NoticePanelProps {
  round: Pick<
    Round,
    'id' | 'status' | 'program' | 'lecturerIds' | 'studentIds'
  >;
  // Giáo vụ gửi toàn đợt như một loa chung; giảng viên gửi nhóm mình hướng dẫn
  // (PDR-079). Cùng một component cho tab Thông báo ở trang đợt hai vai trò.
  mode: NoticePanelMode;
  service?: NoticeService;
  loadGroups?: (roundId: string) => Promise<TopicDto[]>;
}

const newId = () => crypto.randomUUID();

const SENT_PAGE = 20;

const defaultLoadGroups = async (roundId: string) =>
  (await lecturerTopicService.listMine(roundId)).items.filter(
    (t) => t.group.length > 0,
  );

// OQ-041(f): tạm khóa gửi ở đợt Nháp (BE 404) và Kết thúc (BE 409).
function lockReason(status: Round['status']): string | null {
  if (status === 'Nháp')
    return 'Đợt đang Nháp, giảng viên và sinh viên chưa thấy đợt nên chưa gửi thông báo được.';
  if (status === 'Đã kết thúc')
    return 'Đợt đã kết thúc nên không gửi thêm thông báo.';
  return null;
}

export const NoticePanel: React.FC<NoticePanelProps> = ({
  round,
  mode,
  service = defaultNoticeService,
  loadGroups = defaultLoadGroups,
}) => {
  const id = useId();
  const staff = mode === 'staff';
  const roundId = round.id;
  const locked = lockReason(round.status);
  const [groups, setGroups] = useState<TopicDto[]>([]);
  const [chosen, setChosen] = useState<string[]>([]);
  const [title, setTitle] = useState('');
  const [body, setBody] = useState('');
  const [errors, setErrors] = useState<{
    title?: string;
    body?: string;
    to?: string;
  }>({});
  const [sendId, setSendId] = useState(newId);
  const [busy, setBusy] = useState(false);
  // "Tất cả": mọi bài của đợt (Giáo vụ thấy cả bài giảng viên gửi nhóm);
  // "Tôi đã gửi": bài của mình chưa ẩn, có nút Ẩn (PDR-038).
  const [view, setView] = useState<NoticeView>('all');
  const [sent, setSent] = useState<Notice[]>([]);
  const [sentTotal, setSentTotal] = useState(0);
  const [open, setOpen] = useState<string | null>(null);
  const [hiding, setHiding] = useState<Notice | null>(null);

  // Tải lại từ đầu, giữ số bài đang hiện để người gửi không mất chỗ sau khi gửi/ẩn.
  const refreshSent = useCallback(
    async (count = SENT_PAGE) => {
      const page = await service.list({
        roundId,
        source: view,
        limit: Math.max(SENT_PAGE, count),
      });
      setSent(page.items);
      setSentTotal(page.total);
    },
    [roundId, service, view],
  );

  const loadMoreSent = async () => {
    try {
      const page = await service.list({
        roundId,
        source: view,
        limit: SENT_PAGE,
        offset: sent.length,
      });
      setSent((prev) => [...prev, ...page.items]);
      setSentTotal(page.total);
    } catch (err: unknown) {
      toast.error(
        err instanceof Error ? err.message : 'Không tải được thông báo.',
      );
    }
  };

  useEffect(() => {
    void refreshSent().catch(() => setSent([]));
  }, [refreshSent]);

  useEffect(() => {
    setChosen([]);
    if (!staff)
      loadGroups(roundId)
        .then(setGroups)
        .catch(() => setGroups([]));
    // loadGroups là prop thay thế khi test; chỉ tải lại khi đổi đợt.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [roundId, staff]);

  const clear = () => {
    setTitle('');
    setBody('');
    setChosen([]);
    setErrors({});
  };

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (locked) return;
    const next: typeof errors = {};
    if (!title.trim()) next.title = 'Nhập tiêu đề.';
    if (!body.trim()) next.body = 'Nhập nội dung.';
    if (!staff && chosen.length === 0) next.to = 'Chọn ít nhất một nhóm.';
    setErrors(next);
    if (Object.keys(next).length > 0) return;
    setBusy(true);
    try {
      const notice = await service.send({
        id: sendId,
        roundId,
        ...(staff ? { audience: 'all' as const } : { topicIds: chosen }),
        title: title.trim(),
        body: body.trim(),
      });
      toast.success(
        `Đã gửi thông báo tới ${notice.recipientCount ?? 0} người.`,
      );
      clear();
      setSendId(newId());
      setOpen(notice.id);
      await refreshSent(sent.length + 1);
    } catch (err: unknown) {
      toast.error(
        err instanceof Error ? err.message : 'Không gửi được thông báo.',
      );
    } finally {
      setBusy(false);
    }
  };

  const hide = async () => {
    if (!hiding) return;
    setBusy(true);
    try {
      await service.hide(hiding.id);
      toast.success('Đã ẩn khỏi danh sách đã gửi của bạn.');
      setHiding(null);
      await refreshSent(sent.length);
    } catch (err: unknown) {
      toast.error(
        err instanceof Error ? err.message : 'Không ẩn được thông báo.',
      );
    } finally {
      setBusy(false);
    }
  };

  const fieldProps = (key: 'title' | 'body') => ({
    id: `${id}-${key}`,
    disabled: Boolean(locked),
    'aria-invalid': Boolean(errors[key]),
    'aria-describedby':
      [errors[key] && `${id}-${key}-error`, locked && `${id}-lock`]
        .filter(Boolean)
        .join(' ') || undefined,
  });
  const fieldError = (key: 'title' | 'body' | 'to') =>
    errors[key] && (
      <span id={`${id}-${key}-error`} className="ntc-error" role="alert">
        {errors[key]}
      </span>
    );

  const reach = `${round.lecturerIds.length} giảng viên, ${round.studentIds.length} ${studentNoun(round.program)}`;

  return (
    <div className="ntc-panel">
      <form
        className="app-card ntc-form"
        onSubmit={submit}
        noValidate
        aria-labelledby={`${id}-compose`}
      >
        <div className="ntc-head">
          <h2 id={`${id}-compose`}>
            {staff ? 'Soạn thông báo cho đợt' : 'Soạn thông báo cho nhóm'}
          </h2>
          {staff && (
            <span className="app-chip">Gửi cho toàn bộ đợt · {reach}</span>
          )}
        </div>

        {locked && (
          <p id={`${id}-lock`} role="note" className="app-lock-note">
            {locked}
          </p>
        )}

        {!staff && (
          <fieldset
            className="ntc-field ntc-groups"
            disabled={Boolean(locked)}
            aria-describedby={errors.to ? `${id}-to-error` : undefined}
          >
            <legend>Gửi đến nhóm</legend>
            {groups.length === 0 ? (
              <p className="app-muted">
                Bạn chưa có nhóm hướng dẫn trong đợt này.
              </p>
            ) : (
              <>
                <label className="ntc-check">
                  <input
                    type="checkbox"
                    checked={chosen.length === groups.length}
                    onChange={(e) =>
                      setChosen(e.target.checked ? groups.map((g) => g.id) : [])
                    }
                  />
                  Tất cả nhóm hướng dẫn ({groups.length})
                </label>
                {groups.map((g) => (
                  <label key={g.id} className="ntc-check">
                    <input
                      type="checkbox"
                      checked={chosen.includes(g.id)}
                      onChange={(e) =>
                        setChosen((prev) =>
                          e.target.checked
                            ? [...prev, g.id]
                            : prev.filter((x) => x !== g.id),
                        )
                      }
                    />
                    {g.code} · {g.group.map((m) => m.name).join(', ')}
                  </label>
                ))}
              </>
            )}
            {fieldError('to')}
          </fieldset>
        )}

        <div className="ntc-field">
          <label htmlFor={`${id}-title`}>Tiêu đề</label>
          <input
            {...fieldProps('title')}
            value={title}
            maxLength={200}
            placeholder="Ví dụ: Lịch nộp đề cương"
            onChange={(e) => setTitle(e.target.value)}
          />
          {fieldError('title')}
        </div>
        <div className="ntc-field">
          <label htmlFor={`${id}-body`}>Nội dung</label>
          <textarea
            {...fieldProps('body')}
            value={body}
            maxLength={4000}
            rows={4}
            placeholder={
              staff
                ? 'Nội dung gửi đến mọi giảng viên và sinh viên của đợt'
                : 'Nội dung gửi đến các nhóm đã chọn'
            }
            onChange={(e) => setBody(e.target.value)}
          />
          {fieldError('body')}
        </div>
        <div className="ntc-foot">
          <p className="app-muted">
            {staff
              ? 'Thông báo đến toàn bộ giảng viên và sinh viên của đợt, giống một loa chung. Muốn nhắn riêng một nhóm thì để giảng viên hướng dẫn gửi.'
              : 'Thông báo hiện ở Bảng thông báo, tab Thông báo của đề tài và chuông của thành viên nhóm.'}
          </p>
          <div className="ntc-actions">
            <button
              type="button"
              className="app-button"
              disabled={Boolean(locked)}
              onClick={clear}
            >
              Hủy
            </button>
            <button
              type="submit"
              className="app-button app-button-primary"
              disabled={busy || Boolean(locked)}
            >
              {busy ? 'Đang gửi…' : 'Gửi thông báo'}
            </button>
          </div>
        </div>
      </form>

      <section className="app-card ntc-sent" aria-labelledby={`${id}-sent`}>
        <div className="ntc-head">
          <h2 id={`${id}-sent`}>
            Thông báo của đợt{view === 'all' ? ` (${sentTotal})` : ''}
          </h2>
          <div
            className="app-segmented"
            role="group"
            aria-label="Lọc thông báo"
          >
            {VIEWS.map((v) => (
              <button
                key={v.id}
                type="button"
                aria-pressed={view === v.id}
                onClick={() => setView(v.id)}
              >
                {v.label}
              </button>
            ))}
          </div>
        </div>
        {sent.length === 0 ? (
          <p className="app-muted">
            {view === 'mine'
              ? 'Chưa có thông báo nào bạn đã gửi trong đợt này.'
              : 'Chưa có thông báo nào trong đợt này.'}
          </p>
        ) : (
          <ul>
            {sent.map((n) => {
              const isOpen = open === n.id;
              return (
                <li key={n.id} className="ntc-sent-row">
                  <div className="ntc-sent-main">
                    <button
                      type="button"
                      className="ntc-sent-toggle"
                      aria-expanded={isOpen}
                      onClick={() => setOpen(isOpen ? null : n.id)}
                    >
                      <b>{n.title}</b>
                      <span className="app-muted">
                        {view === 'mine'
                          ? `${n.audience} · ${n.recipientCount} người nhận`
                          : `${n.sender} · ${n.source}`}{' '}
                        · {formatDateTime(n.createdAt)}
                      </span>
                    </button>
                    {isOpen && <p className="ntc-sent-body">{n.body}</p>}
                  </div>
                  {view === 'mine' && (
                    <button
                      type="button"
                      className="app-button app-button-small"
                      onClick={() => setHiding(n)}
                    >
                      Ẩn
                    </button>
                  )}
                </li>
              );
            })}
          </ul>
        )}
        {sent.length < sentTotal && (
          <button
            type="button"
            className="app-button"
            onClick={() => void loadMoreSent()}
          >
            Tải thêm ({sentTotal - sent.length} bài cũ hơn)
          </button>
        )}
      </section>

      {hiding && (
        <ConfirmDialog
          title="Ẩn khỏi danh sách đã gửi của bạn?"
          description={`“${hiding.title}” chỉ biến mất khỏi danh sách Tôi đã gửi của bạn. Người nhận vẫn xem được thông báo; đây không phải thu hồi.`}
          cancelLabel="Giữ lại"
          confirmLabel="Ẩn khỏi danh sách"
          busy={busy}
          onCancel={() => setHiding(null)}
          onConfirm={() => void hide()}
        />
      )}
    </div>
  );
};
