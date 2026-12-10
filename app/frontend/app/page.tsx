import type { Metadata } from 'next';
import { PublicHome } from '@/features/public-home/PublicHome';

export const metadata: Metadata = { title: 'UIT-ĐKKLTN | Khám phá khóa luận' };

export default function Home() {
  return <PublicHome />;
}
