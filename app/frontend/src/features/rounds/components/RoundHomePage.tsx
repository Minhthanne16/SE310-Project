'use client';

import React, { useCallback, useEffect, useRef, useState } from 'react';
import Link from 'next/link';
import { ArrowLeft, ArrowRight } from 'lucide-react';
import toast from 'react-hot-toast';
import { StatusState } from '@/components/ui/StatusState';
import { useSession } from '@/features/auth/session/SessionProvider';
import { TopbarContent } from '@/features/navigation/components/TopbarSlot';
import { LecturerHomeSections } from '@/features/rounds/components/LecturerHomeSections';
import { NoticeBoard } from '@/features/rounds/components/NoticeBoard';
import { RoundGantt } from '@/features/rounds/components/RoundGantt';
import {
  addDays,
  currentMilestone,
  currentWeek,
  daysBetween,
  deriveTasks,
  formatDate,
  milestoneProgress,
  milestoneStatus,
  roundSpan,
} from '@/features/rounds/roundUtils';
import {
  roundService as defaultRoundService,
  type RoundService,
} from '@/features/rounds/services/roundService';
import { useUrlParam } from '@/lib/useUrlParam';
import { formatVnDateTime } from '@/lib/date';
import type {
  MilestoneKey,
  Round,
  RoundStatus,
  AttentionAlert,
  AttentionAlertAction,
  OverviewFeedItem,
  OverviewFeedKind,
  AttentionAlertKind,
  OverviewStatistics,
  RoundOverview,
  LecturerHome,
} from '@/types/round';
import type { UserRole } from '@/types/auth';

interface RoundHomePageProps {
  roundService?: RoundService;
}

const STATUS_RANK: Record<RoundStatus, number> = {
  'Đang diễn ra': 0,
  Nháp: 1,
  'Đã kết thúc': 2,
};

const manageHref = (id: string, tab?: string) =>
  `/giao-vu/dot/${id}${tab ? `?tab=${tab}` : ''}`;

// Đợt đang diễn ra nhưng chưa có tuần hiện tại: trước hoặc sau khoảng các mốc.
function phaseText(round: Round, today: string): string {
  const span = roundSpan(round.milestones);
  if (!span) return 'Chưa đặt ngày cho các mốc';
  return today < span.start ? 'Chưa bắt đầu' : 'Đã qua mốc cuối';
}

// Dòng tuần dưới tên đợt: "Tuần 6/20 của đợt · 12/10 – 18/10/2026".
function weekLine(round: Round, today: string): string {
  const span = roundSpan(round.milestones);
  if (!span) return 'Chưa đặt ngày cho các mốc';
  if (round.status === 'Đã kết thúc') return 'Đợt đã kết thúc';
  if (round.status === 'Nháp')
    return `Đợt chưa bắt đầu · tuần 1 bắt đầu ${formatDate(span.start)}`;
  const week = currentWeek(round, today);
  if (week === null) return phaseText(round, today);
  const from = addDays(span.start, (week - 1) * 7);
  const to = addDays(from, 6);
  return `Tuần ${week}/${span.weeks} của đợt · ${formatDate(from).slice(0, 5)} – ${formatDate(to)}`;
}

// Tên đợt không lặp chương trình đã hiện ở nhãn trên thẻ.
const shortName = (round: Round) =>
  round.name.startsWith(`${round.program} · `)
    ? round.name.slice(round.program.length + 3)
    : round.name;

const STATUS_HINT: Record<RoundStatus, string> = {
  'Đang diễn ra': 'Đang diễn ra',
  Nháp: 'Nháp, GV và SV chưa thấy',
  'Đã kết thúc': 'Đã kết thúc',
};

const STATUS_CLASS: Record<RoundStatus, string> = {
  'Đang diễn ra': 'is-running',
  Nháp: 'is-draft',
  'Đã kết thúc': 'is-ended',
};

const PARTICIPANT_ACTIONS: Record<
  'Student' | 'Lecturer',
  Partial<Record<MilestoneKey, string>>
> = {
  Student: {
    topicRegistration: '/sv/dang-ky',
    outline: '/sv/de-tai',
    midterm: '/sv/de-tai',
    final: '/sv/de-tai',
  },
  Lecturer: {
    topicSubmission: '/gv/dang-huong-dan',
    outline: '/gv/dang-huong-dan',
    midterm: '/gv/dang-huong-dan',
    final: '/gv/dang-huong-dan',
  },
};

