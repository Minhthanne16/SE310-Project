import React from 'react';
import type { CouncilPoolTopic } from '@/types/council';

// Đề tài của đợt chưa xếp hội đồng, kèm điều kiện xếp (artboard HoiDongPanel).
export const CouncilPool: React.FC<{
  topics: CouncilPoolTopic[];
  hint?: string;
}> = ({ topics, hint }) => (
  <div className="cnc-section">
    <h3>{`Đề tài chưa xếp hội đồng (${topics.length})`}</h3>
    {hint && <p className="cnc-hint">{hint}</p>}
    <ul className="cnc-pool">
      {topics.map((p) => (
        <li key={p.topicId} className="cnc-pool-item">
          <div className="cnc-slot-main">
            <span className="cnc-slot-title">{`${p.code} · ${p.title}`}</span>
            <span className="cnc-slot-meta">
              {`HD ${p.supervisor.name} · PB ${p.reviewer?.name ?? 'chưa phân công'} · ${p.thesisVersionCount > 0 ? `đã nộp ${p.thesisVersionCount} bản khóa luận` : 'chưa nộp khóa luận'}`}
            </span>
          </div>
          {p.eligible ? (
            <span className="app-chip app-chip-active">Đủ điều kiện</span>
          ) : (
            <span className="app-chip app-chip-pending">{p.blockedReason}</span>
          )}
        </li>
      ))}
    </ul>
  </div>
);
