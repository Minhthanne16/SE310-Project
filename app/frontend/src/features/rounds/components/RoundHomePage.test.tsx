import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { act } from 'react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { currentUrl, resetNavigation, setUrl } from '@/test/navigationMock';
import { SessionProvider } from '@/features/auth/session/SessionProvider';
import type { AuthService } from '@/features/auth/services/authService';
import { createRoundService } from '@/features/rounds/services/roundDemoService';
import { type RoundService } from '@/features/rounds/services/roundService';
import type { CurrentUser, UserRole } from '@/types/auth';
import { RoundHomePage } from './RoundHomePage';

vi.mock('next/navigation', async () => {
  const mod = await import('@/test/navigationMock');
  return mod.navigationModule;
});

beforeEach(() => resetNavigation('/giao-vu'));
afterEach(cleanup);

const me: CurrentUser = {
  id: 'real-guid',
  userCode: 'GV001',
  fullName: 'Phạm Minh Châu',
  email: 'chau.pm@truong.edu.vn',
  role: 'AcademicAffairs',
  mustChangePassword: false,
};

const fakeAuth = (): AuthService => ({
  login: vi.fn(),
  getCurrentUser: vi.fn().mockResolvedValue(me),
  sendActivationCode: vi.fn(),
  changeInitialPassword: vi.fn(),
  changePassword: vi.fn(),
  logout: vi.fn(),
});

const renderPage = async (
  service: RoundService = createRoundService({ today: '2026-10-26' }),
) => {
  render(
    <SessionProvider authService={fakeAuth()}>
      <RoundHomePage roundService={service} />
    </SessionProvider>,
  );
  await screen.findByRole('link', {
    name: 'Mở đợt Văn bằng 1 HK1 2026–2027',
  });
  return service;
};

// Chi tiết đợt ngay tại Trang chủ (?dot=) chỉ còn cho Sinh viên; thẻ của Giáo vụ
// và Giảng viên đi thẳng trang đợt (PDR-079). /gv?dot= được trang /gv chuyển hướng
// ở máy chủ nên ở đây chỉ đặt URL để kiểm phần hiển thị dùng chung.
const openFirstRound = async () => {
  await renderParticipantHome('Lecturer');
  act(() => setUrl('/gv?dot=r-vb1-hk1'));
  await screen.findByRole('region', { name: 'Việc sắp đến hạn' });
};

it('lists every round as a card, including drafts, with week and milestone', async () => {
  await renderPage();
  expect(screen.getByText('Chào Phạm Minh Châu')).toBeInTheDocument();
  expect(
    screen.getByText(
      /Bạn quản lý 5 đợt khóa luận \(3 đang diễn ra, 1 nháp, 1 đã kết thúc\)/,
    ),
  ).toBeInTheDocument();
  expect(
    screen.getByRole('link', { name: 'Mở đợt Văn bằng 2 HK2 2026–2027' }),
  ).toBeInTheDocument();
  expect(screen.getByText('Chưa mở đợt')).toBeInTheDocument();
  expect(
    screen.getByRole('link', { name: 'Mở đợt Văn bằng 1 HK2 2025–2026' }),
  ).toBeInTheDocument();
  expect(screen.getByText(/^Tuần 8\/\d+ của đợt · /)).toBeInTheDocument();
  expect(screen.getByText('Báo cáo giữa kỳ · hạn 30/10')).toBeInTheDocument();
  expect(
    screen
      .getByRole('link', { name: 'Mở đợt Văn bằng 1 HK1 2026–2027' })
      .querySelector('.progress-bar span'),
  ).toHaveStyle({ width: '67%' });
});

