'use client';

import React, { useState } from 'react';
import Link from 'next/link';
import toast from 'react-hot-toast';
import type {
  ResultOutcome,
  TopicService,
} from '@/features/topics/services/topicService';
import {
  confirmResultBlocker,
  deviationRecipients,
  formatComponentScore,
  formatScore,
  groupScoreRows,
  publishResultBlocker,
  remindDeviationBlocker,
  thesisCell,
  studentDeviations,
  studentTotal,
} from '@/features/topics/topicUtils';
import type { RoundGrading } from '@/types/round';
import type { ScoreRole, Topic } from '@/types/topic';

interface TopicResultPanelProps {
  topic: Topic;
  topicService: TopicService;
  // Hệ số và ngưỡng lệch của đợt (PDR-065).
  grading: RoundGrading;
  // Đã hết hạn chốt bản cuối (công bố không cần nhóm chốt).
  finalLockClosed: boolean;
  // Đợt đã kết thúc: chỉ xem.
  readOnly?: boolean;
  // Gọi sau khi một thao tác đổi dữ liệu để tab tải lại danh sách.
  onChanged: () => void | Promise<void>;
}

const COLUMNS: {
  role: ScoreRole;
  label: string;
  name: string;
  weight: keyof RoundGrading;
}[] = [
  { role: 'CBHD', label: 'HD', name: 'Hướng dẫn', weight: 'weightSupervisor' },
  { role: 'CBPB', label: 'PB', name: 'Phản biện', weight: 'weightReviewer' },
  { role: 'CTHĐ', label: 'CT', name: 'Chủ tịch HĐ', weight: 'weightChair' },
  { role: 'TKHĐ', label: 'TK', name: 'Thư ký HĐ', weight: 'weightSecretary' },
];

// Số cấu hình (hệ số, ngưỡng) viết kiểu Việt, không thêm số 0 thừa: 1,5 / 2.
const num = (n: number) => String(n).replace('.', ',');

// Lời nhắc theo cách xét lệch của PDR-066 và ngưỡng hiện hành của đợt (PDR-065).
export const defaultMessage = (t: Topic, grading: RoundGrading) =>
  `Kính gửi thầy/cô,
Đề tài ${t.code} “${t.title}” có điểm thành phần lệch từ ${num(grading.deviationThreshold)} điểm trở lên so với điểm khóa luận (trung bình có hệ số của đợt, chưa làm tròn). Nhờ thầy/cô xem lại phiếu và trao đổi với nhau, chỉnh phiếu nếu cần trước khi giáo vụ xác nhận kết quả.
Trân trọng,
Giáo vụ khoa`;

const errorMessage = (err: unknown) =>
  err instanceof Error && err.message ? err.message : 'Không thực hiện được.';

