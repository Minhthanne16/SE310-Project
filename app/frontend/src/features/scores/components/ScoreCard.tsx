'use client';

import React, { useState } from 'react';
import toast from 'react-hot-toast';
import type { ScoreService } from '@/features/scores/services/scoreService';
import {
  ROLE_LABEL,
  type SheetDraft,
  checkSheet,
  ownDeviation,
  criterionTotal,
  draftFromEntry,
  entryOf,
  formatScore,
  isDirty,
  templateOf,
  toInput,
  toHalfPoint,
  toScale10,
} from '@/features/scores/scoreSheet';
import type { ScoreBoard, ScoreRole, ScoreTemplate } from '@/types/score';
import { formatVnDateTime } from '@/lib/date';

export type ScoreCardKind = 'supervisor' | 'reviewer' | 'council';

interface ScoreCardProps {
  kind: ScoreCardKind;
  board: ScoreBoard;
  service: ScoreService;
  onBoardChange: (board: ScoreBoard) => void;
}

const CARD: Record<
  ScoreCardKind,
  { title: string; roles: ScoreRole[]; graderLabel: string }
> = {
  supervisor: {
    title: 'Chấm điểm hướng dẫn',
    roles: ['Supervisor'],
    graderLabel: 'Giảng viên hướng dẫn',
  },
  reviewer: {
    title: 'Chấm điểm phản biện',
    roles: ['Reviewer'],
    graderLabel: 'Giảng viên phản biện',
  },
  council: {
    title: 'Điểm hội đồng',
    roles: ['Chair', 'Secretary'],
    graderLabel: 'Hội đồng',
  },
};

const TOTAL_LABEL: Record<ScoreRole, string> = {
  Supervisor: 'Điểm hướng dẫn (CBHD)',
  Reviewer: 'Điểm phản biện (CBPB)',
  Chair: 'Điểm chủ tịch (CTHĐ)',
  Secretary: 'Điểm thư ký (TKHĐ)',
};

const SAVE_TEXT: Record<ScoreRole, string> = {
  Supervisor: 'Lưu điểm',
  Reviewer: 'Lưu điểm',
  Chair: 'Lưu phiếu chủ tịch',
  Secretary: 'Lưu phiếu thư ký',
};

const formatTime = (iso: string) => formatVnDateTime(iso);

