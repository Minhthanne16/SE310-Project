import React from 'react';
import {
  cleanup,
  fireEvent,
  render,
  screen,
  within,
} from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { ApiError } from '@/api/request';
import { resetNavigation } from '@/test/navigationMock';
import { createRoundService } from '@/features/rounds/services/roundDemoService';
import {
  fileNameFrom,
  type DossierFile,
  type DossierSection,
} from '@/features/rounds/dossierExport';
import type { Round, TopicStatus } from '@/types/round';
import { ExportDossierDialog } from './ExportDossierDialog';

vi.mock('next/navigation', async () => {
  const mod = await import('@/test/navigationMock');
  return mod.navigationModule;
});

beforeEach(() => resetNavigation('/giao-vu/dot/r-vb1-hk1'));
afterEach(cleanup);

// Đợt với số đề tài theo trạng thái hiệu lực.
const roundWith = async (
  byStatus: Partial<Record<TopicStatus, number>>,
): Promise<Round> => {
  const round = await createRoundService().get('r-vb1-hk1');
  return {
    ...round,
    name: 'Văn bằng 1 · HK1 2026–2027',
    topicSummary: {
      ...round.topicSummary,
      byStatus: byStatus as Record<TopicStatus, number>,
    },
  };
};

const renderDialog = async (
  byStatus: Partial<Record<TopicStatus, number>>,
  exportFile = vi.fn<
    (roundId: string, sections: DossierSection[]) => Promise<DossierFile>
  >(async (_id, sections) => ({
    blob: new Blob(['x']),
    fileName: `ho-so-dot-van-bang-1-hk1-2026-2027.${sections.includes('files') ? 'zip' : 'xlsx'}`,
  })),
) => {
  const saveFile = vi.fn();
  const onClose = vi.fn();
  render(
    <ExportDossierDialog
      round={await roundWith(byStatus)}
      onClose={onClose}
      exportFile={exportFile}
      saveFile={saveFile}
    />,
  );
  return { exportFile, saveFile, onClose, dialog: screen.getByRole('dialog') };
};

const box = (name: RegExp) => screen.getByRole('checkbox', { name });

it('ticks every part by default and downloads a .zip when all topics are confirmed', async () => {
  const { exportFile, saveFile, onClose, dialog } = await renderDialog({
    'Đã xác nhận': 3,
    'Đã hoàn tất': 2,
    'Không có nhóm': 1,
  });
  expect(dialog).toHaveAccessibleName(
    'Xuất hồ sơ đợt Văn bằng 1 · HK1 2026–2027',
  );
  for (const name of [
    /Sheet Đề tài/,
    /Sheet Điểm chi tiết/,
    /Sheet Hội đồng/,
    /Sheet Giảng viên/,
    /Thư mục PDF bản khóa luận cuối/,
  ]) {
    expect(box(name)).toBeChecked();
    expect(box(name)).toBeEnabled();
  }
  expect(dialog).toHaveTextContent(
    'Tệp sẽ tải: ho-so-dot-van-bang-1-hk1-2026-2027.zip',
  );
  expect(within(dialog).getByRole('note')).toHaveTextContent(
    'Đã xác nhận hết 5 đề tài có điểm',
  );

  fireEvent.click(screen.getByRole('button', { name: 'Tải tệp .zip' }));
  expect(
    await screen.findByText(
      'Đã tải tệp ho-so-dot-van-bang-1-hk1-2026-2027.zip của đợt Văn bằng 1 · HK1 2026–2027.',
    ),
  ).toBeInTheDocument();
  expect(exportFile).toHaveBeenCalledWith('r-vb1-hk1', [
    'topics',
    'scores',
    'councils',
    'lecturers',
    'files',
  ]);
  expect(saveFile).toHaveBeenCalledTimes(1);
  expect(onClose).toHaveBeenCalled();
});