// Phần mở rộng ngay dưới dòng đề tài (artboard GiaoVu-DotKhoaLuan): lưới điểm
// từng sinh viên, người chấm, cờ lệch điểm và thao tác xác nhận/công bố theo
// cả nhóm đề tài (PDR-049).
export const TopicResultPanel: React.FC<TopicResultPanelProps> = ({
  topic,
  topicService,
  grading,
  finalLockClosed,
  readOnly = false,
  onChanged,
}) => {
  const [busy, setBusy] = useState(false);
  const [composing, setComposing] = useState(false);
  const [message, setMessage] = useState(() => defaultMessage(topic, grading));
  const [unconfirming, setUnconfirming] = useState(false);
  const [reason, setReason] = useState('');
  const [publishing, setPublishing] = useState(false);

  const rows = groupScoreRows(topic);
  const recipients = deviationRecipients(topic);
  const thesis = thesisCell(topic);
  const confirmWhy = confirmResultBlocker(topic);
  const publishWhy = publishResultBlocker(topic, finalLockClosed);
  const canRemind = remindDeviationBlocker(topic) === null;
  const students = topic.group.length || rows.length;

  const pairs = rows.flatMap((s) =>
    studentDeviations(s).map((d) => ({
      key: `${s.studentId}-${d.role}`,
      text: `${s.name}: ${d.role} ${formatComponentScore(
        s.scores[d.role],
      )} lệch ${formatScore(d.diff)} so với điểm khóa luận`,
    })),
  );

  const graders: { role: string; name: string | null }[] = [
    { role: 'CBHD', name: topic.supervisor.name },
    { role: 'CBPB', name: topic.reviewer?.name ?? null },
    { role: 'CTHĐ', name: topic.defense?.chair ?? null },
    { role: 'TKHĐ', name: topic.defense?.secretary ?? null },
  ];

  const run = async (
    action: () => Promise<ResultOutcome>,
    after?: () => void,
  ) => {
    if (busy) return;
    setBusy(true);
    try {
      const out = await action();
      if (out.ok) toast.success(out.message);
      else toast.error(out.message);
      if (out.ok) after?.();
      await onChanged();
    } catch (err: unknown) {
      toast.error(errorMessage(err));
    } finally {
      setBusy(false);
    }
  };

  const confirm = () =>
    run(async () => (await topicService.confirmResults([topic.id]))[0]);
  const publish = () =>
    run(
      async () => (await topicService.publishResults([topic.id]))[0],
      () => setPublishing(false),
    );
  const unconfirm = () =>
    run(
      () => topicService.unconfirmResult(topic.id, reason),
      () => {
        setUnconfirming(false);
        setReason('');
      },
    );
  const send = () =>
    run(
      async () => {
        const out = (
          await topicService.remindDeviations([topic.id], message)
        )[0];
        return out.ok
          ? {
              ...out,
              message: `Đã gửi nhắc cho ${recipients.length} giảng viên có điểm lệch.`,
            }
          : out;
      },
      () => setComposing(false),
    );

  return (
    <div className="rnd-result" aria-label={`Chi tiết kết quả ${topic.code}`}>
      <div className="rnd-result-main">
        <table className="rnd-score-grid">
          <caption className="app-visually-hidden">
            Điểm từng sinh viên của {topic.code}
          </caption>
          <thead>
            <tr>
              <th scope="col">Sinh viên</th>
              {COLUMNS.map((c) => (
                <th
                  key={c.role}
                  scope="col"
                  title={`${c.name} · hệ số ${num(grading[c.weight])}`}
                >
                  {c.label}
                </th>
              ))}
              <th scope="col">Điểm KL</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((s) => {
              const dev = new Set(studentDeviations(s).map((d) => d.role));
              const total = studentTotal(s);
              return (
                <tr key={s.studentId}>
                  <th scope="row">
                    {s.name}
                    <span className="rnd-meta">{s.code}</span>
                  </th>
                  {COLUMNS.map((c) => (
                    <td
                      key={c.role}
                      className={
                        dev.has(c.role)
                          ? 'rnd-score-dev'
                          : s.scores[c.role] === null
                            ? 'rnd-score-miss'
                            : ''
                      }
                    >
                      {formatComponentScore(s.scores[c.role])}
                      {dev.has(c.role) && (
                        <span className="app-visually-hidden"> (lệch)</span>
                      )}
                    </td>
                  ))}
                  <td>
                    <b>{formatScore(total)}</b>
                  </td>
                </tr>
              );
            })}
            {rows.length === 0 && (
              <tr>
                <td colSpan={6} className="rnd-meta">
                  Chưa có sinh viên trong nhóm.
                </td>
              </tr>
            )}
          </tbody>
        </table>

        <dl className="rnd-graders" aria-label="Người chấm">
          {graders.map((g) => (
            <div key={g.role}>
              <dt>{g.role}</dt>
              <dd className={g.name ? '' : 'rnd-cell-warn'}>
                {g.name ?? 'Chưa phân công'}
              </dd>
            </div>
          ))}
        </dl>
      </div>

      <div className="rnd-dev-box" role="group" aria-label="Cờ lệch điểm">
        <b>Cờ lệch điểm (so với điểm khóa luận, theo ngưỡng của đợt)</b>
        {pairs.length === 0 ? (
          <p>Không có điểm lệch.</p>
        ) : (
          <ul>
            {pairs.map((p) => (
              <li key={p.key}>{p.text}</li>
            ))}
          </ul>
        )}
      </div>

      <p className="rnd-result-thesis">
        Khóa luận: <b>{thesis.label}</b> · {thesis.sub}.{' '}
        <Link
          className="rnd-row-link"
          href={`/giao-vu/de-tai/${encodeURIComponent(topic.id)}`}
        >
          Mở chi tiết đề tài
        </Link>
      </p>

      {readOnly ? (
        <p className="rnd-meta">Đợt đã kết thúc nên kết quả chỉ để xem.</p>
      ) : topic.status === 'Đã hoàn tất' ? (
        <p className="rnd-meta">
          Kết quả đã công bố cho cả nhóm, chỉ để xem. Không có thao tác mở lại
          thông thường.
        </p>
      ) : topic.status === 'Đã xác nhận' ? (
        <div className="rnd-result-actions">
          {!unconfirming && !publishing && (
            <div className="rnd-result-buttons">
              <button
                type="button"
                className="rnd-btn rnd-btn-sm rnd-btn-danger-outline"
                disabled={busy}
                onClick={() => {
                  setUnconfirming(true);
                }}
              >
                Hủy xác nhận
              </button>
              <button
                type="button"
                className="rnd-btn rnd-btn-sm rnd-btn-primary"
                disabled={busy || publishWhy !== null}
                aria-describedby={
                  publishWhy ? `why-pub-${topic.id}` : undefined
                }
                onClick={() => {
                  setPublishing(true);
                }}
              >
                Công bố kết quả
              </button>
            </div>
          )}
          {publishWhy && !unconfirming && (
            <p id={`why-pub-${topic.id}`} className="rnd-why">
              {publishWhy}
            </p>
          )}
          {publishing && (
            <div
              className="rnd-inline-confirm"
              role="group"
              aria-label="Xác nhận công bố"
            >
              <p>Công bố kết quả cho {students} sinh viên của nhóm?</p>
              <button
                type="button"
                className="rnd-btn rnd-btn-sm rnd-btn-primary"
                disabled={busy}
                onClick={() => void publish()}
              >
                Công bố
              </button>
              <button
                type="button"
                className="rnd-btn rnd-btn-sm"
                onClick={() => setPublishing(false)}
              >
                Để sau
              </button>
            </div>
          )}
          {unconfirming && (
            <div
              className="rnd-inline-confirm"
              role="group"
              aria-label="Hủy xác nhận"
            >
              <label htmlFor={`un-${topic.id}`}>
                Lý do hủy xác nhận (bắt buộc, ghi vào lịch sử)
              </label>
              <textarea
                id={`un-${topic.id}`}
                rows={3}
                value={reason}
                onChange={(e) => setReason(e.target.value)}
              />
              <p className="rnd-meta">
                Cả nhóm về Đã cho điểm để giảng viên sửa phiếu rồi xác nhận lại.
              </p>
              <button
                type="button"
                className="rnd-btn rnd-btn-sm rnd-btn-danger"
                disabled={busy || reason.trim() === ''}
                onClick={() => void unconfirm()}
              >
                Hủy xác nhận kết quả
              </button>
              <button
                type="button"
                className="rnd-btn rnd-btn-sm"
                onClick={() => {
                  setUnconfirming(false);
                  setReason('');
                }}
              >
                Không hủy
              </button>
            </div>
          )}
        </div>
      ) : (
        <div className="rnd-result-actions">
          <div className="rnd-result-buttons">
            <button
              type="button"
              className="rnd-btn rnd-btn-sm rnd-btn-primary"
              disabled={busy || confirmWhy !== null}
              aria-describedby={confirmWhy ? `why-conf-${topic.id}` : undefined}
              onClick={() => void confirm()}
            >
              Xác nhận kết quả
            </button>
            {canRemind && !composing && (
              <button
                type="button"
                className="rnd-btn rnd-btn-sm"
                onClick={() => {
                  setMessage(defaultMessage(topic, grading));
                  setComposing(true);
                }}
              >
                Gửi thông báo
              </button>
            )}
          </div>
          {confirmWhy && (
            <p id={`why-conf-${topic.id}`} className="rnd-why">
              {confirmWhy}
            </p>
          )}
          {composing && (
            <div
              className="rnd-inline-confirm"
              role="group"
              aria-label="Soạn thông báo lệch điểm"
            >
              <p>
                <b>Tiêu đề:</b> [Lệch điểm] {topic.code} · đề nghị xem lại phiếu
              </p>
              <p>
                <b>Gửi đến {recipients.length} giảng viên có điểm lệch:</b>{' '}
                {recipients.join(', ')}. Không gửi cho sinh viên.
              </p>
              <label htmlFor={`msg-${topic.id}`}>Nội dung</label>
              <textarea
                id={`msg-${topic.id}`}
                rows={6}
                value={message}
                onChange={(e) => setMessage(e.target.value)}
              />
              <button
                type="button"
                className="rnd-btn rnd-btn-sm rnd-btn-primary"
                disabled={busy || message.trim() === ''}
                onClick={() => void send()}
              >
                Gửi
              </button>
              <button
                type="button"
                className="rnd-btn rnd-btn-sm"
                onClick={() => setComposing(false)}
              >
                Hủy
              </button>
            </div>
          )}
        </div>
      )}
    </div>
  );
};
