import React from 'react';
import {
  cleanup,
  fireEvent,
  render,
  screen,
  within,
} from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { SendNoticePage } from '@/features/notices/components/SendNoticePage';
import { NoticeTab } from '@/features/workspace/components/tabs/NoticeTab';
import type {
  Notice,
  NoticeService,
  SendNoticeInput,
} from '@/features/notices/services/noticeService';
import type { Round } from '@/types/round';
import type { TopicDto } from '@/types/topic';

afterEach(cleanup);

const rounds = [
  { id: 'r-old', name: 'Đợt cũ', status: 'Đã kết thúc' },
  { id: 'r1', name: 'VB1 HK1', status: 'Đang diễn ra' },
] as Round[];

const groups = [
  { id: 't1', code: 'DT-001', group: [{ id: 's1', name: 'Nguyễn An' }] },
  { id: 't2', code: 'DT-002', group: [{ id: 's2', name: 'Trần Bình' }] },
] as unknown as TopicDto[];

const notice = (over: Partial<Notice> = {}): Notice => ({
  id: 'n1',
  roundId: 'r1',
  title: 'Lịch nộp',
  body: 'Nộp trước thứ Sáu.',
  sender: 'TS. A',
  source: 'Từ giảng viên',
  mine: true,
  createdAt: '2026-12-01T03:00:00Z',
  audience: 'Nhóm DT-001',
  recipientCount: 1,
  ...over,
});

const fake = (sent: Notice[] = []) => {
  const store = [...sent];
  const service: NoticeService = {
    list: vi.fn(async ({ limit, offset = 0 }) => ({
      items: store.slice(offset, offset + (limit ?? store.length)),
      total: store.length,
    })),
    send: vi.fn(async (input: SendNoticeInput) => {
      const n = notice({ id: input.id, title: input.title, recipientCount: 2 });
      store.unshift(n);
      return n;
    }),
    hide: vi.fn(async (id: string) => {
      store.splice(
        store.findIndex((n) => n.id === id),
        1,
      );
    }),
    forTopic: vi.fn(async () => []),
  };
  return service;
};

it('lets a lecturer send only to chosen supervised groups with a single send id', async () => {
  const service = fake();
  render(
    <SendNoticePage
      staff={false}
      service={service}
      loadRounds={async () => rounds}
      loadGroups={async () => groups}
    />,
  );
  // Chỉ đợt đang diễn ra.
  expect(
    await screen.findByRole('option', { name: 'VB1 HK1' }),
  ).toBeInTheDocument();
  expect(screen.queryByRole('option', { name: 'Đợt cũ' })).toBeNull();
  fireEvent.click(await screen.findByRole('button', { name: 'Gửi thông báo' }));
  expect(await screen.findByText('Nhập tiêu đề.')).toBeInTheDocument();
  expect(screen.getByText('Chọn ít nhất một nhóm.')).toBeInTheDocument();
  expect(service.send).not.toHaveBeenCalled();

  fireEvent.click(await screen.findByRole('checkbox', { name: /DT-002/ }));
  fireEvent.change(screen.getByLabelText('Tiêu đề'), {
    target: { value: 'Họp nhóm' },
  });
  fireEvent.change(screen.getByLabelText('Nội dung'), {
    target: { value: 'Thứ Hai 8 giờ.' },
  });
  fireEvent.click(screen.getByRole('button', { name: 'Gửi thông báo' }));

  expect(
    await screen.findByText('Đã gửi thông báo tới 2 người.'),
  ).toBeInTheDocument();
  const input = vi.mocked(service.send).mock.calls[0][0];
  expect(input).toMatchObject({
    roundId: 'r1',
    topicIds: ['t2'],
    title: 'Họp nhóm',
    body: 'Thứ Hai 8 giờ.',
  });
  expect(input.id).toMatch(/[0-9a-f-]{36}/);
  expect(input.audience).toBeUndefined();
});

