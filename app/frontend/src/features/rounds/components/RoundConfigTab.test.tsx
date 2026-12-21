import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { createRoundService } from '../services/roundDemoService';
import { buildMilestones, seedRounds } from '../services/roundSeed';
import { RoundConfigTab } from './RoundConfigTab';
import { RoundGantt } from './RoundGantt';

afterEach(cleanup);

// PDR-091: chỉ hiện khi bật NEXT_PUBLIC_DEMO_MODE; dời lịch để mốc chọn bắt đầu hôm nay.
it('jumps the running round to the chosen milestone only in demo mode', async () => {
  const round = seedRounds()[0];
  const service = createRoundService({ rounds: [round] });
  const onSaved = vi.fn();
  render(
    <RoundConfigTab round={round} roundService={service} onSaved={onSaved} />,
  );
  expect(
    screen.queryByRole('button', { name: 'Đặt làm mốc hiện tại' }),
  ).toBeNull();
  cleanup();

  vi.stubEnv('NEXT_PUBLIC_DEMO_MODE', 'true');
  vi.spyOn(window, 'confirm').mockReturnValue(true);
  try {
    render(
      <RoundConfigTab round={round} roundService={service} onSaved={onSaved} />,
    );
    const outline = round.milestones.find((m) => m.key === 'outline')!;
    fireEvent.change(screen.getByLabelText(/Chế độ demo/), {
      target: { value: 'outline' },
    });
    fireEvent.click(
      screen.getByRole('button', { name: 'Đặt làm mốc hiện tại' }),
    );
    await waitFor(() => expect(onSaved).toHaveBeenCalledOnce());
    const saved = onSaved.mock.calls[0][0] as typeof round;
    expect(saved.milestones.find((m) => m.key === 'outline')!.startDate).toBe(
      service.today,
    );
    expect(outline.startDate).not.toBe(service.today);
  } finally {
    vi.unstubAllEnvs();
    vi.restoreAllMocks();
  }
});

it.each([
  ['2026-12-28', '2026-12-21', '2026-12-31', '2027-01-07'],
  ['2024-02-28', '2024-02-21', '2024-02-29', '2024-03-07'],
  ['2026-12-28', '2026-12-21', '2026-12-21', '2026-12-28'],
])(
  'keeps milestone duration when accepting %s and renders saved dates on Gantt',
  async (suggested, start, end, shiftedEnd) => {
    const round = {
      ...seedRounds()[0],
      milestones: buildMilestones([
        [suggested, suggested],
        [start, end],
      ]),
    };
    const service = createRoundService({ rounds: [round] });
    const onSaved = vi.fn();
    const view = render(
      <RoundConfigTab round={round} roundService={service} onSaved={onSaved} />,
    );
    fireEvent.click(
      screen.getByRole('button', { name: 'Chỉnh sửa mốc thời gian' }),
    );
    fireEvent.click(screen.getByRole('button', { name: /Dùng ngày gợi ý/ }));
    const unsaved = new Event('beforeunload', { cancelable: true });
    window.dispatchEvent(unsaved);
    expect(unsaved.defaultPrevented).toBe(true);
    fireEvent.click(screen.getByRole('button', { name: 'Lưu cấu hình mốc' }));
    await waitFor(() => expect(onSaved).toHaveBeenCalledOnce());
    await waitFor(() =>
      expect(
        screen
          .getByRole('heading', { name: 'Mốc thời gian' })
          .closest('section'),
      ).toHaveTextContent('Chỉ xem'),
    );
    await waitFor(() =>
      expect(
        screen.queryByRole('button', { name: 'Lưu cấu hình mốc' }),
      ).toBeNull(),
    );
    expect(
      screen.getByRole('button', { name: 'Chỉnh sửa mốc thời gian' }),
    ).toBeEnabled();
    expect(
      screen.getByLabelText(`Bắt đầu ${round.milestones[1].name}`),
    ).toBeDisabled();
    expect(
      screen.getByLabelText(`Kết thúc ${round.milestones[1].name}`),
    ).toBeDisabled();
    await waitFor(() => {
      const saved = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(saved);
      expect(saved.defaultPrevented).toBe(false);
    });
    const reloaded = await service.get(round.id);
    expect(reloaded.milestones[1]).toMatchObject({
      startDate: suggested,
      endDate: shiftedEnd,
    });
    view.unmount();
    render(<RoundGantt round={reloaded} today={suggested} />);
    const format = (iso: string) => iso.split('-').reverse().join('/');
    expect(
      within(
        screen.getByText(round.milestones[1].name).closest('li')!,
      ).getByText(
        `: ${format(suggested)} – ${format(shiftedEnd)}, Đang diễn ra.`,
      ),
    ).toBeInTheDocument();
  },
);

it('saves the initial nine-milestone autofill and clears the reload guard', async () => {
  const round = {
    ...seedRounds()[0],
    status: 'Nháp' as const,
    milestones: buildMilestones([]),
  };
  const service = createRoundService({ rounds: [round] });
  const onSaved = vi.fn();
  render(
    <RoundConfigTab round={round} roundService={service} onSaved={onSaved} />,
  );
  fireEvent.change(screen.getByLabelText('Ngày bắt đầu đợt'), {
    target: { value: '2026-12-14' },
  });
  fireEvent.click(screen.getByRole('button', { name: 'Tự điền 9 mốc' }));
  const unsaved = new Event('beforeunload', { cancelable: true });
  window.dispatchEvent(unsaved);
  expect(unsaved.defaultPrevented).toBe(true);
  fireEvent.click(screen.getByRole('button', { name: 'Lưu cấu hình mốc' }));
  await waitFor(() => expect(onSaved).toHaveBeenCalledOnce());
  expect(screen.queryByRole('button', { name: 'Lưu cấu hình mốc' })).toBeNull();
  expect(screen.getByLabelText('Bắt đầu GV gửi đề tài')).toBeDisabled();
  await waitFor(() => {
    const saved = new Event('beforeunload', { cancelable: true });
    window.dispatchEvent(saved);
    expect(saved.defaultPrevented).toBe(false);
  });
  expect(
    (await service.get(round.id)).milestones.every(
      (m) => m.startDate && m.endDate,
    ),
  ).toBe(true);
});
