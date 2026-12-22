import React from 'react';

// Khối giữ chỗ khi đang tải; ẩn khỏi trình đọc màn hình (vùng cha dùng aria-busy).
export const Skeleton: React.FC<{ className?: string }> = ({
  className = '',
}) => (
  <span className={`app-skeleton ${className}`.trim()} aria-hidden="true" />
);
