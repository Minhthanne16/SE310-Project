'use client';

import React from 'react';
import Link from 'next/link';
import { formatDate } from '@/features/rounds/roundUtils';
import { formatVnDateTime } from '@/lib/date';
import type {
  LecturerHome,
  LecturerHomeRole,
  LecturerHomeTaskKind,
} from '@/types/round';

const TASK_LABELS: Record<LecturerHomeTaskKind, string> = {
  OutlinePending: 'ĐỀ CƯƠNG',
  ProposalPending: 'ĐỀ XUẤT',
  BelowMin: 'THIẾU ĐỀ TÀI',
  ScoreMissing: 'PHIẾU CHẤM',
  ScoreDeviation: 'ĐIỂM LỆCH',
};

const ROLE_TITLES: Record<LecturerHomeRole, string> = {
  HD: 'Hướng dẫn',
  PB: 'Phản biện',
  HĐ: 'Hội đồng',
};

const RoleChips: React.FC<{ roles: LecturerHomeRole[] }> = ({ roles }) => (
  <>
    {roles.map((role) => (
      <span key={role} className="app-chip" title={ROLE_TITLES[role]}>
        {role}
      </span>
    ))}
  </>
);

// Trang chủ Giảng viên (PDR-071, G8.4): đợt đang tham gia, việc cần làm theo hạn,
// thay đổi mới nhất và lịch hội đồng; mỗi dòng mở đúng chỗ thao tác.
export const LecturerHomeSections: React.FC<{
  home: LecturerHome;
  today: string;
}> = ({ home, today }) => (
  <>
    <section
      className="app-card home-attention"
      aria-labelledby="lecturer-rounds-title"
    >
      <div className="app-card-header">
        <h2 id="lecturer-rounds-title">Đợt đang tham gia</h2>
      </div>
      {home.rounds.length === 0 ? (
        <p className="app-muted home-attention-empty">
          Bạn chưa tham gia đợt nào đang diễn ra.
        </p>
      ) : (
        <ul className="home-attention-list" aria-label="Đợt đang tham gia">
          {home.rounds.map((round) => (
            <li key={round.roundId} className="home-attention-item">
              <div className="home-attention-main">
                <RoleChips roles={round.roles} />
                <Link
                  href={`/gv/dot/${encodeURIComponent(round.roundId)}`}
                  className="home-attention-round home-attention-link"
                >
                  {round.name}
                </Link>
                <span className="home-attention-msg">
                  {round.roles.includes('HD')
                    ? `${round.topicCount} đề tài hướng dẫn` +
                      (round.loadMax > 0
                        ? ` (tối thiểu ${round.loadMin}, tối đa ${round.loadMax})`
                        : round.loadMin > 0
                          ? ` (tối thiểu ${round.loadMin})`
                          : '')
                    : 'Không hướng dẫn trong đợt này'}
                </span>
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>

    <section
      className="app-card home-attention"
      aria-labelledby="lecturer-tasks-title"
    >
      <div className="app-card-header">
        <h2 id="lecturer-tasks-title">Việc cần làm</h2>
        <span className="app-muted">Hạn gần nhất lên trước.</span>
      </div>
      {home.tasks.length === 0 ? (
        <p className="app-muted home-attention-empty">
          Không có việc nào đang chờ bạn.
        </p>
      ) : (
        <ul className="home-attention-list" aria-label="Việc cần làm">
          {home.tasks.map((task, idx) => {
            const overdue = task.dueDate !== null && task.dueDate < today;
            return (
              <li
                key={`${task.kind}-${task.roundId}-${idx}`}
                className="home-attention-item"
              >
                <div className="home-attention-main">
                  <span className="app-chip app-chip-pending home-attention-chip">
                    {TASK_LABELS[task.kind] ?? task.kind}
                  </span>
                  {task.role && <RoleChips roles={[task.role]} />}
                  <span className="home-attention-round">{task.roundName}</span>
                  <Link
                    href={task.target}
                    className="home-attention-msg home-attention-link"
                  >
                    {task.text}
                  </Link>
                </div>
                <div className="home-attention-actions">
                  <span className="app-muted">
                    {task.dueDate
                      ? `${overdue ? 'Quá hạn' : 'Hạn'} ${formatDate(task.dueDate)}`
                      : 'Không có hạn'}
                  </span>
                  <Link
                    href={task.target}
                    className="app-button app-button-small"
                    aria-label={`Xử lý ${task.text} ở đợt ${task.roundName}`}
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

    <section
      className="app-card home-feed"
      aria-labelledby="lecturer-news-title"
    >
      <div className="app-card-header">
        <h2 id="lecturer-news-title">Thay đổi mới nhất</h2>
        <span className="app-muted">Trong 7 ngày qua.</span>
      </div>
      {home.changes.length === 0 ? (
        <p className="app-muted home-attention-empty">
          Không có thay đổi nào trong 7 ngày qua.
        </p>
      ) : (
        <ul className="home-feed-list" aria-label="Thay đổi mới nhất">
          {home.changes.map((change, idx) => (
            <li key={`${change.topicId}-${change.at}-${idx}`}>
              <Link href={change.target} className="home-feed-row">
                <span className="home-feed-main">
                  <span className="home-feed-text">{change.text}</span>
                  <span className="app-muted">{change.roundName}</span>
                </span>
                <time className="home-feed-time" dateTime={change.at}>
                  {formatVnDateTime(change.at)}
                </time>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </section>

    <section
      className="app-card home-attention"
      aria-labelledby="lecturer-councils-title"
    >
      <div className="app-card-header">
        <h2 id="lecturer-councils-title">Lịch hội đồng sắp tới</h2>
      </div>
      {home.councils.length === 0 ? (
        <p className="app-muted home-attention-empty">
          Bạn chưa có lịch hội đồng sắp tới.
        </p>
      ) : (
        <ul className="home-attention-list" aria-label="Lịch hội đồng sắp tới">
          {home.councils.map((council) => (
            <li key={council.councilId} className="home-attention-item">
              <div className="home-attention-main">
                <span className="app-chip">
                  {council.myRole === 'chair' ? 'Chủ tịch' : 'Thư ký'}
                </span>
                <span className="home-attention-round">{council.name}</span>
                <span className="home-attention-msg">
                  {formatDate(council.date)} · phòng {council.room} ·{' '}
                  {council.topicCount} đề tài
                </span>
              </div>
              <div className="home-attention-actions">
                <Link
                  href={council.target}
                  className="app-button app-button-small"
                  aria-label={`Mở phiếu chấm hội đồng ${council.name}`}
                >
                  Mở phiếu chấm
                </Link>
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  </>
);
