import React from 'react';
import {
  cleanup,
  fireEvent,
  render,
  screen,
  within,
} from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { ApiError } from '@/api/request';
import { ScoresTab } from '@/features/workspace/components/tabs/ScoresTab';
import type { ScoreService } from '@/features/scores/services/scoreService';
import type { ScoreRoleInfo, ScoreSheet, TopicScores } from '@/types/score';
import type { ScoreRole, TopicDetailDto } from '@/types/topic';

afterEach(cleanup);

const topic = { id: 't1', status: 'Đang cho điểm' } as TopicDetailDto;

// Mẫu 2 + 2 + 6 = 10 điểm: tiêu chí cha "Báo cáo" chỉ nhóm hai hạng mục con.
const criteria = [
  {
    id: 'c1',
    name: 'Báo cáo',
    description: null,
    maxScore: 4,
    subCriteria: [
      { id: 's1', name: 'Hình thức', maxScore: 2 },
      { id: 's2', name: 'Nội dung', maxScore: 2 },
    ],
  },
  {
    id: 'c2',
    name: 'Sản phẩm',
    description: null,
    maxScore: 6,
    subCriteria: [],
  },
];

const role = (
  r: ScoreRole,
  over: Partial<ScoreRoleInfo> = {},
): ScoreRoleInfo => ({
  role: r,
  grader: `GV ${r}`,
  canEdit: false,
  blocker: 'Không phải phiếu của bạn.',
  templateId: null,
  templateName: null,
  templateMaxScore: null,
  criteria: [],
  ...over,
});

const sheet = (r: ScoreRole, score: number): ScoreSheet => ({
  role: r,
  score,
  items: [],
  comment: null,
  grader: `GV ${r}`,
  enteredBy: `GV ${r}`,
  templateId: 'tpl',
  templateName: 'Mẫu',
  updatedAt: '2026-12-01T00:00:00Z',
  deviated: false,
});

const data = (
  over: Partial<TopicScores> = {},
  sheets: ScoreSheet[] = [],
): TopicScores => ({
  topicId: 't1',
  status: 'Đang cho điểm',
  config: {
    chair: 1,
    secretary: 1,
    supervisor: 2,
    reviewer: 2,
    deviationThreshold: 2,
  },
  students: [
    {
      studentId: 'sv1',
      code: 'SV1',
      name: 'Nguyễn An',
      sheets,
      total: null,
      grade: null,
      deviations: [],
    },
  ],
  roles: [
    role('CTHĐ'),
    role('TKHĐ'),
    role('CBHD', {
      canEdit: true,
      blocker: null,
      templateId: 'tpl',
      templateName: 'Mẫu HD',
      templateMaxScore: 10,
      criteria,
    }),
    role('CBPB'),
  ],
  confirmedAt: null,
  publishedAt: null,
  confirmBlocker: null,
  publishBlocker: null,
  ...over,
});

const fake = (
  initial: TopicScores,
  save?: ScoreService['save'],
): ScoreService => ({
  get: vi.fn(async () => initial),
  save: vi.fn(save ?? (async () => initial)),
});

const fill = (form: HTMLElement, values: string[]) =>
  within(form)
    .getAllByRole('textbox')
    .slice(0, values.length)
    .forEach((input, i) =>
      fireEvent.change(input, { target: { value: values[i] } }),
    );

it('hides scores from students until the result is published, then shows only theirs', async () => {
  const { unmount } = render(
    <ScoresTab
      topic={topic}
      viewerRole="member"
      service={fake(data({ roles: [], students: [] }))}
    />,
  );
  expect(await screen.findByText('Chưa công bố')).toBeInTheDocument();
  unmount();

  const published = data({ roles: [] }, [
    sheet('CTHĐ', 8),
    sheet('TKHĐ', 8),
    sheet('CBHD', 8),
    sheet('CBPB', 8),
  ]);
  published.students[0].total = 8;
  published.students[0].grade = 'Giỏi';
  render(
    <ScoresTab topic={topic} viewerRole="member" service={fake(published)} />,
  );
  expect(await screen.findByText('Đã công bố')).toBeInTheDocument();
  expect(screen.getByRole('table')).toHaveTextContent('Giỏi');
  expect(screen.getByRole('table')).toHaveTextContent('8,00');
});

it('sums leaf criteria into the sheet score and saves the items of the supervisor sheet', async () => {
  const service = fake(data());
  render(<ScoresTab topic={topic} viewerRole="supervisor" service={service} />);
  const form = await screen.findByRole('form', {
    name: 'Phiếu CBHD · Nguyễn An',
  });

  fill(form, ['1,5', '2', '5']);
  // Tiêu chí cha không cộng thêm: 1,5 + 2 + 5 = 8,5.
  expect(form).toHaveTextContent('Điểm CBHD: 8,5 / 10');
  fireEvent.click(within(form).getByRole('button', { name: 'Lưu điểm' }));

  expect(
    await screen.findByText('Đã lưu điểm CBHD của Nguyễn An.'),
  ).toBeInTheDocument();
  expect(service.save).toHaveBeenCalledWith('t1', {
    studentId: 'sv1',
    role: 'CBHD',
    items: [
      { criterionId: 's1', score: 1.5 },
      { criterionId: 's2', score: 2 },
      { criterionId: 'c2', score: 5 },
    ],
    comment: null,
  });
  // Phiếu GVPB và hội đồng không phải của người xem: chỉ xem kèm lý do.
  expect(
    screen.getAllByText('Không phải phiếu của bạn.').length,
  ).toBeGreaterThan(0);
});

