'use client';

import { InfoTip } from '@/components/ui/InfoTip';
import React, { useCallback, useEffect, useState } from 'react';
import '@/features/scores/scores.css';
import { ScoreCard } from '@/features/scores/components/ScoreCard';
import {
  type ScoreService,
  scoreService,
} from '@/features/scores/services/scoreService';
import { ROLE_LABEL, entryOf, formatScore } from '@/features/scores/scoreSheet';
import type { OutlineViewerRole } from '@/types/outline';
import type { ScoreBoard, ScoreRole, TopicResult } from '@/types/score';
import { SCORE_ROLES } from '@/types/topic';
import type { TopicDetailDto } from '@/types/topic';
import { formatScore as formatTotal } from '@/lib/number';

interface ScoresTabProps {
  topic: TopicDetailDto;
  viewerRole: OutlineViewerRole;
  service?: ScoreService;
}

export const ScoresTab: React.FC<ScoresTabProps> = ({
  topic,
  viewerRole,
  service = scoreService,
}) => {
  const isStudent = viewerRole === 'member';
  const isCompleted = topic.status === 'Đã hoàn tất';

  if (isStudent) {
    return (
      <div
        id="wsp-tabpanel-diem-so"
        role="tabpanel"
        aria-labelledby="wsp-tab-diem-so"
      >
        <section className="app-card wsp-score-card">
          <div className="wsp-score-card-header">
            <h2 className="wsp-score-card-title">Kết quả</h2>
            <span
              className={`app-chip ${
                isCompleted ? 'app-chip-active' : 'app-chip-pending'
              }`}
            >
              {isCompleted ? 'Đã công bố' : 'Chưa công bố'}
            </span>
          </div>

          <div className="wsp-score-card-content">
            {isCompleted ? (
              <StudentResultView topicId={topic.id} service={service} />
            ) : (
              <p>
                Điểm hướng dẫn, phản biện, hội đồng và điểm tổng kết hiển thị
                sau khi giáo vụ công bố kết quả.
              </p>
            )}
          </div>
        </section>
      </div>
    );
  }

  return (
    <StaffScores topic={topic} viewerRole={viewerRole} service={service} />
  );
};

type BoardState =
  | { kind: 'loading' }
  | { kind: 'error'; message: string }
  | { kind: 'ready'; board: ScoreBoard };

const ROLE_NOTE: Partial<Record<OutlineViewerRole, string>> = {
  supervisor:
    'Bạn đang xem với vai trò giảng viên hướng dẫn. Ba phần chấm diễn ra song song, mỗi người chỉ nhập phiếu của mình.',
  reviewer:
    'Bạn đang xem với vai trò giảng viên phản biện. Phiếu phản biện mở khi nhóm đã nộp báo cáo cuối kỳ.',
  council:
    'Bạn đang xem với vai trò thành viên hội đồng. Thư ký nhập điểm cho cả chủ tịch và thư ký; chủ tịch chỉ sửa khi điểm hội đồng lệch.',
};

const SCORE_ORDER: ScoreRole[] = [
  'Supervisor',
  'Reviewer',
  'Chair',
  'Secretary',
];

