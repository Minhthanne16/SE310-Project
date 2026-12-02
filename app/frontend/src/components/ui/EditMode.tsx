'use client';

import React, { useCallback, useEffect, useId, useRef, useState } from 'react';
import { Pencil } from 'lucide-react';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { useDialogFocus } from '@/lib/useDialogFocus';

// Chế độ chỉ xem / chỉnh sửa cho mục sửa dữ liệu đã có (PDR-075).

const FIRST_FIELD =
  'input:not([disabled]):not([readonly]), select:not([disabled]), textarea:not([disabled]):not([readonly])';

// Bấm vào những thứ này là rời mục đang sửa: liên kết, tab và nút được đánh dấu.
const LEAVES = 'a[href], [role="tab"], [data-leaves-edit]';

interface Guarded {
  dirty: boolean;
  save: () => Promise<boolean> | boolean;
  discard: () => void;
  ask: (target: HTMLElement) => void;
}

// Các mục đang mở trên trang; một bộ lắng nghe chung hỏi trước khi rời.
const registry = new Set<React.RefObject<Guarded>>();
let replaying = false;

const dirtyRefs = () => [...registry].filter((r) => r.current.dirty);
const dirtyEntries = () => dirtyRefs().map((r) => r.current);

function onClickCapture(e: MouseEvent) {
  if (replaying || e.button !== 0) return;
  if (e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
  const target = (e.target as Element).closest?.<HTMLElement>(LEAVES);
  if (
    !target ||
    target.getAttribute('aria-selected') === 'true' ||
    target.hasAttribute('download') ||
    target.getAttribute('target') === '_blank'
  )
    return;
  const [first] = dirtyEntries();
  if (!first) return;
  e.preventDefault();
  e.stopPropagation();
  first.ask(target);
}

function leave(target: HTMLElement) {
  replaying = true;
  try {
    target.click();
  } finally {
    replaying = false;
  }
}

interface EditModeOptions {
  // false khi mục bị khóa theo nghiệp vụ: thoát chế độ sửa ngay.
  canEdit?: boolean;
  // Mở sẵn chế độ sửa, ví dụ mục còn trống hoàn toàn.
  initial?: boolean;
  // Có thay đổi chưa lưu.
  dirty: boolean;
  // Trả bản nháp về dữ liệu đã lưu.
  onDiscard: () => void;
  // Lưu; trả false nếu chưa lưu xong (lỗi, hoặc còn cần xác nhận).
  onSave: () => Promise<boolean> | boolean;
}

export function useEditMode({
  canEdit = true,
  initial = false,
  dirty,
  onDiscard,
  onSave,
}: EditModeOptions) {
  const [open, setEditing] = useState(initial);
  const editing = open && canEdit;
  const [confirming, setConfirming] = useState(false);
  const [leaving, setLeaving] = useState<HTMLElement | null>(null);
  const [saving, setSaving] = useState(false);
  const areaRef = useRef<HTMLElement & HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const previous = useRef(editing);
  const unsaved = editing && dirty;

  // Vào sửa thì focus ô đầu; thoát thì trả focus về nút "Chỉnh sửa".
  // Mở sẵn lúc đầu thì không giành focus.
  useEffect(() => {
    if (previous.current === editing) return;
    previous.current = editing;
    if (editing)
      areaRef.current?.querySelector<HTMLElement>(FIRST_FIELD)?.focus();
    else buttonRef.current?.focus();
  }, [editing]);

  useEffect(() => {
    if (!unsaved) return;
    const warn = (e: BeforeUnloadEvent) => e.preventDefault();
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [unsaved]);

  const discard = () => {
    setConfirming(false);
    onDiscard();
    setEditing(false);
  };

  const guard = useRef<Guarded>({
    dirty: false,
    save: onSave,
    discard,
    ask: setLeaving,
  });
  guard.current = {
    dirty: unsaved,
    save: onSave,
    discard,
    ask: setLeaving,
  };
  useEffect(() => {
    if (registry.size === 0)
      document.addEventListener('click', onClickCapture, true);
    registry.add(guard);
    return () => {
      registry.delete(guard);
      if (registry.size === 0)
        document.removeEventListener('click', onClickCapture, true);
    };
  }, []);

  const start = useCallback(() => setEditing(true), []);
  // Gọi sau khi lưu thành công.
  const finish = useCallback(() => setEditing(false), []);
  const cancel = () => (dirty ? setConfirming(true) : discard());

  const saveAndLeave = async () => {
    const target = leaving;
    if (!target) return;
    setSaving(true);
    let ok = true;
    for (const entry of dirtyRefs()) {
      ok = (await entry.current.save()) && ok;
    }
    setSaving(false);
    setLeaving(null);
    if (ok) leave(target);
  };
  const discardAndLeave = () => {
    const target = leaving;
    if (!target) return;
    dirtyEntries().forEach((entry) => entry.discard());
    setLeaving(null);
    leave(target);
  };

  const confirm = (
    <>
      {confirming && (
        <ConfirmDialog
          title="Bỏ thay đổi?"
          description="Các thay đổi chưa lưu sẽ mất."
          cancelLabel="Ở lại"
          confirmLabel="Bỏ thay đổi"
          danger
          onCancel={() => setConfirming(false)}
          onConfirm={discard}
        />
      )}
      {leaving && (
        <LeaveDialog
          busy={saving}
          onStay={() => setLeaving(null)}
          onDiscard={discardAndLeave}
          onSave={() => void saveAndLeave()}
        />
      )}
    </>
  );

  return {
    editing,
    unsaved,
    start,
    finish,
    cancel,
    save: onSave,
    confirm,
    areaRef,
    buttonRef,
  };
}

export type EditMode = ReturnType<typeof useEditMode>;

const LeaveDialog: React.FC<{
  busy: boolean;
  onStay: () => void;
  onDiscard: () => void;
  onSave: () => void;
}> = ({ busy, onStay, onDiscard, onSave }) => {
  const stayRef = useRef<HTMLButtonElement>(null);
  const ref = useDialogFocus<HTMLDivElement>({ initialFocusRef: stayRef });
  const id = useId();
  return (
    <div className="dialog-backdrop">
      <div
        ref={ref}
        role="alertdialog"
        aria-modal="true"
        aria-labelledby={`${id}-title`}
        aria-describedby={`${id}-text`}
        className="dialog"
        onKeyDown={(e) => {
          if (e.key === 'Escape' && !busy) onStay();
        }}
      >
        <div className="login-form">
          <div className="login-heading">
            <h2 id={`${id}-title`}>Lưu thay đổi?</h2>
            <p id={`${id}-text`}>Mục đang sửa có thay đổi chưa lưu.</p>
          </div>
          <div className="dialog-actions dialog-actions-split">
            <button
              ref={stayRef}
              type="button"
              className="app-button"
              disabled={busy}
              onClick={onStay}
            >
              Ở lại
            </button>
            <span className="app-edit-actions">
              <button
                type="button"
                className="app-button app-button-danger"
                disabled={busy}
                onClick={onDiscard}
              >
                Không lưu
              </button>
              <button
                type="button"
                className="app-button app-button-primary"
                disabled={busy}
                aria-busy={busy}
                onClick={onSave}
              >
                {busy ? 'Đang lưu...' : 'Lưu'}
              </button>
            </span>
          </div>
        </div>
      </div>
    </div>
  );
};

// Chip cạnh tiêu đề khi mục sửa được đang ở chế độ chỉ xem.
export const ReadOnlyChip: React.FC<{ edit: EditMode }> = ({ edit }) =>
  edit.editing ? null : <span className="app-chip app-chip-info">Chỉ xem</span>;

interface EditActionsProps {
  edit: EditMode;
  // Tên mục, ghép vào tên nút Chỉnh sửa cho trình đọc màn hình.
  label: string;
  saveLabel: string;
  saveDisabled?: boolean;
  saving?: boolean;
  describedBy?: string;
  // Mục bị khóa theo nghiệp vụ: nút Chỉnh sửa vẫn hiện nhưng tắt; đây là id của
  // dòng lý do (.app-lock-note) ngay dưới tiêu đề.
  lockedReasonId?: string;
  // Thao tác phụ chỉ hiện khi đang sửa, đứng trước Hủy.
  children?: React.ReactNode;
}

// Bộ nút nằm cùng dòng tiêu đề: Chỉnh sửa, hoặc Hủy và Lưu.
export const EditActions: React.FC<EditActionsProps> = ({
  edit,
  label,
  saveLabel,
  saveDisabled = false,
  saving = false,
  describedBy,
  lockedReasonId,
  children,
}) => (
  <div className="app-edit-actions">
    {edit.editing ? (
      <>
        {children}
        <button
          type="button"
          className="app-button"
          disabled={saving}
          onClick={edit.cancel}
        >
          Hủy
        </button>
        <button
          type="button"
          className="app-button app-button-primary"
          disabled={saveDisabled || saving}
          aria-busy={saving}
          aria-describedby={describedBy}
          onClick={() => void edit.save()}
        >
          {saving ? 'Đang lưu...' : saveLabel}
        </button>
      </>
    ) : (
      <button
        ref={edit.buttonRef}
        type="button"
        className="app-button"
        aria-label={`Chỉnh sửa ${label}`}
        disabled={!!lockedReasonId}
        aria-describedby={lockedReasonId}
        onClick={edit.start}
      >
        <Pencil size={16} strokeWidth={1.8} aria-hidden="true" />
        Chỉnh sửa
      </button>
    )}
  </div>
);
