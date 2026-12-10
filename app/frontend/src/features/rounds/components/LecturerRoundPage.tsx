'use client';

import React, { useEffect, useRef, useState } from 'react';
import Link from 'next/link';
import { ChevronLeft, Search } from 'lucide-react';
import '@/features/rounds/rounds.css';
import { StatusState } from '@/components/ui/StatusState';
import { useSession } from '@/features/auth/session/SessionProvider';
import { NoticePanel } from '@/features/notices/components/NoticePanel';
import type { NoticeService } from '@/features/notices/services/noticeService';
import { RoundStatusPill } from '@/features/rounds/components/RoundChips';
import { RoundGantt } from '@/features/rounds/components/RoundGantt';
import { formatDate } from '@/features/rounds/roundUtils';
import {
  RoundNotFoundError,
  roundService as defaultRoundService,
  type RoundService,
} from '@/features/rounds/services/roundService';
import {
  STUDENT_STATE_LABEL,
  roundStudentService as defaultStudentService,
  type RoundStudentBoard,
  type RoundStudentService,
} from '@/features/rounds/services/roundStudentService';
import { LecturerProposalsPage } from '@/features/topics/components/LecturerProposalsPage';
import { LecturerTopicsPage } from '@/features/topics/components/LecturerTopicsPage';
import {
  lecturerTopicService,
  type LecturerTopicService,
} from '@/features/topics/services/topicApiService';
import { useUrlParam } from '@/lib/useUrlParam';
import type { Round } from '@/types/round';
import type { LecturerTopicList } from '@/types/topic';

type LecturerRoundTab =
  'tong-quan' | 'de-tai' | 'sinh-vien' | 'de-xuat' | 'thong-bao';

const TABS: { id: LecturerRoundTab; label: string }[] = [
  { id: 'tong-quan', label: 'Tổng quan' },
  { id: 'de-tai', label: 'Đề tài của tôi' },
  { id: 'sinh-vien', label: 'Sinh viên' },
  { id: 'de-xuat', label: 'Đề xuất từ SV' },
  { id: 'thong-bao', label: 'Thông báo' },
];

const isTab = (value: string | null): value is LecturerRoundTab =>
  TABS.some((t) => t.id === value);

const STUDENT_PAGE = 50;

const STATE_CHIP: Record<string, string> = {
  NoGroup: 'app-chip-pending',
  Reserved: 'app-chip-info',
  InGroup: 'app-chip-active',
};

interface LecturerRoundPageProps {
  roundId: string;
  roundService?: RoundService;
  topicService?: LecturerTopicService;
  studentService?: RoundStudentService;
  noticeService?: NoticeService;
}

