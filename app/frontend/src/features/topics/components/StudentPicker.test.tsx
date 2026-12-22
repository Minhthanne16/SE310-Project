import React, { useState } from 'react';
import {
  cleanup,
  fireEvent,
  render,
  screen,
  within,
} from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import type { RoundStudentService } from '@/features/rounds/services/roundStudentService';
import { StudentPicker, type PickedStudent } from './StudentPicker';

afterEach(cleanup);

const service = (): RoundStudentService => ({
  list: vi.fn(async () => ({
    maxGroupSize: 2,
    total: 3,
    items: [
      {
        id: 's1',
        code: '22520001',
        name: 'Nguyễn Văn An',
        unit: '',
        state: 'NoGroup' as const,
      },
      {
        id: 's2',
        code: '22520002',
        name: 'Lê Thị Bình',
        unit: '',
        state: 'Reserved' as const,
      },
      {
        id: 's3',
        code: '22520003',
        name: 'Phạm Minh Châu',
        unit: '',
        state: 'InGroup' as const,
      },
    ],
  })),
});

const Harness: React.FC<{
  svc: RoundStudentService;
  initial?: PickedStudent[];
  onChange?: (v: PickedStudent[]) => void;
}> = ({ svc, initial = [], onChange }) => {
  const [value, setValue] = useState(initial);
  return (
    <StudentPicker
      roundId="r1"
      maxGroupSize={2}
      value={value}
      service={svc}
      onChange={(v) => {
        setValue(v);
        onChange?.(v);
      }}
    />
  );
};

const search = (text: string) =>
  fireEvent.change(screen.getByRole('searchbox'), { target: { value: text } });

// PDR-079 (P9d): ba trạng thái, tối đa số SV mỗi nhóm, cảnh báo giữ chỗ khác.
it('suggests round students with their state and blocks students already in a group', async () => {
  const svc = service();
  render(<Harness svc={svc} />);
  search('22520');
  const list = await screen.findByRole('list', { name: 'Gợi ý sinh viên' });
  expect(svc.list).toHaveBeenCalledWith('r1', { search: '22520', limit: 8 });
  expect(
    within(list).getByRole('button', { name: 'Chọn Nguyễn Văn An 22520001' }),
  ).toBeEnabled();
  expect(
    within(list).getByText('Đang được giữ chỗ ở đề tài khác'),
  ).toBeInTheDocument();
  expect(
    within(list).getByRole('button', { name: 'Chọn Phạm Minh Châu 22520003' }),
  ).toBeDisabled();
});

it('picks up to the group size, warns about other reservations and removes a pick', async () => {
  const onChange = vi.fn();
  render(<Harness svc={service()} onChange={onChange} />);
  search('an');
  fireEvent.click(
    await screen.findByRole('button', { name: 'Chọn Nguyễn Văn An 22520001' }),
  );
  search('binh');
  fireEvent.click(
    await screen.findByRole('button', { name: /^Chọn Lê Thị Bình 22520002/ }),
  );
  const picked = screen.getByRole('list', { name: 'Sinh viên đã chọn' });
  expect(picked).toHaveTextContent('đang được giữ chỗ ở đề tài khác');
  expect(screen.getByText('Sinh viên giữ chỗ (2/2)')).toBeInTheDocument();
  expect(screen.getByRole('searchbox')).toBeDisabled();
  fireEvent.click(
    within(picked).getByRole('button', { name: 'Bỏ Nguyễn Văn An' }),
  );
  expect(onChange).toHaveBeenLastCalledWith([
    { id: 's2', code: '22520002', name: 'Lê Thị Bình', warn: true },
  ]);
});

it('keeps confirmed students without a remove button', () => {
  render(
    <Harness
      svc={service()}
      initial={[
        { id: 's1', code: '22520001', name: 'Nguyễn Văn An', locked: true },
      ]}
    />,
  );
  const picked = screen.getByRole('list', { name: 'Sinh viên đã chọn' });
  expect(picked).toHaveTextContent('đã xác nhận');
  expect(within(picked).queryByRole('button')).toBeNull();
});

// QA-05/07: lỗi tìm kiếm không để lại kết quả cũ có thể chọn.
it('drops earlier suggestions when a later search fails', async () => {
  const svc = service();
  render(<Harness svc={svc} />);
  search('an');
  await screen.findByRole('button', { name: 'Chọn Nguyễn Văn An 22520001' });
  vi.mocked(svc.list).mockRejectedValueOnce(new Error('Máy chủ lỗi'));
  search('anh');
  expect(await screen.findByRole('alert')).toHaveTextContent('Máy chủ lỗi');
  expect(screen.queryByRole('list', { name: 'Gợi ý sinh viên' })).toBeNull();
});
