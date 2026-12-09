import { Suspense } from 'react';
import { redirect } from 'next/navigation';
import { legacyGiaoVuTarget } from '@/features/navigation/legacyRedirects';
import { RoundHomePage } from '@/features/rounds/components/RoundHomePage';

// Trang chủ Giáo vụ: thẻ các đợt, việc cần xử lý. Thẻ đợt đi thẳng
// /giao-vu/dot/{id}; liên kết cũ /giao-vu?dot= chuyển hướng tới đó (PDR-079).
export default async function Home({
  searchParams,
}: {
  searchParams: Promise<{ dot?: string | string[] }>;
}) {
  const { dot } = await searchParams;
  const target = legacyGiaoVuTarget('/giao-vu', dot);
  if (target) redirect(target);
  return (
    <Suspense fallback={null}>
      <RoundHomePage />
    </Suspense>
  );
}
