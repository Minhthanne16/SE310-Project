import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import toast from 'react-hot-toast';
import { resetNavigation } from '@/test/navigationMock';
import { createRoundService } from '@/features/rounds/services/roundDemoService';
import { RoundEvaluationTab } from './RoundEvaluationTab';
import { classifyScore } from '@/types/round';
import type { EvaluationService } from '@/features/evaluations/services/evaluationService';

vi.mock('next/navigation', async () => {
  const mod = await import('@/test/navigationMock');
  return mod.navigationModule;
});

vi.mock('react-hot-toast', () => ({
  default: {
    success: vi.fn(),
    error: vi.fn(),
  },
}));

afterEach(cleanup);
beforeEach(() => {
  resetNavigation('/giao-vu/dot/x?tab=danh-gia');
  vi.clearAllMocks();
});

const fakeEvaluation = (roles: string[] = ['Supervisor']): EvaluationService =>
  ({
    list: vi.fn().mockResolvedValue([
      {
        id: 't-1',
        name: 'Phiếu hướng dẫn chuẩn',
        status: 'Active',
      },
    ]),
    listAssignments: vi.fn().mockResolvedValue(
      roles.map((r) => ({
        roundId: 'r-vb1-hk1',
        role: r,
        templateId: 't-1',
        templateName: 'Phiếu hướng dẫn chuẩn',
      })),
    ),
    assign: vi.fn().mockResolvedValue({
      roundId: 'r-vb1-hk1',
      role: 'Supervisor',
      templateId: 't-1',
      templateName: 'Phiếu hướng dẫn chuẩn',
    }),
    unassign: vi.fn().mockResolvedValue(undefined),
  }) as unknown as EvaluationService;