it('downloads only .xlsx without the PDF folder and needs at least one part', async () => {
  const { exportFile } = await renderDialog({ 'Đã xác nhận': 1 });
  fireEvent.click(box(/Thư mục PDF/));
  expect(
    screen.getByText(/ho-so-dot-van-bang-1-hk1-2026-2027\.xlsx/),
  ).toBeInTheDocument();
  for (const name of [
    /Sheet Đề tài/,
    /Sheet Điểm chi tiết/,
    /Sheet Hội đồng/,
    /Sheet Giảng viên/,
  ])
    fireEvent.click(box(name));
  const go = screen.getByRole('button', { name: 'Chọn ít nhất một mục' });
  expect(go).toBeDisabled();
  expect(screen.getByText('Chọn ít nhất một mục để xuất.')).toBeInTheDocument();
  fireEvent.click(box(/Sheet Hội đồng/));
  fireEvent.click(screen.getByRole('button', { name: 'Tải tệp .xlsx' }));
  await screen.findByText(/Đã tải tệp .*\.xlsx/);
  expect(exportFile).toHaveBeenCalledWith('r-vb1-hk1', ['councils']);
});

// Quyết định 2026-12-06 14:41: còn đề tài chưa xác nhận thì khóa điểm và PDF.
it('locks scores and PDF with the reason and a link to the filtered topics tab', async () => {
  const { exportFile, dialog } = await renderDialog({
    'Đã xác nhận': 4,
    'Có lệch điểm': 2,
    'Đang cho điểm': 1,
    'Không có nhóm': 3,
  });
  expect(box(/Sheet Điểm chi tiết/)).toBeDisabled();
  expect(box(/Sheet Điểm chi tiết/)).not.toBeChecked();
  expect(box(/Thư mục PDF/)).toBeDisabled();
  expect(box(/Thư mục PDF/)).not.toBeChecked();
  expect(box(/Sheet Đề tài/)).toBeEnabled();
  expect(dialog).toHaveTextContent(
    'Còn 3 đề tài chưa xác nhận kết quả nên phần này đang khóa.',
  );
  const links = within(dialog).getAllByRole('link', {
    name: 'Xem 3 đề tài chưa xác nhận',
  });
  expect(links).toHaveLength(2);
  expect(links[0]).toHaveAttribute(
    'href',
    '/giao-vu/dot/r-vb1-hk1?tab=de-tai&loc=chua-xac-nhan',
  );
  expect(dialog).toHaveTextContent(
    'Sheet Đề tài chưa có cột điểm khóa luận và xếp loại.',
  );
  fireEvent.click(screen.getByRole('button', { name: 'Tải tệp .xlsx' }));
  await screen.findByText(/Đã tải tệp/);
  expect(exportFile).toHaveBeenCalledWith('r-vb1-hk1', [
    'topics',
    'councils',
    'lecturers',
  ]);
});

it('locks scores when no topic is confirmed yet', async () => {
  const { dialog } = await renderDialog({ 'Không có nhóm': 2 });
  expect(box(/Sheet Điểm chi tiết/)).toBeDisabled();
  expect(dialog).toHaveTextContent(
    'Đợt chưa có đề tài nào được xác nhận kết quả nên phần này đang khóa.',
  );
});

it('keeps the popup open and locks scores again when the server answers 409', async () => {
  const exportFile = vi.fn<
    (roundId: string, sections: DossierSection[]) => Promise<DossierFile>
  >(async () => {
    throw new ApiError('Còn 1 đề tài chưa xác nhận kết quả.', 409, {
      unconfirmedCount: 1,
      topics: [
        { id: 't1', code: 'DT-001', title: 'A', status: 'Có lệch điểm' },
      ],
    });
  });
  const { onClose, dialog } = await renderDialog(
    { 'Đã xác nhận': 2 },
    exportFile,
  );
  fireEvent.click(screen.getByRole('button', { name: 'Tải tệp .zip' }));
  expect(
    await within(dialog).findByText('Còn 1 đề tài chưa xác nhận kết quả.'),
  ).toBeInTheDocument();
  expect(onClose).not.toHaveBeenCalled();
  expect(box(/Thư mục PDF/)).toBeDisabled();
  expect(box(/Sheet Điểm chi tiết/)).toBeDisabled();
  expect(
    within(dialog).getAllByRole('link', { name: 'Xem 1 đề tài chưa xác nhận' }),
  ).not.toHaveLength(0);
});

it('reads the file name from Content-Disposition', () => {
  expect(
    fileNameFrom(
      "attachment; filename=ho-so-dot-a.xlsx; filename*=UTF-8''ho-so-dot-a.xlsx",
      'x',
    ),
  ).toBe('ho-so-dot-a.xlsx');
  expect(fileNameFrom('attachment; filename="b.zip"', 'x')).toBe('b.zip');
  expect(fileNameFrom(null, 'x.xlsx')).toBe('x.xlsx');
});