// Trang đợt của Giảng viên /gv/dot/{id} (PDR-079, artboard GV-ChiTietDot): năm
// tab, đợt gắn sẵn cho mọi thao tác. Máy chủ chỉ trả đợt bạn tham gia (404 nếu không).
export const LecturerRoundPage: React.FC<LecturerRoundPageProps> = ({
  roundId,
  roundService = defaultRoundService,
  topicService = lecturerTopicService,
  studentService = defaultStudentService,
  noticeService,
}) => {
  const { session } = useSession();
  const me = session.status === 'authenticated' ? session.user.id : '';
  const [tabParam, setTabParam] = useUrlParam('tab');
  const tab: LecturerRoundTab = isTab(tabParam) ? tabParam : 'tong-quan';
  const [round, setRound] = useState<Round | null>(null);
  const [notFound, setNotFound] = useState(false);
  const [loadError, setLoadError] = useState<string | null>(null);
  const tabRefs = useRef<
    Partial<Record<LecturerRoundTab, HTMLButtonElement | null>>
  >({});

  useEffect(() => {
    let cancelled = false;
    setRound(null);
    setNotFound(false);
    setLoadError(null);
    roundService
      .get(roundId)
      .then((r) => {
        if (!cancelled) setRound(r);
      })
      .catch((err: unknown) => {
        if (cancelled) return;
        if (err instanceof RoundNotFoundError) setNotFound(true);
        else
          setLoadError(
            err instanceof Error && err.message
              ? err.message
              : 'Không tải được đợt.',
          );
      });
    return () => {
      cancelled = true;
    };
  }, [roundService, roundId]);

  const selectTab = (id: LecturerRoundTab) =>
    setTabParam(id === 'tong-quan' ? null : id, 'replace');

  const onTabKey = (e: React.KeyboardEvent, index: number) => {
    let next = -1;
    if (e.key === 'ArrowRight') next = (index + 1) % TABS.length;
    else if (e.key === 'ArrowLeft')
      next = (index - 1 + TABS.length) % TABS.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = TABS.length - 1;
    if (next < 0) return;
    e.preventDefault();
    selectTab(TABS[next].id);
    tabRefs.current[TABS[next].id]?.focus();
  };

  if (notFound)
    return (
      <StatusState
        variant="notFound"
        title="Không tìm thấy đợt"
        description="Đợt không tồn tại hoặc bạn không tham gia đợt này."
        action={{ href: '/gv', label: '← Về Trang chủ' }}
      />
    );
  if (loadError)
    return (
      <section className="status-state" role="alert">
        <h2>Không tải được đợt</h2>
        <p>{loadError}</p>
      </section>
    );
  if (!round)
    return (
      <p role="status" className="app-muted">
        Đang tải đợt...
      </p>
    );

  const myRole = round.lecturerRoles?.find((r) => r.userId === me);
  const roles = [
    myRole?.isSupervisor && 'Hướng dẫn',
    myRole?.isReviewer && 'Phản biện',
    myRole?.isCommittee && 'Hội đồng',
  ].filter(Boolean) as string[];

  return (
    <div className="rnd-stack-18">
      <nav aria-label="Đường dẫn" className="rnd-crumbs">
        <Link href="/gv">
          <ChevronLeft size={16} strokeWidth={2} aria-hidden="true" />
          Trang chủ
        </Link>
        <span aria-hidden="true">/</span>
        <span aria-current="page">{round.name}</span>
      </nav>

      <div className="rnd-detail-head">
        <div className="rnd-head-text">
          <span className="rnd-detail-title">
            <h1>{round.name}</h1>
            <RoundStatusPill status={round.status} />
          </span>
          <span className="rnd-meta">
            {round.program} · {round.periodLabel} · vai trò của bạn:{' '}
            {roles.length ? roles.join(', ') : 'chưa được gán'}
          </span>
        </div>
      </div>

      <div role="tablist" aria-label="Nội dung đợt" className="rnd-tabs">
        {TABS.map((t, i) => (
          <button
            key={t.id}
            ref={(el) => {
              tabRefs.current[t.id] = el;
            }}
            type="button"
            role="tab"
            id={`gv-round-tab-${t.id}`}
            aria-selected={tab === t.id}
            aria-controls="gv-round-panel"
            tabIndex={tab === t.id ? 0 : -1}
            className="rnd-tab"
            onClick={() => selectTab(t.id)}
            onKeyDown={(e) => onTabKey(e, i)}
          >
            {t.label}
          </button>
        ))}
      </div>

      <div
        role="tabpanel"
        id="gv-round-panel"
        aria-labelledby={`gv-round-tab-${tab}`}
        className="rnd-panel"
      >
        {tab === 'tong-quan' && (
          <OverviewTab
            round={round}
            roles={roles}
            today={roundService.today}
            topicService={topicService}
          />
        )}
        {tab === 'de-tai' && (
          <LecturerTopicsPage roundId={round.id} service={topicService} />
        )}
        {tab === 'sinh-vien' &&
          (myRole?.isSupervisor === false ? (
            <p role="note" className="app-lock-note">
              Chỉ giảng viên hướng dẫn của đợt xem được danh sách sinh viên.
            </p>
          ) : (
            <StudentsTab roundId={round.id} service={studentService} />
          ))}
        {tab === 'de-xuat' && <LecturerProposalsPage roundId={round.id} />}
        {tab === 'thong-bao' && (
          <NoticePanel mode="lecturer" round={round} service={noticeService} />
        )}
      </div>
    </div>
  );
};

// Tab Tổng quan: hạn gửi đề tài, số đề tài của bạn so với mức, vai trò, Gantt chỉ đọc.
const OverviewTab: React.FC<{
  round: Round;
  roles: string[];
  today: string;
  topicService: LecturerTopicService;
}> = ({ round, roles, today, topicService }) => {
  const [mine, setMine] = useState<LecturerTopicList | null>(null);
  useEffect(() => {
    let cancelled = false;
    topicService
      .listMine(round.id)
      .then((list) => {
        if (!cancelled) setMine(list);
      })
      .catch(() => {
        if (!cancelled) setMine(null);
      });
    return () => {
      cancelled = true;
    };
  }, [topicService, round.id]);
  const submit = round.milestones.find((m) => m.key === 'topicSubmission');
  const range =
    round.lecturerLoadMin || round.lecturerLoadMax
      ? `mức ${round.lecturerLoadMin}–${round.lecturerLoadMax}`
      : 'chưa đặt mức';
  return (
    <div className="rnd-stack-18">
      <section
        className="gv-round-summary"
        aria-label="Tóm tắt của bạn trong đợt"
      >
        <div className="app-card gv-round-stat">
          <span className="gv-round-stat-label">Giảng viên gửi đề tài</span>
          <b>
            {submit
              ? `${formatDate(submit.startDate)} – ${formatDate(submit.endDate)}`
              : 'Chưa đặt ngày'}
          </b>
        </div>
        <div className="app-card gv-round-stat">
          <span className="gv-round-stat-label">Đề tài của bạn · {range}</span>
          <b>{mine ? `${mine.load.count} đề tài` : '—'}</b>
        </div>
        <div className="app-card gv-round-stat">
          <span className="gv-round-stat-label">Vai trò của bạn trong đợt</span>
          <b>{roles.length ? roles.join(', ') : 'Chưa được gán'}</b>
        </div>
      </section>
      <RoundGantt
        round={round}
        today={today}
        heading={`Tiến độ đợt · ${round.name}`}
      />
    </div>
  );
};

