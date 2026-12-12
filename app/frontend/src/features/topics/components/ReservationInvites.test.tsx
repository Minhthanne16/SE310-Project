import React from 'react';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import type { MyReservation } from '@/types/topic';
import {
  ReservationInvites,
  type ReservationService,
} from './ReservationInvites';

afterEach(cleanup);

const invite = (over: Partial<MyReservation> = {}): MyReservation => ({
  id: 'v1',
  topicId: 't1',
  topicCode: 'DT-001',
  topicTitle: 'Hệ thống đặt lịch',
  supervisor: 'TS. Trần Minh Khoa',
  status: 'Pending',
  createdAt: '2026-09-03T03:00:00Z',
  deadline: '2026-09-16',
  canRespond: true,
  ...over,
});

const service = (): ReservationService => ({
  listMine: vi.fn(async () => [invite()]),
  confirm: vi.fn(async () => [
    invite({ status: 'Confirmed', canRespond: false }),
  ]),
  decline: vi.fn(async () => [
    invite({ status: 'Declined', canRespond: false }),
  ]),
});

// PDR-068 (P9b): sinh viên xác nhận hoặc từ chối lời mời trong ứng dụng.
it('confirms an invitation and refreshes the page data', async () => {
  const svc = service();
  const onChanged = vi.fn();
  render(
    <ReservationInvites roundId="r1" service={svc} onChanged={onChanged} />,
  );
  expect(
    await screen.findByText('DT-001 · Hệ thống đặt lịch'),
  ).toBeInTheDocument();
  expect(screen.getByText(/hạn xác nhận 16\/09\/2026/)).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Xác nhận' }));
  expect(
    await screen.findByText('Đã xác nhận giữ chỗ. Bạn đã vào nhóm của đề tài.'),
  ).toBeInTheDocument();
  expect(svc.confirm).toHaveBeenCalledWith('v1');
  expect(onChanged).toHaveBeenCalled();
  expect(screen.queryByRole('button', { name: 'Xác nhận' })).toBeNull();
});

it('shows the server reason when confirming fails', async () => {
  const svc = service();
  vi.mocked(svc.confirm).mockRejectedValue(
    new Error('Nhóm của đề tài đã đủ sinh viên.'),
  );
  render(<ReservationInvites roundId="r1" service={svc} />);
  fireEvent.click(await screen.findByRole('button', { name: 'Xác nhận' }));
  expect(
    await screen.findByText('Nhóm của đề tài đã đủ sinh viên.'),
  ).toBeInTheDocument();
});

it('declines and renders nothing without invitations', async () => {
  const svc = service();
  render(<ReservationInvites roundId="r1" service={svc} />);
  fireEvent.click(await screen.findByRole('button', { name: 'Từ chối' }));
  expect(
    await screen.findByText('Đã từ chối giữ chỗ; chỗ đã trả lại.'),
  ).toBeInTheDocument();
  cleanup();
  const empty = service();
  vi.mocked(empty.listMine).mockResolvedValue([]);
  const { container } = render(
    <ReservationInvites roundId="r1" service={empty} />,
  );
  await vi.waitFor(() => expect(empty.listMine).toHaveBeenCalled());
  await vi.waitFor(() => expect(screen.queryByRole('status')).toBeNull());
  expect(container).toBeEmptyDOMElement();
});

// QA-04: lỗi tải không được trông như "không có lời mời" và không làm mất danh sách đang có.
it('shows a retryable error instead of an empty state when loading fails', async () => {
  const svc = service();
  vi.mocked(svc.listMine).mockRejectedValueOnce(new Error('offline'));
  render(<ReservationInvites roundId="r1" service={svc} />);
  expect(await screen.findByRole('alert')).toHaveTextContent(
    'Không tải được lời mời giữ chỗ.',
  );
  fireEvent.click(screen.getByRole('button', { name: 'Thử lại' }));
  expect(
    await screen.findByText('DT-001 · Hệ thống đặt lịch'),
  ).toBeInTheDocument();
});

it('keeps valid invitations when a refresh fails after an action error', async () => {
  const svc = service();
  vi.mocked(svc.confirm).mockRejectedValue(new Error('Lỗi xác nhận'));
  render(<ReservationInvites roundId="r1" service={svc} />);
  fireEvent.click(await screen.findByRole('button', { name: 'Xác nhận' }));
  vi.mocked(svc.listMine).mockRejectedValueOnce(new Error('offline'));
  await screen.findByText('Lỗi xác nhận');
  expect(screen.getByText('DT-001 · Hệ thống đặt lịch')).toBeInTheDocument();
});