it('links each card of AcademicAffairs straight to the round page', async () => {
  await renderPage();
  expect(
    screen.getByRole('link', { name: 'Mở đợt Văn bằng 1 HK1 2026–2027' }),
  ).toHaveAttribute('href', '/giao-vu/dot/r-vb1-hk1');
  expect(
    screen.getByRole('link', { name: 'Mở đợt Thạc sĩ Đợt 1/2026' }),
  ).toHaveAttribute('href', '/giao-vu/dot/r-ths-1-2026');
  // Draft cũng mở được trang đợt để cấu hình.
  for (const link of screen.getAllByRole('link', { name: /^Mở đợt/ })) {
    expect(link.getAttribute('href')).toMatch(/^\/giao-vu\/dot\/[^?]+$/);
  }
  expect(
    screen.queryByRole('button', { name: /^Mở đợt/ }),
  ).not.toBeInTheDocument();
  expect(currentUrl()).toBe('/giao-vu');
});

it('does not render the in-page round detail for AcademicAffairs even with ?dot=', async () => {
  setUrl('/giao-vu?dot=r-vb1-hk1');
  render(
    <SessionProvider authService={fakeAuth()}>
      <RoundHomePage roundService={createRoundService()} />
    </SessionProvider>,
  );
  expect(
    await screen.findByRole('link', {
      name: 'Mở đợt Văn bằng 1 HK1 2026–2027',
    }),
  ).toBeInTheDocument();
  expect(
    screen.queryByRole('region', { name: 'Việc sắp đến hạn' }),
  ).not.toBeInTheDocument();
  expect(
    screen.queryByRole('button', { name: 'Tất cả đợt' }),
  ).not.toBeInTheDocument();
});

it('links each card of Lecturer to the lecturer round page (PDR-079, P7)', async () => {
  await renderParticipantHome('Lecturer');
  expect(
    screen.getByRole('link', { name: 'Mở đợt Văn bằng 1 HK1 2026–2027' }),
  ).toHaveAttribute('href', '/gv/dot/r-vb1-hk1');
});

it('shows the in-page round detail from ?dot= and goes back to all rounds', async () => {
  await openFirstRound();
  expect(currentUrl()).toBe('/gv?dot=r-vb1-hk1');
  expect(screen.getByText('Đợt')).toBeInTheDocument();
  expect(
    screen.queryByRole('link', { name: /Quản lý đợt/ }),
  ).not.toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Tất cả đợt' }));
  expect(
    await screen.findByRole('link', { name: /^Mở đợt/ }),
  ).toBeInTheDocument();
  expect(currentUrl()).toBe('/gv');
});

it('shows a not-found state for an unknown ?dot=', async () => {
  await renderParticipantHome('Lecturer');
  act(() => setUrl('/gv?dot=khong-co'));
  expect(await screen.findByText('Không tìm thấy đợt')).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Tất cả đợt' }));
  expect(
    await screen.findByRole('link', {
      name: 'Mở đợt Văn bằng 1 HK1 2026–2027',
    }),
  ).toBeInTheDocument();
});

