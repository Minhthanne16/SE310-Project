import { cleanup, render, screen, within } from '@testing-library/react';
import { afterEach, describe, expect, it } from 'vitest';
import { LecturerHomeSections } from '@/features/rounds/components/LecturerHomeSections';
import type { LecturerHome } from '@/types/round';

const home: LecturerHome = {
  rounds: [
    {
      roundId: 'r1',
      name: 'Đợt K1',
      program: 'Văn bằng 1',
      currentMilestoneKey: 'grading',
      roles: ['HD', 'PB', 'HĐ'],
      topicCount: 2,
      loadMin: 3,
      loadMax: 5,
    },
    {
      roundId: 'r2',
      name: 'Đợt K2',
      program: 'Văn bằng 2',
      currentMilestoneKey: null,
      roles: ['PB'],
      topicCount: 0,
      loadMin: 0,
      loadMax: 0,
    },
  ],
  tasks: [
    {
      kind: 'ScoreMissing',
      roundId: 'r1',
      roundName: 'Đợt K1',
      role: 'PB',
      text: 'Nhập phiếu PB cho DT-001 (2 sinh viên)',
      dueDate: '2026-12-10',
      target: '/gv/phan-bien',
    },
    {
      kind: 'ProposalPending',
      roundId: 'r1',
      roundName: 'Đợt K1',
      role: 'HD',
      text: '1 đề xuất từ sinh viên chờ trả lời',
      dueDate: null,
      target: '/gv/de-xuat',
    },
  ],
  changes: [
    {
      roundId: 'r1',
      roundName: 'Đợt K1',
      topicId: 't1',
      text: 'DT-001: bạn được phân công phản biện',
      at: '2026-12-09T03:00:00Z',
      target: '/gv/phan-bien',
    },
  ],
  councils: [
    {
      councilId: 'c1',
      roundId: 'r1',
      roundName: 'Đợt K1',
      name: 'Hội đồng 1',
      myRole: 'secretary',
      date: '2026-12-20',
      room: 'B4.14',
      topicCount: 3,
      target: '/gv/hoi-dong',
    },
  ],
};

describe('LecturerHomeSections', () => {
  afterEach(cleanup);

  it('shows rounds with role labels and the load against min and max', () => {
    render(<LecturerHomeSections home={home} today="2026-12-01" />);
    const rounds = screen.getByRole('list', { name: 'Đợt đang tham gia' });
    const first = within(rounds).getAllByRole('listitem')[0];
    expect(within(first).getByText('HD')).toBeInTheDocument();
    expect(within(first).getByText('PB')).toBeInTheDocument();
    expect(within(first).getByText('HĐ')).toBeInTheDocument();
    expect(first).toHaveTextContent(
      '2 đề tài hướng dẫn (tối thiểu 3, tối đa 5)',
    );
    expect(within(first).getByRole('link', { name: 'Đợt K1' })).toHaveAttribute(
      'href',
      '/gv/dot/r1',
    );
    expect(within(rounds).getAllByRole('listitem')[1]).toHaveTextContent(
      'Không hướng dẫn trong đợt này',
    );
  });

  it('lists tasks with role chip, deadline and a link to the right place', () => {
    render(<LecturerHomeSections home={home} today="2026-12-01" />);
    const tasks = screen.getByRole('list', { name: 'Việc cần làm' });
    const [score, proposal] = within(tasks).getAllByRole('listitem');
    expect(score).toHaveTextContent('PHIẾU CHẤM');
    expect(score).toHaveTextContent('Hạn 10/12/2026');
    expect(
      within(score).getByRole('link', {
        name: 'Nhập phiếu PB cho DT-001 (2 sinh viên)',
      }),
    ).toHaveAttribute('href', '/gv/phan-bien');
    expect(proposal).toHaveTextContent('Không có hạn');
  });

  it('marks a task past its deadline as overdue', () => {
    render(<LecturerHomeSections home={home} today="2026-12-11" />);
    expect(screen.getByText('Quá hạn 10/12/2026')).toBeInTheDocument();
  });

  it('shows recent changes and upcoming councils', () => {
    render(<LecturerHomeSections home={home} today="2026-12-01" />);
    expect(
      screen.getByRole('link', { name: /bạn được phân công phản biện/ }),
    ).toHaveAttribute('href', '/gv/phan-bien');
    const councils = screen.getByRole('list', {
      name: 'Lịch hội đồng sắp tới',
    });
    expect(councils).toHaveTextContent('Thư ký');
    expect(councils).toHaveTextContent('20/12/2026 · phòng B4.14 · 3 đề tài');
    expect(
      within(councils).getByRole('link', {
        name: 'Mở phiếu chấm hội đồng Hội đồng 1',
      }),
    ).toHaveAttribute('href', '/gv/hoi-dong');
  });

  it('shows a plain line in every empty block', () => {
    render(
      <LecturerHomeSections
        home={{ rounds: [], tasks: [], changes: [], councils: [] }}
        today="2026-12-01"
      />,
    );
    expect(
      screen.getByText('Bạn chưa tham gia đợt nào đang diễn ra.'),
    ).toBeInTheDocument();
    expect(
      screen.getByText('Không có việc nào đang chờ bạn.'),
    ).toBeInTheDocument();
    expect(
      screen.getByText('Không có thay đổi nào trong 7 ngày qua.'),
    ).toBeInTheDocument();
    expect(
      screen.getByText('Bạn chưa có lịch hội đồng sắp tới.'),
    ).toBeInTheDocument();
  });
});
