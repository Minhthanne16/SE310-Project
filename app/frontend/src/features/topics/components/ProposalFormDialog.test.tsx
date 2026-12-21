import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { ProposalFormDialog } from './ProposalFormDialog';

afterEach(cleanup);

const supervisors = [
  { id: 'gv1', code: 'GV0001', name: 'Cô Ánh' },
  { id: 'gv2', code: 'GV0002', name: 'Thầy Bình' },
];

const search = (text: string) =>
  fireEvent.change(screen.getByRole('combobox', { name: /Giảng viên/ }), {
    target: { value: text },
  });

it('finds lecturers by name, sends to every chosen one and requires at least one (PDR-092)', async () => {
  const onSubmit = vi.fn().mockResolvedValue(undefined);
  render(
    <ProposalFormDialog
      roundId="r1"
      supervisors={supervisors}
      existingGroup
      onClose={vi.fn()}
      onSubmit={onSubmit}
    />,
  );
  fireEvent.change(screen.getByLabelText(/Tên đề tài/), {
    target: { value: 'Đề tài nhóm' },
  });
  fireEvent.change(screen.getByLabelText(/Lĩnh vực/), {
    target: { value: 'AI' },
  });
  fireEvent.change(screen.getByLabelText(/Mô tả/), {
    target: { value: 'Mô tả' },
  });
  fireEvent.click(screen.getByRole('button', { name: 'Gửi đề xuất' }));
  expect(
    await screen.findByText('Chọn ít nhất một giảng viên.'),
  ).toBeInTheDocument();
  expect(onSubmit).not.toHaveBeenCalled();

  search('anh'); // không dấu vẫn khớp "Ánh"
  expect(screen.queryByRole('button', { name: /Thầy Bình/ })).toBeNull();
  fireEvent.click(screen.getByRole('button', { name: /Cô Ánh/ }));
  search('binh');
  fireEvent.click(screen.getByRole('button', { name: /Thầy Bình/ }));
  expect(screen.getByRole('button', { name: 'Bỏ Cô Ánh' })).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Gửi đề xuất' }));
  expect(onSubmit).toHaveBeenCalledWith(
    expect.objectContaining({ roundId: 'r1', supervisorIds: ['gv1', 'gv2'] }),
  );
});

it('keeps lecturers who refused from being invited again when editing', () => {
  render(
    <ProposalFormDialog
      roundId="r1"
      supervisors={supervisors}
      existingGroup
      proposal={
        {
          id: 'p1',
          code: 'DT-009',
          title: 'Đề tài',
          field: 'AI',
          description: 'Mô tả',
          requirements: null,
          supervisor: supervisors[0],
          invitations: [
            { lecturer: supervisors[0], status: 'Rejected', reason: 'Bận' },
            { lecturer: supervisors[1], status: 'Pending' },
          ],
        } as never
      }
      onClose={vi.fn()}
      onSubmit={vi.fn()}
    />,
  );
  expect(
    screen.getByRole('button', { name: 'Bỏ Thầy Bình' }),
  ).toBeInTheDocument();
  search('Ánh');
  expect(screen.getByRole('button', { name: /Cô Ánh/ })).toBeDisabled();
});
