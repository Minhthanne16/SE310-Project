import React from 'react';

export interface StatCard {
  label: string;
  value: React.ReactNode;
  // Nhãn đã nói rõ nghĩa; màu chỉ nhấn thêm.
  tone?: 'info' | 'warn' | 'danger';
}

// Dãy thẻ số liệu ở đầu một mục (artboard PhanBienPanel, HoiDongPanel).
export const StatCards: React.FC<{ items: StatCard[] }> = ({ items }) => (
  <dl className="app-stats">
    {items.map((item) => (
      <div key={item.label} data-tone={item.tone}>
        <dt>{item.label}</dt>
        <dd>{item.value}</dd>
      </div>
    ))}
  </dl>
);
