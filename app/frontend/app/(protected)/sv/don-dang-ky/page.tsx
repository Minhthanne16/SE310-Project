import { StudentLegacyRedirect } from '@/features/student-home/StudentLegacyRedirect';

// Route đã bỏ (PDR-089): chuyển tới trang đợt hoặc không gian đề tài.
export default function Page() {
  return <StudentLegacyRedirect kind="don-dang-ky" />;
}
