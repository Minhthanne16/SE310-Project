import { fireEvent, render, screen, within } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { DataTable } from '@/components/ui/DataTable';

describe('DataTable', () => {
  it('renders labelled region, column headers and fixed widths', () => {
    render(
      <DataTable
        aria-label="Danh sách mẫu"
        columns={[
          { key: 'a', header: 'Tên', width: '40%' },
          { key: 'b', header: 'Thao tác', hideHeader: true, align: 'end' },
        ]}
      >
        <tr>
          <td>Mẫu 1</td>
          <td>Sửa</td>
        </tr>
      </DataTable>,
    );
    const region = screen.getByRole('region', { name: 'Danh sách mẫu' });
    const table = within(region).getByRole('table');
    expect(table).toHaveClass('data-table-fixed');
    expect(
      within(table).getByRole('columnheader', { name: 'Tên' }),
    ).toBeInTheDocument();
    expect(
      within(table).getByRole('columnheader', { name: 'Thao tác' }),
    ).toHaveClass('data-table-end');
    expect(within(table).getByText('Mẫu 1')).toBeInTheDocument();
  });
});

describe('DataTable states', () => {
  const columns = [{ key: 'a', header: 'Tên' }];

  it('shows skeleton rows and aria-busy while loading', () => {
    render(
      <DataTable aria-label="Bảng" columns={columns} loading>
        <tr>
          <td>Hàng thật</td>
        </tr>
      </DataTable>,
    );
    expect(screen.getByRole('region', { name: 'Bảng' })).toHaveAttribute(
      'aria-busy',
      'true',
    );
    expect(screen.queryByText('Hàng thật')).not.toBeInTheDocument();
  });

  it('shows the empty state when there are no rows', () => {
    render(
      <DataTable columns={columns} empty={{ title: 'Chưa có dữ liệu' }}>
        {[]}
      </DataTable>,
    );
    expect(screen.getByText('Chưa có dữ liệu')).toBeInTheDocument();
  });

  it('shows an alert with retry on error', () => {
    const onRetry = vi.fn();
    render(
      <DataTable columns={columns} error="Không tải được" onRetry={onRetry}>
        <tr>
          <td>Hàng cũ</td>
        </tr>
      </DataTable>,
    );
    expect(screen.getByRole('alert')).toHaveTextContent('Không tải được');
    expect(screen.queryByText('Hàng cũ')).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Thử lại' }));
    expect(onRetry).toHaveBeenCalledOnce();
  });
});
