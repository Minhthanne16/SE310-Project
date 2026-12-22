import {
  BarChart3,
  BookOpen,
  CalendarRange,
  ClipboardList,
  FileSearch,
  FolderOpen,
  House,
  Inbox,
  Presentation,
  Users,
  type LucideIcon,
} from 'lucide-react';
import type { StudentContextData } from '@/features/student-home/studentContextData';
import type { UserRole } from '@/types/auth';

export interface NavItem {
  href: string;
  label: string;
  icon: LucideIcon;
  // Tiền tố đường dẫn cũng làm mục này sáng (ví dụ trang đợt có id đổi theo đợt).
  match?: string[];
}

export interface NavSection {
  // Nhãn nhóm menu (chữ hoa 11px); không có nhãn với menu một nhóm.
  title?: string;
  items: NavItem[];
}

// Menu theo vai trò, theo docs/DESIGN/02-thiet-ke-dung-chung.md và route gợi ý
// trong 01-sitemap.md. Giáo vụ theo canvas TrangChu (PDR-079): phản biện, hội
// đồng, kết quả, thông báo nằm trong trang đợt /giao-vu/dot/{id}. Ẩn menu không phải phân quyền; quyền kiểm tra ở backend.
export const ROLE_MENUS: Record<UserRole, NavSection[]> = {
  // Menu Sinh viên phụ thuộc đợt và đề tài của nhóm nên dựng bằng studentMenu (PDR-089).
  Student: [],
  Lecturer: [
    {
      title: 'Đề tài',
      items: [
        { href: '/gv', label: 'Trang chủ', icon: House },
        {
          href: '/gv/dang-huong-dan',
          label: 'Đề tài đang hướng dẫn',
          icon: BookOpen,
        },
        { href: '/gv/de-xuat', label: 'Đề xuất từ SV', icon: Inbox },
      ],
    },
    {
      // PDR-079 (P8), canvas TrangChu: bỏ "Đề tài của tôi", "Lịch sử đề tài", "Hướng dẫn".
      title: 'Đánh giá',
      items: [
        { href: '/gv/phan-bien', label: 'Phản biện', icon: FileSearch },
        { href: '/gv/hoi-dong', label: 'Hội đồng', icon: Presentation },
      ],
    },
  ],
  AcademicAffairs: [
    {
      title: 'Quản lý',
      items: [
        { href: '/giao-vu', label: 'Trang chủ', icon: House },
        { href: '/giao-vu/dot', label: 'Đợt khóa luận', icon: CalendarRange },
        {
          href: '/giao-vu/phieu-danh-gia',
          label: 'Phiếu đánh giá',
          icon: ClipboardList,
        },
        { href: '/giao-vu/nguoi-dung', label: 'Người dùng', icon: Users },
        { href: '/giao-vu/de-tai', label: 'Đề tài', icon: BookOpen },
      ],
    },
    {
      title: 'Báo cáo',
      items: [
        { href: '/giao-vu/thong-ke', label: 'Thống kê', icon: BarChart3 },
      ],
    },
  ],
};

// PDR-089: chỉ "Đợt khóa luận" (khi có đợt) và "Không gian đề tài" (khi nhóm có đề tài dùng được).
export function studentMenu(
  context: Pick<StudentContextData, 'current' | 'topic'> | null,
): NavSection[] {
  const items: NavItem[] = [];
  if (context?.current)
    items.push({
      href: `/sv/dot/${context.current.id}`,
      label: 'Đợt khóa luận',
      icon: CalendarRange,
      match: ['/sv/dot', '/sv/dang-ky'],
    });
  if (context?.topic)
    items.push({
      href: `/de-tai/${context.topic.id}`,
      label: 'Không gian đề tài',
      icon: FolderOpen,
    });
  return items.length ? [{ title: 'Khóa luận', items }] : [];
}

const underPrefix = (pathname: string, prefix: string) =>
  pathname === prefix || pathname.startsWith(`${prefix}/`);

// Trang chủ khớp chính xác; mục khác khớp cả màn con (ví dụ chi tiết đề tài).
export function isNavItemActive(
  item: NavItem,
  pathname: string,
  homeHref: string,
): boolean {
  if (item.href === homeHref) return pathname === homeHref;
  return (
    underPrefix(pathname, item.href) ||
    (item.match?.some((prefix) => underPrefix(pathname, prefix)) ?? false)
  );
}

export function findNavItem(
  sections: NavSection[],
  pathname: string,
): NavItem | undefined {
  const items = sections.flatMap((section) => section.items);
  return (
    items.find((item) => item.href === pathname) ??
    items.find((item) => item.match?.some((p) => underPrefix(pathname, p)))
  );
}
