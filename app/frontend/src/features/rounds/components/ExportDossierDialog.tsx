'use client';

import React, { useId, useRef, useState } from 'react';
import Link from 'next/link';
import toast from 'react-hot-toast';
import { ApiError } from '@/api/request';
import { RoundModal } from '@/features/rounds/components/RoundModal';
import {
  confirmationCounts,
  exportDossier as defaultExport,
  saveBlob as defaultSave,
  type DossierFile,
  type DossierSection,
  type ExportBlocked,
} from '@/features/rounds/dossierExport';
import { slugify } from '@/lib/xlsx';
import type { Round } from '@/types/round';

type SheetKey = 'topics' | 'scores' | 'councils' | 'lecturers';

const SHEETS: { key: SheetKey; name: string; cols: string }[] = [
  {
    key: 'topics',
    name: 'Đề tài',
    cols: 'mỗi dòng một đề tài: mã, tên đề tài, thành viên (mã và họ tên SV1, SV2…), GVHD, GVPB, tên hội đồng, trạng thái, tên tệp bản cuối, điểm khóa luận và xếp loại của từng sinh viên.',
  },
  {
    key: 'scores',
    name: 'Điểm chi tiết',
    cols: 'mỗi dòng một sinh viên: mã đề tài, mã và tên sinh viên, điểm HD, PB, CT, TK, điểm khóa luận, xếp loại, đã công bố hay chưa.',
  },
  {
    key: 'councils',
    name: 'Hội đồng',
    cols: 'mỗi dòng một hội đồng: tên, Chủ tịch, Thư ký, ngày, giờ, phòng, số đề tài, danh sách mã đề tài.',
  },
  {
    key: 'lecturers',
    name: 'Giảng viên',
    cols: 'mỗi dòng một giảng viên trong đợt: mã, họ tên, vai trò HD/PB/HĐ (đánh dấu), số đề tài hướng dẫn, số đề tài phản biện, các hội đồng tham gia.',
  },
];

interface ExportDossierDialogProps {
  round: Round;
  onClose: () => void;
  exportFile?: (
    roundId: string,
    sections: DossierSection[],
  ) => Promise<DossierFile>;
  saveFile?: (file: DossierFile) => void;
}