describe('RoundEvaluationTab (PDR-065, PDR-070)', () => {
  it('switches between four sections and keeps active section', async () => {
    const service = createRoundService();
    const rounds = await service.list();
    const round = rounds.find((r) => r.id === 'r-vb1-hk1')!;
    const evalService = fakeEvaluation();

    render(
      <RoundEvaluationTab
        round={round}
        roundService={service}
        evaluationService={evalService}
      />,
    );

    // Initial section is Cấu hình điểm
    expect(screen.getByRole('tab', { name: 'Cấu hình điểm' })).toHaveAttribute(
      'aria-selected',
      'true',
    );
    expect(
      screen.getByRole('heading', { name: 'Hệ số điểm' }),
    ).toBeInTheDocument();

    // Switch to Mẫu phiếu
    fireEvent.click(screen.getByRole('tab', { name: 'Mẫu phiếu' }));
    expect(screen.getByRole('tab', { name: 'Mẫu phiếu' })).toHaveAttribute(
      'aria-selected',
      'true',
    );
    expect(
      await screen.findByRole('button', { name: /GIẢNG VIÊN HƯỚNG DẪN/ }),
    ).toBeInTheDocument();

    // Switch to Phản biện
    fireEvent.click(screen.getByRole('tab', { name: 'Phản biện' }));
    expect(screen.getByRole('tab', { name: 'Phản biện' })).toHaveAttribute(
      'aria-selected',
      'true',
    );

    // Switch to Hội đồng
    fireEvent.click(screen.getByRole('tab', { name: 'Hội đồng' }));
    expect(screen.getByRole('tab', { name: 'Hội đồng' })).toHaveAttribute(
      'aria-selected',
      'true',
    );
  });

  it('explains instead of calling the API for reviewers and councils while the round is a draft', async () => {
    const service = createRoundService();
    const rounds = await service.list();
    const draftRound = rounds.find((r) => r.status === 'Nháp')!;
    const reviewerService = { list: vi.fn() } as never;
    const councilService = { board: vi.fn() } as never;

    render(
      <RoundEvaluationTab
        round={draftRound}
        roundService={service}
        evaluationService={fakeEvaluation()}
        reviewerService={reviewerService}
        councilService={councilService}
      />,
    );

    fireEvent.click(screen.getByRole('tab', { name: 'Phản biện' }));
    expect(screen.getByRole('note')).toHaveTextContent(
      'chưa có đề tài để phân công phản biện',
    );
    fireEvent.click(screen.getByRole('tab', { name: 'Hội đồng' }));
    expect(screen.getByRole('note')).toHaveTextContent(
      'chưa có đề tài để xếp hội đồng',
    );
    expect(screen.queryByText('Không tìm thấy đợt.')).not.toBeInTheDocument();
  });

  it('calculates weighted score dynamically in grading config and saves in draft round', async () => {
    const service = createRoundService();
    const rounds = await service.list();
    // Use a draft round
    const draftRound = rounds.find((r) => r.status === 'Nháp')!;
    const evalService = fakeEvaluation();
    const onChanged = vi.fn();

    render(
      <RoundEvaluationTab
        round={draftRound}
        roundService={service}
        evaluationService={evalService}
        onChanged={onChanged}
      />,
    );

    // Initial grading example
    expect(
      screen.getByText('Ví dụ với hệ số và ngưỡng đang chọn'),
    ).toBeInTheDocument();

    expect(screen.getByLabelText('Chủ tịch hội đồng')).toBeDisabled();
    fireEvent.click(
      screen.getByRole('button', { name: 'Chỉnh sửa cấu hình điểm' }),
    );

    // Change chair weight
    const chairInput = screen.getByLabelText('Chủ tịch hội đồng');
    fireEvent.change(chairInput, { target: { value: '2' } });

    // Save button should be enabled in draft
    const saveBtn = screen.getByRole('button', { name: 'Lưu cấu hình điểm' });
    expect(saveBtn).toBeEnabled();

    fireEvent.click(saveBtn);
    await waitFor(() => {
      expect(toast.success).toHaveBeenCalledWith(
        'Đã lưu cấu hình điểm của đợt.',
      );
      expect(onChanged).toHaveBeenCalled();
    });
  });

  it('only accepts whole-number weights with a positive sum (QA-11)', async () => {
    const service = createRoundService();
    const rounds = await service.list();
    const draftRound = rounds.find((r) => r.status === 'Nháp')!;

    render(
      <RoundEvaluationTab
        round={draftRound}
        roundService={service}
        evaluationService={fakeEvaluation()}
      />,
    );
    fireEvent.click(
      screen.getByRole('button', { name: 'Chỉnh sửa cấu hình điểm' }),
    );
    const saveBtn = () =>
      screen.getByRole('button', { name: 'Lưu cấu hình điểm' });
    const chair = screen.getByLabelText('Chủ tịch hội đồng');
    const secretary = screen.getByLabelText('Thư ký hội đồng');

    // Hệ số 0 hợp lệ khi tổng còn dương.
    fireEvent.change(chair, { target: { value: '0' } });
    expect(saveBtn()).toBeEnabled();

    // Hệ số lẻ bị chặn.
    fireEvent.change(chair, { target: { value: '1.5' } });
    expect(saveBtn()).toBeDisabled();
    fireEvent.change(chair, { target: { value: '3' } });
    expect(saveBtn()).toBeEnabled();

    // Cả bốn hệ số bằng 0: tổng không dương.
    fireEvent.change(chair, { target: { value: '0' } });
    fireEvent.change(secretary, { target: { value: '0' } });
    fireEvent.change(screen.getByLabelText('GV hướng dẫn'), {
      target: { value: '0' },
    });
    fireEvent.change(screen.getByLabelText('GV phản biện'), {
      target: { value: '0' },
    });
    expect(saveBtn()).toBeDisabled();
    expect(
      screen.getByText(
        'Mỗi hệ số phải là số nguyên từ 0 đến 100 và tổng bốn hệ số phải lớn hơn 0.',
      ),
    ).toBeInTheDocument();
  });

  it('edits grade bounds, classifies the example with them and sends them on save', async () => {
    const service = createRoundService();
    const rounds = await service.list();
    const draftRound = rounds.find((r) => r.status === 'Nháp')!;
    const saveGrading = vi.spyOn(service, 'saveGrading');

    render(
      <RoundEvaluationTab
        round={draftRound}
        roundService={service}
        evaluationService={fakeEvaluation()}
      />,
    );

    const excellent = screen.getByLabelText('Cận dưới Xuất sắc');
    const good = screen.getByLabelText('Cận dưới Giỏi');
    const fair = screen.getByLabelText('Cận dưới Khá');
    const average = screen.getByLabelText('Cận dưới Trung bình');
    expect(excellent).toHaveValue(9);
    expect(good).toHaveValue(8);
    expect(fair).toHaveValue(7);
    expect(average).toHaveValue(5);
    expect(good).toBeDisabled();
    // Điểm ví dụ 7.50 là Khá với cận mặc định.
    expect(screen.getByTestId('example-grade')).toHaveTextContent('Khá');

    fireEvent.click(
      screen.getByRole('button', { name: 'Chỉnh sửa cấu hình điểm' }),
    );
    const saveBtn = () =>
      screen.getByRole('button', { name: 'Lưu cấu hình điểm' });

    fireEvent.change(good, { target: { value: '7' } });
    expect(good).toHaveAttribute('aria-invalid', 'true');
    expect(good).toHaveAccessibleDescription('Phải lớn hơn cận Khá.');
    expect(saveBtn()).toBeDisabled();

    fireEvent.change(good, { target: { value: '7.455' } });
    expect(good).toHaveAccessibleDescription(
      'Nhập từ 0 đến 10, tối đa 2 chữ số thập phân.',
    );

    fireEvent.change(good, { target: { value: '7.5' } });
    expect(good).not.toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByTestId('example-grade')).toHaveTextContent('Giỏi');

    fireEvent.click(saveBtn());
    await waitFor(() =>
      expect(saveGrading).toHaveBeenCalledWith(
        draftRound.id,
        expect.objectContaining({
          excellentMin: 9,
          goodMin: 7.5,
          fairMin: 7,
          averageMin: 5,
        }),
      ),
    );
    await waitFor(() => expect(good).toBeDisabled());
    expect(good).toHaveValue(7.5);
  });

  it('classifies against the given bounds', () => {
    const bounds = {
      excellentMin: 9.5,
      goodMin: 8.25,
      fairMin: 6.5,
      averageMin: 4,
    };
    expect(
      [9.5, 9.49, 8.24, 6.49, 3.99].map((s) => classifyScore(s, bounds)),
    ).toEqual(['Xuất sắc', 'Giỏi', 'Khá', 'Trung bình', 'Không đạt']);
  });

  it('locks editing in a running round and says why under the title', async () => {
    const service = createRoundService();
    const rounds = await service.list();
    const runningRound = rounds.find((r) => r.status === 'Đang diễn ra')!;
    const evalService = fakeEvaluation();

    render(
      <RoundEvaluationTab
        round={runningRound}
        roundService={service}
        evaluationService={evalService}
      />,
    );

    const button = screen.getByRole('button', {
      name: 'Chỉnh sửa cấu hình điểm',
    });
    expect(button).toBeDisabled();
    expect(button).toHaveAccessibleDescription(
      /Đợt đã mở nên cấu hình điểm đã khóa/,
    );
    expect(screen.getByText('Chỉ xem')).toBeInTheDocument();
    expect(screen.getByLabelText('Chủ tịch hội đồng')).toBeDisabled();
    expect(
      screen.queryByRole('button', { name: 'Lưu cấu hình điểm' }),
    ).not.toBeInTheDocument();
  });
});
