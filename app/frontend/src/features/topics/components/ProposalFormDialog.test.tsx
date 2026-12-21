import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { ProposalFormDialog } from './ProposalFormDialog';

afterEach(cleanup);

const supervisors = [
  { id: 'gv1', code: 'GV0001', name: 'Cô A' },
  { id: 'gv2', code: 'GV0002', name: 'Thầy B' },
];

it('sends the proposal to every ticked lecturer and requires at least one (PDR-092)', async () => {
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

  fireEvent.click(screen.getByRole('checkbox', { name: /Cô A/ }));
  fireEvent.click(screen.getByRole('checkbox', { name: /Thầy B/ }));
  fireEvent.click(screen.getByRole('button', { name: 'Gửi đề xuất' }));
  expect(onSubmit).toHaveBeenCalledWith(
    expect.objectContaining({ roundId: 'r1', supervisorIds: ['gv1', 'gv2'] }),
  );
});

it('keeps lecturers who refused out of the list when editing', () => {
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
  expect(screen.getByRole('checkbox', { name: /Cô A/ })).toBeDisabled();
  expect(screen.getByRole('checkbox', { name: /Thầy B/ })).toBeChecked();
});
