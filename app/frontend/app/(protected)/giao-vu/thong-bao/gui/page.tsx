import { redirect } from 'next/navigation';
import { legacyGiaoVuTarget } from '@/features/navigation/legacyRedirects';

// Route đã bỏ (PDR-079): chuyển sang tab Thông báo của trang đợt (P5).
export default async function Page({
  searchParams,
}: {
  searchParams: Promise<{ dot?: string | string[] }>;
}) {
  const { dot } = await searchParams;
  redirect(legacyGiaoVuTarget('/giao-vu/thong-bao/gui', dot) ?? '/giao-vu');
}
