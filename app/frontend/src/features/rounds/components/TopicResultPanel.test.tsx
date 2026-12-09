import {
  cleanup,
  fireEvent,
  render,
  screen,
  within,
} from '@testing-library/react';
import React from 'react';
import { afterEach, expect, it, vi } from 'vitest';
import { seedTopics } from '@/features/topics/services/topicSeed';
import type { TopicService } from '@/features/topics/services/topicService';
import type { RoundGrading } from '@/types/round';
import { TopicResultPanel, defaultMessage } from './TopicResultPanel';

afterEach(cleanup);

// Đợt tùy chỉnh (PDR-065): hệ số 1 : 1 : 1 : 1, ngưỡng lệch 1.5.
const CUSTOM: RoundGrading = {
  weightChair: 1,
  weightSecretary: 1,
  weightSupervisor: 1,
  weightReviewer: 1,
  deviationThreshold: 1.5,
  excellentMin: 9,
  goodMin: 8,
  fairMin: 7,
  averageMin: 5,
};

const deviating = () => seedTopics().find((t) => t.code === 'VB1-13')!;

it('describes the reminder with the round threshold and the PDR-066 rule', () => {
  const text = defaultMessage(deviating(), CUSTOM);
  expect(text).toContain('lệch từ 1.5 điểm trở lên so với điểm khóa luận');
  expect(text).toContain('trung bình có hệ số của đợt, chưa làm tròn');
  expect(text).not.toContain('giữa hội đồng và giảng viên');
  expect(
    defaultMessage(deviating(), { ...CUSTOM, deviationThreshold: 2 }),
  ).toContain('lệch từ 2 điểm trở lên');
});

it('shows the round weights on the score columns and prefills the composer from the round', () => {
  render(
    <TopicResultPanel
      topic={deviating()}
      topicService={{} as TopicService}
      grading={CUSTOM}
      finalLockClosed={false}
      onChanged={vi.fn()}
    />,
  );

  const grid = screen.getByRole('table');
  for (const [label, title] of [
    ['HD', 'Hướng dẫn · hệ số 1'],
    ['PB', 'Phản biện · hệ số 1'],
    ['CT', 'Chủ tịch HĐ · hệ số 1'],
    ['TK', 'Thư ký HĐ · hệ số 1'],
  ])
    expect(
      within(grid).getByRole('columnheader', { name: label }),
    ).toHaveAttribute('title', title);

  fireEvent.click(screen.getByRole('button', { name: 'Gửi thông báo' }));
  const composer = screen.getByRole('group', {
    name: 'Soạn thông báo lệch điểm',
  });
  expect(
    (within(composer).getByRole('textbox') as HTMLTextAreaElement).value,
  ).toContain('lệch từ 1.5 điểm trở lên so với điểm khóa luận');
});
