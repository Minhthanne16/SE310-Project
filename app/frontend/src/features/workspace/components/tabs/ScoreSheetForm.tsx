'use client';

import React, { useId, useState } from 'react';
import toast from 'react-hot-toast';
import {
  formatComponentScore,
  scoreDeviations,
  type GradingConfig,
} from '@/features/topics/topicUtils';
import type { Criterion } from '@/types/evaluation';
import type { ScoreSheet, ScoreItem } from '@/types/score';
import type { RoleScores, ScoreRole } from '@/types/topic';

interface Leaf {
  id: string;
  name: string;
  max: number;
}

// Tiêu chí cấp cuối (PDR-035): hạng mục con; tiêu chí không có hạng mục con là cấp cuối.
export function leavesOf(criteria: Criterion[]): Leaf[] {
  return criteria.flatMap((c) =>
    c.subCriteria.length === 0
      ? [{ id: c.id, name: c.name, max: c.maxScore }]
      : c.subCriteria.map((s) => ({
          id: s.id,
          name: `${c.name} · ${s.name}`,
          max: s.maxScore,
        })),
  );
}

const parse = (raw: string): number | null => {
  const text = raw.trim().replace(',', '.');
  if (text === '') return null;
  const value = Number(text);
  return Number.isFinite(value) ? value : null;
};

interface ScoreSheetFormProps {
  role: ScoreRole;
  studentName: string;
  criteria: Criterion[];
  templateMaxScore: number;
  sheet: ScoreSheet | undefined;
  // Điểm đã lưu của các vai trò khác cho sinh viên này, để báo lệch trước khi lưu (PDR-066).
  saved: RoleScores;
  config: GradingConfig;
  saveLabel: string;
  onSave: (items: ScoreItem[], comment: string | null) => Promise<void>;
}

export const ScoreSheetForm: React.FC<ScoreSheetFormProps> = ({
  role,
  studentName,
  criteria,
  templateMaxScore,
  sheet,
  saved,
  config,
  saveLabel,
  onSave,
}) => {
  const id = useId();
  const leaves = leavesOf(criteria);
  const [values, setValues] = useState<Record<string, string>>(() =>
    Object.fromEntries(
      leaves.map((leaf) => {
        const v = sheet?.items.find((i) => i.criterionId === leaf.id)?.score;
        return [leaf.id, v === null || v === undefined ? '' : String(v)];
      }),
    ),
  );
  const [comment, setComment] = useState(sheet?.comment ?? '');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const parsed = leaves.map((leaf) => ({
    leaf,
    value: parse(values[leaf.id]),
  }));
  const invalid = parsed.filter(
    (p) =>
      values[p.leaf.id].trim() !== '' &&
      (p.value === null || p.value < 0 || p.value > p.leaf.max),
  );
  const complete =
    parsed.every((p) => p.value !== null) && invalid.length === 0;
  const sum =
    parsed.reduce((acc, p) => acc + Math.round((p.value ?? 0) * 100), 0) / 100;
  const score = complete
    ? Math.round((sum * 10 * 100) / templateMaxScore) / 100
    : null;

  // Báo trước khi lưu theo PDR-066: điểm đang nhập lệch thì chặn, điểm người khác lệch thì cảnh báo.
  const deviations =
    score === null
      ? []
      : scoreDeviations({ ...saved, [role]: score }, config).items;
  const own = deviations.find((d) => d.role === role);
  const others = deviations.filter((d) => d.role !== role);

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!complete) {
      setError(
        invalid.length > 0
          ? `Điểm tiêu chí "${invalid[0].leaf.name}" phải từ 0 đến ${formatComponentScore(invalid[0].leaf.max)}.`
          : 'Nhập điểm cho mọi tiêu chí trước khi lưu.',
      );
      return;
    }
    if (own) return;
    setBusy(true);
    setError(null);
    try {
      await onSave(
        parsed.map((p) => ({ criterionId: p.leaf.id, score: p.value })),
        comment.trim() || null,
      );
      toast.success(`Đã lưu điểm ${role} của ${studentName}.`);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : 'Không lưu được phiếu.');
    } finally {
      setBusy(false);
    }
  };

  const errorId = `${id}-error`;
  return (
    <form
      className="wsp-sheet"
      onSubmit={submit}
      aria-label={`Phiếu ${role} · ${studentName}`}
      noValidate
    >
      <div className="wsp-sheet-head">
        <b>{studentName}</b>
        <span className="wsp-sheet-total">
          Điểm {role}: <b>{formatComponentScore(score)}</b> / 10
        </span>
      </div>
      <div className="wsp-sheet-grid">
        {leaves.map((leaf) => {
          const bad = invalid.some((p) => p.leaf.id === leaf.id);
          return (
            <label key={leaf.id} className="wsp-sheet-field">
              <span>
                {leaf.name}{' '}
                <span className="app-muted">
                  (tối đa {formatComponentScore(leaf.max)})
                </span>
              </span>
              <input
                inputMode="decimal"
                value={values[leaf.id]}
                aria-invalid={bad}
                aria-describedby={bad || error ? errorId : undefined}
                onChange={(e) =>
                  setValues((prev) => ({ ...prev, [leaf.id]: e.target.value }))
                }
              />
            </label>
          );
        })}
      </div>
      <label className="wsp-sheet-field">
        <span>Nhận xét (không bắt buộc)</span>
        <textarea
          value={comment}
          maxLength={2000}
          onChange={(e) => setComment(e.target.value)}
        />
      </label>
      {own && (
        <p className="wsp-sheet-alert" role="alert">
          Điểm đang nhập bị lệch: {role} {formatComponentScore(score)} lệch{' '}
          {formatComponentScore(own.diff)} so với điểm khóa luận trung bình có
          hệ số. Sửa điểm này mới lưu được.
        </p>
      )}
      {!own && others.length > 0 && (
        <p className="wsp-sheet-warn" role="note">
          Cảnh báo lệch điểm:{' '}
          {others
            .map((d) => `${d.role} lệch ${formatComponentScore(d.diff)}`)
            .join(', ')}
          . Vẫn lưu được; người có điểm lệch sẽ nhận thông báo (hội đồng thì gửi
          cả Chủ tịch và Thư ký). Còn lệch thì giáo vụ chưa xác nhận được nhóm.
        </p>
      )}
      {error && (
        <p id={errorId} className="wsp-sheet-alert" role="alert">
          {error}
        </p>
      )}
      <div className="wsp-sheet-actions">
        <span className="app-muted">
          {sheet
            ? `Đã lưu · ${sheet.enteredBy}. Sửa được đến khi giáo vụ xác nhận kết quả.`
            : 'Sửa được điểm đến khi giáo vụ xác nhận kết quả.'}
        </span>
        <button
          type="submit"
          className="app-button app-button-primary"
          disabled={busy || Boolean(own)}
        >
          {busy ? 'Đang lưu…' : saveLabel}
        </button>
      </div>
    </form>
  );
};