it('filters the notice board by source and by title or sender, and opens an item', async () => {
  await openFirstRound();
  const board = screen.getByRole('region', { name: 'Bảng thông báo' });
  await within(board).findByText('Nhắc hạn nộp báo cáo giữa kỳ');
  // Mới hiện 5 thông báo; "Xem thêm N thông báo cũ hơn" lấy nốt.
  expect(
    within(board).queryByText('Bắt đầu đợt khóa luận HK1 2026–2027'),
  ).not.toBeInTheDocument();
  fireEvent.click(
    within(board).getByRole('button', {
      name: /^Xem thêm \d+ thông báo cũ hơn$/,
    }),
  );
  expect(
    await within(board).findByText('Bắt đầu đợt khóa luận HK1 2026–2027'),
  ).toBeInTheDocument();
  expect(
    within(board).queryByRole('button', { name: /^Xem thêm/ }),
  ).not.toBeInTheDocument();

  fireEvent.click(within(board).getByRole('button', { name: 'Từ giáo vụ' }));
  await waitFor(() =>
    expect(
      within(board).queryByText('Lịch họp nhóm hướng dẫn tuần 8'),
    ).not.toBeInTheDocument(),
  );
  expect(
    within(board).getByText('Cập nhật mẫu báo cáo giữa kỳ'),
  ).toBeInTheDocument();

  fireEvent.click(within(board).getByRole('button', { name: 'Tôi đã gửi' }));
  await waitFor(() =>
    expect(
      within(board).queryByText('Cập nhật mẫu báo cáo giữa kỳ'),
    ).not.toBeInTheDocument(),
  );
  expect(
    within(board).getByText('Nhắc hạn nộp báo cáo giữa kỳ'),
  ).toBeInTheDocument();

  fireEvent.click(within(board).getByRole('button', { name: 'Tất cả' }));
  fireEvent.change(within(board).getByLabelText('Tìm thông báo'), {
    target: { value: 'hương' },
  });
  await waitFor(() =>
    expect(
      within(board).queryByText('Nhắc hạn nộp báo cáo giữa kỳ'),
    ).not.toBeInTheDocument(),
  );
  const item = within(board).getByRole('button', {
    name: /Lịch họp nhóm hướng dẫn tuần 8/,
  });
  expect(item).toHaveAttribute('aria-expanded', 'false');
  fireEvent.click(item);
  expect(item).toHaveAttribute('aria-expanded', 'true');
  expect(
    within(board).getByText(/phòng B3\.02/, { selector: '.notice-body' }),
  ).toBeInTheDocument();

  fireEvent.change(within(board).getByLabelText('Tìm thông báo'), {
    target: { value: 'khong-ai-ca' },
  });
  expect(
    await within(board).findByText('Không có thông báo phù hợp.'),
  ).toBeInTheDocument();
});

it('draws the Gantt with a text list per milestone', async () => {
  await openFirstRound();
  const gantt = screen.getByRole('group', {
    name: 'Tiến độ Văn bằng 1 · HK1 2026–2027',
  });
  expect(within(gantt).getByText('T8')).toBeInTheDocument();
  expect(within(gantt).getAllByRole('listitem').length).toBeGreaterThanOrEqual(
    9,
  );
  expect(
    within(gantt).getByText(': 19/10/2026 – 30/10/2026, Đang diễn ra.'),
  ).toBeInTheDocument();
});

it('follows a URL change made by Next navigation without popstate', async () => {
  await openFirstRound();
  // Ví dụ bấm "Trang chủ" trên sidebar: Link của Next đổi URL, không popstate.
  act(() => setUrl('/gv'));
  expect(
    await screen.findByRole('link', { name: /^Mở đợt/ }),
  ).toBeInTheDocument();
  act(() => setUrl('/gv?dot=r-vb1-hk1'));
  expect(
    await screen.findByRole('region', { name: 'Việc sắp đến hạn' }),
  ).toBeInTheDocument();
});

it('moves focus to the heading of the new view', async () => {
  await openFirstRound();
  await waitFor(() =>
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus(),
  );
  fireEvent.click(screen.getByRole('button', { name: 'Tất cả đợt' }));
  await waitFor(() =>
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(
      'Chào Phạm Minh Châu',
    ),
  );
  expect(screen.getByRole('heading', { level: 1 })).toHaveFocus();
});

it('tells apart a running round before its first week and after its last milestone', async () => {
  const base = createRoundService();
  const [vb1] = await base.list({ status: 'Đang diễn ra' });
  const shift = (days: number) => {
    const move = (iso: string) =>
      new Date(Date.parse(`${iso}T00:00:00Z`) + days * 86_400_000)
        .toISOString()
        .slice(0, 10);
    return {
      ...vb1,
      milestones: vb1.milestones.map((m) => ({
        ...m,
        startDate: move(m.startDate),
        endDate: move(m.endDate),
      })),
    };
  };
  const later = {
    ...shift(400),
    id: 'later',
    name: 'Đợt tương lai',
  };
  const earlier = { ...shift(-400), id: 'earlier', name: 'Đợt đã qua mốc' };
  const service = createRoundService({
    today: '2026-10-26',
    rounds: [later, earlier],
  });
  render(
    <SessionProvider authService={fakeAuth()}>
      <RoundHomePage roundService={service} />
    </SessionProvider>,
  );
  await screen.findByRole('link', {
    name: 'Mở đợt Văn bằng 1 Đợt tương lai',
  });
  expect(screen.getByText('Chưa bắt đầu')).toBeInTheDocument();
  expect(screen.getByText('Đã qua mốc cuối')).toBeInTheDocument();
});

