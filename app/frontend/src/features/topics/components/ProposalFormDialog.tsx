'use client';

import React, { useState } from 'react';
import { effectiveMaxGroupSize } from '@/features/rounds/roundUtils';
import { useDialogFocus } from '@/lib/useDialogFocus';
import type {
  ProposalInput,
  ProposalUpdateInput,
  TopicDetailDto,
  TopicPerson,
} from '@/types/topic';

interface ProposalFormDialogProps {
  roundId: string;
  proposal?: TopicDetailDto;
  supervisors: TopicPerson[];
  existingGroup: boolean;
  maxGroupSize?: number;
  onClose: () => void;
  onSubmit: (input: ProposalInput | ProposalUpdateInput) => Promise<void>;
}

type Values = {
  title: string;
  field: string;
  description: string;
  requirements: string;
};

type Field = keyof Values | 'supervisorIds';
type Errors = Partial<Record<Field, string>>;

const initialValues = (proposal?: TopicDetailDto): Values => ({
  title: proposal?.title ?? '',
  field: proposal?.field ?? '',
  description: proposal?.description ?? '',
  requirements: proposal?.requirements ?? '',
});

// Sửa đề xuất: chọn sẵn GV còn đang chờ trả lời (PDR-092).
const initialLecturers = (proposal?: TopicDetailDto): string[] =>
  proposal
    ? (proposal.invitations ?? [])
        .filter((i) => i.status === 'Pending')
        .map((i) => i.lecturer.id)
    : [];

// GV đã từ chối không mời lại được trong cùng đề xuất.
const refusedLecturers = (proposal?: TopicDetailDto): Set<string> =>
  new Set(
    (proposal?.invitations ?? [])
      .filter((i) => i.status === 'Rejected')
      .map((i) => i.lecturer.id),
  );

const errorText = (error: unknown) =>
  error instanceof Error && error.message
    ? error.message
    : 'Không lưu được đề xuất. Thử lại sau.';

function validate(values: Values, lecturers: string[]): Errors {
  const errors: Errors = {};
  if (!values.title.trim()) errors.title = 'Nhập tên đề tài.';
  if (!values.field.trim()) errors.field = 'Nhập lĩnh vực.';
  if (!values.description.trim()) errors.description = 'Nhập mô tả đề tài.';
  if (lecturers.length === 0)
    errors.supervisorIds = 'Chọn ít nhất một giảng viên.';
  return errors;
}

