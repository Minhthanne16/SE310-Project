import React from 'react';
import { Skeleton } from './Skeleton';

export interface DataTableColumn {
  key: string;
  header: React.ReactNode;
  // Độ rộng cột (vd '160px', '30%'). Cột không có độ rộng chia phần còn lại.
  width?: string;
  align?: 'start' | 'center' | 'end';
  // Ẩn tiêu đề khỏi mắt nhưng giữ cho trình đọc màn hình (cột thao tác).
  hideHeader?: boolean;
}

interface DataTableProps {
  columns: DataTableColumn[];
  // Các hàng <tr> của tbody. Ô trong hàng dùng cùng thứ tự với columns.
  children: React.ReactNode;
  'aria-label'?: string;
  // Độ rộng tối thiểu của bảng; màn hẹp thì cuộn ngang.
  minWidth?: number;
  // false khi trang đã tự bọc khung viền quanh bảng.
  framed?: boolean;
  className?: string;
  // Đang tải: hiện các hàng giữ chỗ thay cho children.
  loading?: boolean;
  // Lời thông báo cho trình đọc màn hình khi đang tải (vùng role="status", ẩn khỏi mắt).
  loadingLabel?: string;
  // Lỗi tải: hiện thông báo (role="alert") và nút Thử lại nếu có onRetry.
  error?: string | null;
  onRetry?: () => void;
  // Không có hàng nào: hiện trạng thái trống thay cho tbody rỗng.
  empty?: { title: string; description?: string };
}

const SKELETON_ROWS = 5;

// Bảng dùng chung: bọc cuộn ngang, viền, tiêu đề, độ rộng cột cố định và căn
// giữa theo chiều dọc để checkbox, chip, select và nút nằm cùng một trục.
export const DataTable: React.FC<DataTableProps> = ({
  columns,
  children,
  className = '',
  minWidth,
  framed = true,
  loading = false,
  loadingLabel,
  error = null,
  onRetry,
  empty,
  ...rest
}) => {
  const hasRows = React.Children.toArray(children).length > 0;
  const message = error ? (
    <div className="data-table-state" role="alert">
      <p>{error}</p>
      {onRetry && (
        <button type="button" className="app-button" onClick={onRetry}>
          Thử lại
        </button>
      )}
    </div>
  ) : !loading && !hasRows && empty ? (
    <div className="data-table-state">
      <strong>{empty.title}</strong>
      {empty.description && <p>{empty.description}</p>}
    </div>
  ) : null;
  const fixed = columns.some((c) => c.width);
  const lastEnd = columns[columns.length - 1]?.align === 'end';
  return (
    <div
      className={framed ? 'app-table-scroll' : 'data-table-bare'}
      role={rest['aria-label'] ? 'region' : undefined}
      aria-label={rest['aria-label']}
      aria-busy={loading || undefined}
    >
      <table
        className={`app-table data-table ${fixed ? 'data-table-fixed' : ''} ${lastEnd ? 'data-table-last-end' : ''} ${className}`.trim()}
        aria-label={rest['aria-label']}
        style={minWidth ? { minWidth } : undefined}
      >
        {fixed && (
          <colgroup>
            {columns.map((c) => (
              <col
                key={c.key}
                style={c.width ? { width: c.width } : undefined}
              />
            ))}
          </colgroup>
        )}
        <thead>
          <tr>
            {columns.map((c) => (
              <th
                key={c.key}
                scope="col"
                className={c.align ? `data-table-${c.align}` : undefined}
              >
                {c.hideHeader ? (
                  <span className="app-visually-hidden">{c.header}</span>
                ) : (
                  c.header
                )}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {loading
            ? Array.from({ length: SKELETON_ROWS }, (_, row) => (
                <tr key={row} className="data-table-skeleton-row">
                  {columns.map((c) => (
                    <td key={c.key}>
                      <Skeleton />
                    </td>
                  ))}
                </tr>
              ))
            : error
              ? null
              : children}
        </tbody>
      </table>
      {loading && loadingLabel && (
        <span role="status" className="app-visually-hidden">
          {loadingLabel}
        </span>
      )}
      {!loading && message}
    </div>
  );
};
