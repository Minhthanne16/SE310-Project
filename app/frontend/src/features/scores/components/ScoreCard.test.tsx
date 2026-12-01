import React from 'react';
import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ScoresTab } from '@/features/workspace/components/tabs/ScoresTab';
import type { ScoreService } from '@/features/scores/services/scoreService';
import type {
  ScoreBoard,
  ScoreEntry,
  ScoreRole,
  ScoreSheet,
  ScoreTemplate,
} from '@/types/score';
import type { TopicDetailDto } from '@/types/topic';

const template = (id: string, name: string): ScoreTemplate => ({
  id,
  name,
  maxScore: 10,
  criteria: [
    {
      id: `${id}-c1`,
      name: 'Nội dung',
      description: null,
      maxScore: 4,
      items: [
        { id: `${id}-i1`, name: 'Phương pháp', maxScore: 2 },
        { id: `${id}-i2`, name: 'Kết quả', maxScore: 2 },
      ],
    },
    {
      id: `${id}-c2`,
      name: 'Trình bày',
      description: null,
      maxScore: 6,
      items: [{ id: `${id}-i3`, name: 'Báo cáo', maxScore: 6 }],
    },
  ],
});

const person = (id: string, name: string) => ({ id, code: id, name });
const templates = {
  Supervisor: template('hd', 'Mẫu hướng dẫn'),
  Reviewer: template('pb', 'Mẫu phản biện'),
  Chair: template('hdg', 'Mẫu hội đồng'),
  Secretary: template('hdg', 'Mẫu hội đồng'),
};
const graders: Record<ScoreRole, ReturnType<typeof person>> = {
  Supervisor: person('gv-a', 'GV Hướng dẫn'),
  Reviewer: person('gv-b', 'GV Phản biện'),
  Chair: person('gv-c', 'GV Chủ tịch'),
  Secretary: person('gv-d', 'GV Thư ký'),
};

const sheet = (role: ScoreRole, scores: number[]): ScoreSheet => {
  const t = templates[role];
  const items = t.criteria.flatMap((c) => c.items);
  const total = scores.reduce((a, b) => a + b, 0);
  return {
    id: `sheet-${role}`,
    version: 1,
    templateId: t.id,
    templateName: t.name,
    total,
    maxScore: 10,
    score: total,
    grader: graders[role],
    enteredBy: role === 'Chair' ? graders.Secretary : graders[role],
    createdAt: '2026-12-01T03:00:00Z',
    updatedAt: null,
    items: items.map((item, i) => ({ itemId: item.id, score: scores[i] })),
    history: [
      {
        at: '2026-12-01T03:00:00Z',
        actor: graders[role],
        action: 'Nhập phiếu',
        previousScore: null,
        newScore: total,
        detail: null,
      },
    ],
  };
};

interface BoardOptions {
  editable?: ScoreRole[];
  sheets?: Partial<Record<ScoreRole, ScoreSheet>>;
  blockers?: Partial<Record<ScoreRole, string>>;
  lockedReason?: string | null;
  students?: number;
}

const makeBoard = ({
  editable = [],
  sheets = {},
  blockers = {},
  lockedReason = null,
  students = 2,
}: BoardOptions = {}): ScoreBoard => {
  const list = [
    { id: 'sv-1', code: '22520001', name: 'SV Một', deviatedRoles: [] },
    { id: 'sv-2', code: '22520002', name: 'SV Hai', deviatedRoles: [] },
  ].slice(0, students) as ScoreBoard['students'];
  const roles: ScoreRole[] = ['Supervisor', 'Reviewer', 'Chair', 'Secretary'];
  const entries: ScoreEntry[] = list.flatMap((s) =>
    roles.map((role) => ({
      studentId: s.id,
      role,
      grader: graders[role],
      templateId: templates[role].id,
      canSave: editable.includes(role),
      blocker: blockers[role] ?? null,
      sheet: s.id === 'sv-1' ? (sheets[role] ?? null) : null,
    })),
  );
  return {
    topicId: 'top-1',
    topicCode: 'DT-001',
    topicStatus: 'Đang thực hiện',
    lockedReason,
    council: {
      id: 'hd-1',
      name: 'HĐ 1',
      chair: graders.Chair,
      secretary: graders.Secretary,
    },
    grading: {
      chair: 1,
      secretary: 1,
      supervisor: 2,
      reviewer: 2,
      deviationThreshold: 2,
    },
    students: list,
    templates: [templates.Supervisor, templates.Reviewer, templates.Chair],
    entries,
  };
};