// Form dùng cho cả tạo mới, gửi lại bằng nhóm đã giữ, và sửa đơn còn chờ.
// Mã thành viên chỉ xuất hiện lúc tạo nhóm lần đầu; backend vẫn là nơi xác thực mã.
export const ProposalFormDialog: React.FC<ProposalFormDialogProps> = ({
  roundId,
  proposal,
  supervisors,
  existingGroup,
  maxGroupSize = 2,
  onClose,
  onSubmit,
}) => {
  const [values, setValues] = useState<Values>(() => initialValues(proposal));
  const [errors, setErrors] = useState<Errors>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [memberCodes, setMemberCodes] = useState<string[]>([]);
  const [lecturers, setLecturers] = useState<string[]>(() =>
    initialLecturers(proposal),
  );
  const refused = refusedLecturers(proposal);
  const dialogRef = useDialogFocus<HTMLDivElement>();
  const editing = !!proposal;

  const toggleLecturer = (id: string, checked: boolean) => {
    setLecturers((cur) =>
      checked ? [...cur, id] : cur.filter((item) => item !== id),
    );
    setErrors((current) => ({ ...current, supervisorIds: undefined }));
    setServerError(null);
  };

  const set = (field: keyof Values, value: string) => {
    setValues((current) => ({ ...current, [field]: value }));
    setErrors((current) => ({ ...current, [field]: undefined }));
    setServerError(null);
  };

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    const nextErrors = validate(values, lecturers);
    setErrors(nextErrors);
    if (Object.keys(nextErrors).length > 0 || saving) return;
    setSaving(true);
    try {
      const common = {
        title: values.title,
        field: values.field,
        description: values.description,
        requirements: values.requirements,
        supervisorIds: lecturers,
      };
      await onSubmit(
        editing
          ? common
          : {
              ...common,
              roundId,
              memberCodes: existingGroup
                ? []
                : memberCodes.map((c) => c.trim()).filter(Boolean),
            },
      );
    } catch (error: unknown) {
      setServerError(errorText(error));
      setSaving(false);
    }
  };

  const field = (
    name: keyof Values,
    label: string,
    multiline = false,
    required = false,
  ) => {
    const id = `proposal-${name}`;
    const errorId = `${id}-error`;
    return (
      <div className="tpc-form-field">
        <label htmlFor={id}>
          {label}
          {required && <span aria-hidden="true"> *</span>}
        </label>
        {multiline ? (
          <textarea
            id={id}
            rows={name === 'description' ? 5 : 3}
            value={values[name]}
            disabled={saving}
            aria-invalid={errors[name] ? true : undefined}
            aria-describedby={errors[name] ? errorId : undefined}
            onChange={(event) => set(name, event.target.value)}
          />
        ) : (
          <input
            id={id}
            value={values[name]}
            disabled={saving}
            aria-invalid={errors[name] ? true : undefined}
            aria-describedby={errors[name] ? errorId : undefined}
            onChange={(event) => set(name, event.target.value)}
          />
        )}
        {errors[name] && (
          <p id={errorId} className="tpc-form-error">
            {errors[name]}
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
        aria-labelledby="proposal-form-title"
        onKeyDown={(event) => event.key === 'Escape' && !saving && onClose()}
      >
        <h2 id="proposal-form-title">
          {editing ? `Sửa đề xuất ${proposal.code}` : 'Đề xuất đề tài mới'}
        </h2>
        {!editing && existingGroup && (
          <p className="tpc-dialog-warn">
            Đề xuất sẽ dùng lại nhóm hiện có, gồm đúng các thành viên và đại
            diện đã được giữ.
          </p>
        )}
        {serverError && (
          <p className="tpc-dialog-err" role="alert">
            {serverError}
          </p>
        )}
        <form className="tpc-form" onSubmit={submit} noValidate>
          {field('title', 'Tên đề tài', false, true)}
          {field('field', 'Lĩnh vực', false, true)}
          {field('description', 'Mô tả', true, true)}
          {field('requirements', 'Yêu cầu', true)}
          <fieldset
            className="tpc-form-field tpc-lecturer-pick"
            aria-describedby={
              errors.supervisorIds ? 'proposal-supervisor-error' : undefined
            }
          >
            <legend>
              Giảng viên hướng dẫn <span aria-hidden="true">*</span>
            </legend>
            <p className="tpc-sub">
              Chọn một hoặc nhiều giảng viên. Mỗi người nhận một lời mời; ai
              đồng ý trước sẽ hướng dẫn, lời mời còn lại tự hủy.
            </p>
            {supervisors.length === 0 && (
              <p className="tpc-sub">Đợt chưa có giảng viên hướng dẫn.</p>
            )}
            <div className="tpc-check-list">
              {supervisors.map((person) => (
                <label key={person.id} className="tpc-check">
                  <input
                    type="checkbox"
                    checked={lecturers.includes(person.id)}
                    disabled={saving || refused.has(person.id)}
                    onChange={(event) =>
                      toggleLecturer(person.id, event.target.checked)
                    }
                  />
                  <span>
                    {person.code} · {person.name}
                    {refused.has(person.id) ? ' (đã từ chối)' : ''}
                  </span>
                </label>
              ))}
            </div>
            {errors.supervisorIds && (
              <p
                id="proposal-supervisor-error"
                className="tpc-form-error"
                role="alert"
              >
                {errors.supervisorIds}
              </p>
            )}
          </fieldset>
          {!editing && !existingGroup && (
            <div className="tpc-form-field">
              {Array.from(
                {
                  length: Math.max(0, effectiveMaxGroupSize(maxGroupSize) - 1),
                },
                (_, i) => (
                  <React.Fragment key={i}>
                    <label htmlFor={`proposal-member-${i}`}>
                      {`Mã số sinh viên thành viên thứ ${i === 0 ? 'hai' : i + 2}`}
                    </label>
                    <input
                      id={`proposal-member-${i}`}
                      value={memberCodes[i] ?? ''}
                      disabled={saving}
                      onChange={(event) => {
                        setMemberCodes((cur) => {
                          const next = [...cur];
                          next[i] = event.target.value;
                          return next;
                        });
                        setServerError(null);
                      }}
                    />
                  </React.Fragment>
                ),
              )}
              <p className="tpc-hint">
                Để trống nếu làm một mình. Mã được kiểm tra khi gửi đề xuất.
              </p>
            </div>
          )}
          <div className="tpc-dialog-actions">
            <button
              type="button"
              className="tpc-btn"
              disabled={saving}
              onClick={onClose}
            >
              Hủy
            </button>
            <button
              type="submit"
              className="tpc-btn tpc-btn-primary"
              disabled={saving}
              aria-busy={saving}
            >
              {saving
                ? 'Đang lưu...'
                : editing
                  ? 'Lưu thay đổi'
                  : 'Gửi đề xuất'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
};
