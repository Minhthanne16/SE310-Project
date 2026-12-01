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
  GRADE_CLASSIFICATIONS,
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
  { key: 'range', header: 'Mức điểm', width: '50%' },
  { key: 'grade', header: 'Xếp loại' },
];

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
  const [saveAsDefault, setSaveAsDefault] = useState(false);
  const [confirmingDefault, setConfirmingDefault] = useState(false);
  const [saving, setSaving] = useState(false);

  // Validate
  const isValidWeight = (w: number) => !isNaN(w) && w > 0 && w <= 10;
  const isValidThreshold = (t: number) => !isNaN(t) && t > 0 && t <= 10;
  const formValid =
    isValidWeight(weightChair) &&
    isValidWeight(weightSecretary) &&
    isValidWeight(weightSupervisor) &&
    isValidWeight(weightReviewer) &&
    isValidThreshold(deviationThreshold);

  // Example calculation
  const sampleScores = {
    chair: 8.0,
    secretary: 7.0,
    supervisor: 9.0,
    reviewer: 6.0,
  };
  const exampleScore = calculateWeightedScore(sampleScores, {
    weightChair: isValidWeight(weightChair) ? weightChair : 1,
    weightSecretary: isValidWeight(weightSecretary) ? weightSecretary : 1,
    weightSupervisor: isValidWeight(weightSupervisor) ? weightSupervisor : 2,
    weightReviewer: isValidWeight(weightReviewer) ? weightReviewer : 2,
  });
  const exampleGrade = classifyScore(exampleScore);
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
      setSaveAsDefault(false);
    },
  });

  const handleSave = async (confirmedDefault = false) => {
    if (saving || !isDraft) return false;
    if (!formValid) {
      toast.error('Chưa lưu được. Sửa các hệ số không hợp lệ trước.');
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
    <div
      ref={edit.areaRef}
      className="rnd-grading-section"
      aria-label="Cấu hình điểm"
    >
      {!isDraft && (
        <div role="note" className="rnd-note rnd-note-info">
          Đợt đã mở, không sửa cấu hình điểm. Cấu hình điểm chỉ được sửa khi đợt
          còn ở trạng thái Nháp.
        </div>
      )}

      <div className="app-edit-head">
        <div className="app-edit-title">
          <h2 className="rnd-eval-title">Cấu hình điểm</h2>
          {isDraft && <ReadOnlyChip edit={edit} />}
        </div>
        {isDraft && (
          <EditActions
            edit={edit}
            label="cấu hình điểm"
            saveLabel="Lưu cấu hình điểm"
            saveDisabled={!dirty || !formValid}
            saving={saving}
          />
        )}
      </div>

      <div className="rnd-grading-grid">
        <section
          className="app-card rnd-grading-card"
          aria-labelledby="weights-heading"
        >
          <div className="app-title-row">
            <h3 id="weights-heading" className="rnd-section-title">
              Hệ số tính điểm khóa luận
            </h3>
            <InfoTip label="Giải thích hệ số tính điểm">
              Điểm tổng kết khóa luận được tính bằng trung bình có trọng số của
              4 điểm thành phần. Mỗi hệ số từ 0.1 đến 10.
            </InfoTip>
          </div>

          <div className="rnd-fields-row">
            <div className="rnd-field">
              <label htmlFor="w-chair">Chủ tịch hội đồng</label>
              <input
                id="w-chair"
                type="number"
                min="0.1"
                max="10"
                step="0.5"
                disabled={!edit.editing || saving}
                value={weightChair}
                onChange={(e) => setWeightChair(parseFloat(e.target.value))}
              />
            </div>
            <div className="rnd-field">
              <label htmlFor="w-sec">Thư ký hội đồng</label>
              <input
                id="w-sec"
                type="number"
                min="0.1"
                max="10"
                step="0.5"
                disabled={!edit.editing || saving}
                value={weightSecretary}
                onChange={(e) => setWeightSecretary(parseFloat(e.target.value))}
              />
            </div>
            <div className="rnd-field">
              <label htmlFor="w-sup">GV hướng dẫn</label>
              <input
                id="w-sup"
                type="number"
                min="0.1"
                max="10"
                step="0.5"
                disabled={!edit.editing || saving}
                value={weightSupervisor}
                onChange={(e) =>
                  setWeightSupervisor(parseFloat(e.target.value))
                }
              />
            </div>
            <div className="rnd-field">
              <label htmlFor="w-rev">GV phản biện</label>
              <input
                id="w-rev"
                type="number"
                min="0.1"
                max="10"
                step="0.5"
                disabled={!edit.editing || saving}
                value={weightReviewer}
                onChange={(e) => setWeightReviewer(parseFloat(e.target.value))}
              />
            </div>
          </div>
        </section>

        <section
          className="app-card rnd-grading-card"
          aria-labelledby="threshold-heading"
        >
          <div className="app-title-row">
            <h3 id="threshold-heading" className="rnd-section-title">
              Ngưỡng lệch điểm
            </h3>
            <InfoTip label="Giải thích ngưỡng lệch điểm">
              Đề tài có điểm thành phần lệch so với điểm KL từ{' '}
              {deviationThreshold} điểm trở lên sẽ được gắn cờ.
            </InfoTip>
          </div>
          <div className="rnd-field rnd-field-single">
            <label htmlFor="dev-thresh">Ngưỡng lệch điểm cần chú ý</label>
            <div className="rnd-input-hint-row">
              <input
                id="dev-thresh"
                type="number"
                min="0.1"
                max="10"
                step="0.5"
                disabled={!edit.editing || saving}
                value={deviationThreshold}
                onChange={(e) =>
                  setDeviationThreshold(parseFloat(e.target.value))
                }
              />
            </div>
          </div>

          <div className="rnd-example-box">
            <h4>Ví dụ tính điểm</h4>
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
                      className={`app-chip ${r.bad ? 'app-chip-error' : 'app-chip-success'}`}
                    >
                      {r.bad ? 'Lệch, gắn cờ' : 'Bình thường'}
                    </span>
                  </td>
                </tr>
              ))}
            </DataTable>
            <p className="rnd-example-result">
              Điểm khóa luận ={' '}
              <code>
                (8×{weightChair} + 7×{weightSecretary} + 9×{weightSupervisor} +
                6×{weightReviewer}) / ({weightChair}+{weightSecretary}+
                {weightSupervisor}+{weightReviewer})
              </code>{' '}
              = <b>{exampleScore.toFixed(2)}</b> &rarr; Xếp loại:{' '}
              <b>{exampleGrade}</b>
            </p>
          </div>
        </section>

        <section
          className="app-card rnd-grading-info"
          aria-labelledby="rules-heading"
        >
          <div className="app-title-row">
            <h3 id="rules-heading" className="rnd-section-title">
              Quy định chấm & Xếp loại
            </h3>
            <InfoTip label="Giải thích quy tắc làm tròn">
              <b>Quy tắc làm tròn:</b> Điểm khóa luận được làm tròn đến 2 chữ số
              thập phân theo quy tắc làm tròn nửa lên (Round half up).
            </InfoTip>
          </div>
          <div className="rnd-rule-item">
            <b>Bảng xếp loại khóa luận tốt nghiệp:</b>
            <DataTable
              aria-label="Bảng xếp loại khóa luận"
              columns={TIER_COLUMNS}
            >
              {GRADE_CLASSIFICATIONS.map((cl) => (
                <tr key={cl.label}>
                  <td>
                    {cl.min === 0
                      ? '< 5.00'
                      : cl.min === 9.0
                        ? '≥ 9.00'
                        : `≥ ${cl.min.toFixed(2)}`}
                  </td>
                  <td>
                    <b>{cl.label}</b>
                  </td>
                </tr>
              ))}
            </DataTable>
          </div>
        </section>
      </div>

      {edit.editing && (
        <div className="rnd-grading-actions">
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
        </div>
      )}

      {edit.confirm}

      {confirmingDefault && (
        <ConfirmDialog
          title="Xác nhận lưu cấu hình mặc định"
          description={`Bạn có chắc chắn muốn lưu cấu hình hệ số điểm này làm mặc định cho tất cả các đợt tạo mới của chương trình ${round.program}?`}
          confirmLabel="Lưu mặc định"
          cancelLabel="Hủy"
          onCancel={() => setConfirmingDefault(false)}
          onConfirm={() => void handleSave(true)}
        />
      )}
    </div>
  );
};
