import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import type { StudentTopicService } from '@/features/topics/services/topicApiService';
import type { Round } from '@/types/round';
import type { MyRegistration, RoundTopicList, TopicDto } from '@/types/topic';
import { StudentTopicsPage } from './StudentTopicsPage';

afterEach(cleanup);

const round = (overrides: Partial<Round> = {}): Round =>
  ({
    id: 'r1',
    name: 'Văn bằng 1 · HK1',
    status: 'Đang diễn ra',
    topicsPublishedAt: '2026-11-11T02:00:00Z',
    ...overrides,
  }) as Round;

const topic = (overrides: Partial<TopicDto> = {}): TopicDto => ({
  id: 't1',
  roundId: 'r1',
  code: 'DT-001',
  title: 'Hệ thống gợi ý khóa học',
  field: 'Trí tuệ nhân tạo',
  description: 'Gợi ý theo lịch sử học tập',
  requirements: null,
  supervisor: { id: 'gv1', code: 'GV0001', name: 'Trần Thị Bình' },
  source: 'GV công bố',
  status: 'Chưa đăng ký',
  createdAt: '2026-11-07T08:00:00Z',
  updatedAt: null,
  canEdit: 'none',
  canDelete: false,
  group: [],
  outlineApprovedAt: null,
  ...overrides,
});

const published: RoundTopicList = {
  round: {
    roundId: 'r1',
    roundName: 'Văn bằng 1 · HK1',
    roundStatus: 'Đang diễn ra',
    topicsPublishedAt: '2026-11-11T02:00:00Z',
    submissionStart: '2026-11-01',
    submissionEnd: '2026-11-10',
    registrationEnd: '2026-11-20',
    canSubmit: false,
    submitBlockedReason: null,
  },
  items: [
    topic(),
    topic({
      id: 't2',
      code: 'DT-002',
      title: 'Phân tích log',
      field: 'Khoa học dữ liệu',
      status: 'Đã đăng ký',
    }),
  ],
  loads: [],
};

const noGroup: MyRegistration = {
  round: published.round,
  registrationOpen: true,
  group: null,
  topic: null,
  canCancel: false,
  history: [],
};

const fakeService = (
  overrides: Partial<StudentTopicService> = {},
): StudentTopicService => ({
  listRounds: vi.fn().mockResolvedValue([round()]),
  listPublished: vi.fn().mockResolvedValue(published),
  get: vi.fn(),
  myRegistration: vi.fn().mockResolvedValue(noGroup),
  register: vi.fn(),
  cancel: vi.fn(),
  ...overrides,
});

it('shows the published topics with registration deadline, search and details', async () => {
  render(<StudentTopicsPage service={fakeService()} />);

  expect(
    await screen.findByText('Hệ thống gợi ý khóa học'),
  ).toBeInTheDocument();
  expect(
    screen.getByText(/đăng ký đến 23:59 ngày 20\/11\/2026/),
  ).toBeInTheDocument();
  expect(screen.getByText('Đã đăng ký')).toBeInTheDocument();
  expect(screen.getAllByText('Không có yêu cầu riêng.')).toHaveLength(2);

  fireEvent.change(screen.getByLabelText('Tìm đề tài'), {
    target: { value: 'khoa học' },
  });
  expect(screen.queryByText('Hệ thống gợi ý khóa học')).not.toBeInTheDocument();
  expect(screen.getByText('Phân tích log')).toBeInTheDocument();

  fireEvent.change(screen.getByLabelText('Tìm đề tài'), {
    target: { value: 'không có' },
  });
  expect(
    screen.getByRole('heading', { name: 'Không có đề tài phù hợp' }),
  ).toBeInTheDocument();
});

it('does not ask for the list before staff publishes it', async () => {
  const service = fakeService({
    listRounds: vi.fn().mockResolvedValue([round({ topicsPublishedAt: null })]),
  });
  render(<StudentTopicsPage service={service} />);

  expect(
    await screen.findByRole('heading', { name: 'Chưa có danh sách đề tài' }),
  ).toBeInTheDocument();
  expect(service.listPublished).not.toHaveBeenCalled();
});