const renderParticipantHome = async (role: UserRole, assigned = true) => {
  const id = role === 'Student' ? 'student-guid' : 'lecturer-guid';
  const source = createRoundService();
  const all = await source.list();
  const running = all.find((r) => r.status === 'Đang diễn ra')!;
  const draft = all.find((r) => r.status === 'Nháp')!;
  const outsider = all.find((r) => r.status === 'Đã kết thúc')!;
  const withParticipants = {
    ...running,
    studentIds: assigned ? ['student-guid'] : [],
    lecturerIds: assigned ? ['lecturer-guid'] : [],
  };
  const service = createRoundService({
    today: '2026-10-26',
    rounds: [
      withParticipants,
      { ...draft, studentIds: [id], lecturerIds: [id] },
      outsider,
    ],
  });
  resetNavigation(role === 'Student' ? '/sv' : '/gv');
  render(
    <SessionProvider
      authService={{
        ...fakeAuth(),
        getCurrentUser: vi.fn().mockResolvedValue({ ...me, id, role }),
      }}
    >
      <RoundHomePage roundService={service} />
    </SessionProvider>,
  );
  await screen.findByRole('heading', { name: 'Chào Phạm Minh Châu' });
  return withParticipants;
};

it.each([
  ['Student', '/sv/de-tai'],
  ['Lecturer', '/gv/dang-huong-dan'],
] as const)(
  'shows only assigned opened rounds and safe actions for %s',
  async (role, actionHref) => {
    const round = await renderParticipantHome(role);
    expect(
      screen.getByText(/Bạn tham gia 1 đợt khóa luận/),
    ).toBeInTheDocument();
    expect(screen.queryByText('Chưa mở đợt')).not.toBeInTheDocument();
    expect(
      screen.queryByRole('link', { name: 'Đến danh sách đợt' }),
    ).not.toBeInTheDocument();
    const cardName = `Mở đợt ${round.program} ${round.name.slice(round.program.length + 3)}`;
    if (role === 'Lecturer') {
      expect(screen.getByRole('link', { name: cardName })).toHaveAttribute(
        'href',
        `/gv/dot/${round.id}`,
      );
      act(() => setUrl(`/gv?dot=${round.id}`));
    } else fireEvent.click(screen.getByRole('button', { name: cardName }));
    const tasks = await screen.findByRole('region', {
      name: 'Việc sắp đến hạn',
    });
    expect(
      within(tasks).getByRole('link', { name: /Báo cáo giữa kỳ/ }),
    ).toHaveAttribute('href', actionHref);
    expect(
      screen.queryByRole('link', { name: /Quản lý đợt/ }),
    ).not.toBeInTheDocument();
    expect(
      screen.queryByRole('link', { name: /Cấu hình mốc/ }),
    ).not.toBeInTheDocument();
    expect(
      screen.getByRole('link', { name: 'Thao tác mốc Báo cáo giữa kỳ' }),
    ).toHaveAttribute('href', actionHref);
    // Giảng viên soạn thông báo ở tab Thông báo của trang đợt (PDR-079).
    expect(
      screen.queryByRole('link', { name: 'Soạn thông báo' }),
    ).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Tất cả đợt' }));
    expect(
      screen.getAllByRole(role === 'Lecturer' ? 'link' : 'button', {
        name: /^Mở đợt/,
      }),
    ).toHaveLength(1);
  },
);

it('hides drafts and unrelated rounds even if a service returns them for a student', async () => {
  await renderParticipantHome('Student', false);
  expect(screen.getByText('Chưa có đợt nào')).toBeInTheDocument();
  expect(
    screen.getByText('Bạn chưa được phân công vào đợt khóa luận nào đã mở.'),
  ).toBeInTheDocument();
  expect(
    screen.queryByRole('button', { name: /^Mở đợt/ }),
  ).not.toBeInTheDocument();
});

