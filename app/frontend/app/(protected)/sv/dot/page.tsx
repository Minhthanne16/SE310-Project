import { StudentLegacyRedirect } from '@/features/student-home/StudentLegacyRedirect';

// /sv/dot (không kèm id): chuyển tới đợt hiện tại của Sinh viên, không có thì về trang chủ.
export default function Page() {
  return <StudentLegacyRedirect kind="dot" />;
}