// Một thẻ phiếu chấm (canvas KhongGianDeTai-GV, tab Điểm số). Thẻ Hội đồng có hai phiếu riêng CTHĐ/TKHĐ cùng mẫu
// (PDR-024), chọn bằng công tắc.
export const ScoreCard: React.FC<ScoreCardProps> = ({
  kind,
  board,
  service,
  onBoardChange,
}) => {
  const config = CARD[kind];
  const [role, setRole] = useState<ScoreRole>(config.roles[0]);
  const entries = board.students.map((s) => entryOf(board, s.id, role));
  const template = templateOf(board, entries);
  const headingId = `scr-${kind}-title`;

  const savedCount = board.students.filter((s) =>
    config.roles.every((r) => entryOf(board, s.id, r)?.sheet),
  ).length;
  const chip =
    board.students.length > 0 && savedCount === board.students.length
      ? { text: 'Đã lưu', className: 'app-chip-active' }
      : savedCount > 0
        ? {
            text: `Đã lưu ${savedCount}/${board.students.length} sinh viên`,
            className: 'app-chip-pending',
          }
        : { text: 'Chưa nhập', className: 'app-chip-disabled' };
  const blockers = Array.from(
    new Set(entries.map((e) => e?.blocker).filter(Boolean) as string[]),
  );
  const grader = entries.find((e) => e?.grader)?.grader ?? null;
  // Thân thẻ nạp lại ô nhập mỗi khi phiếu đã lưu đổi (lưu xong, đổi phiếu CT/TK).
  const bodyKey = `${role}|${entries
    .map((e) => `${e?.studentId}:${e?.sheet?.version ?? 0}`)
    .join('|')}`;

  return (
    <section className="app-card wsp-score-card" aria-labelledby={headingId}>
      <div className="wsp-score-card-header">
        <h2 id={headingId} className="wsp-score-card-title">
          {config.title}
        </h2>
        <span className={`app-chip ${chip.className}`}>{chip.text}</span>
      </div>

      <div className="scr-meta">
        <span>
          {kind === 'council'
            ? board.council
              ? `${board.council.name} · Chủ tịch ${board.council.chair.name} · Thư ký ${board.council.secretary.name}`
              : 'Chưa có lịch bảo vệ đã công bố'
            : grader
              ? `${grader.name} · ${config.graderLabel}`
              : 'Chưa phân công giảng viên phản biện'}
        </span>
        {template && (
          <span>
            Mẫu phiếu: <strong>{template.name}</strong>
          </span>
        )}
      </div>

      {kind === 'council' && (
        <div
          className="app-segmented scr-switch"
          role="group"
          aria-label="Chọn phiếu hội đồng"
        >
          {config.roles.map((r) => (
            <button
              key={r}
              type="button"
              aria-pressed={role === r}
              onClick={() => setRole(r)}
            >
              {r === 'Chair' ? 'Phiếu chủ tịch' : 'Phiếu thư ký'}
              {board.students.length > 0 &&
              board.students.every((s) => entryOf(board, s.id, r)?.sheet)
                ? ' · đã lưu'
                : ''}
            </button>
          ))}
        </div>
      )}

      {board.lockedReason && savedCount > 0 && (
        <div role="note" className="wsp-role-banner scr-note">
          <span className="wsp-role-banner-text">
            {board.lockedReason} Nếu cần điều chỉnh điểm, liên hệ giáo vụ khoa.
          </span>
        </div>
      )}
      {!board.lockedReason &&
        blockers.map((b) => (
          <div key={b} role="note" className="wsp-role-banner scr-note">
            <span className="wsp-role-banner-text">{b}</span>
          </div>
        ))}

      {board.students.length === 0 ? (
        <p className="wsp-score-card-content">Đề tài chưa có sinh viên.</p>
      ) : !template ? (
        <p className="wsp-score-card-content">
          Đợt chưa gán mẫu phiếu cho vai trò này.
        </p>
      ) : (
        <ScoreSheetBody
          key={bodyKey}
          kind={kind}
          role={role}
          board={board}
          template={template}
          caption={
            kind === 'council'
              ? `${config.title} · ${TOTAL_LABEL[role]}`
              : config.title
          }
          service={service}
          onBoardChange={onBoardChange}
        />
      )}
    </section>
  );
};

interface BodyProps {
  kind: ScoreCardKind;
  role: ScoreRole;
  board: ScoreBoard;
  template: ScoreTemplate;
  caption: string;
  service: ScoreService;
  onBoardChange: (board: ScoreBoard) => void;
}

