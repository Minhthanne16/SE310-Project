'use client';

import React, { useCallback, useEffect, useRef, useState } from 'react';
import Link from 'next/link';
import { usePathname, useRouter } from 'next/navigation';
import { ChevronLeft } from 'lucide-react';
import '@/features/rounds/rounds.css';
import { StatusState } from '@/components/ui/StatusState';
import { NoticeBoard } from '@/features/rounds/components/NoticeBoard';
import { RoundMembersTab } from '@/features/rounds/components/RoundMembersTab';
import { RoundStatusPill } from '@/features/rounds/components/RoundChips';
import { RoundGantt } from '@/features/rounds/components/RoundGantt';
import {
  RoundNotFoundError,
  roundService as defaultRoundService,
  type RoundService,
} from '@/features/rounds/services/roundService';
import type { RoundMemberService } from '@/features/rounds/services/roundMemberService';
import { useOptionalStudentContext } from '@/features/student-home/StudentContextProvider';
import { usableTopic } from '@/features/student-home/studentContextData';
import { ReservationInvites } from '@/features/topics/components/ReservationInvites';
import type { ReservationService } from '@/features/topics/components/ReservationInvites';
import { StudentProposalsPage } from '@/features/topics/components/StudentProposalsPage';
import { StudentTopicsPage } from '@/features/topics/components/StudentTopicsPage';
import {
  studentProposalService as defaultProposalService,
  studentTopicService as defaultTopicService,
  type StudentProposalService,
  type StudentTopicService,
} from '@/features/topics/services/topicApiService';
import { useUrlParam } from '@/lib/useUrlParam';
import type { Round } from '@/types/round';
import type { MyRegistration } from '@/types/topic';

type StudentRoundTab = 'tong-quan' | 'de-tai' | 'de-xuat' | 'thanh-vien';

const TABS: { id: StudentRoundTab; label: string }[] = [
  { id: 'tong-quan', label: 'Tổng quan' },
  { id: 'de-tai', label: 'Đề tài' },
  { id: 'de-xuat', label: 'Đề xuất của tôi' },
  { id: 'thanh-vien', label: 'Thành viên' },
];

const isTab = (value: string | null): value is StudentRoundTab =>
  TABS.some((t) => t.id === value);

// Mốc nào dẫn vào không gian đề tài khi nhóm đã có đề tài (PDR-089).
const WORKSPACE_MILESTONES = ['outline', 'midterm', 'final', 'finalize'];

interface StudentRoundPageProps {
  roundId: string;
  roundService?: RoundService;
  topicService?: StudentTopicService;
  proposalService?: StudentProposalService;
  memberService?: RoundMemberService;
  reservationService?: ReservationService;
}

