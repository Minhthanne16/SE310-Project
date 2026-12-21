'use client';

import React, { useCallback, useEffect, useState } from 'react';
import { FileSpreadsheet, Pencil, Plus, Trash2 } from 'lucide-react';
import toast from 'react-hot-toast';
import '@/features/topics/topics.css';
import {
  effectiveMaxGroupSize,
  formatDate,
} from '@/features/rounds/roundUtils';
import { TopicStatusChip } from '@/features/topics/components/TopicChips';
import {
  lecturerTopicService as defaultService,
  type LecturerTopicService,
} from '@/features/topics/services/topicApiService';
import { useDialogFocus } from '@/lib/useDialogFocus';
import {
  StudentPicker,
  type PickedStudent,
} from '@/features/topics/components/StudentPicker';
import type { Round } from '@/types/round';
import type { LecturerTopicList, TopicDto, TopicInput } from '@/types/topic';
import { DataTable, type DataTableColumn } from '@/components/ui/DataTable';
import { TopicImportDialog } from '@/features/topics/components/TopicImportDialog';

const MY_TOPIC_COLUMNS: DataTableColumn[] = [
  { key: 'c0', header: 'Đề tài' },
  { key: 'c1', header: 'Lĩnh vực' },
  { key: 'c2', header: 'Trạng thái' },
  { key: 'c3', header: 'Thao tác', hideHeader: true, align: 'end' },
];

interface LecturerTopicsPageProps {
  service?: LecturerTopicService;
  // Nhúng trong trang đợt /gv/dot/{id} (PDR-079): đợt gắn sẵn, không có ô chọn đợt.
  roundId?: string;
}

// Gợi ý cho ô Lĩnh vực (vẫn nhập tự do).
const FIELD_SUGGESTIONS = [
  'Phát triển phần mềm',
  'Trí tuệ nhân tạo',
  'Khoa học dữ liệu',
  'Hệ thống thông tin',
  'An toàn thông tin',
  'Mạng máy tính',
];

const errorText = (err: unknown, fallback: string) =>
  err instanceof Error && err.message ? err.message : fallback;

const dateText = (iso: string) => (iso ? formatDate(iso.slice(0, 10)) : '');

const emptyInput = (): TopicInput => ({
  title: '',
  field: '',
  description: '',
  requirements: '',
});

type FormErrors = Partial<Record<keyof TopicInput, string>>;

function validate(input: TopicInput): FormErrors {
  const errors: FormErrors = {};
  if (!input.title.trim()) errors.title = 'Nhập tên đề tài.';
  if (!input.field.trim()) errors.field = 'Chọn lĩnh vực.';
  if (!input.description.trim()) errors.description = 'Nhập mô tả đề tài.';
  return errors;
}

// Lý do không thêm/sửa/xóa và mức đề tài của đợt (DESIGN · Đề tài của tôi).
function PhaseNote({ data }: { data: LecturerTopicList }) {
  const { round } = data;
  if (round.topicsPublishedAt)
    return (
      <p className="tpc-publish-line" role="status">
        Đã công bố danh sách ngày {dateText(round.topicsPublishedAt)}: không
        thêm hoặc xóa đề tài; chỉ sửa mô tả và yêu cầu của đề tài chưa có nhóm.
      </p>
    );
  return (
    <p className="tpc-publish-line" role="status">
      Đang gửi đề tài
      {round.submissionEnd ? ` (hạn ${dateText(round.submissionEnd)})` : ''}:
      thêm, sửa, xóa tự do đến khi Giáo vụ công bố danh sách.
    </p>
  );
}

function LoadNote({ data }: { data: LecturerTopicList }) {
  const { load } = data;
  if (load.level === 'over')
    return (
      <div className="tpc-banner tpc-banner-warn" role="note">
        Bạn đang có {load.count} đề tài, vượt mức tối đa {load.max} đề tài của
        đợt. Đây chỉ là cảnh báo, Giáo vụ sẽ thấy cờ “GV vượt mức”.
      </div>
    );
  if (load.level === 'below')
    return (
      <div className="tpc-banner tpc-banner-info" role="note">
        Bạn đang có {load.count} đề tài, chưa đạt mức tối thiểu {load.min} đề
        tài của đợt.
      </div>
    );
  return null;
}

