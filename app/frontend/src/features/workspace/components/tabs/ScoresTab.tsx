'use client';

import React, { useCallback, useEffect, useState } from 'react';
import {
  scoreService as defaultScoreService,
  type ScoreService,
} from '@/features/scores/services/scoreService';
import { ScoreSheetForm } from '@/features/workspace/components/tabs/ScoreSheetForm';
import {
  dateOf,
  formatComponentScore,
  formatScore,
} from '@/features/topics/topicUtils';
import type { OutlineViewerRole } from '@/types/outline';
import type { ScoreRoleInfo, StudentScores, TopicScores } from '@/types/score';
import { SCORE_ROLES, type RoleScores, type ScoreRole } from '@/types/topic';
import type { TopicDetailDto } from '@/types/topic';

interface ScoresTabProps {
  topic: TopicDetailDto;
  viewerRole: OutlineViewerRole;
  service?: ScoreService;
}

type State =
  | { kind: 'loading' }
  | { kind: 'error'; message: string }
  | { kind: 'ready'; data: TopicScores };

// Ba phần chấm theo canvas KhongGianDeTai-GV; hội đồng gồm hai phiếu riêng (PDR-024).
const CARDS: { title: string; roles: ScoreRole[] }[] = [
  { title: 'Chấm điểm hướng dẫn', roles: ['CBHD'] },
  { title: 'Chấm điểm phản biện', roles: ['CBPB'] },
  { title: 'Điểm hội đồng', roles: ['CTHĐ', 'TKHĐ'] },
];

const SAVE_LABEL: Record<ScoreRole, string> = {
  CBHD: 'Lưu điểm',
  CBPB: 'Lưu điểm',
  CTHĐ: 'Lưu phiếu chủ tịch',
  TKHĐ: 'Lưu phiếu thư ký',
};

const ROLE_NAME: Record<ScoreRole, string> = {
  CTHĐ: 'Chủ tịch',
  TKHĐ: 'Thư ký',
  CBHD: 'Hướng dẫn',
  CBPB: 'Phản biện',
};

function savedScores(student: StudentScores): RoleScores {
  return Object.fromEntries(
    SCORE_ROLES.map((r) => [
      r,
      student.sheets.find((s) => s.role === r)?.score ?? null,
    ]),
  ) as RoleScores;
}

function formula(data: TopicScores): string {
  const c = data.config;
  const part = (label: string, w: number) =>
    w === 1 ? label : `${label}×${w}`;
  const total = c.chair + c.secretary + c.supervisor + c.reviewer;
  return `(${[
    part('CTHĐ', c.chair),
    part('TKHĐ', c.secretary),
    part('CBHD', c.supervisor),
    part('CBPB', c.reviewer),
  ].join(
    ' + ',
  )}) / ${total} · chỉ tính khi đủ 4 điểm · lệch khi cách điểm khóa luận từ ${formatComponentScore(c.deviationThreshold)} điểm`;
}

// Bảng điểm chỉ xem: một dòng mỗi sinh viên, ô lệch có chữ "(lệch)".
const ScoreTable: React.FC<{ students: StudentScores[]; caption: string }> = ({
  students,
  caption,
}) => (
  <div className="app-table-scroll">
    <table className="app-table">
      <caption className="app-visually-hidden">{caption}</caption>
      <thead>
        <tr>
          <th scope="col">Sinh viên</th>
          {SCORE_ROLES.map((r) => (
            <th key={r} scope="col">
              {r}
            </th>
          ))}
          <th scope="col">Điểm KL</th>
          <th scope="col">Xếp loại</th>
        </tr>
      </thead>
      <tbody>
        {students.map((s) => (
          <tr key={s.studentId}>
            <th scope="row">
              {s.name} <span className="app-muted">{s.code}</span>
            </th>
            {SCORE_ROLES.map((r) => {
              const sheet = s.sheets.find((x) => x.role === r);
              return (
                <td
                  key={r}
                  className={sheet?.deviated ? 'wsp-score-dev' : undefined}
                >
                  {formatComponentScore(sheet?.score ?? null)}
                  {sheet?.deviated && ' (lệch)'}
                </td>
              );
            })}
            <td>
              <b>{s.total === null ? 'Chưa đủ điểm' : formatScore(s.total)}</b>
            </td>
            <td>{s.grade ?? '—'}</td>
          </tr>
        ))}
      </tbody>
    </table>
  </div>
);

