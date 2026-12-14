import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import toast from 'react-hot-toast';
import { createRoundService } from '@/features/rounds/services/roundDemoService';
import { createTopicService } from '@/features/topics/services/topicDemoService';
import { RoundParticipantsTab } from './RoundParticipantsTab';
import type { Round } from '@/types/round';

vi.mock('react-hot-toast', () => ({
  default: {
    success: vi.fn(),
    error: vi.fn(),
  },
}));

afterEach(cleanup);
beforeEach(() => {
  vi.clearAllMocks();
});

describe('RoundParticipantsTab - Lecturer Roles (PDR-070)', () => {
  it('renders lecturer roles checkboxes and updates role on toggle', async () => {
    const service = createRoundService();
    const rounds = await service.list();
    const round = rounds.find((r) => r.id === 'r-vb1-hk1')!;
    const onChanged = vi.fn();

    render(
      <RoundParticipantsTab
        kind="lecturer"
        round={round}
        roundService={service}
        onChanged={onChanged}
      />,
    );

    // Wait for participants table to load
    await screen.findByRole('table');
    expect(
      screen.getByRole('columnheader', { name: 'Vai trò trong đợt' }),
    ).toBeInTheDocument();

    // Check that checkboxes exist
    const checkboxes = screen.getAllByRole('checkbox');
    expect(checkboxes.length).toBeGreaterThan(0);

    // Lọc theo vai trò qua nút Bộ lọc, rồi gỡ bằng chip.
    fireEvent.click(screen.getByRole('button', { name: 'Bộ lọc' }));
    fireEvent.click(screen.getByRole('radio', { name: 'Hội đồng' }));
    fireEvent.click(screen.getByRole('button', { name: 'Xong' }));
    expect(screen.getByText('Vai trò trong đợt: Hội đồng')).toBeInTheDocument();
    fireEvent.click(
      screen.getByRole('button', { name: 'Bỏ lọc Vai trò trong đợt' }),
    );

    // Click "Nhập vai trò từ Excel" button
    const importBtn = screen.getByRole('button', {
      name: 'Nhập vai trò từ Excel',
    });
    fireEvent.click(importBtn);

    // Dialog should appear
    expect(
      screen.getByRole('heading', { name: 'Nhập vai trò giảng viên từ Excel' }),
    ).toBeInTheDocument();

    // Close dialog by clicking "Hủy"
    const cancelBtn = screen.getByRole('button', { name: 'Hủy' });
    fireEvent.click(cancelBtn);
    expect(
      screen.queryByRole('heading', {
        name: 'Nhập vai trò giảng viên từ Excel',
      }),
    ).not.toBeInTheDocument();

    // Chỉ xem: ô vai trò bị khóa cho tới khi bấm Chỉnh sửa.
    expect(checkboxes[1]).toBeDisabled();
    fireEvent.click(
      screen.getByRole('button', { name: 'Chỉnh sửa vai trò giảng viên' }),
    );

    // Toggle Reviewer role for first lecturer
    const reviewerCheckbox = checkboxes[1]; // first row: 0=supervisor, 1=reviewer, 2=committee
    expect(reviewerCheckbox).toBeChecked();
    const update = vi.spyOn(service, 'updateLecturerRoles');
    fireEvent.click(reviewerCheckbox);
    // Mới vào bản nháp, chưa gửi.
    expect(update).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole('button', { name: 'Lưu vai trò' }));

    await waitFor(() => {
      expect(onChanged).toHaveBeenCalled();
    });
  });

  it('prevents unchecking all three roles', async () => {
    const service = createRoundService();
    const rounds = await service.list();
    // Create a round with a lecturer having only 1 role
    const baseRound = rounds.find((r) => r.id === 'r-vb1-hk1')!;
    const lecturerId = baseRound.lecturerIds[0];
    const round: Round = {
      ...baseRound,
      lecturerRoles: [
        {
          userId: lecturerId,
          code: 'GV001',
          name: 'Nguyen Van A',
          email: 'nva@fit.edu.vn',
          unit: 'CNTT',
          isSupervisor: true,
          isReviewer: false,
          isCommittee: false,
        },
      ],
    };
    const onChanged = vi.fn();

    render(
      <RoundParticipantsTab
        kind="lecturer"
        round={round}
        roundService={service}
        onChanged={onChanged}
      />,
    );

    await screen.findByRole('table');

    // Find the supervisor checkbox for this lecturer and uncheck it
    fireEvent.click(
      screen.getByRole('button', { name: 'Chỉnh sửa vai trò giảng viên' }),
    );
    const checkboxes = screen.getAllByRole('checkbox');
    const supervisorCheckbox = checkboxes[0]; // first checkbox of the first row
    expect(supervisorCheckbox).toBeChecked();

    fireEvent.click(supervisorCheckbox);

    // Toast error should be called
    expect(toast.error).toHaveBeenCalledWith(
      'Mỗi giảng viên phải có ít nhất 1 vai trò trong đợt.',
    );
    expect(onChanged).not.toHaveBeenCalled();
  });
});

