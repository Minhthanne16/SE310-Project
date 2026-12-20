import React from 'react';
import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { currentUrl, resetNavigation } from '@/test/navigationMock';
import { RoundNotFoundError } from '@/features/rounds/services/roundService';
import { createRoundService } from '@/features/rounds/services/roundDemoService';
import type { RoundMemberService } from '@/features/rounds/services/roundMemberService';
import type { ReservationService } from '@/features/topics/components/ReservationInvites';
import type { StudentTopicService } from '@/features/topics/services/topicApiService';
import type { MyRegistration } from '@/types/topic';
import { StudentRoundPage } from './StudentRoundPage';

vi.mock('next/navigation', async () => {
  const mod = await import('@/test/navigationMock');
  return mod.navigationModule;
});

// Hai trang con có bài kiểm tra riêng; ở đây chỉ kiểm tra cách trang đợt truyền props.
vi.mock('@/features/topics/components/StudentTopicsPage', () => ({
  StudentTopicsPage: (props: {
    round?: { id: string };
    embedded?: boolean;
    reloadKey?: number;
    onPropose?: () => void;
  }) => (
    <div data-testid="topics-page">
      {`topics ${props.round?.id} embedded=${String(props.embedded)} reload=${props.reloadKey}`}
      {props.onPropose && (
        <button type="button" onClick={props.onPropose}>
          Gửi đề xuất
        </button>
      )}
    </div>
  ),
}));
vi.mock('@/features/topics/components/StudentProposalsPage', () => ({
  StudentProposalsPage: (props: {
    openCreate?: boolean;
    showInvites?: boolean;
    groupHasTopic?: boolean;
    onCreateOpened?: () => void;
  }) => (
    <div data-testid="proposals-page">
      {`proposals open=${String(props.openCreate)} invites=${String(props.showInvites)} hasTopic=${String(props.groupHasTopic)}`}
      <button type="button" onClick={props.onCreateOpened}>
        đã mở
      </button>
    </div>
  ),
}));

beforeEach(() => resetNavigation('/sv/dot/r-vb1-hk1'));
afterEach(cleanup);

const registration = (over: Partial<MyRegistration> = {}): MyRegistration =>
  ({
    registrationOpen: false,
    group: null,
    topic: null,
    canCancel: false,
    history: [],
    ...over,
  }) as unknown as MyRegistration;

const topicService = (reg: MyRegistration): StudentTopicService =>
  ({
    myRegistration: vi.fn().mockResolvedValue(reg),
  }) as unknown as StudentTopicService;

const reservations = (): ReservationService => ({
  listMine: vi.fn().mockResolvedValue([]),
  confirm: vi.fn(),
  decline: vi.fn(),
});

const memberService = (): RoundMemberService => ({
  list: vi.fn().mockResolvedValue({
    lecturers: [
      {
        id: 'gv1',
        code: 'GV0001',
        name: 'Trần Thị Bình',
        department: 'KTPM',
        academicTitle: '',
        isSupervisor: true,
        isReviewer: false,
        isCommittee: false,
      },
    ],
    students: [],
  }),
});

const renderPage = async (
  reg: MyRegistration = registration(),
  options: { missing?: boolean } = {},
) => {
  const source = createRoundService({ today: '2026-10-26' });
  const roundService = options.missing
    ? Object.assign(createRoundService({ today: '2026-10-26' }), {
        get: vi.fn().mockRejectedValue(new RoundNotFoundError()),
      })
    : source;
  render(
    <StudentRoundPage
      roundId="r-vb1-hk1"
      roundService={roundService}
      topicService={topicService(reg)}
      memberService={memberService()}
      reservationService={reservations()}
    />,
  );
};

const tab = (name: string) => screen.getByRole('tab', { name });

it('opens the Topics tab by default while registration is open', async () => {
  await renderPage(registration({ registrationOpen: true }));

  expect(await screen.findByTestId('topics-page')).toHaveTextContent(
    'topics r-vb1-hk1 embedded=true',
  );
  expect(tab('Đề tài')).toHaveAttribute('aria-selected', 'true');
  expect(screen.getAllByRole('tab').map((t) => t.textContent)).toEqual([
    'Tổng quan',
    'Đề tài',
    'Đề xuất của tôi',
    'Thành viên',
  ]);
});

it('opens the Overview when registration is closed, with round notices but no "Tôi đã gửi"', async () => {
  await renderPage(registration({ registrationOpen: false }));

  await waitFor(() =>
    expect(tab('Tổng quan')).toHaveAttribute('aria-selected', 'true'),
  );
  expect(
    await screen.findByRole('heading', { name: 'Thông báo của đợt' }),
  ).toBeInTheDocument();
  expect(
    screen.getByRole('button', { name: 'Từ giáo vụ' }),
  ).toBeInTheDocument();
  expect(
    screen.queryByRole('button', { name: 'Tôi đã gửi' }),
  ).not.toBeInTheDocument();
});