function participantReminders(round: Round, today: string) {
  if (round.status !== 'Đang diễn ra') return [];
  return round.milestones
    .filter(
      (m) =>
        milestoneStatus(m, today) === 'Đang diễn ra' &&
        daysBetween(today, m.endDate) <= 7,
    )
    .map((m) => ({
      key: m.key,
      name: m.name,
      daysLeft: daysBetween(today, m.endDate),
    }));
}

const KIND_LABELS: Record<AttentionAlertKind, string> = {
  LecturerBelowMin: 'THIẾU ĐỀ TÀI',
  LecturerAboveMax: 'VƯỢT ĐỀ TÀI',
  StudentsWithoutGroup: 'CHƯA CÓ NHÓM',
  TopicsWithoutReviewer: 'CHƯA CÓ PHẢN BIỆN',
  TopicsWithoutCouncil: 'CHƯA XẾP HỘI ĐỒNG',
  CouncilConflicts: 'XUNG ĐỘT HỘI ĐỒNG',
  MilestoneMissing: 'CHƯA ĐẶT NGÀY',
  LateSubmissions: 'NỘP TRỄ',
  ScoreDeviation: 'LỆCH ĐIỂM',
  ReservationExpiring: 'GIỮ CHỖ SẮP HẾT HẠN',
};

const ACTION_LABELS: Record<AttentionAlertAction, string> = {
  RemindStudents: 'Gửi nhắc SV',
  RemindLecturers: 'Nhắc GV',
};

interface AttentionListProps {
  alerts: AttentionAlert[];
  roundService?: RoundService;
}

// Khối Cần xử lý của Trang chủ Giáo vụ (PDR-071, PDR-079): bấm dòng mở trang đợt
// ở đúng tab đã lọc sẵn; dòng có thao tác một nút thì nhắc ngay tại đây (PDR-077).
export const AttentionList: React.FC<AttentionListProps> = ({
  alerts,
  roundService = defaultRoundService,
}) => {
  const [sending, setSending] = useState<string | null>(null);

  const remind = async (alert: AttentionAlert, key: string) => {
    if (!alert.action || sending) return;
    setSending(key);
    try {
      const result =
        alert.action === 'RemindStudents'
          ? await roundService.remindUnassignedStudents(alert.roundId)
          : await roundService.remindLecturersBelowMin(alert.roundId);
      const who =
        alert.action === 'RemindStudents' ? 'sinh viên' : 'giảng viên';
      toast.success(
        `Đã nhắc ${result.sent} ${who} ở đợt ${alert.roundName}.` +
          (result.alreadyRemindedToday > 0
            ? ` ${result.alreadyRemindedToday} người đã được nhắc hôm nay nên không gửi lại.`
            : ''),
      );
    } catch (err: unknown) {
      // 409: ngoài hạn nhắc, đã nhắc hôm nay, không còn ai để nhắc; dòng giữ nguyên.
      toast.error(
        err instanceof Error && err.message
          ? err.message
          : 'Không gửi được nhắc. Thử lại sau.',
      );
    } finally {
      setSending(null);
    }
  };

  return (
    <section
      className="app-card home-attention"
      aria-labelledby="home-attention-title"
    >
      <div className="app-card-header">
        <h2 id="home-attention-title">Cần xử lý</h2>
      </div>
      {alerts.length === 0 ? (
        <p className="app-muted home-attention-empty">
          Không có việc cần xử lý.
        </p>
      ) : (
        <ul
          className="home-attention-list"
          aria-label="Danh sách việc cần xử lý"
        >
          {alerts.map((alert, idx) => {
            const key = `${alert.roundId}-${alert.kind}-${idx}`;
            return (
              <li key={key} className="home-attention-item">
                <div className="home-attention-main">
                  <span className="app-chip app-chip-pending home-attention-chip">
                    {KIND_LABELS[alert.kind] ?? alert.kind}
                  </span>
                  <span className="home-attention-round">
                    {alert.roundName}
                  </span>
                  <Link href={alert.target} className="home-attention-msg">
                    {alert.message}
                  </Link>
                </div>
                <div className="home-attention-actions">
                  {alert.action && (
                    <button
                      type="button"
                      className="app-button app-button-small"
                      disabled={sending !== null}
                      aria-busy={sending === key}
                      aria-label={`${ACTION_LABELS[alert.action]} ở đợt ${alert.roundName}`}
                      onClick={() => void remind(alert, key)}
                    >
                      {sending === key
                        ? 'Đang gửi…'
                        : ACTION_LABELS[alert.action]}
                    </button>
                  )}
                  <Link
                    href={alert.target}
                    className="app-button app-button-small"
                    aria-label={`Xử lý ${alert.message} ở đợt ${alert.roundName}`}
                  >
                    Xử lý
                  </Link>
                </div>
              </li>
            );
          })}
        </ul>
      )}
    </section>
  );
};