it('rejects a missing or out-of-range criterion inside the form', async () => {
  const service = fake(data());
  render(<ScoresTab topic={topic} viewerRole="supervisor" service={service} />);
  const form = await screen.findByRole('form', {
    name: 'Phiếu CBHD · Nguyễn An',
  });

  fill(form, ['3', '2', '5']);
  fireEvent.click(within(form).getByRole('button', { name: 'Lưu điểm' }));
  expect(within(form).getByRole('alert')).toHaveTextContent(
    'Hình thức" phải từ 0 đến 2,0',
  );
  expect(within(form).getAllByRole('textbox')[0]).toHaveAttribute(
    'aria-invalid',
    'true',
  );

  fill(form, ['2', '', '5']);
  fireEvent.click(within(form).getByRole('button', { name: 'Lưu điểm' }));
  expect(within(form).getByRole('alert')).toHaveTextContent(
    'Nhập điểm cho mọi tiêu chí trước khi lưu.',
  );
  expect(service.save).not.toHaveBeenCalled();
});

it('blocks saving when the score being entered deviates and only warns when another score does (PDR-066)', async () => {
  render(
    <ScoresTab
      topic={topic}
      viewerRole="supervisor"
      service={fake(
        data({}, [sheet('CTHĐ', 8), sheet('TKHĐ', 8), sheet('CBPB', 8)]),
      )}
    />,
  );
  const form = await screen.findByRole('form', {
    name: 'Phiếu CBHD · Nguyễn An',
  });
  // HD 4: Điểm KL (8 + 8 + 8 + 16) / 6 = 6,67 → HD lệch 2,67.
  fill(form, ['1', '1', '2']);
  expect(within(form).getByRole('alert')).toHaveTextContent(
    'Điểm đang nhập bị lệch: CBHD 4,0 lệch 2,67',
  );
  expect(within(form).getByRole('button', { name: 'Lưu điểm' })).toBeDisabled();

  fill(form, ['2', '2', '4']);
  expect(within(form).queryByRole('alert')).toBeNull();
  expect(within(form).getByRole('button', { name: 'Lưu điểm' })).toBeEnabled();
});

it('warns about another grader deviating and shows server errors in the form', async () => {
  const service = fake(
    data({}, [sheet('CTHĐ', 4), sheet('TKHĐ', 8), sheet('CBPB', 8)]),
    async () => {
      throw new ApiError('Kết quả đã xác nhận, không sửa được điểm.', 409);
    },
  );
  render(<ScoresTab topic={topic} viewerRole="supervisor" service={service} />);
  const form = await screen.findByRole('form', {
    name: 'Phiếu CBHD · Nguyễn An',
  });
  // HD 8: Điểm KL (4 + 8 + 16 + 16) / 6 = 7,33 → CTHĐ lệch 3,33, vẫn lưu được.
  fill(form, ['2', '2', '4']);
  expect(within(form).getByRole('note')).toHaveTextContent(
    'Cảnh báo lệch điểm: CTHĐ lệch 3,33',
  );

  fireEvent.click(within(form).getByRole('button', { name: 'Lưu điểm' }));
  expect(await within(form).findByRole('alert')).toHaveTextContent(
    'Kết quả đã xác nhận, không sửa được điểm.',
  );
});

it('shows a locked note and no form once the result is confirmed', async () => {
  const confirmed = data(
    {
      confirmedAt: '2026-12-05T02:00:00Z',
      roles: [
        role('CTHĐ'),
        role('TKHĐ'),
        role('CBHD', {
          criteria,
          templateMaxScore: 10,
          blocker:
            'Kết quả đã xác nhận, không sửa được điểm. Giáo vụ hủy xác nhận trước khi sửa.',
        }),
        role('CBPB'),
      ],
    },
    [sheet('CBHD', 8)],
  );
  render(
    <ScoresTab
      topic={topic}
      viewerRole="supervisor"
      service={fake(confirmed)}
    />,
  );
  expect(
    await screen.findByText(
      'Giáo vụ đã xác nhận kết quả ngày 05/12/2026. Phiếu đã khóa.',
    ),
  ).toBeInTheDocument();
  expect(screen.queryByRole('form')).toBeNull();
  expect(
    screen.getByText(/Giáo vụ hủy xác nhận trước khi sửa/),
  ).toBeInTheDocument();
});
