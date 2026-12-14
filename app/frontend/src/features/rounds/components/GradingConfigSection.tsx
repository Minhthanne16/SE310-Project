'use client';

import { InfoTip } from '@/components/ui/InfoTip';
import {
  EditActions,
  ReadOnlyChip,
  useEditMode,
} from '@/components/ui/EditMode';
import React, { useState } from 'react';
import toast from 'react-hot-toast';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { DataTable, type DataTableColumn } from '@/components/ui/DataTable';
import {
  calculateWeightedScore,
  classifyScore,
  DEFAULT_GRADE_BOUNDS,
  FAILED_GRADE,
  GRADE_BANDS,
  gradeBoundErrors,
  type GradeBounds,
  type Round,
  type UpdateRoundGradingInput,
} from '@/types/round';
import type { RoundService } from '@/features/rounds/services/roundService';

const SAMPLE_COLUMNS: DataTableColumn[] = [
  { key: 'role', header: 'Vai trò', width: '44%' },
  { key: 'score', header: 'Điểm', width: '92px' },
  { key: 'note', header: 'Nhận xét' },
];

const TIER_COLUMNS: DataTableColumn[] = [
  { key: 'grade', header: 'Xếp loại', width: '28%' },
  { key: 'range', header: 'Mức điểm', width: '44%' },
  { key: 'note', header: 'Ghi chú' },
];

// Giữ chuỗi đang gõ để ô trống không biến thành 0.
type BoundTexts = Record<keyof GradeBounds, string>;

const boundTexts = (bounds: GradeBounds): BoundTexts => ({
  excellentMin: String(bounds.excellentMin),
  goodMin: String(bounds.goodMin),
  fairMin: String(bounds.fairMin),
  averageMin: String(bounds.averageMin),
});

const parseBounds = (texts: BoundTexts): GradeBounds => {
  const parse = (text: string) => (text.trim() === '' ? NaN : Number(text));
  return {
    excellentMin: parse(texts.excellentMin),
    goodMin: parse(texts.goodMin),
    fairMin: parse(texts.fairMin),
    averageMin: parse(texts.averageMin),
  };
};

const storedBounds = (grading: Round['grading'] | undefined): GradeBounds => ({
  excellentMin: grading?.excellentMin ?? DEFAULT_GRADE_BOUNDS.excellentMin,
  goodMin: grading?.goodMin ?? DEFAULT_GRADE_BOUNDS.goodMin,
  fairMin: grading?.fairMin ?? DEFAULT_GRADE_BOUNDS.fairMin,
  averageMin: grading?.averageMin ?? DEFAULT_GRADE_BOUNDS.averageMin,
});

interface GradingConfigSectionProps {
  round: Round;
  roundService: RoundService;
  onChanged: (round: Round) => void;
}

