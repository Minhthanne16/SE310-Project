import {
  cleanup,
  fireEvent,
  render,
  screen,
  within,
} from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import type { RoundMemberService } from '@/features/rounds/services/roundMemberService';
import type { RoundMembers } from '@/types/round';
import { RoundMembersTab } from './RoundMembersTab';

afterEach(cleanup);

const members: RoundMembers = {
  lecturers: [
    {
      id: 'gv1',
      code: 'GV0001',
      name: 'Trần Thị Bình',
      department: 'Kỹ thuật phần mềm',
      academicTitle: 'TS.',
      isSupervisor: true,
      isReviewer: false,
      isCommittee: true,
    },
    {
      id: 'gv2',
      code: 'GV0002',
      name: 'Đỗ Văn Cường',
      department: 'Khoa học máy tính',
      academicTitle: '',
      isSupervisor: false,
      isReviewer: true,
      isCommittee: false,
    },
  ],
  students: [
    {
      id: 'sv1',
      code: '22520001',
      name: 'Nguyễn Văn An',
      className: 'KTPM2022',
    },
    { id: 'sv2', code: '22520002', name: 'Lê Thị Bích', className: '' },
  ],
};

const fakeService = (
  list: RoundMemberService['list'] = vi.fn().mockResolvedValue(members),
): RoundMemberService => ({ list });

it('lists lecturers first with department and role chips', async () => {
  const service = fakeService();
  render(<RoundMembersTab roundId="r1" service={service} />);

  const table = await screen.findByRole('table', {
    name: 'Giảng viên của đợt',
  });
  expect(service.list).toHaveBeenCalledWith('r1');
  expect(within(table).getByText('TS. Trần Thị Bình')).toBeInTheDocument();
  expect(within(table).getByText('Kỹ thuật phần mềm')).toBeInTheDocument();
  expect(within(table).getByText('Hướng dẫn')).toBeInTheDocument();
  expect(within(table).getByText('Hội đồng')).toBeInTheDocument();
  expect(within(table).getByText('Phản biện')).toBeInTheDocument();
  expect(
    screen.getByRole('button', { name: 'Giảng viên (2)' }),
  ).toHaveAttribute('aria-pressed', 'true');
});

it('switches to students and searches by name or code ignoring diacritics', async () => {
  render(<RoundMembersTab roundId="r1" service={fakeService()} />);
  await screen.findByRole('table', { name: 'Giảng viên của đợt' });

  fireEvent.click(screen.getByRole('button', { name: 'Sinh viên (2)' }));
  const table = screen.getByRole('table', { name: 'Sinh viên của đợt' });
  expect(within(table).getByText('KTPM2022')).toBeInTheDocument();

  fireEvent.change(screen.getByLabelText('Tìm thành viên theo tên hoặc mã'), {
    target: { value: 'le thi bich' },
  });
  expect(within(table).queryByText('Nguyễn Văn An')).not.toBeInTheDocument();
  expect(within(table).getByText('Lê Thị Bích')).toBeInTheDocument();

  fireEvent.change(screen.getByLabelText('Tìm thành viên theo tên hoặc mã'), {
    target: { value: '22520001' },
  });
  expect(within(table).getByText('Nguyễn Văn An')).toBeInTheDocument();

  fireEvent.change(screen.getByLabelText('Tìm thành viên theo tên hoặc mã'), {
    target: { value: 'không có ai' },
  });
  expect(screen.getByText('Không có sinh viên phù hợp')).toBeInTheDocument();
});

it('filters lecturers by department and hides the filter for students', async () => {
  render(<RoundMembersTab roundId="r1" service={fakeService()} />);
  await screen.findByRole('table', { name: 'Giảng viên của đợt' });

  fireEvent.click(screen.getByRole('button', { name: 'Bộ lọc' }));
  fireEvent.click(screen.getByRole('radio', { name: 'Khoa học máy tính' }));
  const table = screen.getByRole('table', { name: 'Giảng viên của đợt' });
  expect(
    within(table).queryByText('TS. Trần Thị Bình'),
  ).not.toBeInTheDocument();
  expect(within(table).getByText('Đỗ Văn Cường')).toBeInTheDocument();

  fireEvent.click(screen.getByRole('button', { name: 'Sinh viên (2)' }));
  expect(
    screen.queryByRole('button', { name: /Bộ lọc/ }),
  ).not.toBeInTheDocument();
});

it('shows a retryable error', async () => {
  const list = vi
    .fn()
    .mockRejectedValueOnce(new Error('Máy chủ bận.'))
    .mockResolvedValue(members);
  render(<RoundMembersTab roundId="r1" service={fakeService(list)} />);

  expect(await screen.findByRole('alert')).toHaveTextContent('Máy chủ bận.');
  fireEvent.click(screen.getByRole('button', { name: 'Thử lại' }));
  expect(
    await screen.findByRole('table', { name: 'Giảng viên của đợt' }),
  ).toBeInTheDocument();
  expect(list).toHaveBeenCalledTimes(2);
});
