import { redirect } from 'next/navigation';
import { legacyGiaoVuTarget } from '@/features/navigation/legacyRedirects';

// Route đã bỏ (PDR-079): chuyển sang tab Đề tài của trang đợt.
export default async function Page({
  searchParams,
}: {
  searchParams: Promise<{ dot?: string | string[] }>;
}) {
  const { dot } = await searchParams;
  redirect(legacyGiaoVuTarget('/giao-vu/ket-qua', dot) ?? '/giao-vu');
}
