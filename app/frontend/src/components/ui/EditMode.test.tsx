import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from '@testing-library/react';
import { useState } from 'react';
import { afterEach, expect, it, vi } from 'vitest';
import { AccountMenu } from '@/features/navigation/components/AccountMenu';
import { EditActions, ReadOnlyChip, useEditMode } from './EditMode';

afterEach(cleanup);

const Form = ({
  canEdit = true,
  initial = false,
  save = async () => true,
  onLeave = () => {},
}: {
  canEdit?: boolean;
  initial?: boolean;
  save?: () => Promise<boolean>;
  onLeave?: () => void;
}) => {
  const [value, setValue] = useState('cũ');
  const edit = useEditMode({
    canEdit,
    initial,
    dirty: value !== 'cũ',
    onDiscard: () => setValue('cũ'),
    onSave: async () => {
      const ok = await save();
      if (ok) edit.finish();
      return ok;
    },
  });
  return (
    <>
      <section ref={edit.areaRef}>
        <h2>Tên gọi</h2>
        <ReadOnlyChip edit={edit} />
        <EditActions
          edit={edit}
          label="tên"
          saveLabel="Lưu tên"
          saveDisabled={value === 'cũ'}
        />
        <input
          aria-label="Tên"
          value={value}
          disabled={!edit.editing}
          onChange={(e) => setValue(e.target.value)}
        />
        {edit.confirm}
      </section>
      <button type="button" role="tab" aria-selected="false" onClick={onLeave}>
        Tab khác
      </button>
      <button type="button" onClick={onLeave}>
        Nút thường
      </button>
    </>
  );
};

const input = () => screen.getByLabelText('Tên');
const button = (name: string) => screen.getByRole('button', { name });
const startButton = () => button('Chỉnh sửa tên');
const otherTab = () => screen.getByRole('tab', { name: 'Tab khác' });
const makeDirty = () => {
  fireEvent.click(startButton());
  fireEvent.change(input(), { target: { value: 'mới' } });
};

it('shows a read-only chip, then swaps Chỉnh sửa for Hủy and Lưu', () => {
  render(<Form />);
  expect(screen.getByText('Chỉ xem')).toHaveClass('app-chip');
  expect(input()).toBeDisabled();
  fireEvent.click(startButton());
  expect(input()).toHaveFocus();
  expect(screen.queryByText('Chỉ xem')).not.toBeInTheDocument();
  expect(button('Hủy')).toBeEnabled();
  expect(button('Lưu tên')).toBeDisabled();
});

it('leaves at once when nothing changed and returns focus to Chỉnh sửa', () => {
  render(<Form />);
  fireEvent.click(startButton());
  fireEvent.click(button('Hủy'));
  expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
  expect(startButton()).toHaveFocus();
});

it('asks before Hủy drops changes', () => {
  render(<Form />);
  makeDirty();
  fireEvent.click(button('Hủy'));
  fireEvent.click(button('Ở lại'));
  expect(input()).toHaveValue('mới');
  fireEvent.click(button('Hủy'));
  fireEvent.click(button('Bỏ thay đổi'));
  expect(input()).toHaveValue('cũ');
});

it('asks to save before leaving, and stays on request', () => {
  const onLeave = vi.fn();
  render(<Form onLeave={onLeave} />);
  makeDirty();
  fireEvent.click(otherTab());
  expect(
    screen.getByRole('alertdialog', { name: 'Lưu thay đổi?' }),
  ).toBeInTheDocument();
  expect(onLeave).not.toHaveBeenCalled();
  fireEvent.click(button('Ở lại'));
  expect(onLeave).not.toHaveBeenCalled();
  expect(input()).toHaveValue('mới');
});

