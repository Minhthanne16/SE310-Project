'use client';

import React, {
  useCallback,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
} from 'react';
import Link from 'next/link';
import toast from 'react-hot-toast';
import { Search, X } from 'lucide-react';
import '@/features/rounds/rounds.css';
import {
  noticeService as defaultNoticeService,
  type NoticeService,
} from '@/features/notices/services/noticeService';
import {
  STAGE_NAME,
  STAGE_STATE,
  supervisionService as defaultService,
  type SupervisedTopic,
  type SupervisionDetail,
  type SupervisionService,
  type SupervisionStage,
} from '@/features/outline/services/supervisionService';
import { formatDateOrDash, formatVnDate, formatVnDateTime } from '@/lib/date';
import { formatScore } from '@/lib/number';
import { useDialogFocus } from '@/lib/useDialogFocus';
import { useUrlParam } from '@/lib/useUrlParam';

const ALL_PROGRAMS = '';
const fold = (text: string) =>
  text
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/đ/g, 'd')
    .replace(/Đ/g, 'D')
    .toLowerCase();

const stageDate = (s: SupervisionStage) =>
  s.submittedAt
    ? formatVnDate(s.submittedAt)
    : s.dueDate
      ? `Hạn ${formatDateOrDash(s.dueDate)}`
      : '';

const StageChip: React.FC<{ stage: SupervisionStage }> = ({ stage }) => (
  <span className="gv-sup-stage">
    <span className={`app-chip ${STAGE_STATE[stage.state].chip}`}>
      {STAGE_STATE[stage.state].label}
    </span>
    <span className="app-muted">{stageDate(stage)}</span>
  </span>
);

interface SupervisedTopicsPageProps {
  service?: SupervisionService;
  noticeService?: NoticeService;
}