it('keeps only the failed lecturer in the draft and stays in edit mode', async () => {
  const service = createRoundService();
  const rounds = await service.list();
  const round = rounds.find((r) => r.id === 'r-vb1-hk1')!;
  const onChanged = vi.fn();
  const update = vi
    .spyOn(service, 'updateLecturerRoles')
    .mockResolvedValueOnce(round)
    .mockRejectedValueOnce(new Error('Đang bận'));
  render(
    <>
      <RoundParticipantsTab
        kind="lecturer"
        round={round}
        roundService={service}
        onChanged={onChanged}
      />
    </>,
  );
  await screen.findByRole('table');
  fireEvent.click(
    screen.getByRole('button', { name: 'Chỉnh sửa vai trò giảng viên' }),
  );
  const boxes = screen.getAllByRole('checkbox');
  fireEvent.click(boxes[1]);
  fireEvent.click(boxes[4]);
  fireEvent.click(screen.getByRole('button', { name: 'Lưu vai trò' }));

  await waitFor(() =>
    expect(toast.error).toHaveBeenCalledWith(
      expect.stringMatching(/Chưa lưu được vai trò của: .*Đang bận/),
    ),
  );
  expect(update).toHaveBeenCalledTimes(2);
  expect(onChanged).toHaveBeenCalledWith(round);
  expect(
    screen.getByText(/^1 giảng viên có thay đổi chưa lưu\./),
  ).toBeInTheDocument();
});

const editRoles = async () => {
  const service = createRoundService();
  const round = (await service.list()).find((r) => r.id === 'r-vb1-hk1')!;
  const props = {
    kind: 'lecturer' as const,
    roundService: service,
    onChanged: vi.fn(),
  };
  const view = render(<RoundParticipantsTab {...props} round={round} />);
  await screen.findByRole('table');
  fireEvent.click(
    screen.getByRole('button', { name: 'Chỉnh sửa vai trò giảng viên' }),
  );
  return { service, round, props, view };
};

it('locks the roles again when the round finishes during editing', async () => {
  const { round, props, view } = await editRoles();
  view.rerender(
    <RoundParticipantsTab
      {...props}
      round={{ ...round, status: 'Đã kết thúc' }}
    />,
  );
  for (const box of screen.getAllByRole('checkbox')) expect(box).toBeDisabled();
});

it('blocks the Excel import while roles are unsaved and drops a removed lecturer from the draft', async () => {
  const { service, round, props } = await editRoles();
  vi.spyOn(service, 'removeParticipant').mockResolvedValue(round);
  const importButton = screen.getByRole('button', {
    name: 'Nhập vai trò từ Excel',
  });
  const remove = screen
    .getAllByRole('button', { name: /^Gỡ .* khỏi đợt$/ })
    .find((b) => !(b as HTMLButtonElement).disabled)!;
  fireEvent.click(
    remove.closest('tr')!.querySelectorAll('input[type="checkbox"]')[1],
  );
  expect(importButton).toBeDisabled();
  fireEvent.click(remove);
  fireEvent.click(screen.getByRole('button', { name: 'Gỡ khỏi đợt' }));
  await waitFor(() => expect(props.onChanged).toHaveBeenCalled());
  expect(screen.queryByText(/thay đổi chưa lưu/)).not.toBeInTheDocument();
  expect(importButton).toBeEnabled();
});

