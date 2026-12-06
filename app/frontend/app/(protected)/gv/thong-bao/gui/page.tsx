import { redirect } from 'next/navigation';

// Route đã bỏ (PDR-079, P7): Giảng viên gửi thông báo ở tab Thông báo của trang
// đợt /gv/dot/{id}; không biết đợt nên về Trang chủ.
export default function Page() {
  redirect('/gv');
}