it('shows AttentionList with alerts and action links for AcademicAffairs', async () => {
  const service = createRoundService({ today: '2026-10-26' });
  service.getOverview = vi.fn().mockResolvedValue({
    rounds: [
      {
        roundId: 'r-vb1-hk1',
        name: 'Văn bằng 1 · HK1 2026–2027',
        status: 'Đang diễn ra',
        currentMilestoneKey: 'midterm',
        topicCount: 15,
        studentsWithGroup: 28,
        studentCount: 30,
        topicsWithReviewer: 12,
        topicsScored: null,
        topicsWithDeviation: null,
      },
    ],
    alerts: [
      {
        kind: 'TopicsWithoutReviewer',
        roundId: 'r-vb1-hk1',
        roundName: 'HK1 2026–2027',
        count: 3,
        target: '/giao-vu/dot/r-vb1-hk1?tab=danh-gia&muc=phan-bien',
        message: '3 đề tài chưa có phản biện',
      },
    ],
  });

  await renderPage(service);
  const attention = await screen.findByRole('region', { name: 'Cần xử lý' });
  // Khối vẽ rỗng trước khi overview về; chờ dòng xuất hiện.
  expect(
    await within(attention).findByText('CHƯA CÓ PHẢN BIỆN'),
  ).toBeInTheDocument();
  expect(within(attention).getByText('HK1 2026–2027')).toBeInTheDocument();
  expect(
    within(attention).getByText('3 đề tài chưa có phản biện'),
  ).toBeInTheDocument();
  const link = within(attention).getByRole('link', { name: /Xử lý/ });
  expect(link).toHaveAttribute(
    'href',
    '/giao-vu/dot/r-vb1-hk1?tab=danh-gia&muc=phan-bien',
  );

  // Thẻ đợt hiển thị số liệu nhanh và '—' khi topicsScored null
  expect(screen.getByText('15 đề tài')).toBeInTheDocument();
  expect(screen.getByText('28/30 SV có nhóm')).toBeInTheDocument();
  expect(screen.getByText('12 đã phân công PB')).toBeInTheDocument();
  expect(screen.getAllByText('—').length).toBeGreaterThan(0);
});

// PDR-079 (P3): loại mới, số thật trên thẻ đợt, nút nhắc một chạm (PDR-077).
const p3Overview = {
  rounds: [
    {
      roundId: 'r-vb1-hk1',
      name: 'Văn bằng 1 · HK1 2026–2027',
      status: 'Đang diễn ra',
      currentMilestoneKey: 'final',
      topicCount: 15,
      studentsWithGroup: 28,
      studentCount: 30,
      topicsWithReviewer: 15,
      topicsScored: 9,
      topicsWithDeviation: 2,
    },
  ],
  alerts: [
    {
      kind: 'LateSubmissions',
      roundId: 'r-vb1-hk1',
      roundName: 'HK1 2026–2027',
      count: 4,
      target: '/giao-vu/dot/r-vb1-hk1?tab=de-tai&loc=nop-tre',
      message: '4 đề tài nộp trễ chưa được nhận xét',
      action: null,
    },
    {
      kind: 'ScoreDeviation',
      roundId: 'r-vb1-hk1',
      roundName: 'HK1 2026–2027',
      count: 2,
      target: '/giao-vu/dot/r-vb1-hk1?tab=de-tai&loc=lech-diem',
      message: '2 đề tài có lệch điểm',
      action: null,
    },
    {
      kind: 'StudentsWithoutGroup',
      roundId: 'r-vb1-hk1',
      roundName: 'HK1 2026–2027',
      count: 2,
      target: '/giao-vu/dot/r-vb1-hk1?tab=sinh-vien',
      message: '2 sinh viên chưa có nhóm',
      action: 'RemindStudents',
    },
  ],
};