// Popup "Xuất hồ sơ đợt" (PDR-079, artboard GiaoVu-DotKhoaLuan): chọn sheet và
// thư mục PDF. Điểm chi tiết và PDF chỉ xuất khi mọi đề tài đã xác nhận kết quả
// (quyết định 2026-12-06 14:41); máy chủ chặn thật bằng 409.
export const ExportDossierDialog: React.FC<ExportDossierDialogProps> = ({
  round,
  onClose,
  exportFile = defaultExport,
  saveFile = defaultSave,
}) => {
  const id = useId();
  const titleId = `${id}-title`;
  const cancelRef = useRef<HTMLButtonElement>(null);
  const counts = confirmationCounts(round.topicSummary);
  const [blocked, setBlocked] = useState<ExportBlocked | null>(null);
  const unconfirmed = blocked?.unconfirmedCount ?? counts.unconfirmed;
  // Khóa khi còn đề tài chưa xác nhận hoặc chưa có đề tài nào xác nhận (OQ-042(c)).
  const locked = blocked !== null || unconfirmed > 0 || counts.confirmed === 0;
  const [sheets, setSheets] = useState<Record<SheetKey, boolean>>({
    topics: true,
    scores: true,
    councils: true,
    lecturers: true,
  });
  const [pdf, setPdf] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const on = (key: SheetKey) => sheets[key] && !(key === 'scores' && locked);
  const pdfOn = pdf && !locked;
  const chosen = SHEETS.filter((s) => on(s.key));
  const none = chosen.length === 0 && !pdfOn;
  const ext = pdfOn ? 'zip' : 'xlsx';
  const fileName = none
    ? 'chưa chọn mục nào'
    : `ho-so-dot-${slugify(round.name) || 'dot'}.${ext}`;
  const names = chosen.map((s) => s.name).join(', ');
  const noScore =
    locked && on('topics')
      ? ' Sheet Đề tài chưa có cột điểm khóa luận và xếp loại.'
      : '';
  const description = none
    ? 'Chọn ít nhất một mục để xuất.'
    : pdfOn
      ? `Tệp .zip gồm ${chosen.length ? `ho-so-dot.xlsx (${chosen.length} sheet: ${names}) và ` : ''}thư mục tep/ với bản khóa luận cuối PDF của từng đề tài.`
      : `Tệp .xlsx có ${chosen.length} sheet: ${names}. Không chọn thư mục PDF nên tải thẳng tệp .xlsx, không nén .zip.${noScore}`;
  const reason =
    unconfirmed > 0
      ? `Còn ${unconfirmed} đề tài chưa xác nhận kết quả nên phần này đang khóa.`
      : 'Đợt chưa có đề tài nào được xác nhận kết quả nên phần này đang khóa.';
  const filterHref = `/giao-vu/dot/${encodeURIComponent(round.id)}?tab=de-tai&loc=chua-xac-nhan`;
  const lockNote = (key: string) => (
    <p id={`${id}-${key}-why`} className="rnd-dossier-why">
      {reason}{' '}
      {unconfirmed > 0 && (
        <Link className="rnd-link" href={filterHref} onClick={onClose}>
          Xem {unconfirmed} đề tài chưa xác nhận
        </Link>
      )}
    </p>
  );

  const run = async () => {
    if (none || busy) return;
    setBusy(true);
    setError(null);
    const sections: DossierSection[] = [
      ...chosen.map((s) => s.key),
      ...(pdfOn ? (['files'] as const) : []),
    ];
    try {
      const file = await exportFile(round.id, sections);
      saveFile(file);
      toast.success(`Đã tải tệp ${file.fileName} của đợt ${round.name}.`);
      onClose();
    } catch (err: unknown) {
      if (err instanceof ApiError && err.status === 409 && err.data) {
        // Dữ liệu trang cũ: hiện lại lý do và khóa phần điểm/PDF, không đóng popup.
        setBlocked(err.data as ExportBlocked);
      }
      setError(
        err instanceof Error && err.message
          ? err.message
          : 'Không xuất được hồ sơ đợt.',
      );
    } finally {
      setBusy(false);
    }
  };

  return (
    <RoundModal
      titleId={titleId}
      size="md"
      busy={busy}
      onClose={onClose}
      initialFocusRef={cancelRef}
    >
      <h2 id={titleId}>Xuất hồ sơ đợt {round.name}</h2>
      <p className="rnd-modal-text">
        Chọn phần cần xuất. Điểm và báo cáo cuối kỳ chỉ xuất khi mọi đề tài của
        đợt đã xác nhận kết quả.
      </p>
      <fieldset className="rnd-dossier-options">
        <legend>Nội dung xuất</legend>
        {SHEETS.map((s) => {
          const lock = s.key === 'scores' && locked;
          return (
            <div key={s.key}>
              <label
                className={`rnd-dossier-option${lock ? ' is-locked' : ''}`}
              >
                <input
                  type="checkbox"
                  checked={on(s.key)}
                  disabled={lock || busy}
                  aria-describedby={lock ? `${id}-scores-why` : undefined}
                  onChange={(e) =>
                    setSheets((cur) => ({ ...cur, [s.key]: e.target.checked }))
                  }
                />
                <span>
                  <b>Sheet {s.name}</b>
                  <span>{s.cols}</span>
                </span>
              </label>
              {lock && lockNote('scores')}
            </div>
          );
        })}
        <div>
          <label className={`rnd-dossier-option${locked ? ' is-locked' : ''}`}>
            <input
              type="checkbox"
              checked={pdfOn}
              disabled={locked || busy}
              aria-describedby={locked ? `${id}-pdf-why` : undefined}
              onChange={(e) => setPdf(e.target.checked)}
            />
            <span>
              <b>Thư mục PDF bản khóa luận cuối</b>
              <span>
                Mỗi đề tài một thư mục con (ví dụ DT-001/), chỉ chứa bản khóa
                luận cuối đã chốt dạng PDF. Đề cương và báo cáo giữa kỳ không
                đưa vào.
              </span>
            </span>
          </label>
          {locked && lockNote('pdf')}
        </div>
      </fieldset>
      <div className="rnd-dossier-file" aria-live="polite">
        <span>
          Tệp sẽ tải: <b>{fileName}</b>
        </span>
        <span>{description}</span>
      </div>
      <p
        role="note"
        className={`rnd-note ${locked ? 'rnd-note-warn' : 'rnd-note-ok'}`}
      >
        {locked
          ? `${reason.replace(' nên phần này đang khóa.', '')} nên điểm và báo cáo cuối kỳ (PDF) đang khóa. Hội đồng, Giảng viên và phần không điểm của sheet Đề tài vẫn xuất được.`
          : `Đã xác nhận hết ${counts.confirmed} đề tài có điểm: xuất được đầy đủ điểm và báo cáo cuối kỳ.`}
      </p>
      {error && (
        <p role="alert" className="rnd-note rnd-note-bad">
          {error}
        </p>
      )}
      <div className="rnd-modal-actions">
        <button
          ref={cancelRef}
          type="button"
          className="app-button"
          disabled={busy}
          onClick={onClose}
        >
          Hủy
        </button>
        <button
          type="button"
          className="app-button app-button-primary"
          disabled={none || busy}
          aria-busy={busy}
          onClick={() => void run()}
        >
          {busy
            ? 'Đang xuất…'
            : none
              ? 'Chọn ít nhất một mục'
              : `Tải tệp .${ext}`}
        </button>
      </div>
    </RoundModal>
  );
};
