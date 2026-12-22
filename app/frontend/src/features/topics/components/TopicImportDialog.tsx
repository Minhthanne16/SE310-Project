'use client';

import React, { useState } from 'react';
import toast from 'react-hot-toast';
import { Download, Upload } from 'lucide-react';
import { DataTable, type DataTableColumn } from '@/components/ui/DataTable';
import { cellToText, downloadXlsx } from '@/lib/xlsx';
import { useDialogFocus } from '@/lib/useDialogFocus';
import type { LecturerTopicService } from '@/features/topics/services/topicApiService';
import type { TopicImportResult, TopicImportRow } from '@/types/topic';

const TEMPLATE_HEADER = [
  'Tên đề tài *',
  'Lĩnh vực *',
  'Mô tả *',
  'Yêu cầu',
  'MSSV giữ chỗ (cách nhau bằng dấu phẩy)',
];

const COLUMNS: DataTableColumn[] = [
  { key: 'row', header: 'Dòng', width: '72px' },
  { key: 'title', header: 'Đề tài' },
  { key: 'students', header: 'Sinh viên giữ chỗ' },
  { key: 'result', header: 'Kết quả', width: '240px' },
];

const errorText = (err: unknown, fallback: string) =>
  err instanceof Error && err.message ? err.message : fallback;

// Dòng 1 là tiêu đề; dòng trống bỏ qua; MSSV tách theo dấu phẩy, chấm phẩy hoặc khoảng trắng.
export async function readTopicRows(file: File): Promise<TopicImportRow[]> {
  if (!file.name.toLowerCase().endsWith('.xlsx'))
    throw new Error('Chỉ nhận tệp .xlsx tải từ mẫu.');
  const ExcelJS = (await import('exceljs/dist/exceljs.min.js')).default;
  const workbook = new ExcelJS.Workbook();
  try {
    await workbook.xlsx.load(await file.arrayBuffer());
  } catch {
    throw new Error(
      `Không đọc được tệp "${file.name}". Hãy lưu lại dạng .xlsx rồi thử lại.`,
    );
  }
  const sheet = workbook.worksheets[0];
  const rows: TopicImportRow[] = [];
  sheet?.eachRow({ includeEmpty: false }, (row, rowNumber) => {
    if (rowNumber === 1) return;
    const cell = (i: number) => cellToText(row.getCell(i).value).trim();
    const values = [1, 2, 3, 4, 5].map(cell);
    if (values.every((v) => v === '')) return;
    rows.push({
      row: rowNumber,
      title: values[0],
      field: values[1],
      description: values[2],
      requirements: values[3],
      studentCodes: values[4].split(/[,;\s]+/).filter(Boolean),
    });
  });
  if (rows.length === 0) throw new Error('Tệp không có dòng đề tài nào.');
  return rows;
}

interface TopicImportDialogProps {
  roundId: string;
  service: LecturerTopicService;
  onClose: () => void;
  onImported: () => Promise<void>;
}