it('lists late and deviation rows that open the filtered topics tab, with real card numbers', async () => {
  const service = createRoundService({ today: '2026-10-26' });
  service.getOverview = vi.fn().mockResolvedValue(p3Overview);
  await renderPage(service);
  const attention = await screen.findByRole('region', { name: 'Cần xử lý' });
  // Khối vẽ rỗng trước khi overview về; chờ dòng xuất hiện.
  expect(await within(attention).findByText('NỘP TRỄ')).toBeInTheDocument();
  expect(within(attention).getByText('LỆCH ĐIỂM')).toBeInTheDocument();
  expect(
    within(attention).getByRole('link', { name: '2 đề tài có lệch điểm' }),
  ).toHaveAttribute('href', '/giao-vu/dot/r-vb1-hk1?tab=de-tai&loc=lech-diem');
  expect(
    within(attention).getByRole('link', {
      name: '4 đề tài nộp trễ chưa được nhận xét',
    }),
  ).toHaveAttribute('href', '/giao-vu/dot/r-vb1-hk1?tab=de-tai&loc=nop-tre');
  // Chỉ dòng có action mới có nút nhắc.
  expect(within(attention).getAllByRole('button')).toHaveLength(1);
  expect(screen.getByText('9 đã có điểm')).toBeInTheDocument();
  expect(screen.getByText('2 có lệch')).toBeInTheDocument();
});

it('reminds students from the row once and reports the result', async () => {
  const service = createRoundService({ today: '2026-10-26' });
  service.getOverview = vi.fn().mockResolvedValue(p3Overview);
  let resolve: (v: {
    sent: number;
    alreadyRemindedToday: number;
  }) => void = () => {};
  service.remindUnassignedStudents = vi.fn(
    () =>
      new Promise<{ sent: number; alreadyRemindedToday: number }>((r) => {
        resolve = r;
      }),
  );
  await renderPage(service);
  const button = await screen.findByRole('button', {
    name: 'Gửi nhắc SV ở đợt HK1 2026–2027',
  });
  fireEvent.click(button);
  // Đang gửi: khóa nút, bấm lại không gọi thêm.
  expect(button).toBeDisabled();
  fireEvent.click(button);
  expect(service.remindUnassignedStudents).toHaveBeenCalledTimes(1);
  expect(service.remindUnassignedStudents).toHaveBeenCalledWith('r-vb1-hk1');
  resolve({ sent: 2, alreadyRemindedToday: 0 });
  expect(
    await screen.findByText('Đã nhắc 2 sinh viên ở đợt HK1 2026–2027.'),
  ).toBeInTheDocument();
  expect(button).toBeEnabled();
});

it('keeps the row and shows the reason when the reminder is refused', async () => {
  const service = createRoundService({ today: '2026-10-26' });
  service.getOverview = vi.fn().mockResolvedValue(p3Overview);
  service.remindUnassignedStudents = vi
    .fn()
    .mockRejectedValue(new Error('Hôm nay đã nhắc sinh viên của đợt này.'));
  await renderPage(service);
  fireEvent.click(
    await screen.findByRole('button', {
      name: 'Gửi nhắc SV ở đợt HK1 2026–2027',
    }),
  );
  expect(
    await screen.findByText('Hôm nay đã nhắc sinh viên của đợt này.'),
  ).toBeInTheDocument();
  expect(screen.getByText('2 sinh viên chưa có nhóm')).toBeInTheDocument();
});