const topic = { id: 'top-1', group: [] } as unknown as TopicDetailDto;

const service = (board: ScoreBoard, saved?: ScoreBoard): ScoreService => ({
  get: vi.fn().mockResolvedValue(board),
  save: vi.fn().mockResolvedValue(saved ?? board),
  getResult: vi.fn(),
});

const card = async (name: string) =>
  screen.findByRole('region', { name }) as Promise<HTMLElement>;

describe('ScoresTab · phiếu chấm', () => {
  afterEach(cleanup);

  it('lets the supervisor score each student on the same sheet and sends leaf items', async () => {
    const savedBoard = makeBoard({
      editable: ['Supervisor'],
      sheets: { Supervisor: sheet('Supervisor', [2, 1.5, 5]) },
    });
    const svc = service(makeBoard({ editable: ['Supervisor'] }), savedBoard);
    render(<ScoresTab topic={topic} viewerRole="supervisor" service={svc} />);
    const hd = await card('Chấm điểm hướng dẫn');

    const inputs = within(hd).getAllByRole('textbox');
    // 3 hạng mục × 2 sinh viên.
    expect(inputs).toHaveLength(6);
    fireEvent.change(
      within(hd).getByLabelText('Phương pháp, SV Một, tối đa 2'),
      { target: { value: '2' } },
    );
    fireEvent.change(within(hd).getByLabelText('Kết quả, SV Một, tối đa 2'), {
      target: { value: '1,5' },
    });
    fireEvent.change(within(hd).getByLabelText('Báo cáo, SV Một, tối đa 6'), {
      target: { value: '5' },
    });
    fireEvent.change(
      within(hd).getByLabelText('Phương pháp, SV Hai, tối đa 2'),
      { target: { value: '1' } },
    );
    fireEvent.change(within(hd).getByLabelText('Kết quả, SV Hai, tối đa 2'), {
      target: { value: '1' },
    });
    fireEvent.change(within(hd).getByLabelText('Báo cáo, SV Hai, tối đa 6'), {
      target: { value: '4' },
    });
    // Tổng tự cộng theo từng sinh viên.
    const totalRow = within(hd).getByRole('row', {
      name: /Điểm hướng dẫn \(CBHD\)/,
    });
    expect(within(totalRow).getByText('8,5')).toBeInTheDocument();
    expect(within(totalRow).getByText('6')).toBeInTheDocument();

    fireEvent.click(within(hd).getByRole('button', { name: 'Lưu điểm' }));

    await waitFor(() => expect(svc.save).toHaveBeenCalledTimes(2));
    expect(svc.save).toHaveBeenNthCalledWith(1, 'top-1', 'sv-1', 'Supervisor', {
      version: null,
      items: [
        { itemId: 'hd-i1', score: 2 },
        { itemId: 'hd-i2', score: 1.5 },
        { itemId: 'hd-i3', score: 5 },
      ],
    });
    expect(
      await screen.findByText('Đã lưu CBHD cho 2 sinh viên.'),
    ).toBeInTheDocument();
  });

  it('does not save while an item is blank and lists what is missing', async () => {
    const svc = service(makeBoard({ editable: ['Supervisor'], students: 1 }));
    render(<ScoresTab topic={topic} viewerRole="supervisor" service={svc} />);
    const hd = await card('Chấm điểm hướng dẫn');

    fireEvent.change(
      within(hd).getByLabelText('Phương pháp, SV Một, tối đa 2'),
      { target: { value: '2' } },
    );
    fireEvent.change(within(hd).getByLabelText('Báo cáo, SV Một, tối đa 6'), {
      target: { value: '7' },
    });
    fireEvent.click(within(hd).getByRole('button', { name: 'Lưu điểm' }));

    expect(
      within(hd).getByText('Chưa lưu được điểm. Còn 1 hạng mục bỏ trống:'),
    ).toBeInTheDocument();
    expect(within(hd).getByText('Nội dung › Kết quả')).toBeInTheDocument();
    expect(
      within(hd).getByLabelText('Báo cáo, SV Một, tối đa 6'),
    ).toHaveAttribute('aria-invalid', 'true');
    expect(within(hd).getByText('Tối đa 6.')).toBeInTheDocument();
    expect(svc.save).not.toHaveBeenCalled();
  });

  it('shows the reviewer why the sheet is still closed', async () => {
    const svc = service(
      makeBoard({ blockers: { Reviewer: 'Nhóm chưa nộp báo cáo cuối kỳ' } }),
    );
    render(<ScoresTab topic={topic} viewerRole="reviewer" service={svc} />);
    const pb = await card('Chấm điểm phản biện');

    expect(
      within(pb).getByText('Nhóm chưa nộp báo cáo cuối kỳ'),
    ).toBeInTheDocument();
    expect(within(pb).queryByRole('textbox')).not.toBeInTheDocument();
    expect(within(pb).queryByRole('button', { name: 'Lưu điểm' })).toBeNull();
  });

  it('gives the secretary two separate council sheets and shows who entered them', async () => {
    const svc = service(
      makeBoard({
        editable: ['Chair', 'Secretary'],
        sheets: { Chair: sheet('Chair', [1, 1, 3]) },
      }),
    );
    render(<ScoresTab topic={topic} viewerRole="council" service={svc} />);
    const council = await card('Điểm hội đồng');

    expect(
      within(council).getByRole('button', { name: 'Lưu phiếu chủ tịch' }),
    ).toBeInTheDocument();
    expect(
      within(council).getByText(
        /người chấm GV Chủ tịch · người nhập GV Thư ký/,
      ),
    ).toBeInTheDocument();
    expect(within(council).getByText(/mẫu Mẫu hội đồng/)).toBeInTheDocument();

    fireEvent.click(
      within(council).getByRole('button', { name: 'Phiếu thư ký' }),
    );

    expect(
      within(council).getByRole('button', { name: 'Lưu phiếu thư ký' }),
    ).toBeInTheDocument();
    expect(
      within(council).getByLabelText('Báo cáo, SV Một, tối đa 6'),
    ).toHaveValue('');
  });

  it('keeps every sheet read-only once the result is confirmed', async () => {
    const svc = service(
      makeBoard({
        sheets: { Supervisor: sheet('Supervisor', [2, 2, 4]) },
        lockedReason: 'Giáo vụ đã xác nhận kết quả; phiếu không sửa được.',
      }),
    );
    render(<ScoresTab topic={topic} viewerRole="supervisor" service={svc} />);
    const hd = await card('Chấm điểm hướng dẫn');

    expect(
      within(hd).getByText(
        /Giáo vụ đã xác nhận kết quả; phiếu không sửa được\. Nếu cần điều chỉnh điểm, liên hệ giáo vụ khoa\./,
      ),
    ).toBeInTheDocument();
    expect(screen.queryAllByRole('textbox')).toHaveLength(0);
    expect(screen.queryByRole('button', { name: /^Lưu/ })).toBeNull();
  });

  // PDR-066 (P07-S02): CBHD 8, CBPB 8, TKHĐ 7 đã lưu; CTHĐ 5 → Điểm KL 7,33, CTHĐ lệch 2,33 ≥ 2.
  it('warns before saving a score that deviates and does not send it', async () => {
    const svc = service(
      makeBoard({
        editable: ['Chair', 'Secretary'],
        students: 1,
        sheets: {
          Supervisor: sheet('Supervisor', [2, 2, 4]),
          Reviewer: sheet('Reviewer', [2, 2, 4]),
          Secretary: sheet('Secretary', [2, 2, 3]),
        },
      }),
    );
    render(<ScoresTab topic={topic} viewerRole="council" service={svc} />);
    const council = await card('Điểm hội đồng');
    const enter = (values: string[]) =>
      ['Phương pháp', 'Kết quả', 'Báo cáo'].forEach((label, i) =>
        fireEvent.change(
          within(council).getByLabelText(new RegExp(`^${label}, SV Một`)),
          { target: { value: values[i] } },
        ),
      );

    enter(['1', '1', '3']);

    const alert = within(council).getByRole('alert');
    expect(alert).toHaveTextContent(
      'CTHĐ 5 lệch 2,33 so với điểm khóa luận (ngưỡng 2).',
    );
    fireEvent.click(
      within(council).getByRole('button', { name: 'Lưu phiếu chủ tịch' }),
    );
    expect(svc.save).not.toHaveBeenCalled();

    // CTHĐ 6,5 → Điểm KL 7,58, lệch 1,08: không cảnh báo, lưu được.
    enter(['2', '1,5', '3']);
    expect(within(council).queryByRole('alert')).toBeNull();
    fireEvent.click(
      within(council).getByRole('button', { name: 'Lưu phiếu chủ tịch' }),
    );
    await waitFor(() => expect(svc.save).toHaveBeenCalledTimes(1));
  });

  it('shows a student only their own published result', async () => {
    const svc = service(makeBoard());
    vi.mocked(svc.getResult).mockResolvedValue({
      topicId: 'top-1',
      status: 'Đã hoàn tất',
      config: {
        chair: 1,
        secretary: 1,
        supervisor: 2,
        reviewer: 2,
        deviationThreshold: 2,
      },
      students: [
        {
          studentId: 'sv-1',
          code: '22520001',
          name: 'SV Một',
          scores: { CTHĐ: 8, TKHĐ: 9, CBHD: 8, CBPB: 8.5 },
          total: 8.33,
          grade: 'Giỏi',
          deviations: [],
        },
      ],
      confirmedAt: null,
      publishedAt: '2026-12-20T03:00:00Z',
      confirmBlocker: null,
      publishBlocker: null,
    });
    const published = { ...topic, status: 'Đã hoàn tất' } as TopicDetailDto;
    render(<ScoresTab topic={published} viewerRole="member" service={svc} />);

    const mine = await screen.findByLabelText('Điểm của bạn');
    expect(mine).toHaveTextContent('CBPB8,5');
    expect(mine).toHaveTextContent('Điểm khóa luận8,33 · Giỏi');
    expect(svc.getResult).toHaveBeenCalledWith('top-1');
    expect(svc.get).not.toHaveBeenCalled();
  });

  it('does not ask for scores before the result is published', async () => {
    const svc = service(makeBoard());
    render(<ScoresTab topic={topic} viewerRole="member" service={svc} />);

    expect(await screen.findByText('Chưa công bố')).toBeInTheDocument();
    expect(svc.getResult).not.toHaveBeenCalled();
  });

  it('reports a failed save with a toast and keeps what was typed', async () => {
    const svc = service(makeBoard({ editable: ['Supervisor'], students: 1 }));
    vi.mocked(svc.save).mockRejectedValue(
      new Error(
        'Phiếu vừa được người khác lưu. Tải lại để xem điểm mới rồi sửa tiếp.',
      ),
    );
    render(<ScoresTab topic={topic} viewerRole="supervisor" service={svc} />);
    const hd = await card('Chấm điểm hướng dẫn');
    for (const [label, value] of [
      ['Phương pháp', '2'],
      ['Kết quả', '2'],
      ['Báo cáo', '6'],
    ])
      fireEvent.change(
        within(hd).getByLabelText(new RegExp(`^${label}, SV Một`)),
        { target: { value } },
      );

    fireEvent.click(within(hd).getByRole('button', { name: 'Lưu điểm' }));

    expect(
      await screen.findByText(
        'Phiếu vừa được người khác lưu. Tải lại để xem điểm mới rồi sửa tiếp.',
      ),
    ).toBeInTheDocument();
    expect(within(hd).getByLabelText(/^Báo cáo, SV Một/)).toHaveValue('6');
  });
});
