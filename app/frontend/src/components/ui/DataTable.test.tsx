import { render, screen, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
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
