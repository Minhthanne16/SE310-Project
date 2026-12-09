import { redirect } from 'next/navigation';
import { legacyGiaoVuTarget } from '@/features/navigation/legacyRedirects';

// Route đã bỏ (PDR-079): chuyển sang tab Đánh giá của trang đợt.
export default async function Page({
  searchParams,
}: {
  searchParams: Promise<{ dot?: string | string[] }>;
}) {
  const { dot } = await searchParams;
  redirect(legacyGiaoVuTarget('/giao-vu/phan-bien', dot) ?? '/giao-vu');
}