const FEED_LABELS: Record<OverviewFeedKind, string> = {
  LecturerSubmitted: 'GỬI ĐỀ TÀI',
  RegistrationCancelled: 'HỦY GHI DANH',
  ScoresComplete: 'ĐỦ ĐIỂM',
  ProposalRejected: 'TỪ CHỐI ĐỀ XUẤT',
};

const FEED_PREVIEW = 5;

// Khối "Mới cập nhật" của Trang chủ Giáo vụ (PDR-079, artboard TrangChu): chỉ
// sự kiện có thể dẫn tới việc của Giáo vụ; bấm dòng mở đúng chỗ trong trang đợt.
export const RecentUpdates: React.FC<{ feed: OverviewFeedItem[] }> = ({
  feed,
}) => {
  const [all, setAll] = useState(false);
  const shown = all ? feed : feed.slice(0, FEED_PREVIEW);
  return (
    <section className="app-card home-feed" aria-labelledby="home-feed-title">
      <div className="app-card-header">
        <h2 id="home-feed-title">Mới cập nhật</h2>
        <span className="app-muted">
          Chỉ những sự kiện có thể dẫn tới việc của giáo vụ. Bấm một dòng để mở
          đúng chỗ trong trang đợt.
        </span>
      </div>
      {feed.length === 0 ? (
        <p className="app-muted home-attention-empty">
          Không có cập nhật nào trong 7 ngày qua.
        </p>
      ) : (
        <>
          <ul className="home-feed-list" aria-label="Danh sách cập nhật mới">
            {shown.map((item, idx) => (
              <li key={`${item.kind}-${item.roundId}-${item.at}-${idx}`}>
                <Link href={item.target} className="home-feed-row">
                  <span className="app-chip home-attention-chip">
                    {FEED_LABELS[item.kind] ?? item.kind}
                  </span>
                  <span className="home-feed-main">
                    <span className="home-feed-text">{item.text}</span>
                    <span className="app-muted">{item.roundName}</span>
                  </span>
                  <time className="home-feed-time" dateTime={item.at}>
                    {formatVnDateTime(item.at)}
                  </time>
                </Link>
              </li>
            ))}
          </ul>
          {feed.length > FEED_PREVIEW && (
            <button
              type="button"
              className="app-button app-button-small home-feed-more"
              aria-expanded={all}
              onClick={() => setAll((v) => !v)}
            >
              {all
                ? 'Thu gọn'
                : `Xem thêm ${feed.length - FEED_PREVIEW} cập nhật`}
            </button>
          )}
        </>
      )}
    </section>
  );
};

interface RoundCardProps {
  round: Round;
  overview?: RoundOverview;
  today: string;
  role: UserRole;
  // Giáo vụ: thẻ là liên kết tới trang đợt; vai trò khác mở chi tiết ngay tại Trang chủ.
  href?: string;
  onOpen?: () => void;
}