// Trang đợt của Sinh viên /sv/dot/{id} (PDR-089): bốn tab, đợt gắn sẵn cho mọi thao tác.
// Máy chủ chỉ trả đợt bạn tham gia (404 nếu không).
export const StudentRoundPage: React.FC<StudentRoundPageProps> = ({
  roundId,
  roundService = defaultRoundService,
  topicService = defaultTopicService,
  proposalService = defaultProposalService,
  memberService,
  reservationService,
}) => {
  const router = useRouter();
  const pathname = usePathname() ?? '';
  const studentContext = useOptionalStudentContext();
  const [tabParam, setTabParam] = useUrlParam('tab');
  const [moi, setMoi] = useUrlParam('moi');
  const [round, setRound] = useState<Round | null>(null);
  const [registration, setRegistration] = useState<MyRegistration | null>(null);
  const [registrationLoaded, setRegistrationLoaded] = useState(false);
  const [notFound, setNotFound] = useState(false);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [listVersion, setListVersion] = useState(0);
  const tabRefs = useRef<
    Partial<Record<StudentRoundTab, HTMLButtonElement | null>>
  >({});

  const loadRegistration = useCallback(
    () =>
      topicService
        .myRegistration(roundId)
        .then(setRegistration)
        .catch(() => setRegistration(null))
        .finally(() => setRegistrationLoaded(true)),
    [topicService, roundId],
  );

  useEffect(() => {
    let cancelled = false;
    setRound(null);
    setNotFound(false);
    setLoadError(null);
    setRegistration(null);
    setRegistrationLoaded(false);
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
    void loadRegistration();
    return () => {
      cancelled = true;
    };
  }, [roundService, roundId, loadRegistration]);

  const defaultTab: StudentRoundTab = registration?.registrationOpen
    ? 'de-tai'
    : 'tong-quan';
  const tab: StudentRoundTab = isTab(tabParam) ? tabParam : defaultTab;

  // Chưa biết đăng ký đang mở hay không thì chưa chọn tab mặc định để khỏi nháy sai tab.
  const tabReady = isTab(tabParam) || registrationLoaded;

  // Luôn ghi ?tab= để liên kết và nút Quay lại không phụ thuộc tab mặc định.
  const selectTab = (id: StudentRoundTab) => setTabParam(id, 'replace');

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
        action={{ href: '/', label: '← Về trang chủ' }}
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

  const topic = usableTopic(registration);
  const workspaceHref = (key: string) => {
    if (key === 'topicRegistration') return '?tab=de-tai';
    if (topic && WORKSPACE_MILESTONES.includes(key))
      return `/de-tai/${topic.id}?tab=hoat-dong`;
    return undefined;
  };

  return (
    <div className="rnd-stack-18">
      <nav aria-label="Đường dẫn" className="rnd-crumbs">
        <Link href="/">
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
            {round.program} · {round.periodLabel}
          </span>
        </div>
      </div>

      {topic && (
        <div role="note" className="rnd-note rnd-note-info">
          <p>
            Đề tài của nhóm: {topic.code} · {topic.title}
          </p>
          <Link
            href={`/de-tai/${topic.id}`}
            className="app-button app-button-small"
          >
            Mở không gian đề tài
          </Link>
        </div>
      )}

      <div role="tablist" aria-label="Nội dung đợt" className="rnd-tabs">
        {TABS.map((t, i) => (
          <button
            key={t.id}
            ref={(el) => {
              tabRefs.current[t.id] = el;
            }}
            type="button"
            role="tab"
            id={`sv-round-tab-${t.id}`}
            aria-selected={tab === t.id}
            aria-controls="sv-round-panel"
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
        id="sv-round-panel"
        aria-labelledby={`sv-round-tab-${tab}`}
        className="rnd-panel"
      >
        {!tabReady && (
          <p role="status" className="app-muted">
            Đang tải...
          </p>
        )}
        {tabReady && tab === 'tong-quan' && (
          <div className="rnd-stack-18">
            <RoundGantt
              round={round}
              today={roundService.today}
              heading={`Tiến độ đợt · ${round.name}`}
              actionHref={workspaceHref}
              actionLabel="Mở"
            />
            <NoticeBoard
              roundId={round.id}
              roundService={roundService}
              showMine={false}
              title="Thông báo của đợt"
            />
          </div>
        )}
        {tabReady && tab === 'de-tai' && (
          <div className="rnd-stack-18">
            <ReservationInvites
              roundId={round.id}
              service={reservationService}
              onChanged={() => {
                setListVersion((n) => n + 1);
                void loadRegistration();
                void studentContext?.refresh();
              }}
            />
            <StudentTopicsPage
              service={topicService}
              round={round}
              embedded
              reloadKey={listVersion}
              onPropose={
                topic
                  ? undefined
                  : () => router.push(`${pathname}?tab=de-xuat&moi=1`)
              }
            />
          </div>
        )}
        {tabReady && tab === 'de-xuat' && (
          <StudentProposalsPage
            service={proposalService}
            round={round}
            embedded
            showInvites={false}
            groupHasTopic={!!topic}
            openCreate={moi === '1'}
            onCreateOpened={() => setMoi(null, 'replace')}
          />
        )}
        {tabReady && tab === 'thanh-vien' && (
          <RoundMembersTab roundId={round.id} service={memberService} />
        )}
      </div>
    </div>
  );
};
