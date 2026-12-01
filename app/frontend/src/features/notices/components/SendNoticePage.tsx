'use client';

import React, { useCallback, useEffect, useId, useState } from 'react';
import toast from 'react-hot-toast';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import {
  noticeService as defaultNoticeService,
  type Notice,
  type NoticeAudience,
  type NoticeService,
} from '@/features/notices/services/noticeService';
import { roundService } from '@/features/rounds/services/roundService';
import { formatDateTime } from '@/features/rounds/roundUtils';
import { lecturerTopicService } from '@/features/topics/services/topicApiService';
import type { Round } from '@/types/round';
import type { TopicDto } from '@/types/topic';
import '@/features/notices/notices.css';

interface SendNoticePageProps {
  // Giáo vụ gửi theo phạm vi đợt; giảng viên gửi nhóm mình hướng dẫn.
  staff: boolean;
  service?: NoticeService;
  loadRounds?: () => Promise<Round[]>;
  loadGroups?: (roundId: string) => Promise<TopicDto[]>;
}

const AUDIENCES: { id: NoticeAudience; label: string }[] = [
  { id: 'students', label: 'Tất cả sinh viên' },
  { id: 'lecturers', label: 'Tất cả giảng viên' },
  { id: 'all', label: 'Tất cả người dùng' },
];

const newId = () => crypto.randomUUID();

const SENT_PAGE = 20;

