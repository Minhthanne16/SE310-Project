import type { Metadata } from 'next';
import { SendNoticePage } from '@/features/notices/components/SendNoticePage';

export const metadata: Metadata = {
  title: 'Gửi thông báo · QLKLTN',
};

export default function Page() {
  return <SendNoticePage staff={false} />;
}
