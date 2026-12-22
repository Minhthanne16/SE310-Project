'use client';

import React, { useEffect, useState } from 'react';
import Link from 'next/link';
import { RoundStatusPill } from '@/features/rounds/components/RoundChips';
import { currentMilestone, formatDate } from '@/features/rounds/roundUtils';
import { formatDateOrDash } from '@/lib/date';
import { buildTodos, nextAction, roundHref } from './studentActions';
import type { StudentHomeData } from './studentHome';

interface StudentWorkspaceBlockProps {
  load: () => Promise<StudentHomeData>;
  // Hôm nay (yyyy-MM-dd) để tính mốc đang chạy và hạn của việc cần làm.
  today: string;
}

type State =
  | { kind: 'loading' }
  | { kind: 'error'; message: string }
  | { kind: 'ready'; data: StudentHomeData };

// Khối "Khóa luận của bạn" thay hero ở landing khi Sinh viên đã đăng nhập (PDR-089):
// thẻ đợt hiện tại, một nút chính theo giai đoạn và việc cần làm.
export const StudentWorkspaceBlock: React.FC<StudentWorkspaceBlockProps> = ({
  load,
  today,
}) => {
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    let cancelled = false;
    setState({ kind: 'loading' });
    load().then(
      (data) => {
        if (!cancelled) setState({ kind: 'ready', data });
      },
      (err: unknown) => {
        if (!cancelled)
          setState({
            kind: 'error',
            message:
              err instanceof Error && err.message
                ? err.message
                : 'Không tải được khóa luận của bạn.',
          });
      },
    );
    return () => {
      cancelled = true;
    };
  }, [load, attempt]);

  return (
    <section className="public-workspace" aria-labelledby="public-title">
      <h1 id="public-title">Khóa luận của bạn</h1>
      {state.kind === 'loading' && (
        <p role="status" className="app-muted">
          Đang tải khóa luận của bạn...
        </p>
      )}
      {state.kind === 'error' && (
        <div className="status-state" role="alert">
          <p>{state.message}</p>
          <button
            type="button"
            className="app-button"
            onClick={() => setAttempt((n) => n + 1)}
          >
            Thử lại
          </button>
        </div>
      )}
      {state.kind === 'ready' && (
        <WorkspaceBody data={state.data} today={today} />
      )}
    </section>
  );
};

const WorkspaceBody: React.FC<{ data: StudentHomeData; today: string }> = ({
  data,
  today,
}) => {
  const { current, registration } = data;
  if (!current)
    return (
      <div className="status-state app-empty">
        <strong>Chưa có đợt khóa luận</strong>
        <p>Bạn chưa thuộc đợt khóa luận nào đã mở. Liên hệ Giáo vụ Khoa.</p>
      </div>
    );

  const reservations = data.reservations.ok ? data.reservations.value : [];
  const action = nextAction({ round: current, registration, reservations });
  const milestone = currentMilestone(current, today);
  const todos = buildTodos({
    round: current,
    registration,
    reservations,
    workspace:
      data.workspace.ok && data.workspace.value
        ? {
            topic: data.workspace.value.topic,
            outline: data.workspace.value.outline,
            submissions: data.workspace.value.submissions,
          }
        : null,
    today,
  });
  const others = data.rounds.filter((r) => r.id !== current.id);

  return (
    <>
      <article
        className="app-card public-workspace-round"
        aria-labelledby="public-round-name"
      >
        <div className="public-workspace-head">
          <h2 id="public-round-name">{current.name}</h2>
          <RoundStatusPill status={current.status} />
        </div>
        <p className="public-workspace-milestone">
          {milestone
            ? `Đang chạy: ${milestone.name}, ${formatDate(milestone.startDate)} – ${formatDate(milestone.endDate)}`
            : 'Hiện chưa có mốc nào đang chạy.'}
        </p>

        <h3>Thông báo mới nhất</h3>
        {!data.notifications.ok ? (
          <p role="alert" className="public-workspace-error">
            {data.notifications.message}
          </p>
        ) : data.notifications.value.items.length === 0 ? (
          <p className="app-muted">Chưa có thông báo nào trong đợt.</p>
        ) : (
          <ul className="public-workspace-notices">
            {data.notifications.value.items.map((n) => (
              <li key={n.id}>
                <span>{n.title}</span>
                <time dateTime={n.createdAt}>
                  {formatDateOrDash(n.createdAt)}
                </time>
              </li>
            ))}
          </ul>
        )}
        <Link
          className="public-workspace-all"
          href={roundHref(current.id, 'tong-quan')}
        >
          Xem tất cả thông báo
        </Link>

        <div className="public-workspace-action">
          <Link className="app-button app-button-primary" href={action.href}>
            {action.label}
          </Link>
          {action.note && <span className="app-muted">{action.note}</span>}
        </div>
      </article>

      <section
        className="app-card public-workspace-todos"
        aria-labelledby="public-todos-title"
      >
        <h2 id="public-todos-title">Việc cần làm</h2>
        {!data.reservations.ok && (
          <p role="alert" className="public-workspace-error">
            {data.reservations.message}
          </p>
        )}
        {!data.workspace.ok && (
          <p role="alert" className="public-workspace-error">
            {data.workspace.message}
          </p>
        )}
        {todos.length === 0 ? (
          <p className="app-muted">
            Không có việc nào sắp đến hạn trong 7 ngày tới.
          </p>
        ) : (
          <ul>
            {todos.map((todo) => (
              <li key={todo.id}>
                <Link href={todo.href} className="public-workspace-todo">
                  <span className="app-chip app-chip-info">{todo.kind}</span>
                  <span className="public-workspace-todo-text">
                    {todo.text}
                  </span>
                  {todo.due && (
                    <span className="app-muted">
                      Hạn {formatDateOrDash(todo.due)}
                    </span>
                  )}
                </Link>
              </li>
            ))}
          </ul>
        )}
      </section>

      {others.length > 0 && (
        <p className="public-workspace-others">
          Các đợt khác:{' '}
          {others.map((r, i) => (
            <React.Fragment key={r.id}>
              {i > 0 && ', '}
              <Link href={roundHref(r.id)}>{r.name}</Link>
            </React.Fragment>
          ))}
        </p>
      )}
    </>
  );
};