describe('RoundParticipantsTab - tải danh sách', () => {
  it('shows loading, then an error with retry instead of an empty list', async () => {
    const service = createRoundService();
    const round = await service.get('r-vb1-hk1');
    const list = vi
      .spyOn(service, 'listParticipants')
      .mockRejectedValueOnce(new Error('Mất kết nối.'));
    render(
      <RoundParticipantsTab
        kind="student"
        round={round}
        roundService={service}
        topicService={createTopicService()}
        onChanged={() => {}}
      />,
    );
    expect(screen.getByRole('status')).toHaveTextContent(
      'Đang tải danh sách sinh viên...',
    );
    expect(screen.queryByText(/phù hợp/)).not.toBeInTheDocument();

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Không tải được danh sách sinh viên');
    expect(alert).toHaveTextContent('Mất kết nối.');
    expect(screen.queryByText(/phù hợp/)).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Thử lại' }));
    expect(await screen.findByRole('table')).toBeInTheDocument();
    expect(list).toHaveBeenCalledTimes(2);
  });
});

describe('RoundParticipantsTab - lọc sẵn từ cảnh báo (QA-03)', () => {
  const renderStudents = async (loc: string | null) => {
    const service = createRoundService();
    const round = (await service.list()).find((r) => r.id === 'r-vb1-hk1')!;
    const [first, second] = round.studentIds;
    const topicService = createTopicService();
    topicService.list = vi.fn().mockResolvedValue({
      items: [
        {
          id: 't1',
          code: 'DT-001',
          status: 'Đã đăng ký',
          group: [{ id: first }],
          reservations: [{ studentId: second, status: 'Pending' }],
        },
      ],
      loads: {},
    });
    const onClearLoc = vi.fn();
    render(
      <RoundParticipantsTab
        kind="student"
        round={round}
        roundService={service}
        topicService={topicService}
        onChanged={vi.fn()}
        loc={loc}
        onClearLoc={onClearLoc}
      />,
    );
    await screen.findByRole('table');
    return { total: round.studentIds.length, onClearLoc };
  };
  // Trừ dòng tiêu đề.
  const rows = () => screen.getAllByRole('row').length - 1;

  it('loc=giu-cho chỉ còn sinh viên có lời mời đang chờ và gỡ lọc được', async () => {
    const { onClearLoc } = await renderStudents('giu-cho');
    expect(rows()).toBe(1);
    expect(
      screen.getByText('Đang lọc: Giữ chỗ chưa xác nhận'),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Bỏ lọc' }));
    expect(onClearLoc).toHaveBeenCalled();
  });

  it('loc=chua-co-de-tai bỏ sinh viên đang giữ đề tài', async () => {
    const { total } = await renderStudents('chua-co-de-tai');
    expect(rows()).toBe(total - 1);
  });

  it('không báo đang lọc khi tải đề tài lỗi', async () => {
    const service = createRoundService();
    const round = (await service.list()).find((r) => r.id === 'r-vb1-hk1')!;
    const topicService = createTopicService();
    topicService.list = vi.fn().mockRejectedValue(new Error('Mất kết nối.'));
    render(
      <RoundParticipantsTab
        kind="student"
        round={round}
        roundService={service}
        topicService={topicService}
        onChanged={vi.fn()}
        loc="giu-cho"
      />,
    );
    await screen.findByRole('button', { name: 'Tải lại đề tài' });
    await screen.findByRole('table');
    expect(screen.queryByText(/Đang lọc/)).not.toBeInTheDocument();
  });

  it('giá trị loc lạ thì không lọc', async () => {
    const { total } = await renderStudents('bay-ba');
    expect(rows()).toBe(total);
    expect(screen.queryByText(/Đang lọc/)).not.toBeInTheDocument();
  });
});