it('lets staff choose the audience of the round', async () => {
  const service = fake();
  render(
    <SendNoticePage staff service={service} loadRounds={async () => rounds} />,
  );
  fireEvent.click(
    await screen.findByRole('button', { name: 'Tất cả giảng viên' }),
  );
  expect(
    screen.getByRole('button', { name: 'Tất cả giảng viên' }),
  ).toHaveAttribute('aria-pressed', 'true');
  fireEvent.change(screen.getByLabelText('Tiêu đề'), {
    target: { value: 'Họp' },
  });
  fireEvent.change(screen.getByLabelText('Nội dung'), {
    target: { value: 'Nội dung' },
  });
  fireEvent.click(screen.getByRole('button', { name: 'Gửi thông báo' }));
  await screen.findByText('Đã gửi thông báo tới 2 người.');
  expect(vi.mocked(service.send).mock.calls[0][0]).toMatchObject({
    audience: 'lecturers',
  });
});

it('hides a sent notice only after confirming it is not a recall', async () => {
  const service = fake([notice()]);
  render(
    <SendNoticePage staff service={service} loadRounds={async () => rounds} />,
  );
  const sent = await screen.findByRole('region', { name: 'Tôi đã gửi' });
  expect(await within(sent).findByText('Lịch nộp')).toBeInTheDocument();
  expect(sent).toHaveTextContent('Nhóm DT-001 · 1 người nhận');

  fireEvent.click(within(sent).getByRole('button', { name: 'Ẩn' }));
  const dialog = screen.getByRole('alertdialog');
  expect(dialog).toHaveTextContent(
    'Người nhận vẫn xem được thông báo; đây không phải thu hồi.',
  );
  fireEvent.click(
    within(dialog).getByRole('button', { name: 'Ẩn khỏi danh sách' }),
  );

  expect(
    await screen.findByText('Đã ẩn khỏi danh sách đã gửi của bạn.'),
  ).toBeInTheDocument();
  expect(service.hide).toHaveBeenCalledWith('n1');
  expect(
    await within(sent).findByText(
      'Chưa có thông báo nào bạn đã gửi trong đợt này.',
    ),
  ).toBeInTheDocument();
});

// Review #56: người gửi duyệt được bài cũ quá trang đầu để ẩn (PDR-038).
it('loads older sent notices page by page so any of them can be hidden', async () => {
  const many = Array.from({ length: 25 }, (_, i) =>
    notice({ id: `n${i + 1}`, title: `Bài ${i + 1}` }),
  );
  const service = fake(many);
  render(
    <SendNoticePage staff service={service} loadRounds={async () => rounds} />,
  );
  const sent = await screen.findByRole('region', { name: 'Tôi đã gửi' });
  expect(await within(sent).findByText('Bài 20')).toBeInTheDocument();
  expect(within(sent).queryByText('Bài 21')).toBeNull();

  fireEvent.click(
    within(sent).getByRole('button', { name: 'Tải thêm (5 bài cũ hơn)' }),
  );

  expect(await within(sent).findByText('Bài 25')).toBeInTheDocument();
  expect(service.list).toHaveBeenLastCalledWith({
    roundId: 'r1',
    source: 'mine',
    limit: 20,
    offset: 20,
  });
  expect(within(sent).queryByRole('button', { name: /Tải thêm/ })).toBeNull();

  const oldest = within(sent).getByText('Bài 25').closest('li')!;
  fireEvent.click(
    within(oldest as HTMLElement).getByRole('button', { name: 'Ẩn' }),
  );
  fireEvent.click(
    within(screen.getByRole('alertdialog')).getByRole('button', {
      name: 'Ẩn khỏi danh sách',
    }),
  );

  expect(service.hide).toHaveBeenCalledWith('n25');
  // Sau khi ẩn vẫn giữ các bài đã tải, chỉ mất bài vừa ẩn.
  expect(await within(sent).findByText('Bài 24')).toBeInTheDocument();
  await screen.findByText('Đã ẩn khỏi danh sách đã gửi của bạn.');
  expect(within(sent).queryByText('Bài 25')).toBeNull();
});

it('shows the notices sent to the topic group in the workspace tab', async () => {
  const service = fake();
  vi.mocked(service.forTopic).mockResolvedValue([
    notice({
      source: 'Từ giáo vụ',
      sender: 'Giáo vụ khoa',
      title: 'Hạn chốt bản cuối',
    }),
  ]);
  render(<NoticeTab viewerRole="member" topicId="t1" service={service} />);
  const card = await screen.findByRole('article', {
    name: 'Hạn chốt bản cuối',
  });
  expect(card).toHaveTextContent('Giáo vụ khoa');
  expect(card).toHaveTextContent('Nộp trước thứ Sáu.');
  expect(service.forTopic).toHaveBeenCalledWith('t1');
});
