import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import toast from 'react-hot-toast';
import { createRoundService } from '@/features/rounds/services/roundDemoService';
import { createTopicService } from '@/features/topics/services/topicDemoService';
import { seedTopics } from '@/features/topics/services/topicSeed';
import { resetNavigation } from '@/test/navigationMock';
import type { Round } from '@/types/round';
import type { Topic } from '@/types/topic';
import { LecturerSubmissionsBlock } from './LecturerSubmissionsBlock';
import { RoundConfigTab } from './RoundConfigTab';
import { RoundParticipantsTab } from './RoundParticipantsTab';

vi.mock('next/navigation', async () => {
  const mod = await import('@/test/navigationMock');
  return mod.navigationModule;
});
vi.mock('react-hot-toast', () => ({
  default: { success: vi.fn(), error: vi.fn() },
}));

beforeEach(() => {
  vi.clearAllMocks();
  resetNavigation('/giao-vu/dot/x');
});
afterEach(cleanup);

const topic = (
  n: number,
  supervisor: string,
  over: Partial<Topic> = {},
): Topic => ({
  ...seedTopics()[0],
  id: `t${n}`,
  code: `DT-${n}`,
  supervisor: { id: supervisor, code: supervisor, name: supervisor },
  source: 'GV công bố',
  status: 'Chưa đăng ký',
  group: [],
  createdAt: '2026-09-10T18:00:00Z',
  ...over,
});

const member = (id: string) => ({
  id,
  code: id,
  name: id,
  representative: true,
  className: 'L',
});

// CB101 vượt tối đa, CB102 dưới tối thiểu, CB103 không hướng dẫn.
const setup = async () => {
  const roundService = createRoundService({ today: '2026-08-10' });
  const base = await roundService.get('r-vb1-hk1');
  const [s1, s2, s3] = base.studentIds;
  const round: Round = {
    ...base,
    lecturerLoadMin: 1,
    lecturerLoadMax: 1,
    topicsPublishedAt: null,
    milestones: base.milestones.map((m) =>
      m.key === 'topicSubmission'
        ? { ...m, startDate: '2026-08-01', endDate: '2026-08-14' }
        : m,
    ),
    lecturerRoles: base.lecturerIds.map((userId) => ({
      userId,
      code: userId,
      name: userId,
      email: '',
      unit: '',
      isSupervisor: userId !== 'CB103',
      isReviewer: true,
      isCommittee: false,
    })),
  };
  const topics = [
    topic(1, 'CB101', { status: 'Đã đăng ký', group: [member(s1)] }),
    topic(2, 'CB101'),
    topic(3, 'CB101', {
      source: 'SV đề xuất',
      status: 'Bị từ chối',
      group: [member(s2)],
    }),
    topic(4, 'CB102', {
      source: 'SV đề xuất',
      status: 'Chờ GV duyệt',
      group: [member(s3)],
    }),
  ];
  const topicService = createTopicService({ roundService });
  vi.spyOn(topicService, 'list').mockResolvedValue({
    round: {
      roundId: round.id,
      roundName: round.name,
      roundStatus: round.status,
    },
    items: topics,
    roundTotal: topics.length,
    loads: {},
  });
  return { roundService, topicService, round, topics, ids: [s1, s2, s3] };
};

const rowWith = (text: string | RegExp) =>
  screen.getByText(text).closest('tr')!;

it('shows accepted topics against the load range with its flags', async () => {
  const { roundService, topicService, round } = await setup();
  render(
    <RoundParticipantsTab
      kind="lecturer"
      round={round}
      roundService={roundService}
      topicService={topicService}
      onChanged={() => {}}
    />,
  );
  await screen.findByText('2 / 1–1');
  expect(
    screen.getByRole('columnheader', { name: 'Đề tài nhận / mức' }),
  ).toBeInTheDocument();
  expect(screen.getByText('2 / 1–1').closest('td')).toHaveTextContent(
    'Vượt tối đa',
  );
  // Đề xuất đang chờ duyệt chưa tính là đề tài đã nhận.
  expect(screen.getByText('0 / 1–1').closest('td')).toHaveTextContent(
    'Chưa gửi đề tài',
  );
});

it('shows student topic columns and sends the reminder once', async () => {
  const { roundService, topicService, round, ids } = await setup();
  const remind = vi.spyOn(roundService, 'remindUnassignedStudents');
  render(
    <RoundParticipantsTab
      kind="student"
      round={round}
      roundService={roundService}
      topicService={topicService}
      onChanged={() => {}}
    />,
  );
  await screen.findByText('DT-1 · 1 người');
  expect(screen.getByText('DT-4 · đề xuất')).toBeInTheDocument();
  expect(rowWith(ids[1])).toHaveTextContent('Đề xuất bị từ chối');
  expect(rowWith(ids[1])).toHaveTextContent('Chưa có đề tài');

  const button = screen.getByRole('button', {
    name: 'Nhắc sinh viên chưa có đề tài',
  });
  fireEvent.click(button);
  await waitFor(() => expect(button).toBeDisabled());
  expect(remind).toHaveBeenCalledWith(round.id);
  expect(toast.success).toHaveBeenCalledWith(
    expect.stringMatching(/^Đã gửi nhắc cho \d+ sinh viên chưa có đề tài\.$/),
  );
});

