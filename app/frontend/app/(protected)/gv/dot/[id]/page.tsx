import { Suspense } from 'react';
import { LecturerRoundPage } from '@/features/rounds/components/LecturerRoundPage';

// Trang đợt của Giảng viên (PDR-079, P7).
export default async function Page({
  params,
}: Readonly<{ params: Promise<{ id: string }> }>) {
  const { id } = await params;
  return (
    <Suspense fallback={null}>
      <LecturerRoundPage roundId={id} />
    </Suspense>
  );
}