export const ScoresTab: React.FC<ScoresTabProps> = ({
  topic,
  viewerRole,
  service = defaultScoreService,
}) => {
  const [state, setState] = useState<State>({ kind: 'loading' });

  const load = useCallback(async () => {
    try {
      setState({ kind: 'ready', data: await service.get(topic.id) });
    } catch (err: unknown) {
      setState({
        kind: 'error',
        message: err instanceof Error ? err.message : 'Không tải được điểm.',
      });
    }
  }, [service, topic.id]);

  useEffect(() => {
    void load();
  }, [load]);

  const panel = (children: React.ReactNode) => (
    <div
      id="wsp-tabpanel-diem-so"
      role="tabpanel"
      aria-labelledby="wsp-tab-diem-so"
    >
      {children}
    </div>
  );

  if (state.kind === 'loading')
    return panel(
      <p className="app-muted" role="status">
        Đang tải điểm…
      </p>,
    );
  if (state.kind === 'error')
    return panel(
      <section className="app-card wsp-score-card">
        <p role="alert">{state.message}</p>
        <button
          type="button"
          className="app-button"
          onClick={() => void load()}
        >
          Thử lại
        </button>
      </section>,
    );

  const data = state.data;

  // Sinh viên chỉ thấy điểm của mình sau khi giáo vụ công bố kết quả.
  if (viewerRole === 'member') {
    const published = data.students.length > 0;
    return panel(
      <section className="app-card wsp-score-card">
        <div className="wsp-score-card-header">
          <h2 className="wsp-score-card-title">Kết quả</h2>
          <span
            className={`app-chip ${published ? 'app-chip-active' : 'app-chip-pending'}`}
          >
            {published ? 'Đã công bố' : 'Chưa công bố'}
          </span>
        </div>
        {published ? (
          <ScoreTable students={data.students} caption="Điểm của bạn" />
        ) : (
          <p className="wsp-score-card-content">
            Điểm hướng dẫn, phản biện, hội đồng và điểm tổng kết hiển thị sau
            khi giáo vụ công bố kết quả.
          </p>
        )}
      </section>,
    );
  }

  const locked = data.confirmedAt !== null;
  const banner =
    viewerRole === 'staff'
      ? 'Bạn đang xem với vai trò giáo vụ, chỉ xem. Xác nhận và công bố kết quả ở tab Đề tài của đợt.'
      : 'Ba phần chấm diễn ra song song, mỗi người chỉ nhập phiếu của mình. Thư ký nhập điểm cho cả chủ tịch và thư ký.';

  const roleInfo = (r: ScoreRole): ScoreRoleInfo | undefined =>
    data.roles.find((x) => x.role === r);

  const save =
    (role: ScoreRole, studentId: string) =>
    async (
      items: { criterionId: string; score: number | null }[],
      comment: string | null,
    ) => {
      const next = await service.save(topic.id, {
        studentId,
        role,
        items,
        comment,
      });
      setState({ kind: 'ready', data: next });
    };

  return panel(
    <>
      <div role="note" className="wsp-role-banner">
        <span className="wsp-role-banner-text">{banner}</span>
        <span className="wsp-role-banner-badge">SINH VIÊN KHÔNG THẤY</span>
      </div>
      {locked && (
        <div role="note" className="wsp-role-banner">
          <span className="wsp-role-banner-text">
            Giáo vụ đã xác nhận kết quả ngày {dateOf(data.confirmedAt!)}. Phiếu
            đã khóa.
          </span>
        </div>
      )}

      <div className="wsp-scores-cards">
        {viewerRole !== 'staff' &&
          CARDS.map((card) => (
            <section key={card.title} className="app-card wsp-score-card">
              <div className="wsp-score-card-header">
                <h2 className="wsp-score-card-title">{card.title}</h2>
              </div>
              {card.roles.map((r) => {
                const info = roleInfo(r);
                const grader = info?.grader || 'Chưa phân công';
                const editable =
                  info?.canEdit &&
                  info.criteria.length > 0 &&
                  info.templateMaxScore;
                return (
                  <div key={r} className="wsp-score-role">
                    <p className="wsp-score-card-content">
                      <b>
                        {ROLE_NAME[r]} ({r})
                      </b>{' '}
                      · {grader}
                      {info?.templateName && ` · Mẫu ${info.templateName}`}
                    </p>
                    {editable ? (
                      data.students.map((s) => (
                        <ScoreSheetForm
                          key={`${s.studentId}-${s.sheets.find((x) => x.role === r)?.updatedAt ?? 'new'}`}
                          role={r}
                          studentName={s.name}
                          criteria={info.criteria}
                          templateMaxScore={info.templateMaxScore!}
                          sheet={s.sheets.find((x) => x.role === r)}
                          saved={savedScores(s)}
                          config={data.config}
                          saveLabel={SAVE_LABEL[r]}
                          onSave={save(r, s.studentId)}
                        />
                      ))
                    ) : (
                      <>
                        {info?.blocker && (
                          <p className="app-muted" role="note">
                            {info.blocker}
                          </p>
                        )}
                        <ul className="wsp-member-scores-list">
                          {data.students.map((s) => {
                            const sheet = s.sheets.find((x) => x.role === r);
                            return (
                              <li
                                key={s.studentId}
                                className="wsp-member-score-row"
                              >
                                <span className="wsp-member-score-name">
                                  {s.name} ({s.code})
                                </span>
                                <span className="wsp-member-score-status">
                                  {sheet
                                    ? `${formatComponentScore(sheet.score)}${sheet.deviated ? ' (lệch)' : ''} · ${sheet.enteredBy} nhập`
                                    : 'Chưa có điểm'}
                                </span>
                              </li>
                            );
                          })}
                        </ul>
                      </>
                    )}
                  </div>
                );
              })}
            </section>
          ))}

        <section className="app-card wsp-total-scores-card">
          <h2 className="wsp-score-card-title">
            Điểm khóa luận{locked ? '' : ' (tạm tính)'} · theo từng sinh viên
          </h2>
          {data.students.length > 0 ? (
            <ScoreTable
              students={data.students}
              caption="Điểm từng sinh viên"
            />
          ) : (
            <p className="wsp-score-card-content">Chưa có sinh viên.</p>
          )}
          <p className="wsp-formula-note">{formula(data)}</p>
          {viewerRole === 'staff' && data.confirmBlocker && !locked && (
            <p className="wsp-formula-note" role="note">
              Chưa xác nhận được: {data.confirmBlocker}
            </p>
          )}
        </section>
      </div>
    </>,
  );
};