const RoundCard: React.FC<RoundCardProps> = ({
  round,
  overview,
  today,
  role,
  href,
  onOpen,
}) => {
  const milestone = currentMilestone(round, today);
  const tasks =
    role === 'AcademicAffairs'
      ? deriveTasks(round, today).length
      : participantReminders(round, today).length;
  const progress = milestone ? milestoneProgress(milestone, today) : 0;
  const draft = round.status === 'Nháp';
  const needs = !draft && tasks > 0;
  const people = `${round.lecturerIds.length} giảng viên · ${round.studentIds.length} sinh viên`;
  const cardClass = `round-card${needs ? ' needs-action' : ''}`;
  const cardLabel = `Mở đợt ${round.program} ${shortName(round)}`;
  const body = (
    <>
      <span className="round-card-top">
        <span className="round-card-program">{round.program}</span>
        <span className={`round-card-status ${STATUS_CLASS[round.status]}`}>
          {round.status}
        </span>
      </span>
      <span className="round-card-title">
        <span className="round-card-name">{shortName(round)}</span>
        <span className="round-card-week">{weekLine(round, today)}</span>
      </span>
      {overview && (
        <span className="round-card-metrics" aria-label="Số liệu nhanh">
          <span className="round-card-metric-item">{`${overview.topicCount} đề tài`}</span>
          <span aria-hidden="true">·</span>
          <span className="round-card-metric-item">{`${overview.studentsWithGroup}/${overview.studentCount} SV có nhóm`}</span>
          <span aria-hidden="true">·</span>
          <span className="round-card-metric-item">{`${overview.topicsWithReviewer} đã phân công PB`}</span>
          <span aria-hidden="true">·</span>
          <span className="round-card-metric-item">
            {overview.topicsScored !== null
              ? `${overview.topicsScored} đã có điểm`
              : '—'}
          </span>
          <span aria-hidden="true">·</span>
          <span className="round-card-metric-item">
            {overview.topicsWithDeviation !== null
              ? `${overview.topicsWithDeviation} có lệch`
              : '—'}
          </span>
        </span>
      )}
      {round.status === 'Đang diễn ra' && (
        <span className="round-card-progress">
          <span className="round-card-now">
            {milestone
              ? `${milestone.name} · hạn ${formatDate(milestone.endDate).slice(0, 5)}`
              : 'Chưa có mốc đang diễn ra'}
          </span>
          <span className="progress-bar" aria-hidden="true">
            <span style={{ width: `${progress}%` }} />
          </span>
        </span>
      )}
      <span className="round-card-foot">
        <span>{draft ? 'Đang cấu hình mốc và người tham gia' : people}</span>
        <span className={`round-card-need${needs ? ' is-needed' : ''}`}>
          <span className="round-card-dot" aria-hidden="true" />
          {draft
            ? 'Chưa mở đợt'
            : tasks > 0
              ? role === 'AcademicAffairs'
                ? `${tasks} việc cần xử lý`
                : `${tasks} mốc sắp đến hạn`
              : role === 'AcademicAffairs'
                ? 'Không có việc cần xử lý'
                : 'Không có mốc sắp đến hạn'}
        </span>
      </span>
      <span className="round-card-open">
        Xem đợt
        <ArrowRight size={16} strokeWidth={1.8} aria-hidden="true" />
      </span>
    </>
  );
  return href ? (
    <Link className={cardClass} href={href} aria-label={cardLabel}>
      {body}
    </Link>
  ) : (
    <button
      type="button"
      className={cardClass}
      aria-label={cardLabel}
      onClick={onOpen}
    >
      {body}
    </button>
  );
};

const BackButton: React.FC<{ onClick: () => void }> = ({ onClick }) => (
  <button type="button" className="home-back" onClick={onClick}>
    <ArrowLeft size={16} strokeWidth={1.8} aria-hidden="true" />
    Tất cả đợt
  </button>
);