// /gv/dang-huong-dan (PDR-079, artboard GV-DeTai): mọi nhóm bạn hướng dẫn ở các
// chương trình và đợt; bấm dòng mở side panel xem nhanh. Duyệt, đóng yêu cầu và
// chấm điểm vẫn làm trong Không gian đề tài.
export const SupervisedTopicsPage: React.FC<SupervisedTopicsPageProps> = ({
  service = defaultService,
  noticeService = defaultNoticeService,
}) => {
  const [program, setProgram] = useUrlParam('chuong-trinh');
  const [round, setRound] = useUrlParam('dot');
  const [query, setQuery] = useState('');
  const [onlyNew, setOnlyNew] = useState(false);
  const [data, setData] = useState<{
    items: SupervisedTopic[];
    programs: string[];
    rounds: { id: string; name: string; program: string }[];
  } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [openId, setOpenId] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      setError(null);
      setData(await service.list());
    } catch (err: unknown) {
      setError(
        err instanceof Error && err.message
          ? err.message
          : 'Không tải được đề tài đang hướng dẫn.',
      );
    }
  }, [service]);

  useEffect(() => {
    void load();
  }, [load]);

  // Đợt đang lọc không thuộc chương trình đã chọn thì bỏ qua (đổi chương trình không cần xóa ?dot=).
  const activeRound =
    round &&
    (data?.rounds ?? []).some(
      (r) => r.id === round && (!program || r.program === program),
    )
      ? round
      : null;
  const rows = useMemo(() => {
    const q = fold(query.trim());
    return (data?.items ?? []).filter(
      (t) =>
        (!program || t.program === program) &&
        (!activeRound || t.roundId === activeRound) &&
        (!onlyNew || t.unseenCount > 0 || t.openRequestCount > 0) &&
        (!q ||
          fold(
            [
              t.code,
              t.title,
              ...t.members.flatMap((m) => [m.code, m.name]),
            ].join(' '),
          ).includes(q)),
    );
  }, [data, program, activeRound, onlyNew, query]);

  const rounds = (data?.rounds ?? []).filter(
    (r) => !program || r.program === program,
  );

  const open = (topic: SupervisedTopic) => {
    setOpenId(topic.topicId);
    // Đánh dấu đã xem khi mở panel (OQ-041(b): tạm); lỗi không chặn trang.
    service
      .markSeen(topic.topicId)
      .then(() =>
        setData((cur) =>
          cur
            ? {
                ...cur,
                items: cur.items.map((t) =>
                  t.topicId === topic.topicId ? { ...t, unseenCount: 0 } : t,
                ),
              }
            : cur,
        ),
      )
      .catch(() => undefined);
  };

  return (
    <div className="rnd-stack-18">
      <div className="app-page-heading">
        <h1>Đề tài đang hướng dẫn</h1>
        <p>
          Gom mọi nhóm bạn đang hướng dẫn ở các chương trình và đợt. Bấm một
          dòng để xem nhanh tiến độ và việc cần làm. Duyệt đề cương, đóng yêu
          cầu chỉnh sửa và chấm điểm vẫn làm trong Không gian đề tài.
        </p>
      </div>

      <div className="gv-sup-filters">
        <div className="rnd-people-search">
          <Search size={20} aria-hidden="true" />
          <label htmlFor="gv-sup-q" className="app-visually-hidden">
            Tìm đề tài hoặc sinh viên
          </label>
          <input
            id="gv-sup-q"
            type="search"
            placeholder="Tìm theo mã, tên đề tài hoặc sinh viên"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
          />
        </div>
        <select
          className="rnd-select"
          aria-label="Lọc theo chương trình"
          value={program ?? ALL_PROGRAMS}
          onChange={(e) => {
            setProgram(e.target.value || null, 'replace');
          }}
        >
          <option value={ALL_PROGRAMS}>Tất cả chương trình</option>
          {(data?.programs ?? []).map((p) => (
            <option key={p} value={p}>
              {p}
            </option>
          ))}
        </select>
        <select
          className="rnd-select"
          aria-label="Lọc theo đợt"
          value={activeRound ?? ''}
          onChange={(e) => setRound(e.target.value || null, 'replace')}
        >
          <option value="">Tất cả đợt</option>
          {rounds.map((r) => (
            <option key={r.id} value={r.id}>
              {r.name}
            </option>
          ))}
        </select>
        <button
          type="button"
          className="app-button"
          aria-pressed={onlyNew}
          onClick={() => setOnlyNew((v) => !v)}
        >
          Chỉ nhóm có việc mới
        </button>
      </div>

      {error ? (
        <p role="alert" className="rnd-note rnd-note-bad">
          {error}
        </p>
      ) : data === null ? (
        <p role="status" className="app-muted">
          Đang tải đề tài đang hướng dẫn...
        </p>
      ) : (
        <div className="app-table-scroll">
          <table className="app-table" aria-label="Đề tài đang hướng dẫn">
            <thead>
              <tr>
                <th scope="col">Chương trình · đợt</th>
                <th scope="col">Đề tài</th>
                <th scope="col">Thành viên</th>
                {(['Outline', 'Midterm', 'Final', 'Thesis'] as const).map(
                  (k) => (
                    <th key={k} scope="col">
                      {STAGE_NAME[k]}
                    </th>
                  ),
                )}
                <th scope="col">Điểm</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((t) => (
                <tr key={t.topicId}>
                  <td>
                    <b>{t.program}</b>
                    <span className="gv-sup-sub app-muted">{t.roundName}</span>
                  </td>
                  <td>
                    <button
                      type="button"
                      className="gv-sup-open"
                      aria-haspopup="dialog"
                      aria-label={`Xem nhanh ${t.code} ${t.title}`}
                      onClick={() => open(t)}
                    >
                      {t.title}
                    </button>
                    <span className="gv-sup-sub">
                      <span className="app-muted">{t.code}</span>
                      {t.unseenCount > 0 && (
                        <span className="app-chip app-chip-info">
                          Mới {t.unseenCount}
                        </span>
                      )}
                      {t.openRequestCount > 0 && (
                        <span className="app-chip app-chip-pending">
                          {t.openRequestCount} yêu cầu chờ
                        </span>
                      )}
                    </span>
                  </td>
                  <td>{t.members.map((m) => m.name).join(', ') || '—'}</td>
                  {t.stages.map((s) => (
                    <td key={s.kind}>
                      <StageChip stage={s} />
                    </td>
                  ))}
                  <td>
                    {t.members.some((m) => m.total != null)
                      ? t.members.map((m) => formatScore(m.total)).join(' · ')
                      : '—'}
                  </td>
                </tr>
              ))}
              {rows.length === 0 && (
                <tr>
                  <td colSpan={8} className="rnd-empty-cell">
                    {data.items.length === 0
                      ? 'Bạn chưa hướng dẫn nhóm nào.'
                      : 'Không có nhóm nào khớp bộ lọc.'}
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      )}
      <p className="app-muted">
        Màu chặng: xanh là đã nộp, cam là nộp trễ, xám là chưa nộp hoặc chưa mở.
        Huy hiệu Mới đếm sự kiện bạn chưa xem (nộp bản mới, nộp lại theo yêu
        cầu, gửi đề xuất). Gửi đề tài vào đợt ở trang đợt, tab Đề tài của tôi.
      </p>

      {openId && (
        <SupervisionSidePanel
          topicId={openId}
          service={service}
          noticeService={noticeService}
          onClose={() => setOpenId(null)}
        />
      )}
    </div>
  );
};

