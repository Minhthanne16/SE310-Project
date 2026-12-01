import React from 'react';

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
}

// Bảng dùng chung: bọc cuộn ngang, viền, tiêu đề, độ rộng cột cố định và căn
// giữa theo chiều dọc để checkbox, chip, select và nút nằm cùng một trục.
export const DataTable: React.FC<DataTableProps> = ({
  columns,
  children,
  className = '',
  minWidth,
  framed = true,
  ...rest
}) => {
  const fixed = columns.some((c) => c.width);
  const lastEnd = columns[columns.length - 1]?.align === 'end';
  return (
    <div
      className={framed ? 'app-table-scroll' : 'data-table-bare'}
      role={rest['aria-label'] ? 'region' : undefined}
      aria-label={rest['aria-label']}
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
        <tbody>{children}</tbody>
      </table>
    </div>
  );
};
