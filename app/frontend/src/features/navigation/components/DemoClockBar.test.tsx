import { act, cleanup, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { loadDemoClock, resetDemoClockForTests } from '@/lib/demoClock';
import { DemoClockBar } from './DemoClockBar';

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  resetDemoClockForTests();
});

const enable = async (date: string | null) => {
  vi.stubGlobal(
    'fetch',
    vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => ({
        success: true,
        data: { date, today: date ?? '2026-12-30' },
      }),
    }),
  );
  await act(async () => {
    await loadDemoClock();
  });
};

it('không hiện gì khi giờ giả lập tắt (production)', () => {
  const { container } = render(<DemoClockBar />);
  expect(container).toBeEmptyDOMElement();
});

it('mọi vai trò thấy ngày giả và có nút chỉnh giờ', async () => {
  await enable('2026-12-20');
  render(<DemoClockBar />);
  expect(screen.getByText(/ngày 20\/12\/2026/)).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Chỉnh giờ' })).toBeInTheDocument();
});

it('đã về giờ thật thì vẫn còn thanh để đặt lại ngày giả', async () => {
  await enable(null);
  render(<DemoClockBar />);
  expect(screen.getByText(/giờ thật/)).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Chỉnh giờ' })).toBeInTheDocument();
});
