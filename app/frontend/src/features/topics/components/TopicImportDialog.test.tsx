import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from '@testing-library/react';
import ExcelJS from 'exceljs';
import { afterEach, expect, it, vi } from 'vitest';
import type { LecturerTopicService } from '@/features/topics/services/topicApiService';
import type { TopicImportResult } from '@/types/topic';
import { TopicImportDialog } from './TopicImportDialog';

afterEach(cleanup);

async function xlsx(rows: unknown[][]): Promise<File> {
  const workbook = new ExcelJS.Workbook();
  const sheet = workbook.addWorksheet('Đề tài');
  rows.forEach((r) => sheet.addRow(r));
  const buffer = await workbook.xlsx.writeBuffer();
  return {
    name: 'de-tai.xlsx',
    arrayBuffer: async () =>
      Uint8Array.from(buffer as unknown as Uint8Array).buffer,
  } as unknown as File;
}

it('previews rows, flags wrong student codes and sends only valid rows', async () => {
  const file = await xlsx([
    ['Tên đề tài *', 'Lĩnh vực *', 'Mô tả *', 'Yêu cầu', 'MSSV'],
    ['Đề tài A', 'AI', 'Mô tả A', '', '22520001; 22520002'],
    [],
    ['Đề tài B', 'CNPM', 'Mô tả B', 'Biết C#', 22529999],
  ]);
  const preview: TopicImportResult = {
    created: 0,
    items: [
      {
        row: 2,
        title: 'Đề tài A',
        students: [{ id: 's1', code: '22520001', name: 'An' }],
        errors: [],
        warnings: [],
      },
      {
        row: 4,
        title: 'Đề tài B',
        students: [],
        errors: ['MSSV 22529999 không có trong danh sách sinh viên của đợt.'],
        warnings: [],
      },
    ],
  };
  const importTopics = vi
    .fn()
    .mockResolvedValueOnce(preview)
    .mockResolvedValueOnce({ ...preview, created: 1 });
  const onImported = vi.fn().mockResolvedValue(undefined);
  const { container } = render(
    <TopicImportDialog
      roundId="r1"
      service={{ importTopics } as unknown as LecturerTopicService}
      onClose={vi.fn()}
      onImported={onImported}
    />,
  );

  const input = container.querySelector(
    'input[type="file"]',
  ) as HTMLInputElement;
  fireEvent.change(input, { target: { files: [file] } });
  await waitFor(() => expect(importTopics).toHaveBeenCalledTimes(1));
  const rows = importTopics.mock.calls[0][1];
  expect(importTopics.mock.calls[0][2]).toBe(true);
  expect(rows).toEqual([
    {
      row: 2,
      title: 'Đề tài A',
      field: 'AI',
      description: 'Mô tả A',
      requirements: '',
      studentCodes: ['22520001', '22520002'],
    },
    {
      row: 4,
      title: 'Đề tài B',
      field: 'CNPM',
      description: 'Mô tả B',
      requirements: 'Biết C#',
      studentCodes: ['22529999'],
    },
  ]);
  expect(
    await screen.findByText(/MSSV 22529999 không có trong danh sách/),
  ).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Gửi 1 đề tài' }));
  await waitFor(() => expect(onImported).toHaveBeenCalledOnce());
  expect(importTopics).toHaveBeenLastCalledWith('r1', rows, false);
  expect(
    await screen.findByText('Đã gửi 1 đề tài, bỏ qua 1 dòng lỗi.'),
  ).toBeInTheDocument();
}, 15000);