// Tab Sinh viên: sinh viên của đợt và trạng thái nhóm (PDR-079); nhóm của GV khác chỉ ghi "Đã có nhóm".
const StudentsTab: React.FC<{
  roundId: string;
  service: RoundStudentService;
}> = ({ roundId, service }) => {
  const [search, setSearch] = useState('');
  const [query, setQuery] = useState('');
  const [board, setBoard] = useState<RoundStudentBoard | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [offset, setOffset] = useState(0);

  const [reload, setReload] = useState(0);

  // Phản hồi về muộn của lượt tìm cũ (hoặc đợt cũ, tab đã đóng) không được ghi đè (QA-06).
  useEffect(() => {
    let cancelled = false;
    setError(null);
    setBoard(null);
    service
      .list(roundId, { search: query, limit: STUDENT_PAGE, offset })
      .then((result) => {
        if (!cancelled) setBoard(result);
      })
      .catch((err: unknown) => {
        if (!cancelled)
          setError(
            err instanceof Error && err.message
              ? err.message
              : 'Không tải được sinh viên.',
          );
      });
    return () => {
      cancelled = true;
    };
  }, [service, roundId, query, offset, reload]);

  useEffect(() => {
    const id = setTimeout(() => {
      setOffset(0);
      setQuery(search);
    }, 300);
    return () => clearTimeout(id);
  }, [search]);

  return (
    <section className="rnd-stack-18" aria-label="Sinh viên trong đợt">
      <div
        className="rnd-people-tools"
        role="search"
        aria-label="Tìm sinh viên"
      >
        <div className="rnd-people-search">
          <Search size={20} aria-hidden="true" />
          <label htmlFor="gv-round-student-q" className="app-visually-hidden">
            Tìm sinh viên
          </label>
          <input
            id="gv-round-student-q"
            type="search"
            placeholder="Tìm theo mã hoặc tên sinh viên"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
        </div>
      </div>
      {error ? (
        <div role="alert" className="rnd-note rnd-note-bad">
          <p>{error}</p>
          <button
            type="button"
            className="app-button app-button-small"
            onClick={() => setReload((n) => n + 1)}
          >
            Thử lại
          </button>
        </div>
      ) : board === null ? (
        <p role="status" className="app-muted">
          Đang tải sinh viên...
        </p>
      ) : (
        <>
          <div className="app-table-scroll">
            <table className="app-table" aria-label="Sinh viên của đợt">
              <thead>
                <tr>
                  <th scope="col">Sinh viên</th>
                  <th scope="col">Lớp</th>
                  <th scope="col">Trạng thái</th>
                  <th scope="col">Nhóm và đề tài</th>
                </tr>
              </thead>
              <tbody>
                {board.items.map((s) => (
                  <tr key={s.id}>
                    <td>
                      <b>{s.name}</b>
                      <span className="app-muted"> · {s.code}</span>
                    </td>
                    <td>{s.unit || '—'}</td>
                    <td>
                      <span className={`app-chip ${STATE_CHIP[s.state] ?? ''}`}>
                        {STUDENT_STATE_LABEL[s.state] ?? s.state}
                      </span>
                    </td>
                    <td>
                      {s.topicCode
                        ? `Nhóm bạn hướng dẫn · ${s.topicCode}`
                        : s.state === 'InGroup'
                          ? 'Đã có nhóm'
                          : '—'}
                    </td>
                  </tr>
                ))}
                {board.items.length === 0 && (
                  <tr>
                    <td colSpan={4} className="rnd-empty-cell">
                      Không có sinh viên nào khớp.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
          <div className="gv-round-pager">
            <span className="app-muted">
              {board.total === 0
                ? '0 sinh viên'
                : `${offset + 1}–${offset + board.items.length} / ${board.total} sinh viên · tối đa ${board.maxGroupSize} sinh viên mỗi nhóm`}
            </span>
            <span className="rnd-actions">
              <button
                type="button"
                className="app-button app-button-small"
                disabled={offset === 0}
                onClick={() => setOffset(Math.max(0, offset - STUDENT_PAGE))}
              >
                Trang trước
              </button>
              <button
                type="button"
                className="app-button app-button-small"
                disabled={offset + board.items.length >= board.total}
                onClick={() => setOffset(offset + STUDENT_PAGE)}
              >
                Trang sau
              </button>
            </span>
          </div>
        </>
      )}
    </section>
  );
};
