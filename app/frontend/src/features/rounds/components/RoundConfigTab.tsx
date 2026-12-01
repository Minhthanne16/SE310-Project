'use client';

import { InfoTip } from '@/components/ui/InfoTip';
import {
  EditActions,
  ReadOnlyChip,
  useEditMode,
} from '@/components/ui/EditMode';
import React, { useMemo, useRef, useState } from 'react';
import toast from 'react-hot-toast';
import { DateInput } from '@/components/ui/DateInput';
import '@/features/rounds/rounds.css';
import {
  roundSpan,
  validateMilestones,
  formatDate,
} from '@/features/rounds/roundUtils';
import {
  autofillMilestones,
  suggestStart,
} from '@/features/rounds/milestoneAutofill';
import {
  validateRoundInput,
  type RoundFieldErrors,
} from '@/features/rounds/roundValidation';
import {
  DuplicateRoundNameError,
  MilestoneOrderError,
  RoundValidationError,
  type RoundService,
} from '@/features/rounds/services/roundService';
import {
  NOTIFY_AUDIENCES,
  ROUND_PROGRAMS,
  type Milestone,
  type NotifyAudience,
  type Round,
  type RoundProgram,
} from '@/types/round';

interface RoundConfigTabProps {
  round: Round;
  roundService: RoundService;
  onSaved: (round: Round) => void;
}

const AUDIENCE_LABEL: Record<NotifyAudience, string> = {
  'Sinh viên': 'Sinh viên',
  'Giảng viên': 'Giảng viên',
  'Tất cả': 'Sinh viên và giảng viên',
};

const sameConfig = (a: Milestone[], b: Milestone[]) =>
  JSON.stringify(a) === JSON.stringify(b);

// Khớp RoundRules.MaxLecturerLoad ở backend.
const LOAD_LIMIT = 50;

// Số nguyên 0..50; 0 = chưa đặt mức nên chỉ so tối thiểu ≤ tối đa khi cả hai > 0.
function validateLoad(min: string, max: string): string | null {
  const valid = (v: string) =>
    /^\d+$/.test(v.trim()) && Number(v) <= LOAD_LIMIT;
  if (!valid(min) || !valid(max))
    return `Nhập số nguyên từ 0 đến ${LOAD_LIMIT}.`;
  if (Number(min) > 0 && Number(max) > 0 && Number(min) > Number(max))
    return 'Số đề tài tối thiểu không được lớn hơn tối đa.';
  return null;
}