export const GradingConfigSection: React.FC<GradingConfigSectionProps> = ({
  round,
  roundService,
  onChanged,
}) => {
  const isDraft = round.status === 'Nháp';

  const [weightChair, setWeightChair] = useState(
    round.grading?.weightChair ?? 1,
  );
  const [weightSecretary, setWeightSecretary] = useState(
    round.grading?.weightSecretary ?? 1,
  );
  const [weightSupervisor, setWeightSupervisor] = useState(
    round.grading?.weightSupervisor ?? 2,
  );
  const [weightReviewer, setWeightReviewer] = useState(
    round.grading?.weightReviewer ?? 2,
  );
  const [deviationThreshold, setDeviationThreshold] = useState(
    round.grading?.deviationThreshold ?? 2.0,
  );
  const [bounds, setBounds] = useState(() =>
    boundTexts(storedBounds(round.grading)),
  );
  const [saveAsDefault, setSaveAsDefault] = useState(false);
  const [confirmingDefault, setConfirmingDefault] = useState(false);
  const [saving, setSaving] = useState(false);

  const parseWeightInput = (raw: string) =>
    raw.trim() === '' ? NaN : Number(raw);

  // Validate theo PDR-065/082: 4 hệ số nguyên từ 0 đến 100, tổng > 0.
  const isValidWeight = (w: number) =>
    Number.isInteger(w) && w >= 0 && w <= 100;
  const isValidThreshold = (t: number) => !isNaN(t) && t > 0 && t <= 10;
  const draftBounds = parseBounds(bounds);
  const boundErrors = gradeBoundErrors(draftBounds);
  const boundsValid = Object.keys(boundErrors).length === 0;
  const weightSum =
    weightChair + weightSecretary + weightSupervisor + weightReviewer;
  const weightsValid =
    isValidWeight(weightChair) &&
    isValidWeight(weightSecretary) &&
    isValidWeight(weightSupervisor) &&
    isValidWeight(weightReviewer) &&
    weightSum > 0;
  const formValid =
    boundsValid && weightsValid && isValidThreshold(deviationThreshold);

  // Example calculation
  const sampleScores = {
    chair: 8.0,
    secretary: 7.0,
    supervisor: 9.0,
    reviewer: 6.0,
  };
  const exampleScore = calculateWeightedScore(
    sampleScores,
    weightsValid
      ? {
          weightChair,
          weightSecretary,
          weightSupervisor,
          weightReviewer,
        }
      : {
          weightChair: 1,
          weightSecretary: 1,
          weightSupervisor: 2,
          weightReviewer: 2,
        },
  );
  const savedBounds = storedBounds(round.grading);
  const exampleGrade = classifyScore(
    exampleScore,
    boundsValid ? draftBounds : savedBounds,
  );
  const sampleThreshold = isValidThreshold(deviationThreshold)
    ? deviationThreshold
    : 2;
  const sampleRows = [
    { role: 'Chủ tịch hội đồng', score: sampleScores.chair },
    { role: 'Thư ký hội đồng', score: sampleScores.secretary },
    { role: 'GV hướng dẫn', score: sampleScores.supervisor },
    { role: 'GV phản biện', score: sampleScores.reviewer },
  ].map((r) => ({
    ...r,
    bad: Math.abs(r.score - exampleScore) >= sampleThreshold,
  }));

  const saved = {
    chair: round.grading?.weightChair ?? 1,
    secretary: round.grading?.weightSecretary ?? 1,
    supervisor: round.grading?.weightSupervisor ?? 2,
    reviewer: round.grading?.weightReviewer ?? 2,
    threshold: round.grading?.deviationThreshold ?? 2.0,
  };
  const dirty =
    weightChair !== saved.chair ||
    weightSecretary !== saved.secretary ||
    weightSupervisor !== saved.supervisor ||
    weightReviewer !== saved.reviewer ||
    deviationThreshold !== saved.threshold ||
    GRADE_BANDS.some(
      (band) => draftBounds[band.key] !== savedBounds[band.key],
    ) ||
    saveAsDefault;
  const edit = useEditMode({
    canEdit: isDraft,
    dirty,
    onSave: () => handleSave(false),
    onDiscard: () => {
      setWeightChair(saved.chair);
      setWeightSecretary(saved.secretary);
      setWeightSupervisor(saved.supervisor);
      setWeightReviewer(saved.reviewer);
      setDeviationThreshold(saved.threshold);
      setBounds(boundTexts(savedBounds));
      setSaveAsDefault(false);
    },
  });

  const handleSave = async (confirmedDefault = false) => {
    if (saving || !isDraft) return false;
    if (!formValid) {
      toast.error('Chưa lưu được. Sửa các giá trị không hợp lệ trước.');
      return false;
    }

    if (saveAsDefault && !confirmedDefault) {
      setConfirmingDefault(true);
      return false;
    }

    setSaving(true);
    try {
      const input: UpdateRoundGradingInput = {
        weightChair,
        weightSecretary,
        weightSupervisor,
        weightReviewer,
        deviationThreshold,
        ...draftBounds,
        saveAsProgramDefault: saveAsDefault,
      };
      const updated = await roundService.saveGrading(round.id, input);
      // Lấy giá trị máy chủ đã lưu để bản nháp không còn khác.
      const stored = updated.grading;
      if (stored) {
        setWeightChair(stored.weightChair);
        setWeightSecretary(stored.weightSecretary);
        setWeightSupervisor(stored.weightSupervisor);
        setWeightReviewer(stored.weightReviewer);
        setDeviationThreshold(stored.deviationThreshold);
        setBounds(boundTexts(storedBounds(stored)));
      }
      edit.finish();
      setSaveAsDefault(false);
      toast.success(
        saveAsDefault
          ? `Đã lưu cấu hình điểm và cập nhật mặc định cho chương trình ${round.program}.`
          : 'Đã lưu cấu hình điểm của đợt.',
      );
      onChanged(updated);
      return true;
    } catch (err: unknown) {
      const msg =
        err instanceof Error && err.message
          ? err.message
          : 'Không thể lưu cấu hình điểm.';
      toast.error(msg);
    } finally {
      setSaving(false);
      setConfirmingDefault(false);
    }
    return false;
  };

  return (
    <section
      ref={edit.areaRef}
      className="app-card"
      aria-labelledby="grading-title"
    >
      <div className="app-edit-head">
        <div className="app-edit-title">
          <h2 id="grading-title">Cấu hình điểm</h2>
          <ReadOnlyChip edit={edit} />
        </div>
        <EditActions
          edit={edit}
          label="cấu hình điểm"
          saveLabel="Lưu cấu hình điểm"
          saveDisabled={!dirty || !formValid}
          saving={saving}
          lockedReasonId={isDraft ? undefined : 'grading-lock'}
        />
      </div>
      {!isDraft && (
        <p id="grading-lock" className="app-lock-note">
          Đợt đã mở nên cấu hình điểm đã khóa, chỉ xem. Cấu hình điểm chỉ sửa
          được khi đợt còn Nháp.
        </p>
      )}

      <div
        className="rnd-subsection"
        role="group"
        aria-labelledby="weights-heading"
      >
        <div className="app-title-row">
          <h3 id="weights-heading">Hệ số điểm</h3>
          <InfoTip label="Giải thích hệ số tính điểm">
            Điểm tổng kết khóa luận được tính bằng trung bình có trọng số của 4
            điểm thành phần. Mỗi hệ số là số nguyên từ 0 đến 100 và tổng 4 hệ số
            phải lớn hơn 0.
          </InfoTip>
        </div>

        <div className="rnd-fields-row">
          <div className="rnd-field">
            <label htmlFor="w-chair">Chủ tịch hội đồng</label>
            <input
              id="w-chair"
              type="number"
              min="0"
              max="100"
              step="1"
              disabled={!edit.editing || saving}
              value={Number.isNaN(weightChair) ? '' : weightChair}
              onChange={(e) => setWeightChair(parseWeightInput(e.target.value))}
            />
          </div>
          <div className="rnd-field">
            <label htmlFor="w-sec">Thư ký hội đồng</label>
            <input
              id="w-sec"
              type="number"
              min="0"
              max="100"
              step="1"
              disabled={!edit.editing || saving}
              value={Number.isNaN(weightSecretary) ? '' : weightSecretary}
              onChange={(e) =>
                setWeightSecretary(parseWeightInput(e.target.value))
              }
            />
          </div>
          <div className="rnd-field">
            <label htmlFor="w-sup">GV hướng dẫn</label>
            <input
              id="w-sup"
              type="number"
              min="0"
              max="100"
              step="1"
              disabled={!edit.editing || saving}
              value={Number.isNaN(weightSupervisor) ? '' : weightSupervisor}
              onChange={(e) =>
                setWeightSupervisor(parseWeightInput(e.target.value))
              }
            />
          </div>
          <div className="rnd-field">
            <label htmlFor="w-rev">GV phản biện</label>
            <input
              id="w-rev"
              type="number"
              min="0"
              max="100"
              step="1"
              disabled={!edit.editing || saving}
              value={Number.isNaN(weightReviewer) ? '' : weightReviewer}
              onChange={(e) =>
                setWeightReviewer(parseWeightInput(e.target.value))
              }
            />
          </div>
        </div>
        <p className="rnd-formula">
          <b>
            {weightsValid
              ? `Điểm khóa luận = (${weightChair} × CT + ${weightSecretary} × TK + ${weightSupervisor} × HD + ${weightReviewer} × PB) / ${weightSum}`
              : 'Mỗi hệ số phải là số nguyên từ 0 đến 100 và tổng bốn hệ số phải lớn hơn 0.'}
          </b>
        </p>
      </div>

      <div
        className="rnd-subsection"
        role="group"
        aria-labelledby="threshold-heading"
      >
        <div className="app-title-row">
          <h3 id="threshold-heading">Ngưỡng lệch điểm</h3>
          <InfoTip label="Giải thích ngưỡng lệch điểm">
            Đề tài có điểm thành phần lệch so với điểm KL từ{' '}
            {deviationThreshold} điểm trở lên sẽ được gắn cờ.
          </InfoTip>
        </div>
        <div className="rnd-field rnd-field-number">
          <label htmlFor="dev-thresh">Chênh lệch từ (điểm)</label>
          <input
            id="dev-thresh"
            type="number"
            min="0.1"
            max="10"
            step="0.5"
            disabled={!edit.editing || saving}
            value={deviationThreshold}
            onChange={(e) => setDeviationThreshold(parseFloat(e.target.value))}
          />
        </div>

        <div className="rnd-example-box">
          <h4>Ví dụ với hệ số và ngưỡng đang chọn</h4>
          <DataTable
            aria-label="Điểm ví dụ theo vai trò"
            className="rnd-sample-table"
            columns={SAMPLE_COLUMNS}
          >
            {sampleRows.map((r) => (
              <tr key={r.role} className={r.bad ? 'rnd-sample-bad' : ''}>
                <td>
                  <b>{r.role}</b>
                </td>
                <td>{r.score.toFixed(1)}</td>
                <td>
                  <span
                    className={`app-chip ${r.bad ? 'app-chip-error' : 'app-chip-active'}`}
                  >
                    {r.bad ? 'Lệch, gắn cờ' : 'Bình thường'}
                  </span>
                </td>
              </tr>
            ))}
          </DataTable>
          <p>
            Điểm khóa luận của ví dụ: <b>{exampleScore.toFixed(2)}</b> &rarr;
            Xếp loại: <b data-testid="example-grade">{exampleGrade}</b>
          </p>
        </div>
      </div>

      <div
        className="rnd-subsection"
        role="group"
        aria-labelledby="rules-heading"
      >
        <div className="app-title-row">
          <h3 id="rules-heading">Xếp loại</h3>
          <InfoTip label="Giải thích quy tắc làm tròn">
            <b>Quy tắc làm tròn:</b> Điểm khóa luận được làm tròn đến 2 chữ số
            thập phân theo quy tắc làm tròn nửa lên (Round half up).
          </InfoTip>
        </div>
        <DataTable aria-label="Bảng xếp loại khóa luận" columns={TIER_COLUMNS}>
          {GRADE_BANDS.map((band, index) => {
            // Cận trên của một mức là cận dưới của mức ngay trên nó.
            const higher = GRADE_BANDS[index - 1];
            const upper = higher ? draftBounds[higher.key] : 10;
            const error = boundErrors[band.key];
            const errorId = `bound-${band.key}-error`;
            return (
              <tr key={band.key}>
                <td>
                  <b>
                    {band.key === 'averageMin'
                      ? `${band.label} (đạt)`
                      : band.label}
                  </b>
                </td>
                <td>
                  <div className="rnd-grade-bound">
                    <span aria-hidden="true">Từ</span>
                    <input
                      type="number"
                      min="0"
                      max="10"
                      step="0.01"
                      aria-label={`Cận dưới ${band.label}`}
                      aria-invalid={error ? true : undefined}
                      aria-describedby={error ? errorId : undefined}
                      disabled={!edit.editing || saving}
                      value={bounds[band.key]}
                      onChange={(e) =>
                        setBounds({ ...bounds, [band.key]: e.target.value })
                      }
                    />
                  </div>
                  {error && (
                    <span id={errorId} className="rnd-field-err" role="alert">
                      {error}
                    </span>
                  )}
                </td>
                <td>
                  {Number.isFinite(upper)
                    ? `${higher ? 'Dưới' : 'Đến'} ${upper}`
                    : '—'}
                </td>
              </tr>
            );
          })}
          <tr>
            <td>
              <b>{FAILED_GRADE}</b>
            </td>
            <td>Dưới cận của Trung bình</td>
            <td>Phải bảo vệ lại hoặc làm lại đề tài</td>
          </tr>
        </DataTable>
      </div>

      {edit.editing && (
        <label className="rnd-check-label">
          <input
            type="checkbox"
            checked={saveAsDefault}
            disabled={saving}
            onChange={(e) => setSaveAsDefault(e.target.checked)}
          />
          <span>
            Lưu làm mặc định cho các đợt mới của chương trình {round.program}
          </span>
        </label>
      )}

      {edit.confirm}

      {confirmingDefault && (
        <ConfirmDialog
          title="Xác nhận lưu cấu hình mặc định"
          description={`Bạn có chắc chắn muốn lưu cấu hình điểm này làm mặc định cho tất cả các đợt tạo mới của chương trình ${round.program}?`}
          confirmLabel="Lưu mặc định"
          cancelLabel="Hủy"
          onCancel={() => setConfirmingDefault(false)}
          onConfirm={() => void handleSave(true)}
        />
      )}
    </section>
  );
};
