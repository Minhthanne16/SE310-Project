import { redirect } from 'next/navigation';

// Route đã bỏ (PDR-079, P8; OQ-041(g): tạm): chuyển tới Đề tài đang hướng dẫn.
export default function Page() {
  redirect('/gv/dang-huong-dan');
}
