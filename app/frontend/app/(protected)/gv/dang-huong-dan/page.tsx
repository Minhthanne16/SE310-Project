import { Suspense } from 'react';
import type { Metadata } from 'next';
import { SupervisedTopicsPage } from '@/features/outline/components/SupervisedTopicsPage';

export const metadata: Metadata = {
  title: 'Đề tài đang hướng dẫn · QLKLTN',
};

// PDR-079 (P8): gom mọi nhóm Giảng viên đang hướng dẫn ở các chương trình và đợt.
export default function Page() {
  return (
    <Suspense fallback={null}>
      <SupervisedTopicsPage />
    </Suspense>
  );
}
