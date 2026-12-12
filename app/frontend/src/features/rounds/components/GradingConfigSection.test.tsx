import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { createRoundService } from '@/features/rounds/services/roundDemoService';
import { GradingConfigSection } from './GradingConfigSection';

vi.mock('react-hot-toast', () => ({
  default: { success: vi.fn(), error: vi.fn() },
}));

afterEach(cleanup);

const labels = [
  'Chủ tịch hội đồng',
  'Thư ký hội đồng',
  'GV hướng dẫn',
  'GV phản biện',
];

async function editGrading(weights: string[]) {
  const service = createRoundService();
  const round = (await service.list()).find((item) => item.status === 'Nháp')!;
  const save = vi.spyOn(service, 'saveGrading');
  const onChanged = vi.fn();
  render(
    <GradingConfigSection
      round={round}
      roundService={service}
      onChanged={onChanged}
    />,
  );
  expect(screen.getByLabelText(labels[0])).toBeDisabled();
  fireEvent.click(
    screen.getByRole('button', { name: 'Chỉnh sửa cấu hình điểm' }),
  );
  labels.forEach((label, index) => {
    const input = screen.getByLabelText(label);
    expect(input).toHaveAttribute('min', '0');
    expect(input).toHaveAttribute('max', '100');
    expect(input).toHaveAttribute('step', '1');
    fireEvent.change(input, { target: { value: weights[index] } });
  });
  expect(save).not.toHaveBeenCalled();
  return { round, save, onChanged };
}

describe('GradingConfigSection weight domain (A09 / PDR-082)', () => {
  it.each([
    { weights: ['0', '1', '2', '2'], score: '7.40' },
    { weights: ['100', '100', '100', '100'], score: '7.50' },
  ])('previews and explicitly saves $weights', async ({ weights, score }) => {
    const { round, save, onChanged } = await editGrading(weights);
    expect(
      screen.getByText(
        `Điểm khóa luận = (${weights[0]} × CT + ${weights[1]} × TK + ${weights[2]} × HD + ${weights[3]} × PB) / ${weights.reduce((sum, value) => sum + Number(value), 0)}`,
      ),
    ).toBeInTheDocument();
    expect(screen.getByText(score)).toBeInTheDocument();
    const button = screen.getByRole('button', { name: 'Lưu cấu hình điểm' });
    expect(button).toBeEnabled();
    fireEvent.click(button);
    await waitFor(() => expect(onChanged).toHaveBeenCalledOnce());
    expect(save).toHaveBeenCalledWith(
      round.id,
      expect.objectContaining({
        weightChair: Number(weights[0]),
        weightSecretary: Number(weights[1]),
        weightSupervisor: Number(weights[2]),
        weightReviewer: Number(weights[3]),
        saveAsProgramDefault: false,
      }),
    );
    expect(screen.getByLabelText(labels[0])).toHaveValue(Number(weights[0]));
    expect(screen.getByLabelText(labels[0])).toBeDisabled();
  });

  it.each([
    ['1.5', '1.5', '2.5', '2.5'],
    ['-1', '1', '2', '2'],
    ['0', '0', '0', '0'],
    ['101', '1', '2', '2'],
    ['1', '-1', '2', '2'],
    ['1', '1', '2.5', '2'],
    ['1', '1', '2', '101'],
    ['', '1', '2', '2'],
    ['999999999999', '1', '2', '2'],
  ])('blocks invalid weights %s, %s, %s, %s', async (...weights) => {
    const { save, onChanged } = await editGrading(weights);
    expect(
      screen.getByText(
        'Mỗi hệ số phải là số nguyên từ 0 đến 100 và tổng bốn hệ số phải lớn hơn 0.',
      ),
    ).toBeInTheDocument();
    const button = screen.getByRole('button', { name: 'Lưu cấu hình điểm' });
    expect(button).toBeDisabled();
    fireEvent.click(button);
    expect(save).not.toHaveBeenCalled();
    expect(onChanged).not.toHaveBeenCalled();
  });
});
