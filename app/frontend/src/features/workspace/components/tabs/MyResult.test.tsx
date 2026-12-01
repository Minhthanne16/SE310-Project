import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { MyResult } from '@/features/workspace/components/tabs/MyResult';

afterEach(cleanup);

it('shows the published scores of the signed-in student', async () => {
  const mine = vi.fn().mockResolvedValue({
    topicId: 't1',
    published: true,
    result: {
      supervisor: 8,
      reviewer: 8,
      chair: 5,
      secretary: 7,
      total: 7.33,
      grade: 'Khá',
    },
  });
  render(<MyResult topicId="t1" service={{ mine }} />);
  const table = await screen.findByRole('table', { name: 'Kết quả của bạn' });
  expect(table).toHaveTextContent('Điểm khóa luận');
  expect(table).toHaveTextContent('Khá');
  expect(mine).toHaveBeenCalledWith('t1');
});

it('shows no score before publication', async () => {
  const mine = vi
    .fn()
    .mockResolvedValue({ topicId: 't1', published: false, result: null });
  render(<MyResult topicId="t1" service={{ mine }} />);
  expect(
    await screen.findByText(/sau khi giáo vụ công bố/),
  ).toBeInTheDocument();
  expect(screen.queryByRole('table')).not.toBeInTheDocument();
});

it('reports a load failure and offers a retry', async () => {
  const mine = vi.fn().mockRejectedValue(new Error('Mất kết nối.'));
  render(<MyResult topicId="t1" service={{ mine }} />);
  expect(await screen.findByRole('alert')).toHaveTextContent('Mất kết nối.');
  expect(screen.getByRole('button', { name: 'Thử lại' })).toBeInTheDocument();
});