// Trang chủ ba vai trò (docs/DESIGN/03). Giáo vụ: thẻ đợt đi thẳng
// /giao-vu/dot/{id} (PDR-079); GV/SV vẫn xem đợt ngay tại đây qua ?dot=id.
export const RoundHomePage: React.FC<RoundHomePageProps> = ({
  roundService = defaultRoundService,
}) => {
  const { session } = useSession();
  const [dotId, setDotId] = useUrlParam('dot');
  const [rounds, setRounds] = useState<Round[]>([]);
  const [overview, setOverview] = useState<OverviewStatistics | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  // Đổi giữa danh sách thẻ và chi tiết: chuyển tiêu điểm tới h1 của màn mới.
  const headingRef = useRef<HTMLHeadingElement>(null);
  const previousDot = useRef(dotId);
  useEffect(() => {
    if (previousDot.current === dotId) return;
    previousDot.current = dotId;
    headingRef.current?.focus();
  }, [dotId, loading]);

  const load = useCallback(async () => {
    setLoading(true);
    setLoadError(null);
    try {
      const list = await roundService.list();
      setRounds(
        [...list].sort((a, b) => STATUS_RANK[a.status] - STATUS_RANK[b.status]),
      );
    } catch (err: unknown) {
      setLoadError(
        err instanceof Error && err.message
          ? err.message
          : 'Không tải được danh sách đợt.',
      );
    } finally {
      setLoading(false);
    }
  }, [roundService]);

  useEffect(() => {
    void load();
  }, [load]);

  const today = roundService.today;
  const user = session.status === 'authenticated' ? session.user : null;
  const role = user?.role;
  const staff = role === 'AcademicAffairs';

  useEffect(() => {
    if (!staff) return;
    let active = true;
    roundService
      .getOverview()
      .then((data) => {
        if (active) setOverview(data);
      })
      .catch(() => {
        // fallback an toàn nếu overview lỗi
      });
    return () => {
      active = false;
    };
  }, [roundService, staff]);

  const lecturer = role === 'Lecturer';
  const [lecturerHome, setLecturerHome] = useState<LecturerHome | null>(null);
  const [lecturerHomeError, setLecturerHomeError] = useState(false);
  useEffect(() => {
    if (!lecturer) return;
    let active = true;
    roundService
      .getLecturerHome()
      .then((data) => {
        if (active) setLecturerHome(data);
      })
      .catch(() => {
        if (active) setLecturerHomeError(true);
      });
    return () => {
      active = false;
    };
  }, [roundService, lecturer]);

  const visibleRounds = rounds.filter(
    (r) =>
      staff ||
      (r.status !== 'Nháp' &&
        (role === 'Student'
          ? r.studentIds.includes(user!.id)
          : role === 'Lecturer' && r.lecturerIds.includes(user!.id))),
  );
  const selected =
    dotId && !staff ? visibleRounds.find((r) => r.id === dotId) : undefined;
  const name = session.status === 'authenticated' ? session.user.fullName : '';

  if (loading)
    return (
      <p role="status" className="app-muted">
        Đang tải các đợt...
      </p>
    );

  if (loadError)
    return (
      <section className="status-state" role="alert">
        <h2>Không tải được danh sách</h2>
        <p>{loadError}</p>
        <button
          type="button"
          className="app-button"
          onClick={() => void load()}
        >
          Thử lại
        </button>
      </section>
    );

  if (dotId && !staff && !selected)
    return (
      <>
        <StatusState
          variant="notFound"
          title="Không tìm thấy đợt"
          description="Đợt không tồn tại hoặc đã bị xóa."
        />
        <div>
          <BackButton onClick={() => setDotId(null)} />
        </div>
      </>
    );

  if (selected) {
    const reminders = participantReminders(selected, today);
    const actionHrefs =
      role === 'Student' || role === 'Lecturer'
        ? PARTICIPANT_ACTIONS[role]
        : undefined;
    return (
      <>
        <TopbarContent>
          <BackButton onClick={() => setDotId(null)} />
          <span className="home-period">
            Đợt <span className="home-period-chip">{selected.name}</span>
          </span>
          <span className="home-period-hint">
            {STATUS_HINT[selected.status]}
          </span>
        </TopbarContent>

        <div className="app-page-heading">
          <div className="app-heading-row">
            <h1 ref={headingRef} tabIndex={-1}>
              Chào {name}
            </h1>
          </div>
          <p>{weekLine(selected, today)}</p>
        </div>

        <section aria-label="Việc sắp đến hạn">
          {reminders.length === 0 ? (
            <p className="app-muted">
              Không có mốc nào sắp đến hạn trong 7 ngày tới.
            </p>
          ) : (
            <ul className="todo-grid">
              {reminders.map((m, index) => {
                const href = actionHrefs?.[m.key];
                const content = (
                  <>
                    <span className="todo-card-top">
                      <span className="todo-card-kind">TIẾN ĐỘ</span>
                      <span className="todo-card-when">Sắp đến hạn</span>
                    </span>
                    <span className="todo-card-title">
                      Mốc “{m.name}” kết thúc{' '}
                      {m.daysLeft === 0 ? 'hôm nay' : `sau ${m.daysLeft} ngày`}.
                    </span>
                    <span className="todo-card-sub">
                      {href
                        ? 'Mở màn hình liên quan để kiểm tra.'
                        : 'Xem tiến độ đợt bên dưới.'}
                    </span>
                  </>
                );
                return (
                  <li key={m.key}>
                    {href ? (
                      <Link
                        className={`todo-card${index === 0 ? ' is-first' : ''}`}
                        href={href}
                      >
                        {content}
                      </Link>
                    ) : (
                      <div
                        className={`todo-card${index === 0 ? ' is-first' : ''}`}
                      >
                        {content}
                      </div>
                    )}
                  </li>
                );
              })}
            </ul>
          )}
        </section>

        <NoticeBoard
          roundId={selected.id}
          roundService={roundService}
          composeHref={null}
        />

        <section className="app-card" aria-labelledby="round-gantt-title">
          <div className="app-card-header">
            <h2 id="round-gantt-title">Tiến độ đợt</h2>
          </div>
          <RoundGantt
            round={selected}
            today={today}
            actionHref={(key) =>
              selected.milestones.some(
                (m) =>
                  m.key === key && milestoneStatus(m, today) === 'Đang diễn ra',
              )
                ? actionHrefs?.[key as MilestoneKey]
                : undefined
            }
            actionLabel="Thao tác"
          />
        </section>
      </>
    );
  }

  const running = visibleRounds.filter(
    (r) => r.status === 'Đang diễn ra',
  ).length;
  const drafts = visibleRounds.filter((r) => r.status === 'Nháp').length;
  const ended = visibleRounds.length - running - drafts;
  const counts = [
    `${running} đang diễn ra`,
    ...(staff ? [`${drafts} nháp`] : []),
    ...(ended > 0 ? [`${ended} đã kết thúc`] : []),
  ].join(', ');

  return (
    <>
      <div className="app-page-heading">
        <h1 ref={headingRef} tabIndex={-1}>
          Chào {name}
        </h1>
        <p className="home-intro">
          {staff
            ? `Bạn quản lý ${visibleRounds.length}`
            : `Bạn tham gia ${visibleRounds.length}`}{' '}
          đợt khóa luận ({counts}).{' '}
          {staff
            ? 'Chọn một đợt để mở trang quản lý của đợt đó.'
            : 'Chọn một đợt để xem việc sắp đến hạn, bảng thông báo và tiến độ của đợt đó.'}
        </p>
      </div>
      {staff && (
        <AttentionList
          alerts={overview?.alerts ?? []}
          roundService={roundService}
        />
      )}
      {staff && <RecentUpdates feed={overview?.feed ?? []} />}
      {lecturer && lecturerHomeError && (
        <p role="alert" className="app-muted">
          Không tải được việc cần làm và lịch hội đồng. Tải lại trang để thử
          lại.
        </p>
      )}
      {lecturer && lecturerHome && (
        <>
          <LecturerHomeSections home={lecturerHome} today={today} />
          {lecturerHome.rounds.map((r) => (
            <React.Fragment key={r.roundId}>
              {lecturerHome.rounds.length > 1 && (
                <p className="app-muted">Thông báo của đợt {r.name}</p>
              )}
              <NoticeBoard
                roundId={r.roundId}
                roundService={roundService}
                composeHref={null}
              />
            </React.Fragment>
          ))}
        </>
      )}
      {visibleRounds.length === 0 ? (
        <section className="status-state app-empty">
          <h2>Chưa có đợt nào</h2>
          <p>
            {staff
              ? 'Tạo đợt khóa luận đầu tiên để bắt đầu.'
              : 'Bạn chưa được phân công vào đợt khóa luận nào đã mở.'}
          </p>
          {staff && (
            <Link className="status-state-action" href="/giao-vu/dot">
              Đến danh sách đợt
            </Link>
          )}
        </section>
      ) : (
        <section className="round-grid" aria-label="Các đợt khóa luận">
          {visibleRounds.map((r) => (
            <RoundCard
              key={r.id}
              round={r}
              overview={overview?.rounds.find((o) => o.roundId === r.id)}
              today={today}
              role={role ?? 'AcademicAffairs'}
              href={
                staff
                  ? manageHref(r.id)
                  : role === 'Lecturer'
                    ? `/gv/dot/${encodeURIComponent(r.id)}`
                    : undefined
              }
              onOpen={
                staff || role === 'Lecturer' ? undefined : () => setDotId(r.id)
              }
            />
          ))}
        </section>
      )}
      {staff && (
        <p className="home-note">
          Đợt Nháp chỉ giáo vụ thấy. Giảng viên và sinh viên thấy đợt sau khi
          bạn mở đợt.
        </p>
      )}
    </>
  );
};