interface SidePanelProps {
  topicId: string;
  service: SupervisionService;
  noticeService: NoticeService;
  onClose: () => void;
}

// Side panel xem nhanh một nhóm: tiến độ, yêu cầu mở, 5 sự kiện mới nhất; không
// có nút duyệt/đóng yêu cầu/chấm (làm trong Không gian đề tài).
export const SupervisionSidePanel: React.FC<SidePanelProps> = ({
  topicId,
  service,
  noticeService,
  onClose,
}) => {
  const id = useId();
  const drawerRef = useDialogFocus<HTMLElement>();
  const [detail, setDetail] = useState<SupervisionDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [composing, setComposing] = useState(false);
  const [message, setMessage] = useState('');
  const [sending, setSending] = useState(false);
  const sendId = useRef(crypto.randomUUID());

  useEffect(() => {
    let cancelled = false;
    service
      .detail(topicId)
      .then((d) => {
        if (!cancelled) setDetail(d);
      })
      .catch((err: unknown) => {
        if (!cancelled)
          setError(
            err instanceof Error && err.message
              ? err.message
              : 'Không tải được đề tài.',
          );
      });
    return () => {
      cancelled = true;
    };
  }, [service, topicId]);

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape' && !sending) onClose();
    };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [onClose, sending]);

  const send = async () => {
    if (!detail || !message.trim() || sending) return;
    setSending(true);
    try {
      await noticeService.send({
        id: sendId.current,
        roundId: detail.topic.roundId,
        topicIds: [detail.topic.topicId],
        title: `Thông báo cho nhóm ${detail.topic.code}`,
        body: message.trim(),
      });
      toast.success(`Đã gửi thông báo cho nhóm ${detail.topic.code}.`);
      sendId.current = crypto.randomUUID();
      setMessage('');
      setComposing(false);
    } catch (err: unknown) {
      toast.error(
        err instanceof Error && err.message
          ? err.message
          : 'Không gửi được thông báo.',
      );
    } finally {
      setSending(false);
    }
  };

  const t = detail?.topic;
  return (
    <div
      className="app-drawer-backdrop"
      onMouseDown={(e) => {
        if (e.target === e.currentTarget && !sending) onClose();
      }}
    >
      <aside
        ref={drawerRef}
        role="dialog"
        aria-modal="true"
        aria-labelledby={`${id}-title`}
        className="app-drawer"
      >
        <header className="app-drawer-header">
          <div>
            <span className="app-muted">
              {t ? `${t.program} · ${t.roundName} · ${t.code}` : ''}
            </span>
            <h2 id={`${id}-title`}>{t?.title ?? 'Đang tải...'}</h2>
            {t && (
              <span className="app-muted">
                {t.members.map((m) => `${m.name} (${m.code})`).join(', ')}
              </span>
            )}
          </div>
          <button
            type="button"
            className="app-icon-button"
            aria-label="Đóng"
            onClick={onClose}
            disabled={sending}
          >
            <X size={20} aria-hidden="true" />
          </button>
        </header>
        <div className="app-drawer-body">
          {error && (
            <p role="alert" className="rnd-note rnd-note-bad">
              {error}
            </p>
          )}
          {detail && (
            <>
              <section
                aria-label="Tiến độ các chặng"
                className="gv-sup-panel-list"
              >
                <h3>Tiến độ các chặng</h3>
                {detail.topic.stages.map((s) => (
                  <div key={s.kind} className="gv-sup-panel-row">
                    <span>{STAGE_NAME[s.kind]}</span>
                    <StageChip stage={s} />
                  </div>
                ))}
              </section>
              <section
                aria-label="Yêu cầu chỉnh sửa đang mở"
                className="app-drawer-section"
              >
                <h3>
                  Yêu cầu chỉnh sửa đang mở ({detail.openRequests.length})
                </h3>
                {detail.openRequests.length === 0 ? (
                  <span className="app-muted">
                    Không có yêu cầu nào đang mở.
                  </span>
                ) : (
                  detail.openRequests.map((r) => (
                    <div key={r.id} className="gv-sup-panel-row">
                      <span>{r.content}</span>
                      <span className="app-muted">
                        {formatVnDate(r.createdAt)}
                      </span>
                    </div>
                  ))
                )}
              </section>
              <section
                aria-label="Sự kiện mới nhất"
                className="app-drawer-section"
              >
                <h3>Sự kiện mới nhất</h3>
                {detail.events.length === 0 ? (
                  <span className="app-muted">Chưa có sự kiện nào.</span>
                ) : (
                  detail.events.map((e, i) => (
                    <div key={`${e.at}-${i}`} className="gv-sup-panel-row">
                      <span>
                        {e.actor}: {e.action}
                      </span>
                      <span className="app-muted">
                        {formatVnDateTime(e.at)}
                      </span>
                    </div>
                  ))
                )}
              </section>
              {composing && (
                <section
                  aria-label="Gửi thông báo cho nhóm"
                  className="app-drawer-section ntc-field"
                >
                  <label htmlFor={`${id}-msg`}>
                    Thông báo gửi {detail.topic.code}
                  </label>
                  <textarea
                    id={`${id}-msg`}
                    rows={3}
                    maxLength={4000}
                    placeholder="Nội dung gửi đến các thành viên của nhóm"
                    value={message}
                    onChange={(e) => setMessage(e.target.value)}
                  />
                  <span className="rnd-actions">
                    <button
                      type="button"
                      className="app-button"
                      disabled={sending}
                      onClick={() => setComposing(false)}
                    >
                      Hủy
                    </button>
                    <button
                      type="button"
                      className="app-button app-button-primary"
                      disabled={!message.trim() || sending}
                      onClick={() => void send()}
                    >
                      {sending ? 'Đang gửi…' : 'Gửi'}
                    </button>
                  </span>
                </section>
              )}
            </>
          )}
        </div>
        {detail && (
          <footer className="app-drawer-footer">
            <Link
              className="app-button app-button-primary"
              href={`/de-tai/${encodeURIComponent(detail.topic.topicId)}`}
            >
              Mở không gian đề tài
            </Link>
            <button
              type="button"
              className="app-button"
              disabled={composing}
              onClick={() => setComposing(true)}
            >
              Gửi thông báo cho nhóm
            </button>
          </footer>
        )}
      </aside>
    </div>
  );
};
