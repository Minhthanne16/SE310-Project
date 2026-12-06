import React from 'react';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { SendNoticePage } from '@/features/notices/components/SendNoticePage';
import type { NoticeService } from '@/features/notices/services/noticeService';
import type { Round } from '@/types/round';

afterEach(cleanup);

const rounds = [
  { id: 'r-old', name: 'Đợt cũ', status: 'Đã kết thúc' },
  {
    id: 'r1',
    name: 'VB1 HK1',
    status: 'Đang diễn ra',
    program: 'Văn bằng 1',
    lecturerIds: [],
    studentIds: [],
  },
] as unknown as Round[];

const service: NoticeService = {
  list: vi.fn(async () => ({ items: [], total: 0 })),
  send: vi.fn(),
  hide: vi.fn(),
  forTopic: vi.fn(async () => []),
};

// Trang riêng của Giảng viên còn tới P7; phần soạn/gửi kiểm ở NoticePanel.test.
it('lets a lecturer pick only running rounds and compose for groups', async () => {
  render(
    <SendNoticePage
      service={service}
      loadRounds={async () => rounds}
      loadGroups={async () => []}
    />,
  );
  expect(
    await screen.findByRole('option', { name: 'VB1 HK1' }),
  ).toBeInTheDocument();
  expect(screen.queryByRole('option', { name: 'Đợt cũ' })).toBeNull();
  expect(
    await screen.findByText('Bạn chưa có nhóm hướng dẫn trong đợt này.'),
  ).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Gửi thông báo' }));
  expect(await screen.findByText('Chọn ít nhất một nhóm.')).toBeInTheDocument();
  expect(service.list).toHaveBeenCalledWith({
    roundId: 'r1',
    source: 'all',
    limit: 20,
  });
});

it('says so when the lecturer has no running round', async () => {
  render(
    <SendNoticePage service={service} loadRounds={async () => [rounds[0]]} />,
  );
  expect(
    await screen.findByText('Chưa có đợt đang diễn ra'),
  ).toBeInTheDocument();
});
