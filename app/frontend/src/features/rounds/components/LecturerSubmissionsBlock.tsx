'use client';

import React, { useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import { ChevronDown } from 'lucide-react';
import { loadFlag, loadRange } from '@/features/rounds/peopleTopics';
import {
  formatDate,
  submissionClosed,
  submissionEnd,
} from '@/features/rounds/roundUtils';
import type { RoundService } from '@/features/rounds/services/roundService';
import type { Participant, Round } from '@/types/round';
import type { Topic } from '@/types/topic';

interface LecturerSubmissionsBlockProps {
  round: Round;
  topics: Topic[];
  roundService: RoundService;
}

const FLAG_CLASS = {
  'Chưa gửi': 'app-chip-error',
  'Dưới tối thiểu': 'app-chip-pending',
  'Vượt tối đa': 'app-chip-info',
  Đủ: 'app-chip-active',
} as const;

// Ngày Việt Nam (UTC+7) của một mốc thời gian ISO.
const vietnamDate = (iso: string) =>
  formatDate(
    new Date(Date.parse(iso) + 7 * 60 * 60 * 1000).toISOString().slice(0, 10),
  );

// Khối "Theo giảng viên · số đề tài đã gửi" của tab Đề tài: chỉ tính đề tài
// giảng viên gửi; nút nhắc chỉ có khi còn đang trong hạn gửi (PDR-077).
export const LecturerSubmissionsBlock: React.FC<
  LecturerSubmissionsBlockProps
> = ({ round, topics, roundService }) => {
  const today = roundService.today;
  const published = round.topicsPublishedAt !== null;
  const closed = submissionClosed(round, today);
  const start =
    round.milestones.find((m) => m.key === 'topicSubmission')?.startDate ?? '';
  const end = submissionEnd(round);
  const submissionOpen =
    round.status === 'Đang diễn ra' &&
    !published &&
    start !== '' &&
    end !== '' &&
    today >= start &&
    today <= end;

  const [people, setPeople] = useState<Participant[] | null>(null);
  const [failed, setFailed] = useState(false);
  // null: theo mặc định (mở khi đang gửi đề tài hoặc chờ công bố).
  const [openChoice, setOpenChoice] = useState<boolean | null>(null);
  const [onlyBelow, setOnlyBelow] = useState(false);
  const [reminding, setReminding] = useState(false);
  const [reminded, setReminded] = useState(false);
  const open = openChoice ?? (round.status === 'Đang diễn ra' && !published);

  useEffect(() => {
    let cancelled = false;
    setFailed(false);
    roundService
      .listParticipants('lecturer')
      .then((list) => {
        if (!cancelled) setPeople(list);
      })
      .catch(() => {
        if (!cancelled) setFailed(true);
      });
    return () => {
      cancelled = true;
    };
  }, [roundService]);

  // Giảng viên hướng dẫn của đợt (PDR-070), ít đề tài nhất trước. Như máy chủ
  // (ReminderRules): bỏ tài khoản vô hiệu hóa và đề tài đã hủy.
  const rows = round.lecturerIds
    .filter(
      (id) =>
        round.lecturerRoles?.find((r) => r.userId === id)?.isSupervisor ?? true,
    )
    .flatMap((id) => {
      const person = people?.find((p) => p.id === id);
      if (!person || person.accountStatus === 'Vô hiệu hóa') return [];
      const sent = topics.filter(
        (t) =>
          t.supervisor.id === id &&
          t.source === 'GV công bố' &&
          t.status !== 'Đã hủy',
      );
      const last = sent
        .map((t) => t.createdAt ?? '')
        .sort()
        .at(-1);
      return [{ person, count: sent.length, last }];
    })
    .sort((a, b) => a.count - b.count);
  const min = round.lecturerLoadMin;
  const max = round.lecturerLoadMax;
  const below = rows.filter((r) => r.count < min).length;
  const shown = onlyBelow ? rows.filter((r) => r.count < min) : rows;
  const summary = `${rows.filter((r) => r.count > 0).length}/${rows.length} giảng viên đã gửi · ${rows.reduce((sum, r) => sum + r.count, 0)} đề tài · ${below} dưới tối thiểu · ${rows.filter((r) => max > 0 && r.count > max).length} vượt tối đa`;
  const range = loadRange(round);

  const closedText = submissionOpen
    ? null
    : published
      ? `Số liệu chốt tại hạn giảng viên gửi đề tài (23:59 ngày ${formatDate(end)}).`
      : closed
        ? `Đã hết hạn giảng viên gửi đề tài (23:59 ngày ${formatDate(end)}), không nhắc được nữa. Vẫn công bố được; số dưới mức chỉ là cảnh báo.`
        : null;

  const remind = async () => {
    if (reminding) return;
    setReminding(true);
    try {
      const result = await roundService.remindLecturersBelowMin(round.id);
      setReminded(true);
      toast.success(
        `Đã gửi nhắc cho ${result.sent} giảng viên dưới tối thiểu. Hạn gửi đến 23:59 ngày ${formatDate(end)}.`,
      );
    } catch (err: unknown) {
      toast.error(
        err instanceof Error && err.message
          ? err.message
          : 'Không gửi được nhắc. Thử lại sau.',
      );
    } finally {
      setReminding(false);
    }
  };

  return (
    <section className="app-card" aria-labelledby="gv-sent-title">
      <h2>
        <button
          type="button"
          className="rnd-fold"
          aria-expanded={open}
          aria-controls="gv-sent-body"
          // Tên chỉ là tiêu đề; số liệu là mô tả, không đọc dính vào tên.
          aria-labelledby="gv-sent-title"
          aria-describedby="gv-sent-summary"
          onClick={() => setOpenChoice(!open)}
        >
          <span>
            <b id="gv-sent-title">Theo giảng viên · số đề tài đã gửi</b>
            <span id="gv-sent-summary" className="rnd-meta">
              {people === null ? 'Đang tải...' : summary}
            </span>
          </span>
          <ChevronDown size={18} strokeWidth={2} aria-hidden="true" />
        </button>
      </h2>
      {open && (
        <div id="gv-sent-body" className="rnd-fold-body">
          {failed && (
            <p role="alert" className="rnd-field-err">
              Không tải được danh sách giảng viên.
            </p>
          )}
          <div className="rnd-fold-tools">
            <label className="rnd-check-label">
              <input
                type="checkbox"
                checked={onlyBelow}
                onChange={(e) => setOnlyBelow(e.target.checked)}
              />
              <span>Chỉ xem GV dưới tối thiểu ({below})</span>
            </label>
            {submissionOpen && below > 0 && (
              <button
                type="button"
                className="app-button"
                disabled={reminding || reminded}
                aria-busy={reminding}
                title={reminded ? 'Đã nhắc hôm nay.' : undefined}
                onClick={() => void remind()}
              >
                Nhắc {below} GV dưới mức
              </button>
            )}
          </div>
          {closedText && <p className="rnd-hint">{closedText}</p>}
          <div className="rnd-people-box">
            <table className="rnd-table rnd-table-people">
              <thead>
                <tr>
                  <th scope="col">Giảng viên</th>
                  <th scope="col">Đã gửi</th>
                  <th scope="col">{range ? `Mức (${range})` : 'Mức'}</th>
                  <th scope="col">Lần gửi gần nhất</th>
                </tr>
              </thead>
              <tbody>
                {shown.map(({ person, count, last }) => {
                  const flag = loadFlag(count, round);
                  const label =
                    flag === 'Chưa gửi đề tài' ? 'Chưa gửi' : (flag ?? 'Đủ');
                  return (
                    <tr key={person.id}>
                      <td>
                        <span className="rnd-person">
                          <b>{person.name}</b>
                          <span>{person.unit}</span>
                        </span>
                      </td>
                      <td>{count} đề tài</td>
                      <td>
                        <span className={`app-chip ${FLAG_CLASS[label]}`}>
                          {label}
                        </span>
                        {count < min && (
                          <span className="rnd-load-flag">
                            {' '}
                            Thiếu {min - count}
                          </span>
                        )}
                      </td>
                      <td>{last ? vietnamDate(last) : '—'}</td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
          <p className="rnd-hint">
            Chỉ tính đề tài giảng viên gửi, không tính đề tài sinh viên đề xuất.
            Mức tối thiểu và tối đa lấy theo cấu hình đợt.
          </p>
        </div>
      )}
    </section>
  );
};