export const SendNoticePage: React.FC<SendNoticePageProps> = ({
  staff,
  service = defaultNoticeService,
  loadRounds = staff
    ? () => roundService.list()
    : () => lecturerTopicService.listRounds(),
  loadGroups = async (roundId) =>
    (await lecturerTopicService.listMine(roundId)).items.filter(
      (t) => t.group.length > 0,
    ),
}) => {
  const id = useId();
  const [rounds, setRounds] = useState<Round[] | null>(null);
  const [roundId, setRoundId] = useState('');
  const [groups, setGroups] = useState<TopicDto[]>([]);
  const [chosen, setChosen] = useState<string[]>([]);
  const [audience, setAudience] = useState<NoticeAudience>('students');
  const [title, setTitle] = useState('');
  const [body, setBody] = useState('');
  const [errors, setErrors] = useState<{
    title?: string;
    body?: string;
    to?: string;
  }>({});
  const [sendId, setSendId] = useState(newId);
  const [busy, setBusy] = useState(false);
  const [sent, setSent] = useState<Notice[]>([]);
  const [sentTotal, setSentTotal] = useState(0);
  const [hiding, setHiding] = useState<Notice | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);

  useEffect(() => {
    loadRounds()
      .then((all) => {
        const running = all.filter((r) => r.status === 'Đang diễn ra');
        setRounds(running);
        setRoundId(running[0]?.id ?? '');
      })
      .catch((err: unknown) =>
        setLoadError(
          err instanceof Error ? err.message : 'Không tải được đợt.',
        ),
      );
    // Chỉ tải danh sách đợt một lần khi mở trang.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Tải lại từ đầu, giữ số bài đang hiện để người gửi không mất chỗ sau khi gửi/ẩn.
  const refreshSent = useCallback(
    async (count = SENT_PAGE) => {
      if (!roundId) return;
      const page = await service.list({
        roundId,
        source: 'mine',
        limit: Math.max(SENT_PAGE, count),
      });
      setSent(page.items);
      setSentTotal(page.total);
    },
    [roundId, service],
  );

  const loadMoreSent = async () => {
    try {
      const page = await service.list({
        roundId,
        source: 'mine',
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
    if (!roundId) return;
    setChosen([]);
    void refreshSent().catch(() => setSent([]));
    if (!staff)
      loadGroups(roundId)
        .then(setGroups)
        .catch(() => setGroups([]));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [roundId, staff]);

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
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
        ...(staff ? { audience } : { topicIds: chosen }),
        title: title.trim(),
        body: body.trim(),
      });
      toast.success(
        `Đã gửi thông báo tới ${notice.recipientCount ?? 0} người.`,
      );
      setTitle('');
      setBody('');
      setChosen([]);
      setSendId(newId());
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
    'aria-invalid': Boolean(errors[key]),
    'aria-describedby': errors[key] ? `${id}-${key}-error` : undefined,
  });
  const fieldError = (key: 'title' | 'body' | 'to') =>
    errors[key] && (
      <span id={`${id}-${key}-error`} className="ntc-error" role="alert">
        {errors[key]}
      </span>
    );

  return (
    <div className="ntc-page">
      <div className="app-page-heading">
        <h1>Gửi thông báo</h1>
        <p>
          {staff
            ? 'Gửi cho tất cả sinh viên, tất cả giảng viên hoặc tất cả người dùng của một đợt.'
            : 'Gửi cho một, nhiều hoặc tất cả nhóm bạn hướng dẫn.'}{' '}
          Thông báo hiện ở Bảng thông báo, tab Thông báo của đề tài và chuông.
        </p>
      </div>

      {loadError ? (
        <p role="alert">{loadError}</p>
      ) : rounds === null ? (
        <p className="app-muted" role="status">
          Đang tải…
        </p>
      ) : rounds.length === 0 ? (
        <section className="status-state app-empty">
          <h2>Chưa có đợt đang diễn ra</h2>
          <p>Thông báo chỉ gửi được trong đợt đang diễn ra.</p>
        </section>
      ) : (
        <>
          <form
            className="app-card ntc-form"
            onSubmit={submit}
            noValidate
            aria-label="Soạn thông báo"
          >
            <label className="ntc-field">
              <span>Đợt</span>
              <select
                className="app-select"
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

            {staff ? (
              <div className="ntc-field">
                <span id={`${id}-to`}>Gửi đến</span>
                <div
                  className="app-segmented"
                  role="group"
                  aria-labelledby={`${id}-to`}
                >
                  {AUDIENCES.map((a) => (
                    <button
                      key={a.id}
                      type="button"
                      aria-pressed={audience === a.id}
                      onClick={() => setAudience(a.id)}
                    >
                      {a.label}
                    </button>
                  ))}
                </div>
              </div>
            ) : (
              <fieldset
                className="ntc-field ntc-groups"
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
                          setChosen(
                            e.target.checked ? groups.map((g) => g.id) : [],
                          )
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
                rows={6}
                onChange={(e) => setBody(e.target.value)}
              />
              {fieldError('body')}
            </div>
            <div className="ntc-actions">
              <button
                type="button"
                className="app-button"
                onClick={() => {
                  setTitle('');
                  setBody('');
                  setChosen([]);
                  setErrors({});
                }}
              >
                Hủy
              </button>
              <button
                type="submit"
                className="app-button app-button-primary"
                disabled={busy}
              >
                {busy ? 'Đang gửi…' : 'Gửi thông báo'}
              </button>
            </div>
          </form>

          <section className="app-card ntc-sent" aria-labelledby={`${id}-sent`}>
            <h2 id={`${id}-sent`}>Tôi đã gửi</h2>
            {sent.length === 0 ? (
              <p className="app-muted">
                Chưa có thông báo nào bạn đã gửi trong đợt này.
              </p>
            ) : (
              <ul>
                {sent.map((n) => (
                  <li key={n.id} className="ntc-sent-row">
                    <div>
                      <b>{n.title}</b>
                      <p className="app-muted">
                        {n.audience} · {n.recipientCount} người nhận ·{' '}
                        {formatDateTime(n.createdAt)}
                      </p>
                    </div>
                    <button
                      type="button"
                      className="app-button app-button-small"
                      onClick={() => setHiding(n)}
                    >
                      Ẩn
                    </button>
                  </li>
                ))}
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
        </>
      )}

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
