import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from '@testing-library/react';
import ExcelJS from 'exceljs';
import { afterEach, expect, it, vi } from 'vitest';
import type { RoundService } from '../services/roundService';
import { seedRounds } from '../services/roundSeed';
import { LecturerRoleImportDialog } from './LecturerRoleImportDialog';

afterEach(cleanup);

it('reads an xlsx file, previews each role row, and imports the same rows', async () => {
  const round = seedRounds()[0];
  const workbook = new ExcelJS.Workbook();
  const sheet = workbook.addWorksheet('Roles');
  sheet.addRow(['Mã/Email', 'Hướng dẫn', 'Phản biện', 'Hội đồng']);
  sheet.addRow(['GV001', 'x', '', '1']);
  sheet.addRow(['gv2@example.test', '', true, '']);
  const buffer = await workbook.xlsx.writeBuffer();
  const file = {
    name: 'roles.xlsx',
    arrayBuffer: async () =>
      Uint8Array.from(buffer as unknown as Uint8Array).buffer,
  } as unknown as File;
  const rows = [
    { code: 'GV001', isSupervisor: true, isReviewer: false, isCommittee: true },
    {
      code: 'gv2@example.test',
      isSupervisor: false,
      isReviewer: true,
      isCommittee: false,
    },
  ];
  const previewLecturerRoles = vi.fn().mockResolvedValue({
    valid: [
      {
        userId: 'u1',
        name: 'A',
        email: 'gv1@example.test',
        unit: '',
        ...rows[0],
        isNew: false,
      },
    ],
    errors: [
      { code: 'gv2@example.test', reason: 'Giảng viên trùng trong tệp.' },
    ],
  });
  const importLecturerRoles = vi.fn().mockResolvedValue(round);
  const onImported = vi.fn();
  const onClose = vi.fn();
  const { container } = render(
    <LecturerRoleImportDialog
      round={round}
      roundService={
        { previewLecturerRoles, importLecturerRoles } as unknown as RoundService
      }
      onImported={onImported}
      onClose={onClose}
    />,
  );
  const input = container.querySelector(
    'input[type="file"]',
  ) as HTMLInputElement;
  expect(input.accept).toBe('.xlsx');
  fireEvent.change(input, { target: { files: [file] } });
  await waitFor(() =>
    expect(previewLecturerRoles).toHaveBeenCalledWith(round.id, rows),
  );
  expect(
    await screen.findByText(/Giảng viên trùng trong tệp/),
  ).toBeInTheDocument();
  fireEvent.click(
    screen.getByRole('button', { name: /Xác nhận nhập \(1 GV\)/ }),
  );
  await waitFor(() =>
    expect(importLecturerRoles).toHaveBeenCalledWith(round.id, rows),
  );
  expect(onImported).toHaveBeenCalledWith(round);
  expect(onClose).toHaveBeenCalledOnce();
}, 15000);
