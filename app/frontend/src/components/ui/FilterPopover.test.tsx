import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { useState } from 'react';
import { afterEach, expect, it } from 'vitest';
import { FilterPopover } from './FilterPopover';

afterEach(cleanup);

const OPTIONS = [
  { value: 'all', label: 'Tất cả' },
  { value: 'reviewer', label: 'Phản biện' },
];

function Harness() {
  const [role, setRole] = useState('all');
  return (
    <>
      <FilterPopover
        groups={[
          { key: 'role', label: 'Vai trò', value: role, options: OPTIONS },
        ]}
        onChange={(_key, value) => setRole(value)}
        onClear={() => setRole('all')}
      />
      <button type="button">Bên ngoài</button>
    </>
  );
}

const trigger = () => screen.getByRole('button', { name: /^Bộ lọc/ });
const open = () => fireEvent.click(trigger());
const dialog = () => screen.queryByRole('dialog', { name: 'Bộ lọc' });

it('opens a labelled popover and focuses the checked option', () => {
  render(<Harness />);
  expect(trigger()).toHaveAttribute('aria-haspopup', 'dialog');
  expect(trigger()).toHaveAttribute('aria-expanded', 'false');
  expect(dialog()).toBeNull();

  open();
  expect(trigger()).toHaveAttribute('aria-expanded', 'true');
  expect(screen.getByRole('group', { name: 'Vai trò' })).toBeInTheDocument();
  expect(screen.getByRole('radio', { name: 'Tất cả' })).toHaveFocus();
});

it('shows the active count and a removable chip, and removing it returns focus', () => {
  render(<Harness />);
  open();
  fireEvent.click(screen.getByRole('radio', { name: 'Phản biện' }));
  expect(trigger()).toHaveAccessibleName('Bộ lọc (1 đang áp dụng)');
  expect(trigger()).toHaveAttribute('data-active', 'true');
  expect(screen.getByText('Vai trò: Phản biện')).toBeInTheDocument();

  fireEvent.click(screen.getByRole('button', { name: 'Bỏ lọc Vai trò' }));
  expect(screen.queryByText('Vai trò: Phản biện')).toBeNull();
  expect(trigger()).toHaveAccessibleName('Bộ lọc');
  expect(trigger()).toHaveFocus();
});

it('clears every filter with "Xóa lọc"', () => {
  render(<Harness />);
  open();
  fireEvent.click(screen.getByRole('radio', { name: 'Phản biện' }));
  fireEvent.click(screen.getByRole('button', { name: 'Xóa lọc' }));
  expect(screen.getByRole('radio', { name: 'Tất cả' })).toBeChecked();
  expect(screen.queryByText('Vai trò: Phản biện')).toBeNull();
});

it('closes on Escape and on "Xong", returning focus to the button', () => {
  render(<Harness />);
  open();
  fireEvent.keyDown(screen.getByRole('radio', { name: 'Tất cả' }), {
    key: 'Escape',
  });
  expect(dialog()).toBeNull();
  expect(trigger()).toHaveFocus();

  open();
  fireEvent.click(screen.getByRole('button', { name: 'Xong' }));
  expect(dialog()).toBeNull();
  expect(trigger()).toHaveFocus();
});

it('closes on a press outside and when focus moves away', () => {
  render(<Harness />);
  const outside = screen.getByRole('button', { name: 'Bên ngoài' });
  open();
  fireEvent.pointerDown(outside);
  expect(dialog()).toBeNull();

  open();
  fireEvent.blur(screen.getByRole('radio', { name: 'Tất cả' }), {
    relatedTarget: outside,
  });
  expect(dialog()).toBeNull();
});