it('explains when the student has no running round', async () => {
  render(
    <StudentTopicsPage
      service={fakeService({
        listRounds: vi
          .fn()
          .mockResolvedValue([round({ status: 'Đã kết thúc' })]),
      })}
    />,
  );
  expect(
    await screen.findByRole('heading', { name: 'Chưa có đợt đăng ký' }),
  ).toBeInTheDocument();
});

it('shows a load error', async () => {
  render(
    <StudentTopicsPage
      service={fakeService({
        listPublished: vi.fn().mockRejectedValue(new Error('Máy chủ bận.')),
      })}
    />,
  );
  expect(await screen.findByRole('alert')).toHaveTextContent('Máy chủ bận.');
});

it('links every topic to its detail page and tells a student without a group how to register', async () => {
  render(<StudentTopicsPage service={fakeService()} />);

  expect(
    await screen.findByRole('link', { name: 'Xem chi tiết DT-001' }),
  ).toHaveAttribute('href', '/sv/dang-ky/t1');
  expect(screen.getByLabelText('Nhóm của bạn')).toHaveTextContent(
    /Bạn chưa có nhóm. Mở một đề tài còn trống để ghi danh/,
  );
});

it("shows the student's group, its topic and marks that row", async () => {
  const member = (id: string, code: string, name: string, rep: boolean) => ({
    id,
    code,
    name,
    className: 'KTPM2022',
    representative: rep,
  });
  const service = fakeService({
    myRegistration: vi.fn().mockResolvedValue({
      ...noGroup,
      group: {
        id: 'g1',
        representativeId: 'sv1',
        members: [
          member('sv1', '22520001', 'Nguyễn Văn An', true),
          member('sv2', '22520002', 'Lê Thị Bích', false),
        ],
      },
      topic: published.items[1],
      canCancel: true,
    }),
  });
  render(<StudentTopicsPage service={service} />);

  const line = await screen.findByLabelText('Nhóm của bạn');
  expect(line).toHaveTextContent(
    'Nhóm của bạn (Nguyễn Văn An (đại diện), Lê Thị Bích) đang ghi danh DT-002 · Phân tích log.',
  );
  expect(
    screen.getByRole('link', { name: 'Xem đề tài của nhóm' }),
  ).toHaveAttribute('href', '/sv/dang-ky/t2');
  expect(screen.getByText('Nhóm bạn')).toBeInTheDocument();
});

it('still lists topics when the group status cannot be read', async () => {
  render(
    <StudentTopicsPage
      service={fakeService({
        myRegistration: vi.fn().mockRejectedValue(new Error('lỗi')),
      })}
    />,
  );
  expect(
    await screen.findByText('Hệ thống gợi ý khóa học'),
  ).toBeInTheDocument();
  expect(
    screen.getByText(/Không đọc được tình trạng nhóm của bạn/),
  ).toBeInTheDocument();
});

it('embeds in the round page with the given round, no heading and a propose button', async () => {
  const service = fakeService();
  const onPropose = vi.fn();
  render(
    <StudentTopicsPage
      service={service}
      round={round()}
      embedded
      onPropose={onPropose}
    />,
  );

  expect(
    await screen.findByText('Hệ thống gợi ý khóa học'),
  ).toBeInTheDocument();
  expect(service.listRounds).not.toHaveBeenCalled();
  expect(screen.queryByRole('heading', { level: 1 })).not.toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Gửi đề xuất' }));
  expect(onPropose).toHaveBeenCalledTimes(1);
});

it('has no propose button when the page is not given a handler', async () => {
  render(<StudentTopicsPage service={fakeService()} />);
  await screen.findByText('Hệ thống gợi ý khóa học');
  expect(
    screen.queryByRole('button', { name: 'Gửi đề xuất' }),
  ).not.toBeInTheDocument();
});

it('reloads the list when the reload key changes', async () => {
  const service = fakeService();
  const { rerender } = render(
    <StudentTopicsPage service={service} round={round()} reloadKey={0} />,
  );
  await screen.findByText('Hệ thống gợi ý khóa học');
  rerender(
    <StudentTopicsPage service={service} round={round()} reloadKey={1} />,
  );
  await vi.waitFor(() =>
    expect(service.listPublished).toHaveBeenCalledTimes(2),
  );
});
