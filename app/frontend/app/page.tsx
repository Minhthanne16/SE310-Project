import { redirect } from 'next/navigation';

// "/" không có nội dung riêng: chuyển sang trang đăng nhập. Trang đăng nhập tự
// chuyển người đã có phiên về trang chủ theo vai trò (ROLE_HOME).
export default function RootPage() {
  redirect('/login');
}