// PDR-092: GV tải tệp mẫu, điền đề tài, tải lên. Máy chủ kiểm tra từng dòng (kể cả MSSV có trong
// đợt hay không); dòng lỗi được báo và bỏ qua, chỉ dòng hợp lệ được gửi.
export const TopicImportDialog: React.FC<TopicImportDialogProps> = ({
  roundId,
  service,
  onClose,
  onImported,
}) => {
  const [fileName, setFileName] = useState('');
  const [rows, setRows] = useState<TopicImportRow[] | null>(null);
  const [preview, setPreview] = useState<TopicImportResult | null>(null);
  const [busy, setBusy] = useState<'reading' | 'sending' | null>(null);
  const [error, setError] = useState<string | null>(null);
  const dialogRef = useDialogFocus<HTMLDivElement>();
  const validCount =
    preview?.items.filter((i) => i.errors.length === 0).length ?? 0;
  const errorCount = (preview?.items.length ?? 0) - validCount;

  const downloadTemplate = async () => {
    try {
      await downloadXlsx('Mau_nhap_de_tai.xlsx', {
        sheetName: 'Đề tài',
        header: TEMPLATE_HEADER,
        rows: [
          [
            'Hệ thống gợi ý khóa học',
            'Trí tuệ nhân tạo',
            'Gợi ý khóa học dựa trên lịch sử học tập.',
            'Biết Python',
            '22520001, 22520002',
          ],
          [
            'Ứng dụng quản lý phòng lab',
            'Phát triển phần mềm',
            'Đặt lịch và theo dõi thiết bị phòng lab.',
            '',
            '',
          ],
        ],
      });
      toast.success('Đã tải tệp mẫu.');
    } catch {
      toast.error('Không tải được tệp mẫu.');
    }
  };

  const choose = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    event.target.value = '';
    if (!file) return;
    setFileName(file.name);
    setRows(null);
    setPreview(null);
    setError(null);
    setBusy('reading');
    try {
      const parsed = await readTopicRows(file);
      setPreview(await service.importTopics(roundId, parsed, true));
      setRows(parsed);
    } catch (err: unknown) {
      setError(errorText(err, 'Không kiểm tra được tệp.'));
    } finally {
      setBusy(null);
    }
  };

  const send = async () => {
    if (!rows || validCount === 0 || busy) return;
    setBusy('sending');
    setError(null);
    try {
      const result = await service.importTopics(roundId, rows, false);
      const failed = result.items.filter((i) => i.errors.length > 0).length;
      toast.success(
        failed > 0
          ? `Đã gửi ${result.created} đề tài, bỏ qua ${failed} dòng lỗi.`
          : `Đã gửi ${result.created} đề tài.`,
      );
      await onImported();
    } catch (err: unknown) {
      setError(errorText(err, 'Không gửi được đề tài.'));
      setBusy(null);
    }
  };

  return (
    <div className="tpc-backdrop">
      <div
        ref={dialogRef}
        className="tpc-dialog tpc-dialog-import"
        role="dialog"
        aria-modal="true"
        aria-labelledby="topic-import-title"
        onKeyDown={(e) => e.key === 'Escape' && !busy && onClose()}
      >
        <h2 id="topic-import-title">Nhập đề tài từ Excel</h2>
        <p>
          Tải tệp mẫu, mỗi dòng một đề tài. Cột MSSV ghi sinh viên đã liên hệ
          giữ chỗ (có thể để trống). Dòng có lỗi, như MSSV không có trong đợt,
          sẽ bị bỏ qua.
        </p>
        <div className="tpc-import-bar">
          <button
            type="button"
            className="tpc-btn"
            onClick={() => void downloadTemplate()}
          >
            <Download size={16} aria-hidden="true" />
            Tải tệp mẫu
          </button>
          <label className="tpc-btn tpc-btn-primary" aria-disabled={!!busy}>
            <Upload size={16} aria-hidden="true" />
            {fileName ? 'Chọn tệp khác' : 'Chọn tệp Excel'}
            <input
              type="file"
              accept=".xlsx"
              className="app-visually-hidden"
              disabled={!!busy}
              onChange={(e) => void choose(e)}
            />
          </label>
          {fileName && <span className="tpc-sub">{fileName}</span>}
        </div>

        {busy === 'reading' && (
          <p role="status" className="app-muted">
            Đang kiểm tra tệp...
          </p>
        )}
        {error && (
          <p className="tpc-dialog-err" role="alert">
            {error}
          </p>
        )}

        {preview && (
          <>
            <p role="status">
              {validCount} dòng hợp lệ
              {errorCount > 0 ? `, ${errorCount} dòng lỗi sẽ bị bỏ qua` : ''}.
            </p>
            <DataTable
              minWidth={720}
              aria-label="Kết quả kiểm tra tệp"
              columns={COLUMNS}
            >
              {preview.items.map((item) => (
                <tr key={item.row}>
                  <td>{item.row}</td>
                  <td>{item.title || '(trống)'}</td>
                  <td>
                    {item.students.length === 0
                      ? '—'
                      : item.students
                          .map((s) => `${s.code} · ${s.name}`)
                          .join(', ')}
                  </td>
                  <td>
                    <div className="tpc-cell-title">
                      <span
                        className={`app-chip ${item.errors.length ? 'app-chip-error' : 'app-chip-active'}`}
                      >
                        {item.errors.length ? 'Lỗi, bỏ qua' : 'Hợp lệ'}
                      </span>
                      {item.errors.map((e) => (
                        <span key={e} className="tpc-import-err">
                          {e}
                        </span>
                      ))}
                      {item.warnings.map((w) => (
                        <span key={w} className="tpc-import-warn">
                          {w}
                        </span>
                      ))}
                    </div>
                  </td>
                </tr>
              ))}
            </DataTable>
          </>
        )}

        <div className="tpc-dialog-actions">
          <button
            type="button"
            className="tpc-btn"
            disabled={!!busy}
            onClick={onClose}
          >
            Hủy
          </button>
          <button
            type="button"
            className="tpc-btn tpc-btn-primary"
            disabled={!preview || validCount === 0 || !!busy}
            aria-busy={busy === 'sending'}
            onClick={() => void send()}
          >
            {busy === 'sending' ? 'Đang gửi...' : `Gửi ${validCount} đề tài`}
          </button>
        </div>
      </div>
    </div>
  );
};