// Bảng tiêu chí × cột từng Sinh viên; nhập theo hạng mục cấp cuối, tổng tự cộng (PDR-035).
const ScoreSheetBody: React.FC<BodyProps> = ({
  kind,
  role,
  board,
  template,
  caption,
  service,
  onBoardChange,
}) => {
  const [drafts, setDrafts] = useState<Record<string, SheetDraft>>(() =>
    Object.fromEntries(
      board.students.map((s) => [
        s.id,
        draftFromEntry(entryOf(board, s.id, role)),
      ]),
    ),
  );
  const [showErrors, setShowErrors] = useState(false);
  const [saving, setSaving] = useState(false);
  const errorId = `scr-${kind}-errors`;
  const saveText = SAVE_TEXT[role];
  const entries = board.students.map((s) => entryOf(board, s.id, role));
  const editable = entries.some((e) => e?.canSave);

  const checks = board.students.map((s, i) =>
    entries[i]?.canSave ? checkSheet(template, drafts[s.id] ?? {}) : null,
  );
  const missing = board.students.flatMap((s, i) =>
    (checks[i]?.missing ?? []).map((m) =>
      board.students.length > 1 ? `${s.name}: ${m}` : m,
    ),
  );
  const hasInvalid = checks.some((c) => c && Object.keys(c.invalid).length > 0);
  // PDR-066: cảnh báo ngay khi điểm đang nhập lệch so với Điểm KL; máy chủ cũng chặn lưu điểm này.
  const deviations = board.students.flatMap((s, i) => {
    const check = checks[i];
    if (
      !check ||
      check.missing.length > 0 ||
      Object.keys(check.invalid).length > 0
    )
      return [];
    const score = toHalfPoint(toScale10(check.total, template.maxScore));
    const diff = ownDeviation(board, s.id, role, score);
    return diff === null
      ? []
      : [
          `${board.students.length > 1 ? `${s.name}: ` : ''}${ROLE_LABEL[role]} ${formatScore(score)} lệch ${formatScore(diff)} so với điểm khóa luận (ngưỡng ${formatScore(board.grading.deviationThreshold)}).`,
        ];
  });

  const setValue = (studentId: string, itemId: string, value: string) =>
    setDrafts((prev) => ({
      ...prev,
      [studentId]: { ...prev[studentId], [itemId]: value },
    }));

  const handleSave = async () => {
    setShowErrors(true);
    if (missing.length > 0 || hasInvalid || deviations.length > 0) return;
    setSaving(true);
    let latest = board;
    let saved = 0;
    try {
      for (const student of board.students) {
        const entry = entryOf(latest, student.id, role);
        const draft = drafts[student.id] ?? {};
        if (!entry?.canSave || !isDirty(entry, draft)) continue;
        latest = await service.save(
          board.topicId,
          student.id,
          role,
          toInput(template, draft, entry.sheet?.version ?? null),
        );
        saved += 1;
      }
      toast.success(
        saved === 0
          ? 'Điểm không đổi so với phiếu đã lưu.'
          : `Đã lưu ${ROLE_LABEL[role]} cho ${saved} sinh viên.`,
      );
    } catch (err) {
      toast.error(
        err instanceof Error && err.message
          ? err.message
          : 'Không lưu được phiếu chấm.',
      );
    } finally {
      setSaving(false);
      if (latest !== board) onBoardChange(latest);
    }
  };

  return (
    <>
      <div className="app-table-scroll">
        <table className="app-table scr-table">
          <caption className="app-visually-hidden">{caption}</caption>
          <thead>
            <tr>
              <th scope="col">Tiêu chí chung · hạng mục con</th>
              <th scope="col" className="scr-num">
                Tối đa
              </th>
              {board.students.map((s) => (
                <th key={s.id} scope="col" className="scr-num">
                  {s.name}
                  <span className="scr-sub">{s.code}</span>
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {template.criteria.map((criterion, ci) => (
              <React.Fragment key={criterion.id}>
                <tr className="scr-criterion">
                  <th scope="row">
                    {ci + 1}. {criterion.name}
                  </th>
                  <td className="scr-num">{formatScore(criterion.maxScore)}</td>
                  {board.students.map((s) => (
                    <td key={s.id} className="scr-num">
                      {formatScore(
                        criterionTotal(
                          template,
                          criterion.id,
                          drafts[s.id] ?? {},
                        ),
                      )}
                    </td>
                  ))}
                </tr>
                {criterion.items.map((item, ii) => (
                  <tr key={item.id}>
                    <th scope="row" className="scr-item">
                      {ci + 1}.{ii + 1} {item.name}
                    </th>
                    <td className="scr-num">{formatScore(item.maxScore)}</td>
                    {board.students.map((s, si) => {
                      const value = drafts[s.id]?.[item.id] ?? '';
                      if (!entries[si]?.canSave)
                        return (
                          <td key={s.id} className="scr-num">
                            {value || '—'}
                          </td>
                        );
                      const fieldError =
                        checks[si]?.invalid[item.id] ??
                        (showErrors && value.trim() === ''
                          ? 'Chưa nhập.'
                          : undefined);
                      const errId = `scr-${kind}-${s.id}-${item.id}-err`;
                      return (
                        <td key={s.id} className="scr-num">
                          <input
                            className="scr-input"
                            inputMode="decimal"
                            aria-label={`${item.name}, ${s.name}, tối đa ${formatScore(item.maxScore)}`}
                            value={value}
                            disabled={saving}
                            onChange={(e) =>
                              setValue(s.id, item.id, e.target.value)
                            }
                            aria-invalid={fieldError ? true : undefined}
                            aria-describedby={fieldError ? errId : undefined}
                          />
                          {fieldError && (
                            <span
                              id={errId}
                              role="alert"
                              className="scr-field-error"
                            >
                              {fieldError}
                            </span>
                          )}
                        </td>
                      );
                    })}
                  </tr>
                ))}
              </React.Fragment>
            ))}
          </tbody>
          <tfoot>
            <tr className="scr-total">
              <th scope="row">{TOTAL_LABEL[role]}</th>
              <td className="scr-num">{formatScore(template.maxScore)}</td>
              {board.students.map((s, si) => {
                const live = checks[si];
                const value = live
                  ? live.missing.length === 0 &&
                    Object.keys(live.invalid).length === 0
                    ? live.total
                    : null
                  : (entries[si]?.sheet?.total ?? null);
                return (
                  <td key={s.id} className="scr-num">
                    {formatScore(value)}
                    {value !== null && template.maxScore !== 10 && (
                      <span className="scr-sub">
                        {formatScore(
                          toHalfPoint(toScale10(value, template.maxScore)),
                        )}
                        /10
                      </span>
                    )}
                  </td>
                );
              })}
            </tr>
          </tfoot>
        </table>
      </div>

      {showErrors && missing.length > 0 && (
        <div id={errorId} role="alert" className="scr-errors">
          <strong>
            Chưa lưu được điểm. Còn {missing.length} hạng mục bỏ trống:
          </strong>
          <ul>
            {missing.map((m) => (
              <li key={m}>{m}</li>
            ))}
          </ul>
          <span>
            Nhập điểm cho các ô được đánh dấu đỏ rồi bấm {saveText} lại.
          </span>
        </div>
      )}
      {showErrors && missing.length === 0 && hasInvalid && (
        <div role="alert" className="scr-errors">
          Có hạng mục vượt điểm tối đa hoặc sai định dạng. Sửa lại trước khi
          lưu.
        </div>
      )}

      {deviations.length > 0 && (
        <div role="alert" className="scr-errors">
          <strong>
            Điểm đang nhập lệch so với điểm khóa luận, chưa lưu được:
          </strong>
          <ul>
            {deviations.map((d) => (
              <li key={d}>{d}</li>
            ))}
          </ul>
          <span>
            Xem lại phiếu hoặc trao đổi với người chấm khác trước khi lưu.
          </span>
        </div>
      )}

      {entries.some((e) => e?.sheet) && (
        <div className="scr-trace">
          {board.students.map((s, si) => {
            const sheet = entries[si]?.sheet;
            if (!sheet) return null;
            return (
              <details key={s.id} className="scr-history">
                <summary>
                  {board.students.length > 1 ? `${s.name}: ` : ''}
                  {ROLE_LABEL[role]} {formatScore(sheet.score)} · người chấm{' '}
                  {sheet.grader.name} · người nhập {sheet.enteredBy.name} ·{' '}
                  {formatTime(sheet.updatedAt ?? sheet.createdAt)} · mẫu{' '}
                  {sheet.templateName}
                </summary>
                <ol>
                  {sheet.history.map((log) => (
                    <li key={`${log.at}-${log.action}`}>
                      {formatTime(log.at)} · {log.actor.name} · {log.action}:{' '}
                      {log.previousScore !== null
                        ? `${formatScore(log.previousScore)} → `
                        : ''}
                      {formatScore(log.newScore)}
                      {log.detail ? ` (${log.detail})` : ''}
                    </li>
                  ))}
                </ol>
              </details>
            );
          })}
        </div>
      )}

      {editable && (
        <div className="scr-actions">
          <span className="app-muted scr-save-note">
            Sửa được điểm đến khi giáo vụ xác nhận kết quả. Mọi lần sửa đều được
            ghi lại.
          </span>
          <button
            type="button"
            className="app-button app-button-primary"
            onClick={() => void handleSave()}
            disabled={saving}
            aria-describedby={
              showErrors && missing.length > 0 ? errorId : undefined
            }
          >
            {saving ? 'Đang lưu…' : saveText}
          </button>
        </div>
      )}
    </>
  );
};
