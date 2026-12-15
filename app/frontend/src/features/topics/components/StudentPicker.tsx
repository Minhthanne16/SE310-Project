'use client';

import React, { useEffect, useId, useState } from 'react';
import { X } from 'lucide-react';
import { effectiveMaxGroupSize } from '@/features/rounds/roundUtils';
import {
  STUDENT_STATE_LABEL,
  roundStudentService as defaultService,
  type RoundStudentService,
  type RoundStudentStatus,
} from '@/features/rounds/services/roundStudentService';

export interface PickedStudent {
  id: string;
  code: string;
  name: string;
  // Đã xác nhận giữ chỗ thì không gỡ được (máy chủ trả 409).
  locked?: boolean;
  // Đang được giữ chỗ ở đề tài khác: chọn được, kèm cảnh báo.
  warn?: boolean;
}

interface StudentPickerProps {
  roundId: string;
  maxGroupSize: number;
  value: PickedStudent[];
  onChange: (next: PickedStudent[]) => void;
  disabled?: boolean;
  service?: RoundStudentService;
}

const STATE_CHIP: Record<string, string> = {
  NoGroup: 'app-chip-active',
  Reserved: 'app-chip-pending',
  InGroup: 'app-chip-disabled',
};

// Ô chọn Sinh viên giữ chỗ khi gửi đề tài (PDR-068, PDR-079 P9d): tìm theo mã/tên
// trong Sinh viên của đợt; Chưa có nhóm chọn được, Đang được giữ chỗ ở đề tài khác
// chọn được kèm cảnh báo, Đã có nhóm không chọn được; tối đa số SV mỗi nhóm.
export const StudentPicker: React.FC<StudentPickerProps> = ({
  roundId,
  maxGroupSize,
  value,
  onChange,
  disabled = false,
  service = defaultService,
}) => {
  const id = useId();
  const [query, setQuery] = useState('');
  const [results, setResults] = useState<RoundStudentStatus[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const effectiveLimit = effectiveMaxGroupSize(maxGroupSize);
  const full = value.length >= effectiveLimit;

  useEffect(() => {
    const text = query.trim();
    setResults(null); // kết quả của từ khóa/đợt cũ không được chọn tiếp
    if (!text) {
      setError(null);
      return;
    }
    let cancelled = false;
    const timer = setTimeout(() => {
      service
        .list(roundId, { search: text, limit: 8 })
        .then((board) => {
          if (!cancelled) {
            setError(null);
            setResults(board.items);
          }
        })
        .catch((err: unknown) => {
          if (!cancelled) {
            setResults(null);
            setError(
              err instanceof Error && err.message
                ? err.message
                : 'Không tìm được sinh viên.',
            );
          }
        });
    }, 250);
    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [query, roundId, service]);

  const pick = (s: RoundStudentStatus) => {
    if (full || s.state === 'InGroup' || value.some((v) => v.id === s.id))
      return;
    onChange([
      ...value,
      { id: s.id, code: s.code, name: s.name, warn: s.state === 'Reserved' },
    ]);
    setQuery('');
    setResults(null);
  };

  return (
    <div className="tpc-form-field">
      <label htmlFor={`${id}-q`}>
        Sinh viên giữ chỗ ({value.length}/{effectiveLimit})
      </label>
      <p className="app-muted" id={`${id}-hint`}>
        Chỉ gợi ý sinh viên của đợt. Sinh viên được chọn phải xác nhận giữ chỗ
        trong thời gian đăng ký.
      </p>
      {value.length > 0 && (
        <ul className="tpc-picked" aria-label="Sinh viên đã chọn">
          {value.map((s) => (
            <li key={s.id} className="app-chip tpc-picked-chip">
              {s.name} · {s.code}
              {s.locked ? (
                <span className="app-muted"> · đã xác nhận</span>
              ) : (
                <button
                  type="button"
                  className="tpc-picked-remove"
                  aria-label={`Bỏ ${s.name}`}
                  disabled={disabled}
                  onClick={() => onChange(value.filter((v) => v.id !== s.id))}
                >
                  <X size={14} aria-hidden="true" />
                </button>
              )}
              {s.warn && (
                <span className="tpc-picked-warn">
                  {' '}
                  · đang được giữ chỗ ở đề tài khác
                </span>
              )}
            </li>
          ))}
        </ul>
      )}
      <input
        id={`${id}-q`}
        type="search"
        placeholder={
          full
            ? 'Đã đủ số sinh viên của nhóm'
            : 'Tìm theo mã hoặc tên sinh viên'
        }
        value={query}
        disabled={disabled || full}
        aria-describedby={`${id}-hint`}
        onChange={(e) => setQuery(e.target.value)}
      />
      {error && (
        <p className="tpc-form-error" role="alert">
          {error}
        </p>
      )}
      {results && (
        <ul className="tpc-suggest" aria-label="Gợi ý sinh viên">
          {results.length === 0 && (
            <li className="app-muted">Không có sinh viên nào khớp.</li>
          )}
          {results.map((s) => {
            const blocked = s.state === 'InGroup';
            const chosen = value.some((v) => v.id === s.id);
            return (
              <li key={s.id}>
                <button
                  type="button"
                  className="tpc-suggest-item"
                  disabled={blocked || chosen || full || disabled}
                  aria-label={`Chọn ${s.name} ${s.code}${s.state === 'Reserved' ? ', đang được giữ chỗ ở đề tài khác' : ''}`}
                  onClick={() => pick(s)}
                >
                  <span>
                    <b>{s.name}</b> · {s.code}
                  </span>
                  <span className={`app-chip ${STATE_CHIP[s.state] ?? ''}`}>
                    {s.state === 'Reserved'
                      ? 'Đang được giữ chỗ ở đề tài khác'
                      : STUDENT_STATE_LABEL[s.state]}
                  </span>
                </button>
              </li>
            );
          })}
        </ul>
      )}
    </div>
  );
};