// Tab Cấu hình (artboard GiaoVu-DotKhoaLuan): thông tin đợt, mức đề tài mỗi
// giảng viên, 9 mốc với ngày bắt
// đầu/kết thúc, "Thông báo cho", công tắc "Cho nộp trễ" ở các mốc nhận bài.
// Kiểm tra thứ tự mốc ngay khi gõ.
export const RoundConfigTab: React.FC<RoundConfigTabProps> = ({
  round,
  roundService,
  onSaved,
}) => {
  const readOnly = round.status === 'Đã kết thúc';
  // Đợt đã mở (đang diễn ra hoặc đã kết thúc): thông tin đợt và mức đề tài không
  // sửa nữa, giáo vụ chỉ tiếp tục cập nhật các mốc thời gian.
  const infoLocked = round.status !== 'Nháp';
  const [draft, setDraft] = useState<Milestone[]>(round.milestones);
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);

  // Thông tin đợt (chỉ sửa được khi Nháp): chương trình, tên đợt và số SV tối đa mỗi nhóm. Tên lưu
  // của đợt là "{chương trình} · {tên đợt}" như hộp Tạo đợt.
  const [program, setProgram] = useState<RoundProgram>(round.program);
  const [label, setLabel] = useState(round.periodLabel);
  const [maxGroupSize, setMaxGroupSize] = useState<string>(
    String(round.maxGroupSize ?? 2),
  );
  const [autofillStart, setAutofillStart] = useState<string>(
    round.milestones[0]?.startDate || '',
  );
  const [infoSaving, setInfoSaving] = useState(false);
  const [infoError, setInfoError] = useState<string | null>(null);
  const [serverFields, setServerFields] = useState<RoundFieldErrors>({});

  const cleanLabel = label.trim().replace(/\s+/g, ' ');
  const parsedGroupSize = Number(maxGroupSize);
  const groupSizeError =
    !/^\d+$/.test(maxGroupSize.trim()) ||
    parsedGroupSize < 1 ||
    parsedGroupSize > 10
      ? 'Số SV tối đa mỗi nhóm từ 1 đến 10.'
      : null;

  const infoDirty =
    !infoLocked &&
    (program !== round.program ||
      cleanLabel !== round.periodLabel ||
      maxGroupSize !== String(round.maxGroupSize ?? 2));
  const infoFields = validateRoundInput({
    name: `${program} · ${cleanLabel}`,
    program,
    periodLabel: cleanLabel,
  });
  // Lỗi tên đợt hiện khi đang sửa; lỗi từ máy chủ (trùng tên) hiện đến khi sửa tiếp.
  const labelError = infoDirty
    ? (infoFields.periodLabel ?? serverFields.name ?? serverFields.periodLabel)
    : undefined;
  const infoInvalid = Object.keys(infoFields).length > 0 || !!groupSizeError;

  // Số đề tài mỗi GV (chỉ sửa khi Nháp). Giữ chuỗi để ô trống khi đang gõ.
  const [loadMin, setLoadMin] = useState(String(round.lecturerLoadMin));
  const [loadMax, setLoadMax] = useState(String(round.lecturerLoadMax));
  const [loadSaving, setLoadSaving] = useState(false);
  const [loadSaveError, setLoadSaveError] = useState<string | null>(null);
  const loadDirty =
    !infoLocked &&
    (loadMin !== String(round.lecturerLoadMin) ||
      loadMax !== String(round.lecturerLoadMax));
  const loadError = validateLoad(loadMin, loadMax);

  const errors = useMemo(() => validateMilestones(draft), [draft]);
  const errorCount = Object.keys(errors).length;
  const invalid = errorCount > 0;
  const dirty = !sameConfig(draft, round.milestones);
  // Chỉ báo động (role=alert) khi dòng đã đủ hai ngày mà sai; dòng mới nhập
  // một ngày chỉ hiện lỗi tại dòng.
  const hardInvalid = draft.some(
    (m) => errors[m.key] && m.startDate && m.endDate,
  );
  const weekOne = roundSpan(round.milestones)?.start ?? '';

  const infoEdit = useEditMode({
    dirty: infoDirty,
    onSave: () => saveInfo(),
    onDiscard: () => {
      setProgram(round.program);
      setLabel(round.periodLabel);
      setMaxGroupSize(String(round.maxGroupSize ?? 2));
      setServerFields({});
      setInfoError(null);
    },
  });
  const loadEdit = useEditMode({
    dirty: loadDirty,
    onSave: () => saveLoad(),
    onDiscard: () => {
      setLoadMin(String(round.lecturerLoadMin));
      setLoadMax(String(round.lecturerLoadMax));
      setLoadSaveError(null);
    },
  });
  // Đợt Nháp còn trống mốc thì mở sẵn chế độ sửa; lưu xong về chỉ xem.
  const msEdit = useEditMode({
    initial:
      round.status === 'Nháp' &&
      round.milestones.every((m) => !m.startDate && !m.endDate),
    dirty,
    onSave: () => save(),
    onDiscard: () => {
      setDraft(round.milestones);
      setSaveError(null);
    },
  });

  // Bản đợt mới nhất đã lưu: lưu hai mục liền nhau không được gửi lại tên cũ.
  const latestRound = useRef(round);
  latestRound.current = round;
  // Các lệnh lưu của tab chạy lần lượt: API đợt ghi đè cả tên, chương trình.
  const queue = useRef<Promise<unknown>>(Promise.resolve());
  const inOrder = (job: () => Promise<Round>) => {
    const run = queue.current.then(async () => {
      const updated = await job();
      latestRound.current = updated;
      return updated;
    });
    queue.current = run.catch(() => undefined);
    return run;
  };

  const saveInfo = async () => {
    if (!infoDirty) return true;
    if (infoSaving || infoInvalid) {
      toast.error('Chưa lưu được. Sửa các mục báo lỗi trước.');
      return false;
    }
    setInfoSaving(true);
    setInfoError(null);
    setServerFields({});
    try {
      const updated = await inOrder(() =>
        roundService.update(round.id, {
          name: `${program} · ${cleanLabel}`,
          program,
          periodLabel: cleanLabel,
          maxGroupSize: parsedGroupSize,
        }),
      );
      toast.success('Đã lưu thông tin đợt.');
      infoEdit.finish();
      setProgram(updated.program);
      setLabel(updated.periodLabel);
      setMaxGroupSize(String(updated.maxGroupSize ?? 2));
      onSaved(updated);
      return true;
    } catch (err: unknown) {
      if (err instanceof DuplicateRoundNameError)
        setServerFields({ periodLabel: err.message });
      else if (err instanceof RoundValidationError) setServerFields(err.fields);
      else
        setInfoError(
          err instanceof Error && err.message
            ? err.message
            : 'Lưu thông tin đợt thất bại. Thử lại sau.',
        );
    } finally {
      setInfoSaving(false);
    }
    return false;
  };

  const saveLoad = async () => {
    if (!loadDirty) return true;
    if (loadSaving || loadError) {
      toast.error('Chưa lưu được. Sửa các mục báo lỗi trước.');
      return false;
    }
    setLoadSaving(true);
    setLoadSaveError(null);
    try {
      const updated = await inOrder(() =>
        roundService.update(round.id, {
          name: latestRound.current.name,
          program: latestRound.current.program,
          periodLabel: latestRound.current.periodLabel,
          lecturerLoadMin: Number(loadMin),
          lecturerLoadMax: Number(loadMax),
        }),
      );
      toast.success('Đã lưu số đề tài mỗi giảng viên.');
      loadEdit.finish();
      setLoadMin(String(updated.lecturerLoadMin));
      setLoadMax(String(updated.lecturerLoadMax));
      onSaved(updated);
      return true;
    } catch (err: unknown) {
      setLoadSaveError(
        err instanceof RoundValidationError
          ? Object.values(err.fields)[0] || err.message
          : err instanceof Error && err.message
            ? err.message
            : 'Lưu số đề tài thất bại. Thử lại sau.',
      );
    } finally {
      setLoadSaving(false);
    }
    return false;
  };

  const patch = (key: Milestone['key'], change: Partial<Milestone>) => {
    setDraft((list) =>
      list.map((m) => (m.key === key ? { ...m, ...change } : m)),
    );
    setSaveError(null);
  };

  const save = async () => {
    if (!dirty) return true;
    if (saving || invalid) {
      toast.error('Chưa lưu được. Sửa các mục báo lỗi trước.');
      return false;
    }
    setSaving(true);
    setSaveError(null);
    try {
      const updated = await inOrder(() =>
        roundService.updateMilestones(round.id, draft),
      );
      toast.success(
        round.status === 'Nháp'
          ? 'Đã lưu cấu hình. Đợt đang Nháp nên chưa gửi thông báo.'
          : 'Đã lưu cấu hình. Giảng viên và sinh viên trong đợt nhận thông báo về các mốc đã đổi.',
      );
      setDraft(updated.milestones);
      msEdit.finish();
      onSaved(updated);
      return true;
    } catch (err: unknown) {
      setSaveError(
        err instanceof MilestoneOrderError
          ? 'Có mốc sai thứ tự. Sửa các dòng báo lỗi rồi lưu lại.'
          : err instanceof Error && err.message
            ? err.message
            : 'Lưu cấu hình thất bại. Thử lại sau.',
      );
    } finally {
      setSaving(false);
    }
    return false;
  };

  const handleAutofill = () => {
    if (!autofillStart) {
      toast.error('Vui lòng chọn ngày bắt đầu đợt trước khi tự điền.');
      return;
    }
    const hasExisting = draft.some((m) => m.startDate || m.endDate);
    if (
      hasExisting &&
      typeof window !== 'undefined' &&
      !window.confirm(
        'Tự điền 9 mốc sẽ ghi đè các ngày đã nhập. Bạn có chắc chắn muốn tiếp tục?',
      )
    ) {
      return;
    }
    setDraft(autofillMilestones(draft, autofillStart));
    setSaveError(null);
    toast.success('Đã tự điền 9 mốc theo số tuần chuẩn.');
  };

  return (
    <div className="rnd-panel">
      <section
        ref={infoEdit.areaRef}
        className="rnd-section"
        aria-labelledby="round-info-title"
      >
        <div className="app-edit-head">
          <div className="app-edit-title">
            <h2 id="round-info-title">Thông tin đợt</h2>
            <InfoTip label="Giải thích thông tin đợt">
              Ngày bắt đầu tuần 1 là thứ Hai của tuần chứa mốc sớm nhất; đổi
              bằng cách sửa ngày các mốc bên dưới. Tối thiểu luôn là 1 sinh viên
              (sinh viên có thể làm việc một mình hoặc theo nhóm đến tối đa quy
              định).
            </InfoTip>
            {!infoLocked && <ReadOnlyChip edit={infoEdit} />}
          </div>
          {!infoLocked && (
            <EditActions
              edit={infoEdit}
              label="thông tin đợt"
              saveLabel="Lưu thông tin đợt"
              saveDisabled={!infoDirty || infoInvalid}
              saving={infoSaving}
            />
          )}
        </div>
        {infoLocked && (
          <p className="rnd-note rnd-note-warn">
            Đợt đã mở nên không chỉnh sửa mục này nữa. Giáo vụ chỉ tiếp tục cập
            nhật các mốc thời gian.
          </p>
        )}
        <div className="rnd-info-grid">
          <label className="rnd-label">
            Chương trình
            <select
              className="rnd-select"
              disabled={!infoEdit.editing || infoSaving}
              value={infoLocked ? round.program : program}
              onChange={(e) => {
                setProgram(e.target.value as RoundProgram);
                setServerFields({});
                setInfoError(null);
              }}
            >
              {ROUND_PROGRAMS.map((p) => (
                <option key={p} value={p}>
                  {p}
                </option>
              ))}
            </select>
          </label>
          <div className="rnd-label">
            <label htmlFor="round-info-label">Tên đợt</label>
            <input
              id="round-info-label"
              type="text"
              className="rnd-input"
              disabled={!infoEdit.editing || infoSaving}
              value={infoLocked ? round.periodLabel : label}
              aria-invalid={labelError ? true : undefined}
              aria-describedby={
                labelError ? 'round-info-label-error' : undefined
              }
              onChange={(e) => {
                setLabel(e.target.value);
                setServerFields({});
                setInfoError(null);
              }}
            />
            {labelError && (
              <span id="round-info-label-error" className="rnd-field-err">
                {labelError}
              </span>
            )}
          </div>
          <label className="rnd-label">
            Ngày bắt đầu tuần 1
            <DateInput
              className="rnd-input"
              readOnly
              value={weekOne}
              onChange={() => {}}
            />
          </label>
          <div className="rnd-label">
            <label htmlFor="round-max-group-size">Số SV tối đa mỗi nhóm</label>
            <input
              id="round-max-group-size"
              type="number"
              className="rnd-input"
              min={1}
              max={10}
              step={1}
              inputMode="numeric"
              disabled={!infoEdit.editing || infoSaving}
              value={infoLocked ? (round.maxGroupSize ?? 2) : maxGroupSize}
              aria-invalid={groupSizeError ? true : undefined}
              aria-describedby={
                groupSizeError ? 'round-group-size-error' : undefined
              }
              onChange={(e) => {
                setMaxGroupSize(e.target.value);
                setServerFields({});
                setInfoError(null);
              }}
            />
            {groupSizeError && (
              <span id="round-group-size-error" className="rnd-field-err">
                {groupSizeError}
              </span>
            )}
          </div>
        </div>
        {infoError && (
          <p role="alert" className="rnd-field-err">
            {infoError}
          </p>
        )}
        {infoEdit.confirm}
      </section>

      <section
        ref={loadEdit.areaRef}
        className="rnd-section"
        aria-labelledby="round-load-title"
      >
        <div className="app-edit-head">
          <div className="app-edit-title">
            <h2 id="round-load-title">
              Số đề tài mỗi giảng viên nhận hướng dẫn
            </h2>
            <InfoTip label="Giải thích số đề tài mỗi giảng viên">
              Tính cả đề tài giảng viên gửi và đề tài sinh viên đề xuất đã được
              giảng viên chấp nhận. Hai mức chỉ để cảnh báo: dưới tối thiểu khi
              hết hạn gửi đề tài, vượt tối đa khi chấp nhận hoặc khi có nhóm
              đăng ký; không chặn thao tác nào. Giá trị 0 nghĩa là chưa đặt mức
              nên chưa cảnh báo.
            </InfoTip>
            {!infoLocked && <ReadOnlyChip edit={loadEdit} />}
          </div>
          {!infoLocked && (
            <EditActions
              edit={loadEdit}
              label="số đề tài mỗi giảng viên"
              saveLabel="Lưu số đề tài"
              saveDisabled={!loadDirty || !!loadError}
              saving={loadSaving}
            />
          )}
        </div>
        {infoLocked && (
          <p className="rnd-note rnd-note-warn">
            Đợt đã mở nên không chỉnh sửa mục này nữa. Giáo vụ chỉ tiếp tục cập
            nhật các mốc thời gian.
          </p>
        )}
        <div className="rnd-info-grid">
          <label className="rnd-label">
            Tối thiểu
            <input
              type="number"
              className="rnd-input"
              min={0}
              max={LOAD_LIMIT}
              step={1}
              inputMode="numeric"
              readOnly={infoLocked}
              disabled={!loadEdit.editing || loadSaving}
              aria-invalid={loadError ? true : undefined}
              aria-describedby={loadError ? 'round-load-error' : undefined}
              value={loadMin}
              onChange={(e) => {
                setLoadMin(e.target.value);
                setLoadSaveError(null);
              }}
            />
          </label>
          <label className="rnd-label">
            Tối đa
            <input
              type="number"
              className="rnd-input"
              min={0}
              max={LOAD_LIMIT}
              step={1}
              inputMode="numeric"
              readOnly={infoLocked}
              disabled={!loadEdit.editing || loadSaving}
              aria-invalid={loadError ? true : undefined}
              aria-describedby={loadError ? 'round-load-error' : undefined}
              value={loadMax}
              onChange={(e) => {
                setLoadMax(e.target.value);
                setLoadSaveError(null);
              }}
            />
          </label>
        </div>
        {!infoLocked && (loadError || loadSaveError) && (
          <p id="round-load-error" className="rnd-field-err" role="alert">
            {loadError ?? loadSaveError}
          </p>
        )}
        {loadEdit.confirm}
      </section>

      <section
        ref={msEdit.areaRef}
        className="rnd-section rnd-section-flush"
        aria-labelledby="round-config-title"
      >
        <div className="rnd-section-head">
          <div className="app-edit-head">
            <div className="app-edit-title">
              <h2 id="round-config-title">Mốc thời gian</h2>
              {!readOnly && <ReadOnlyChip edit={msEdit} />}
            </div>
            {!readOnly && (
              <EditActions
                edit={msEdit}
                label="mốc thời gian"
                saveLabel="Lưu và thông báo thay đổi"
                saveDisabled={!dirty || invalid}
                saving={saving}
                describedBy={invalid ? 'save-why' : undefined}
              />
            )}
          </div>
        </div>
        {(invalid && msEdit.editing) || saveError ? (
          <p className="rnd-save-note">
            {invalid && (
              <b id="save-why" className="rnd-save-why">
                Chưa lưu được: còn {errorCount} mốc sai thứ tự.
              </b>
            )}
            {saveError && (
              <b role="alert" className="rnd-save-why">
                {saveError}
              </b>
            )}
          </p>
        ) : null}
        {msEdit.editing && (
          <div className="rnd-autofill-bar">
            <label className="rnd-label">
              Ngày bắt đầu đợt
              <input
                type="date"
                className="rnd-date"
                value={autofillStart}
                onChange={(e) => setAutofillStart(e.target.value)}
              />
            </label>
            <button type="button" className="rnd-btn" onClick={handleAutofill}>
              Tự điền 9 mốc
            </button>
          </div>
        )}
        <div className="rnd-table-scroll">
          <table className="rnd-table rnd-table-ms">
            <thead>
              <tr>
                <th scope="col">Mục</th>
                <th scope="col">Bắt đầu</th>
                <th scope="col">Kết thúc</th>
                <th scope="col">Nộp trễ</th>
                <th scope="col">Thông báo cho</th>
              </tr>
            </thead>
            <tbody>
              {draft.map((m, index) => {
                const error = errors[m.key];
                const errorId = `milestone-${m.key}-error`;
                const invalidProps = error
                  ? {
                      'aria-invalid': true as const,
                      'aria-describedby': errorId,
                    }
                  : {};
                return (
                  <tr key={m.key} className={error ? 'rnd-ms-row-bad' : ''}>
                    <th scope="row">
                      <span className="rnd-ms-name">
                        <span>{m.name}</span>
                        {error && (
                          <>
                            <span id={errorId} className="rnd-ms-err">
                              {error}
                            </span>
                            {msEdit.editing &&
                              (() => {
                                const suggested = suggestStart(draft, index);
                                if (!suggested || suggested === m.startDate)
                                  return null;
                                return (
                                  <button
                                    type="button"
                                    className="app-button app-button-small rnd-btn-suggest"
                                    onClick={() =>
                                      patch(m.key, { startDate: suggested })
                                    }
                                  >
                                    Dùng ngày gợi ý ({formatDate(suggested)})
                                  </button>
                                );
                              })()}
                          </>
                        )}
                      </span>
                    </th>
                    <td>
                      <DateInput
                        className="rnd-date"
                        aria-label={`Bắt đầu ${m.name}`}
                        value={m.startDate}
                        disabled={!msEdit.editing}
                        onChange={(startDate) => patch(m.key, { startDate })}
                        {...invalidProps}
                      />
                    </td>
                    <td>
                      <DateInput
                        className="rnd-date"
                        aria-label={`Kết thúc ${m.name}`}
                        value={m.endDate}
                        disabled={!msEdit.editing}
                        onChange={(endDate) => patch(m.key, { endDate })}
                        {...invalidProps}
                      />
                    </td>
                    <td>
                      {m.allowLate === null ? (
                        <>
                          <span className="rnd-na" aria-hidden="true">
                            —
                          </span>
                          <span className="app-visually-hidden">
                            Không áp dụng
                          </span>
                        </>
                      ) : (
                        <label className="rnd-late">
                          <input
                            type="checkbox"
                            role="switch"
                            aria-label={`Cho nộp trễ ${m.name}`}
                            checked={m.allowLate}
                            disabled={!msEdit.editing}
                            onChange={(e) =>
                              patch(m.key, { allowLate: e.target.checked })
                            }
                          />
                          Cho nộp trễ
                        </label>
                      )}
                      {m.allowLate ? (
                        <label className="rnd-late-end">
                          <span>Hạn nộp trễ</span>
                          <DateInput
                            className="rnd-date"
                            aria-label={`Hạn nộp trễ ${m.name}`}
                            value={m.lateEndDate ?? ''}
                            min={m.endDate || undefined}
                            disabled={!msEdit.editing}
                            onChange={(lateEndDate) =>
                              patch(m.key, { lateEndDate })
                            }
                            {...invalidProps}
                          />
                          {!readOnly && !(m.lateEndDate ?? '').trim() ? (
                            <span className="rnd-late-missing">
                              Chưa đặt: sau hạn thường sẽ không nhận bài.
                            </span>
                          ) : null}
                        </label>
                      ) : null}
                    </td>
                    <td>
                      <select
                        aria-label={`Thông báo cho ${m.name}`}
                        value={m.notifyAudience}
                        disabled={!msEdit.editing}
                        onChange={(e) =>
                          patch(m.key, {
                            notifyAudience: e.target.value as NotifyAudience,
                          })
                        }
                      >
                        {NOTIFY_AUDIENCES.map((a) => (
                          <option key={a} value={a}>
                            {AUDIENCE_LABEL[a]}
                          </option>
                        ))}
                      </select>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
        <div
          role={hardInvalid ? 'alert' : 'status'}
          className={`rnd-check-box rnd-check-box-spaced ${invalid ? 'rnd-check-bad' : 'rnd-check-ok'}`}
        >
          <b>
            {invalid
              ? `${errorCount} mốc sai thứ tự. Sửa các dòng tô đỏ để lưu được.`
              : 'Các mốc đúng thứ tự.'}
          </b>
          <span>
            Thứ tự bắt buộc: mỗi mục kết thúc không trước ngày bắt đầu; các mục
            bắt đầu theo đúng thứ tự trong bảng (giảng viên gửi đề tài, công bố
            đề tài và đăng ký, đề cương, giữa kỳ, cuối kỳ, lịch phản biện, lịch
            bảo vệ, thời gian cho điểm, chốt bản cuối).
          </span>
        </div>
      </section>

      {msEdit.confirm}
    </div>
  );
};