it('shows the members tab from ?tab=thanh-vien', async () => {
  resetNavigation('/sv/dot/r-vb1-hk1?tab=thanh-vien');
  await renderPage();

  expect(await screen.findByText('Trần Thị Bình')).toBeInTheDocument();
  expect(tab('Thành viên')).toHaveAttribute('aria-selected', 'true');
});

// Nhóm đã ghi danh đề tài thì máy chủ từ chối đề xuất mới: không mời gửi đề xuất nữa.
it('hides "Gửi đề xuất" and locks proposals once the group has a usable topic', async () => {
  await renderPage(
    registration({
      registrationOpen: true,
      topic: {
        id: 't1',
        code: 'DT-001',
        title: 'Hệ thống gợi ý',
        status: 'Đã đăng ký',
      } as MyRegistration['topic'],
    }),
  );
  await screen.findByTestId('topics-page');
  expect(
    screen.queryByRole('button', { name: 'Gửi đề xuất' }),
  ).not.toBeInTheDocument();

  fireEvent.click(tab('Đề xuất của tôi'));
  expect(await screen.findByTestId('proposals-page')).toHaveTextContent(
    'hasTopic=true',
  );
});

it('shows the topic strip only for a usable topic, not for a waiting proposal', async () => {
  await renderPage(
    registration({
      topic: {
        id: 't1',
        code: 'DT-001',
        title: 'Hệ thống gợi ý',
        status: 'Đang thực hiện',
      } as MyRegistration['topic'],
    }),
  );
  const note = await screen.findByRole('note');
  expect(note).toHaveTextContent('Đề tài của nhóm: DT-001 · Hệ thống gợi ý');
  expect(
    screen.getByRole('link', { name: 'Mở không gian đề tài' }),
  ).toHaveAttribute('href', '/de-tai/t1');
  cleanup();

  await renderPage(
    registration({
      topic: {
        id: 't2',
        code: 'DX-001',
        title: 'Đề xuất chờ',
        status: 'Chờ GV duyệt',
      } as MyRegistration['topic'],
    }),
  );
  await screen.findByRole('heading', { level: 1 });
  await waitFor(() =>
    expect(tab('Tổng quan')).toHaveAttribute('aria-selected', 'true'),
  );
  expect(screen.queryByRole('note')).not.toBeInTheDocument();
});

it('always writes ?tab= when a tab is chosen and supports arrow keys', async () => {
  await renderPage();
  await screen.findByRole('heading', { level: 1 });
  await waitFor(() =>
    expect(tab('Tổng quan')).toHaveAttribute('aria-selected', 'true'),
  );

  fireEvent.click(tab('Tổng quan'));
  expect(currentUrl()).toBe('/sv/dot/r-vb1-hk1?tab=tong-quan');
  fireEvent.keyDown(tab('Tổng quan'), { key: 'ArrowRight' });
  expect(currentUrl()).toBe('/sv/dot/r-vb1-hk1?tab=de-tai');
  fireEvent.keyDown(tab('Đề tài'), { key: 'End' });
  expect(currentUrl()).toBe('/sv/dot/r-vb1-hk1?tab=thanh-vien');
  fireEvent.keyDown(tab('Thành viên'), { key: 'Home' });
  expect(currentUrl()).toBe('/sv/dot/r-vb1-hk1?tab=tong-quan');
});

it('sends "Gửi đề xuất" to the proposals tab, opens the dialog once and clears the flag', async () => {
  resetNavigation('/sv/dot/r-vb1-hk1?tab=de-tai');
  await renderPage(registration({ registrationOpen: true }));

  fireEvent.click(await screen.findByRole('button', { name: 'Gửi đề xuất' }));
  expect(currentUrl()).toBe('/sv/dot/r-vb1-hk1?tab=de-xuat&moi=1');
  expect(await screen.findByTestId('proposals-page')).toHaveTextContent(
    'open=true invites=false',
  );

  fireEvent.click(screen.getByRole('button', { name: 'đã mở' }));
  expect(currentUrl()).toBe('/sv/dot/r-vb1-hk1?tab=de-xuat');
});

it('says the round was not found and links back to the landing page', async () => {
  await renderPage(registration(), { missing: true });

  expect(
    await screen.findByRole('heading', { name: 'Không tìm thấy đợt' }),
  ).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /Về trang chủ/ })).toHaveAttribute(
    'href',
    '/',
  );
});