// Góc nhìn Giảng viên và Giáo vụ: phiếu theo từng Sinh viên (P07-S01). Quyền nhập lấy từ API, không từ viewerRole,
// vì một GV có thể vừa phản biện vừa ngồi hội đồng của cùng đề tài (PDR-063).
const StaffScores: React.FC<{
  topic: TopicDetailDto;
  viewerRole: OutlineViewerRole;
  service: ScoreService;
}> = ({ topic, viewerRole, service }) => {
  const [state, setState] = useState<BoardState>({ kind: 'loading' });

  const load = useCallback(async () => {
    try {
      setState({ kind: 'ready', board: await service.get(topic.id) });
    } catch (err) {
      setState({
        kind: 'error',
        message:
          err instanceof Error && err.message
            ? err.message
            : 'Không tải được phiếu điểm.',
      });
    }
  }, [service, topic.id]);

  useEffect(() => {
    void load();
  }, [load]);

  const roleNoteText =
    ROLE_NOTE[viewerRole] ?? 'Bạn đang xem với vai trò giáo vụ, chỉ xem.';

  return (
    <div
      id="wsp-tabpanel-diem-so"
      role="tabpanel"
      aria-labelledby="wsp-tab-diem-so"
    >
      <div role="note" className="wsp-role-banner">
        <span className="wsp-role-banner-text">{roleNoteText}</span>
        <span className="wsp-role-banner-badge">SINH VIÊN KHÔNG THẤY</span>
      </div>

      {state.kind === 'loading' && (
        <p role="status" className="app-muted">
          Đang tải phiếu điểm…
        </p>
      )}
      {state.kind === 'error' && (
        <section className="status-state" role="alert">
          <h2>Không tải được phiếu điểm</h2>
          <p>{state.message}</p>
          <button
            type="button"
            className="app-button"
            onClick={() => {
              setState({ kind: 'loading' });
              void load();
            }}
          >
            Thử lại
          </button>
        </section>
      )}
      {state.kind === 'ready' && (
        <div className="wsp-scores-cards">
          {(['supervisor', 'reviewer', 'council'] as const).map((kind) => (
            <ScoreCard
              key={kind}
              kind={kind}
              board={state.board}
              service={service}
              onBoardChange={(board) => setState({ kind: 'ready', board })}
            />
          ))}

          <section className="app-card wsp-total-scores-card">
            <div className="app-title-row">
              <h2 className="wsp-score-card-title">
                Bốn điểm thành phần · theo từng sinh viên
              </h2>
              <InfoTip label="Giải thích công thức điểm">
                Điểm khóa luận tính theo hệ số cấu hình của đợt, chỉ khi đủ 4
                điểm.
              </InfoTip>
            </div>
            <div className="wsp-member-scores-list">
              {state.board.students.length > 0 ? (
                state.board.students.map((student) => (
                  <div key={student.id} className="wsp-member-score-row">
                    <span className="wsp-member-score-name">
                      {student.name} ({student.code})
                    </span>
                    <span className="wsp-member-score-status scr-member-scores">
                      {SCORE_ORDER.map((role) => (
                        <span key={role}>
                          {ROLE_LABEL[role]}{' '}
                          {formatScore(
                            entryOf(state.board, student.id, role)?.sheet
                              ?.score,
                          )}
                        </span>
                      ))}
                      {student.deviatedRoles.length > 0 && (
                        <span className="app-chip app-chip-error">
                          Lệch:{' '}
                          {student.deviatedRoles
                            .map((r) => ROLE_LABEL[r])
                            .join(', ')}
                        </span>
                      )}
                    </span>
                  </div>
                ))
              ) : (
                <p className="wsp-score-card-content">Chưa có sinh viên.</p>
              )}
            </div>
          </section>
        </div>
      )}
    </div>
  );
};

type ResultState =
  | { kind: 'loading' }
  | { kind: 'error'; message: string }
  | { kind: 'ready'; result: TopicResult };

// Sinh viên chỉ thấy dòng điểm của mình sau khi cả đề tài được công bố (P07-S03); máy chủ lọc theo người xem.
const StudentResultView: React.FC<{
  topicId: string;
  service: ScoreService;
}> = ({ topicId, service }) => {
  const [state, setState] = useState<ResultState>({ kind: 'loading' });

  useEffect(() => {
    let alive = true;
    service.getResult(topicId).then(
      (result) => alive && setState({ kind: 'ready', result }),
      (err: unknown) =>
        alive &&
        setState({
          kind: 'error',
          message:
            err instanceof Error && err.message
              ? err.message
              : 'Không tải được kết quả.',
        }),
    );
    return () => {
      alive = false;
    };
  }, [service, topicId]);

  if (state.kind === 'loading')
    return (
      <p role="status" className="app-muted">
        Đang tải kết quả…
      </p>
    );
  if (state.kind === 'error') return <p role="alert">{state.message}</p>;
  const mine = state.result.students[0];
  if (!mine) return <p>Chưa có điểm của bạn trong kết quả đã công bố.</p>;
  return (
    <dl className="wsp-member-scores-list" aria-label="Điểm của bạn">
      {SCORE_ROLES.map((role) => (
        <div key={role} className="wsp-member-score-row">
          <dt className="wsp-member-score-name">{role}</dt>
          <dd className="wsp-member-score-status">
            {formatScore(mine.scores[role])}
          </dd>
        </div>
      ))}
      <div className="wsp-member-score-row">
        <dt className="wsp-member-score-name">Điểm khóa luận</dt>
        <dd className="wsp-member-score-status">
          <b>{formatTotal(mine.total)}</b>
          {mine.grade ? ` · ${mine.grade}` : ''}
        </dd>
      </div>
    </dl>
  );
};
