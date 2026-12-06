import { Suspense } from 'react';
import { redirect } from 'next/navigation';
import { RoundHomePage } from '@/features/rounds/components/RoundHomePage';

// Trang chủ Giảng viên. Liên kết cũ /gv?dot={id} (thông báo đã gửi trước P7)
// chuyển tới trang đợt /gv/dot/{id} (PDR-079).
export default async function Home({
  searchParams,
}: {
  searchParams: Promise<{ dot?: string | string[] }>;
}) {
  const { dot } = await searchParams;
  const id = (Array.isArray(dot) ? dot[0] : dot)?.trim();
  if (id) redirect(`/gv/dot/${encodeURIComponent(id)}`);
  return (
    <Suspense fallback={null}>
      <RoundHomePage />
    </Suspense>
  );
}
