import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, expect, it } from 'vitest';
import { InfoTip } from './InfoTip';

afterEach(cleanup);

const setup = () => {
  render(
    <>
      <InfoTip label="Giải thích hệ số">Mỗi hệ số từ 0.1 đến 10.</InfoTip>
      <button type="button">Nút khác</button>
    </>,
  );
  const button = screen.getByRole('button', { name: 'Giải thích hệ số' });
  return { button, wrapper: button.parentElement! };
};

it('is closed at first and describes the button with its content', () => {
  const { button } = setup();
  expect(button).toHaveAttribute('aria-expanded', 'false');
  expect(button).toHaveAccessibleDescription('Mỗi hệ số từ 0.1 đến 10.');
});

it('opens on hover and closes when the pointer leaves', () => {
  const { button, wrapper } = setup();
  fireEvent.mouseEnter(wrapper);
  expect(button).toHaveAttribute('aria-expanded', 'true');
  fireEvent.mouseLeave(wrapper);
  expect(button).toHaveAttribute('aria-expanded', 'false');
});

it('opens on keyboard focus and on tap, closes on Escape', () => {
  const { button } = setup();
  fireEvent.focus(button);
  expect(button).toHaveAttribute('aria-expanded', 'true');
  fireEvent.keyDown(document, { key: 'Escape' });
  expect(button).toHaveAttribute('aria-expanded', 'false');
  fireEvent.click(button);
  expect(button).toHaveAttribute('aria-expanded', 'true');
});

it('closes when focus or a tap moves elsewhere', () => {
  const { button } = setup();
  const other = screen.getByRole('button', { name: 'Nút khác' });
  fireEvent.click(button);
  fireEvent.blur(button, { relatedTarget: other });
  expect(button).toHaveAttribute('aria-expanded', 'false');
  fireEvent.click(button);
  fireEvent.pointerDown(other);
  expect(button).toHaveAttribute('aria-expanded', 'false');
});