// PDR-079 (P4): khối "Mới cập nhật", dòng mở đúng chỗ, giờ Việt Nam dd/mm/yyyy HH:mm.
it('lists recent updates with links, Vietnam time and a show-more toggle', async () => {
  const service = createRoundService({ today: '2026-10-26' });
  const feed = Array.from({ length: 7 }, (_, i) => ({
    kind: 'RegistrationCancelled' as const,
    roundId: 'r-vb1-hk1',
    roundName: 'HK1 2026–2027',
    topicId: `t${i}`,
    text: `Nhóm VB1-0${i} hủy ghi danh`,
    at: `2026-11-2${i}T01:00:00Z`,
    target: `/giao-vu/dot/r-vb1-hk1?tab=de-tai&topic=t${i}`,
  }));
  feed.unshift({
    kind: 'ScoresComplete' as never,
    roundId: 'r-vb1-hk1',
    roundName: 'HK1 2026–2027',
    topicId: 't9',
    text: 'VB1-09 đã nhập đủ điểm, sẵn sàng xác nhận',
    at: '2026-11-30T06:00:00Z',
    target: '/giao-vu/dot/r-vb1-hk1?tab=de-tai&topic=t9',
  });
  service.getOverview = vi
    .fn()
    .mockResolvedValue({ rounds: [], alerts: [], feed });
  await renderPage(service);
  const region = await screen.findByRole('region', { name: 'Mới cập nhật' });
  const first = await within(region).findByRole('link', {
    name: /VB1-09 đã nhập đủ điểm, sẵn sàng xác nhận/,
  });
  expect(first).toHaveAttribute(
    'href',
    '/giao-vu/dot/r-vb1-hk1?tab=de-tai&topic=t9',
  );
  expect(first).toHaveTextContent('ĐỦ ĐIỂM');
  expect(first).toHaveTextContent('30/11/2026 13:00');
  expect(within(region).getAllByRole('link')).toHaveLength(5);
  fireEvent.click(
    within(region).getByRole('button', { name: 'Xem thêm 3 cập nhật' }),
  );
  expect(within(region).getAllByRole('link')).toHaveLength(8);
  expect(
    within(region).getByRole('button', { name: 'Thu gọn' }),
  ).toHaveAttribute('aria-expanded', 'true');
});

it('shows one line when there are no recent updates', async () => {
  const service = createRoundService({ today: '2026-10-26' });
  service.getOverview = vi
    .fn()
    .mockResolvedValue({ rounds: [], alerts: [], feed: [] });
  await renderPage(service);
  const region = await screen.findByRole('region', { name: 'Mới cập nhật' });
  expect(region).toHaveTextContent('Không có cập nhật nào trong 7 ngày qua.');
  expect(within(region).queryByRole('link')).toBeNull();
});

it('shows empty message in AttentionList when there are no alerts', async () => {
  const service = createRoundService({ today: '2026-10-26' });
  service.getOverview = vi.fn().mockResolvedValue({
    rounds: [],
    alerts: [],
  });

  await renderPage(service);
  const attention = await screen.findByRole('region', { name: 'Cần xử lý' });
  expect(
    within(attention).getByText('Không có việc cần xử lý.'),
  ).toBeInTheDocument();
});

it('shows the lecturer blocks from /api/lecturer/home and not the staff blocks', async () => {
  const base = createRoundService({ today: '2026-10-26' });
  const getLecturerHome = vi.fn().mockResolvedValue({
    rounds: [],
    tasks: [
      {
        kind: 'OutlinePending',
        roundId: 'r1',
        roundName: 'Đợt K1',
        role: 'HD',
        text: 'Duyệt đề cương DT-001',
        dueDate: '2026-11-02',
        target: '/gv/dang-huong-dan?dot=r1',
      },
    ],
    changes: [],
    councils: [],
  });
  resetNavigation('/gv');
  render(
    <SessionProvider
      authService={{
        ...fakeAuth(),
        getCurrentUser: vi
          .fn()
          .mockResolvedValue({ ...me, id: 'lecturer-guid', role: 'Lecturer' }),
      }}
    >
      <RoundHomePage roundService={{ ...base, getLecturerHome }} />
    </SessionProvider>,
  );

  expect(
    await screen.findByRole('link', { name: 'Duyệt đề cương DT-001' }),
  ).toHaveAttribute('href', '/gv/dang-huong-dan?dot=r1');
  expect(screen.getByText('Hạn 02/11/2026')).toBeInTheDocument();
  expect(getLecturerHome).toHaveBeenCalledTimes(1);
  expect(
    screen.queryByRole('heading', { name: 'Cần xử lý' }),
  ).not.toBeInTheDocument();
});
