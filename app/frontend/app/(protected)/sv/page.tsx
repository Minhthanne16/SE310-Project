import { redirect } from 'next/navigation';
import { legacyStudentHomeTarget } from '@/features/student-home/legacyStudentTarget';

// Trang chủ Sinh viên đã bỏ (PDR-089): /sv về landing `/`; liên kết cũ /sv?dot={id} tới trang đợt.
export default async function Home({
  searchParams,
}: {
  searchParams: Promise<{ dot?: string | string[] }>;
}) {
  const { dot } = await searchParams;
  redirect(legacyStudentHomeTarget(dot));
}