interface TopicFormProps {
  topic: TopicDto | null;
  onCancel: () => void;
  onSubmit: (input: TopicInput) => Promise<void>;
  // Có đợt và đang trong mốc gửi đề tài thì hiện ô chọn Sinh viên giữ chỗ (PDR-068, P9d).
  reservation?: { roundId: string; maxGroupSize: number } | null;
}

type TextKey = Exclude<keyof TopicInput, 'reservedStudentIds'>;

const TopicForm: React.FC<TopicFormProps> = ({
  topic,
  onCancel,
  onSubmit,
  reservation = null,
}) => {
  const [picked, setPicked] = useState<PickedStudent[]>(
    (topic?.reservations ?? []).map((r) => ({
      id: r.studentId,
      code: r.code,
      name: r.name,
      locked: r.status === 'Confirmed',
    })),
  );
  const [values, setValues] = useState<TopicInput>(
    topic
      ? {
          title: topic.title,
          field: topic.field,
          description: topic.description,
          requirements: topic.requirements ?? '',
        }
      : emptyInput(),
  );
  const [errors, setErrors] = useState<FormErrors>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const dialogRef = useDialogFocus<HTMLDivElement>();

  const set = (key: TextKey, value: string) => {
    setValues((v) => ({ ...v, [key]: value }));
    setErrors((e) => ({ ...e, [key]: undefined }));
    setServerError(null);
  };

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    const found = validate(values);
    setErrors(found);
    if (Object.keys(found).length > 0 || saving) return;
    setSaving(true);
    try {
      await onSubmit(
        reservation
          ? { ...values, reservedStudentIds: picked.map((p) => p.id) }
          : values,
      );
    } catch (err: unknown) {
      setServerError(errorText(err, 'Không lưu được đề tài.'));
      setSaving(false);
    }
  };

  const field = (
    key: TextKey,
    label: string,
    options: { required?: boolean; multiline?: boolean; locked?: boolean },
  ) => {
    const id = `topic-${key}`;
    const errorId = `${id}-error`;
    const common = {
      id,
      value: values[key],
      disabled: options.locked || saving,
      'aria-invalid': errors[key] ? true : undefined,
      'aria-describedby': errors[key] ? errorId : undefined,
    };
    return (
      <div className="tpc-form-field">
        <label htmlFor={id}>
          {label}
          {options.required && <span aria-hidden="true"> *</span>}
        </label>
        {options.multiline ? (
          <textarea
            {...common}
            rows={key === 'description' ? 5 : 3}
            onChange={(e) => set(key, e.target.value)}
          />
        ) : (
          <input
            {...common}
            list={key === 'field' ? 'topic-field-options' : undefined}
            onChange={(e) => set(key, e.target.value)}
          />
        )}
        {errors[key] && (
          <p id={errorId} className="tpc-form-error">
            {errors[key]}
          </p>
        )}
      </div>
    );
  };

  return (
    <div className="tpc-backdrop">
      <div
        ref={dialogRef}
        className="tpc-dialog tpc-dialog-wide"
        role="dialog"
        aria-modal="true"
        aria-labelledby="topic-form-title"
        onKeyDown={(e) => e.key === 'Escape' && !saving && onCancel()}
      >
        <h2 id="topic-form-title">
          {topic ? `Sửa đề tài ${topic.code}` : 'Thêm đề tài'}
        </h2>
        {serverError && (
          <p className="tpc-dialog-err" role="alert">
            {serverError}
          </p>
        )}
        <form className="tpc-form" onSubmit={submit} noValidate>
          {field('title', 'Tên đề tài', { required: true })}
          {field('field', 'Lĩnh vực', { required: true })}
          <datalist id="topic-field-options">
            {FIELD_SUGGESTIONS.map((f) => (
              <option key={f} value={f} />
            ))}
          </datalist>
          {field('description', 'Mô tả', { required: true, multiline: true })}
          {field('requirements', 'Yêu cầu', { multiline: true })}
          {reservation && (
            <StudentPicker
              roundId={reservation.roundId}
              maxGroupSize={reservation.maxGroupSize}
              value={picked}
              onChange={setPicked}
              disabled={saving}
            />
          )}
          <div className="tpc-dialog-actions">
            <button
              type="button"
              className="tpc-btn"
              onClick={onCancel}
              disabled={saving}
            >
              Hủy
            </button>
            <button
              type="submit"
              className="tpc-btn tpc-btn-primary"
              disabled={saving}
              aria-busy={saving}
            >
              {saving ? 'Đang lưu...' : topic ? 'Lưu thay đổi' : 'Gửi đề tài'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
};

interface ConfirmDeleteProps {
  topic: TopicDto;
  onCancel: () => void;
  onConfirm: () => Promise<void>;
}

const ConfirmDelete: React.FC<ConfirmDeleteProps> = ({
  topic,
  onCancel,
  onConfirm,
}) => {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const dialogRef = useDialogFocus<HTMLDivElement>();
  return (
    <div className="tpc-backdrop">
      <div
        ref={dialogRef}
        className="tpc-dialog"
        role="alertdialog"
        aria-modal="true"
        aria-labelledby="topic-delete-title"
        aria-describedby="topic-delete-text"
        onKeyDown={(e) => e.key === 'Escape' && !busy && onCancel()}
      >
        <h2 id="topic-delete-title">Xóa đề tài?</h2>
        <p id="topic-delete-text">
          Xóa “{topic.title}” ({topic.code}). Đề tài chưa công bố nên sinh viên
          chưa thấy; thao tác không hoàn tác được.
        </p>
        {error && (
          <p className="tpc-dialog-err" role="alert">
            {error}
          </p>
        )}
        <div className="tpc-dialog-actions">
          <button
            type="button"
            className="tpc-btn"
            onClick={onCancel}
            disabled={busy}
          >
            Giữ đề tài
          </button>
          <button
            type="button"
            className="tpc-btn tpc-btn-danger"
            disabled={busy}
            onClick={async () => {
              setBusy(true);
              try {
                await onConfirm();
              } catch (err: unknown) {
                setError(errorText(err, 'Không xóa được đề tài.'));
                setBusy(false);
              }
            }}
          >
            {busy ? 'Đang xóa...' : 'Xóa đề tài'}
          </button>
        </div>
      </div>
    </div>
  );
};

type Dialog =
  | { kind: 'create' }
  | { kind: 'edit'; topic: TopicDto }
  | { kind: 'delete'; topic: TopicDto }
  | { kind: 'import' }
  | null;

// GV-DeTai: gửi đề tài vào đợt, sửa, xóa (P03-S01, PDR-053).
export const LecturerTopicsPage: React.FC<LecturerTopicsPageProps> = ({
  service = defaultService,
  roundId: fixedRoundId,
}) => {
  const embedded = Boolean(fixedRoundId);
  const [rounds, setRounds] = useState<Round[] | null>(embedded ? [] : null);
  const [roundId, setRoundId] = useState(fixedRoundId ?? '');
  const [data, setData] = useState<LecturerTopicList | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [dialog, setDialog] = useState<Dialog>(null);

  useEffect(() => {
    if (embedded) return;
    let cancelled = false;
    service
      .listRounds()
      .then((list) => {
        if (cancelled) return;
        const visible = list.filter((r) => r.status !== 'Nháp');
        setRounds(visible);
        setRoundId(
          (visible.find((r) => r.status === 'Đang diễn ra') ?? visible[0])
            ?.id ?? '',
        );
      })
      .catch((err: unknown) => {
        if (!cancelled) setError(errorText(err, 'Không tải được đợt.'));
      });
    return () => {
      cancelled = true;
    };
  }, [service, embedded]);

  const load = useCallback(
    async (id: string) => {
      try {
        setError(null);
        setData(await service.listMine(id));
      } catch (err: unknown) {
        setError(errorText(err, 'Không tải được đề tài.'));
      }
    },
    [service],
  );

  useEffect(() => {
    if (roundId) void load(roundId);
  }, [roundId, load]);

  const afterChange = async (message: string) => {
    setDialog(null);
    toast.success(message);
    await load(roundId);
  };

  if (error && !data)
    return (
      <section className="status-state" role="alert">
        <h2>Không tải được đề tài</h2>
        <p>{error}</p>
      </section>
    );
  if (rounds === null)
    return (
      <p role="status" className="app-muted">
        Đang tải đề tài...
      </p>
    );
  if (!embedded && rounds.length === 0)
    return (
      <div className="tpc-page">
        <div className="tpc-head">
          <div className="tpc-head-text">
            <h1>Đề tài của tôi</h1>
          </div>
        </div>
        <section className="status-state app-empty">
          <h2>Chưa có đợt</h2>
          <p>
            Bạn chưa thuộc đợt khóa luận nào đang mở. Giáo vụ thêm giảng viên
            vào đợt trước khi gửi đề tài.
          </p>
        </section>
      </div>
    );

  const current = data && data.round.roundId === roundId ? data : null;
  // Ô chọn Sinh viên chỉ có trong mốc gửi đề tài (trước công bố), PDR-068.
  const reservationFor = (topic: TopicDto | null) =>
    current?.round.canSubmit && (topic === null || topic.canEdit === 'all')
      ? {
          roundId,
          maxGroupSize: effectiveMaxGroupSize(current.round.maxGroupSize),
        }
      : null;
  const warn = (saved: TopicDto) =>
    (saved.warnings ?? []).forEach((w) => toast(w, { icon: '⚠️' }));

  return (
    <div className="tpc-page">
      {!embedded && (
        <div className="tpc-round-row">
          <label htmlFor="gv-round">Đợt</label>
          <select
            id="gv-round"
            className="tpc-select"
            value={roundId}
            onChange={(e) => {
              // Không xóa data: chỉ dữ liệu khớp đợt đang chọn mới hiện (current),
              // chọn lại đúng đợt cũ thì effect không chạy lại.
              setRoundId(e.target.value);
            }}
          >
            {rounds.map((r) => (
              <option key={r.id} value={r.id}>
                {r.name}
              </option>
            ))}
          </select>
        </div>
      )}

      <div className="tpc-head">
        <div className="tpc-head-text">
          {embedded ? <h2>Đề tài của tôi</h2> : <h1>Đề tài của tôi</h1>}
          <p>
            Gửi đề tài vào đợt để Giáo vụ công bố cho sinh viên đăng ký. Số đề
            tài của bạn gồm đề tài bạn gửi và đề xuất của sinh viên bạn đã chấp
            nhận.
          </p>
        </div>
        <div className="tpc-actions">
          <button
            type="button"
            className="tpc-btn"
            disabled={!current?.round.canSubmit}
            aria-describedby={
              current && !current.round.canSubmit
                ? 'gv-submit-blocked'
                : undefined
            }
            onClick={() => setDialog({ kind: 'import' })}
          >
            <FileSpreadsheet size={16} aria-hidden="true" />
            Nhập từ Excel
          </button>
          <button
            type="button"
            className="tpc-btn tpc-btn-primary"
            disabled={!current?.round.canSubmit}
            aria-describedby={
              current && !current.round.canSubmit
                ? 'gv-submit-blocked'
                : undefined
            }
            onClick={() => {
              setDialog({ kind: 'create' });
            }}
          >
            <Plus size={16} aria-hidden="true" />
            Thêm đề tài
          </button>
        </div>
      </div>

      {current && <PhaseNote data={current} />}
      {current &&
        !current.round.canSubmit &&
        current.round.submitBlockedReason && (
          <p id="gv-submit-blocked" className="tpc-hint">
            {current.round.submitBlockedReason}
          </p>
        )}
      {current && <LoadNote data={current} />}
      {error && (
        <div className="tpc-banner tpc-banner-err" role="alert">
          {error}
        </div>
      )}

      {!current ? (
        <div className="tpc-tablebox">
          <DataTable
            framed={false}
            minWidth={600}
            aria-label="Đề tài của tôi"
            columns={MY_TOPIC_COLUMNS}
            loading
            loadingLabel="Đang tải đề tài..."
          >
            {null}
          </DataTable>
        </div>
      ) : current.items.length === 0 ? (
        <section className="status-state app-empty">
          <h2>Chưa có đề tài</h2>
          <p>
            {current.round.canSubmit
              ? 'Bấm “Thêm đề tài” để gửi đề tài đầu tiên vào đợt.'
              : 'Bạn chưa gửi đề tài nào trong đợt này.'}
          </p>
        </section>
      ) : (
        <div className="tpc-tablebox">
          <DataTable
            framed={false}
            minWidth={600}
            aria-label="Đề tài của tôi"
            columns={MY_TOPIC_COLUMNS}
          >
            {current.items.map((topic) => (
              <tr key={topic.id}>
                <td>
                  <div className="tpc-cell-title">
                    <strong>{topic.title}</strong>
                    <span className="tpc-sub">
                      {topic.code} · {topic.description}
                    </span>
                  </div>
                </td>
                <td>{topic.field}</td>
                <td>
                  <TopicStatusChip status={topic.status} />
                </td>
                <td>
                  <div className="tpc-row-actions">
                    {topic.canEdit !== 'none' && (
                      <button
                        type="button"
                        className="tpc-btn tpc-btn-sm"
                        aria-label={`Sửa ${topic.title}`}
                        onClick={() => {
                          setDialog({ kind: 'edit', topic });
                        }}
                      >
                        <Pencil size={16} aria-hidden="true" />
                        Sửa
                      </button>
                    )}
                    {topic.canDelete && (
                      <button
                        type="button"
                        className="tpc-btn tpc-btn-sm"
                        aria-label={`Xóa ${topic.title}`}
                        onClick={() => {
                          setDialog({ kind: 'delete', topic });
                        }}
                      >
                        <Trash2 size={16} aria-hidden="true" />
                        Xóa
                      </button>
                    )}
                  </div>
                </td>
              </tr>
            ))}
          </DataTable>
        </div>
      )}

      {dialog?.kind === 'create' && (
        <TopicForm
          topic={null}
          onCancel={() => setDialog(null)}
          reservation={reservationFor(null)}
          onSubmit={async (input) => {
            const saved = await service.create(roundId, input);
            warn(saved);
            await afterChange('Đã gửi đề tài.');
          }}
        />
      )}
      {dialog?.kind === 'edit' && (
        <TopicForm
          topic={dialog.topic}
          onCancel={() => setDialog(null)}
          reservation={reservationFor(dialog.topic)}
          onSubmit={async (input) => {
            const saved = await service.update(dialog.topic.id, input);
            warn(saved);
            await afterChange('Đã lưu đề tài.');
          }}
        />
      )}
      {dialog?.kind === 'import' && (
        <TopicImportDialog
          roundId={roundId}
          service={service}
          onClose={() => setDialog(null)}
          onImported={async () => {
            setDialog(null);
            await load(roundId);
          }}
        />
      )}
      {dialog?.kind === 'delete' && (
        <ConfirmDelete
          topic={dialog.topic}
          onCancel={() => setDialog(null)}
          onConfirm={async () => {
            await service.remove(dialog.topic.id);
            await afterChange('Đã xóa đề tài.');
          }}
        />
      )}
    </div>
  );
};