it('lists lecturer submissions, filters below minimum and reminds only while open', async () => {
  const { roundService, round, topics } = await setup();
  const remind = vi.spyOn(roundService, 'remindLecturersBelowMin');
  const view = render(
    <LecturerSubmissionsBlock
      round={round}
      topics={topics}
      roundService={roundService}
    />,
  );
  // Chỉ GV hướng dẫn; đề xuất của sinh viên không tính là đề tài đã gửi.
  await screen.findByText(
    '1/2 giảng viên đã gửi · 2 đề tài · 1 dưới tối thiểu · 1 vượt tối đa',
  );
  const table = screen.getByRole('table');
  expect(within(table).getAllByRole('row')).toHaveLength(3);
  // 18:00 UTC ngày 10/09 là ngày 11/09 giờ Việt Nam.
  expect(table).toHaveTextContent('11/09/2026');
  fireEvent.click(screen.getByLabelText('Chỉ xem GV dưới tối thiểu (1)'));
  expect(within(table).getAllByRole('row')).toHaveLength(2);
  expect(table).toHaveTextContent('Thiếu 1');

  fireEvent.click(screen.getByRole('button', { name: 'Nhắc 1 GV dưới mức' }));
  await waitFor(() => expect(remind).toHaveBeenCalledWith(round.id));

  view.rerender(
    <LecturerSubmissionsBlock
      round={{ ...round, topicsPublishedAt: '2026-08-09T00:00:00Z' }}
      topics={topics}
      roundService={roundService}
    />,
  );
  expect(
    screen.queryByRole('button', { name: /GV dưới mức/ }),
  ).not.toBeInTheDocument();
});

it('saves the reminder of each milestone and the group size default', async () => {
  const roundService = createRoundService();
  const round = await roundService.get('r-vb2-hk2-nhap');
  const update = vi.spyOn(roundService, 'update');
  const updateMilestones = vi.spyOn(roundService, 'updateMilestones');
  render(
    <RoundConfigTab
      round={round}
      roundService={roundService}
      onSaved={() => {}}
    />,
  );

  fireEvent.click(
    screen.getByRole('button', { name: 'Chỉnh sửa thông tin đợt' }),
  );
  fireEvent.click(
    screen.getByLabelText(`Lưu làm mặc định cho chương trình ${round.program}`),
  );
  fireEvent.click(screen.getByRole('button', { name: 'Lưu thông tin đợt' }));
  await waitFor(() =>
    expect(update).toHaveBeenCalledWith(
      round.id,
      expect.objectContaining({ saveGroupSizeAsProgramDefault: true }),
    ),
  );

  const select = screen.getByLabelText('Nhắc trước hạn Báo cáo cuối kỳ');
  expect(select).toHaveValue('7');
  const edit = screen.queryByRole('button', {
    name: 'Chỉnh sửa mốc thời gian',
  });
  if (edit) fireEvent.click(edit);
  fireEvent.change(select, { target: { value: '0' } });
  fireEvent.click(screen.getByRole('button', { name: 'Lưu cấu hình mốc' }));
  await waitFor(() => expect(updateMilestones).toHaveBeenCalled());
  expect(
    updateMilestones.mock.calls[0][1].find((m) => m.key === 'final'),
  ).toMatchObject({ remindDaysBefore: 0 });
});

// Cùng bộ lọc với máy chủ (ReminderRules): bỏ đề tài đã hủy và tài khoản vô hiệu hóa.
const disable = async (
  roundService: Awaited<ReturnType<typeof setup>>['roundService'],
  kind: 'lecturer' | 'student',
  isOff: (id: string) => boolean,
) => {
  const list = await roundService.listParticipants(kind);
  vi.spyOn(roundService, 'listParticipants').mockResolvedValue(
    list.map((p) =>
      isOff(p.id) ? { ...p, accountStatus: 'Vô hiệu hóa' as const } : p,
    ),
  );
};

it('leaves cancelled topics and disabled lecturers out of the submission counts', async () => {
  const { roundService, round, topics } = await setup();
  await disable(roundService, 'lecturer', (id) => id === 'CB102');
  render(
    <LecturerSubmissionsBlock
      round={round}
      topics={[...topics, topic(5, 'CB101', { status: 'Đã hủy' })]}
      roundService={roundService}
    />,
  );
  const summary =
    '1/1 giảng viên đã gửi · 2 đề tài · 0 dưới tối thiểu · 1 vượt tối đa';
  await screen.findByText(summary);
  const title = 'Theo giảng viên · số đề tài đã gửi';
  expect(screen.getByRole('heading', { name: title })).toBeInTheDocument();
  expect(
    screen.getByRole('button', { name: title }),
  ).toHaveAccessibleDescription(summary);
  expect(
    screen.queryByRole('button', { name: /GV dưới mức/ }),
  ).not.toBeInTheDocument();
});

it('does not count cancelled topics as accepted by the lecturer', async () => {
  const { roundService, topicService, round, topics } = await setup();
  vi.mocked(topicService.list).mockResolvedValue({
    round: {
      roundId: round.id,
      roundName: round.name,
      roundStatus: round.status,
    },
    items: [...topics, topic(5, 'CB101', { status: 'Đã hủy' })],
    roundTotal: topics.length + 1,
    loads: {},
  });
  render(
    <RoundParticipantsTab
      kind="lecturer"
      round={round}
      roundService={roundService}
      topicService={topicService}
      onChanged={() => {}}
    />,
  );
  await screen.findByText('2 / 1–1');
});

it('has nobody to remind when every student without a topic is disabled', async () => {
  const { roundService, topicService, round, ids } = await setup();
  // ids[0] và ids[2] đang giữ đề tài.
  await disable(
    roundService,
    'student',
    (id) => id !== ids[0] && id !== ids[2],
  );
  render(
    <RoundParticipantsTab
      kind="student"
      round={round}
      roundService={roundService}
      topicService={topicService}
      onChanged={() => {}}
    />,
  );
  await screen.findByText('DT-1 · 1 người');
  expect(
    screen.getByRole('button', { name: 'Nhắc sinh viên chưa có đề tài' }),
  ).toBeDisabled();
});
