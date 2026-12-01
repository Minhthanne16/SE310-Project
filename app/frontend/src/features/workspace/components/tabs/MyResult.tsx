'use client';

import React, { useCallback, useEffect, useState } from 'react';
import type { MyResultService } from '@/features/scores/services/resultService';
import { formatScore } from '@/features/scores/scoreSheet';
import type { MyResultDto } from '@/types/topic';

type State =
  | { kind: 'loading' }
  | { kind: 'error'; message: string }
  | { kind: 'ready'; data: MyResultDto };

// Điểm của chính sinh viên sau khi Giáo vụ công bố (BUSINESS_RULES, DESIGN/03 Không gian đề tài).
export const MyResult: React.FC<{
  topicId: string;
  service: MyResultService;
}> = ({ topicId, service }) => {
  const [state, setState] = useState<State>({ kind: 'loading' });

  const load = useCallback(async () => {
    setState({ kind: 'loading' });
    try {
      setState({ kind: 'ready', data: await service.mine(topicId) });
    } catch (err: unknown) {
      setState({
        kind: 'error',
        message:
          err instanceof Error && err.message
            ? err.message
            : 'Không tải được kết quả.',
      });
    }
  }, [service, topicId]);

  useEffect(() => {
    void load();
  }, [load]);

  if (state.kind === 'loading') return <p role="status">Đang tải kết quả...</p>;
  if (state.kind === 'error')
    return (
      <div role="alert">
        <p>{state.message}</p>
        <button
          type="button"
          className="app-button app-button-small"
          onClick={() => void load()}
        >
          Thử lại
        </button>
      </div>
    );

  const result = state.data.result;
  if (!result) return <p>Điểm hiển thị sau khi giáo vụ công bố kết quả.</p>;

  const rows: [string, string][] = [
    ['Hướng dẫn', formatScore(result.supervisor)],
    ['Phản biện', formatScore(result.reviewer)],
    ['Chủ tịch hội đồng', formatScore(result.chair)],
    ['Thư ký hội đồng', formatScore(result.secretary)],
    ['Điểm khóa luận', formatScore(result.total)],
    ['Xếp loại', result.grade ?? '—'],
  ];
  return (
    <div className="app-table-scroll">
      <table className="app-table">
        <caption className="app-visually-hidden">Kết quả của bạn</caption>
        <tbody>
          {rows.map(([label, value]) => (
            <tr key={label}>
              <th scope="row">{label}</th>
              <td className="scr-num">{value}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
};
