import { Suspense } from 'react';
import { StudentRoundPage } from '@/features/rounds/components/StudentRoundPage';

// Trang đợt của Sinh viên (PDR-089).
export default async function Page({
  params,
}: Readonly<{ params: Promise<{ id: string }> }>) {
  const { id } = await params;
  return (
    <Suspense fallback={null}>
      <StudentRoundPage roundId={id} />
    </Suspense>
  );
}