it('saves then leaves', async () => {
  const onLeave = vi.fn();
  const save = vi.fn(async () => true);
  render(<Form onLeave={onLeave} save={save} />);
  makeDirty();
  fireEvent.click(otherTab());
  fireEvent.click(button('Lưu'));
  await waitFor(() => expect(onLeave).toHaveBeenCalledTimes(1));
  expect(save).toHaveBeenCalled();
});

it('stays when the save fails', async () => {
  const onLeave = vi.fn();
  render(<Form onLeave={onLeave} save={async () => false} />);
  makeDirty();
  fireEvent.click(otherTab());
  fireEvent.click(button('Lưu'));
  await waitFor(() =>
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument(),
  );
  expect(onLeave).not.toHaveBeenCalled();
  expect(input()).toHaveValue('mới');
});

it('drops the changes and leaves with Không lưu', () => {
  const onLeave = vi.fn();
  render(<Form onLeave={onLeave} />);
  makeDirty();
  fireEvent.click(otherTab());
  fireEvent.click(button('Không lưu'));
  expect(onLeave).toHaveBeenCalledTimes(1);
  expect(input()).toHaveValue('cũ');
});

it('does not interrupt clicks that stay on the page, or a clean form', () => {
  const onLeave = vi.fn();
  render(<Form onLeave={onLeave} />);
  fireEvent.click(startButton());
  fireEvent.click(otherTab());
  expect(onLeave).toHaveBeenCalledTimes(1);
  fireEvent.change(input(), { target: { value: 'mới' } });
  fireEvent.click(button('Nút thường'));
  expect(onLeave).toHaveBeenCalledTimes(2);
  expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
});

it('can start open and warns before the page unloads with changes', () => {
  render(<Form initial />);
  expect(input()).toBeEnabled();
  const clean = new Event('beforeunload', { cancelable: true });
  window.dispatchEvent(clean);
  expect(clean.defaultPrevented).toBe(false);
  fireEvent.change(input(), { target: { value: 'mới' } });
  const dirty = new Event('beforeunload', { cancelable: true });
  window.dispatchEvent(dirty);
  expect(dirty.defaultPrevented).toBe(true);
});

it('drops out of edit mode when the section gets locked', () => {
  const view = render(<Form />);
  makeDirty();
  view.rerender(<Form canEdit={false} />);
  expect(input()).toBeDisabled();
  expect(screen.queryByRole('button', { name: 'Lưu tên' })).toBeNull();
});

it('still logs out from the account menu after the prompt', () => {
  const onLogout = vi.fn();
  render(
    <>
      <Form />
      <AccountMenu
        user={{
          id: 'u1',
          fullName: 'Giáo Vụ',
          email: 'gvu@example.test',
          role: 'AcademicAffairs',
          userCode: 'GVU',
          mustChangePassword: false,
        }}
        onLogout={onLogout}
      />
    </>,
  );
  makeDirty();
  fireEvent.click(screen.getByRole('button', { name: /Giáo Vụ/ }));
  fireEvent.click(screen.getByRole('menuitem', { name: 'Đăng xuất' }));
  const discard = button('Không lưu');
  // Chuột thật phát mousedown trước click; menu không được tự đóng.
  fireEvent.mouseDown(discard);
  fireEvent.click(discard);
  expect(onLogout).toHaveBeenCalledTimes(1);
});

it('keeps a locked section read-only with a disabled edit button and its reason', () => {
  const Locked = () => {
    const edit = useEditMode({
      canEdit: false,
      dirty: false,
      onDiscard: () => {},
      onSave: () => true,
    });
    return (
      <>
        <ReadOnlyChip edit={edit} />
        <EditActions
          edit={edit}
          label="tên"
          saveLabel="Lưu tên"
          lockedReasonId="why"
        />
        <p id="why">Đợt đã mở.</p>
      </>
    );
  };
  render(<Locked />);
  expect(screen.getByText('Chỉ xem')).toBeInTheDocument();
  expect(startButton()).toBeDisabled();
  expect(startButton()).toHaveAccessibleDescription('Đợt đã mở.');
});
