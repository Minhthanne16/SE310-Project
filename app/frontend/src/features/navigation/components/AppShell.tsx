'use client';

import React, { useCallback, useEffect, useRef, useState } from 'react';
import { usePathname, useRouter } from 'next/navigation';
import toast from 'react-hot-toast';
import { AlertCircle, Menu, X } from 'lucide-react';
import { ROLE_HOME } from '@/features/auth/roles';
import { AppToaster } from '@/components/ui/AppToaster';
import type { AuthService } from '@/features/auth/services/authService';
import {
  SessionProvider,
  useSession,
} from '@/features/auth/session/SessionProvider';
import {
  ROLE_MENUS,
  findNavItem,
  studentMenu,
} from '@/features/navigation/menuConfig';
import {
  StudentContextProvider,
  useOptionalStudentContext,
} from '@/features/student-home/StudentContextProvider';
import type { StudentContextDeps } from '@/features/student-home/studentContextData';
import type { UserRole } from '@/types/auth';
import { loadDemoClock, startDemoClockSync } from '@/lib/demoClock';
import { DemoClockBar, useDemoClock } from './DemoClockBar';
import { NotificationBell } from './NotificationBell';
import { Sidebar } from './Sidebar';
import { TopbarSlotContext, useTopbarSlotValue } from './TopbarSlot';

interface AppShellProps {
  // Khu vực của route (/sv, /gv, /giao-vu). Bỏ trống với trang dùng chung.
  area?: UserRole;
  authService?: AuthService;
  // Chỉ để test: nguồn dữ liệu đợt và đề tài của Sinh viên cho menu.
  studentDeps?: StudentContextDeps;
  children: React.ReactNode;
}

const SIDEBAR_ID = 'app-sidebar';

// Điều hướng phía client chỉ để trải nghiệm đúng vai trò; quyền thật vẫn do
// backend kiểm tra ở từng API.
const ShellContent: React.FC<
  Omit<AppShellProps, 'authService' | 'studentDeps'>
> = ({ area, children }) => {
  const { session, refresh, logout } = useSession();
  const studentContext = useOptionalStudentContext();
  const router = useRouter();
  const pathname = usePathname() ?? '';
  const [menuOpen, setMenuOpen] = useState(false);
  const menuButtonRef = useRef<HTMLButtonElement>(null);
  const [loggingOut, setLoggingOut] = useState(false);
  const [slotElement, setSlotElement] = useState<HTMLElement | null>(null);
  const [slotUsers, setSlotUsers] = useState(0);
  const registerSlot = useCallback(
    (delta: 1 | -1) => setSlotUsers((n) => Math.max(0, n + delta)),
    [],
  );
  const slot = useTopbarSlotValue(slotElement, registerSlot);

  // Giờ giả lập (chỉ dev): nạp một lần; khi nạp xong các trang con dựng lại để lấy đúng "hôm nay".
  const demoClock = useDemoClock();
  useEffect(() => {
    void loadDemoClock();
    // Tab hoặc máy khác đổi ngày giả thì trang này tải lại để nhảy theo.
    return startDemoClockSync(() => window.location.reload());
  }, []);

  const user = session.status === 'authenticated' ? session.user : null;
  const wrongArea = !!user && !!area && user.role !== area;
  const blocked = !!user && (user.mustChangePassword || wrongArea);

  useEffect(() => {
    if (session.status === 'unauthenticated') router.replace('/login');
    else if (user?.mustChangePassword) router.replace('/login');
    else if (user && wrongArea) router.replace(ROLE_HOME[user.role]);
  }, [session.status, user, wrongArea, router]);

  useEffect(() => setMenuOpen(false), [pathname]);

  useEffect(() => {
    if (!menuOpen) return;
    const sidebar = document.getElementById(SIDEBAR_ID);
    if (!sidebar) return;

    const previousOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    const focusable = () =>
      Array.from(
        sidebar.querySelectorAll<HTMLElement>(
          'a[href], button:not([disabled])',
        ),
      );
    focusable()[0]?.focus();

    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault();
        setMenuOpen(false);
        menuButtonRef.current?.focus();
        return;
      }
      if (event.key !== 'Tab') return;
      const items = focusable();
      if (items.length === 0) return;
      const first = items[0];
      const last = items[items.length - 1];
      if (event.shiftKey && document.activeElement === first) {
        event.preventDefault();
        last.focus();
      } else if (
        !sidebar.contains(document.activeElement) ||
        (!event.shiftKey && document.activeElement === last)
      ) {
        event.preventDefault();
        first.focus();
      }
    };
    const onResize = () => {
      if (window.innerWidth > 900) setMenuOpen(false);
    };
    document.addEventListener('keydown', onKeyDown);
    window.addEventListener('resize', onResize);
    return () => {
      document.body.style.overflow = previousOverflow;
      document.removeEventListener('keydown', onKeyDown);
      window.removeEventListener('resize', onResize);
    };
  }, [menuOpen]);

  const handleLogout = async () => {
    setLoggingOut(true);
    try {
      await logout();
    } catch {
      toast.error('Không đăng xuất được. Kiểm tra kết nối rồi thử lại.');
    } finally {
      setLoggingOut(false);
    }
  };

  if (session.status === 'error') {
    return (
      <div className="app-gate" role="alert">
        <AlertCircle size={24} aria-hidden="true" />
        <p>Không kiểm tra được phiên đăng nhập: {session.message}</p>
        <button
          type="button"
          className="app-button"
          onClick={() => void refresh()}
        >
          Thử lại
        </button>
      </div>
    );
  }

  // Chưa có phiên hợp lệ hoặc đang chuyển hướng: không hiện menu nào.
  if (!user || blocked) {
    return (
      <div className="app-gate" role="status" aria-live="polite">
        <span className="app-spinner" aria-hidden="true" />
        <p>Đang kiểm tra phiên đăng nhập...</p>
      </div>
    );
  }

  // Sinh viên: menu theo đợt và đề tài của nhóm (đang tải thì chưa có mục nào).
  const sections =
    user.role === 'Student'
      ? studentMenu(studentContext?.state.data ?? null)
      : ROLE_MENUS[user.role];
  const current = findNavItem(sections, pathname);
  const home = ROLE_HOME[user.role];
  const title =
    pathname === home
      ? 'Trang chủ · các đợt khóa luận của bạn'
      : (current?.label ?? (pathname === '/ho-so' ? 'Hồ sơ cá nhân' : ''));

  return (
    <div className="app-shell">
      <Sidebar
        id={SIDEBAR_ID}
        user={user}
        pathname={pathname}
        sections={sections}
        open={menuOpen}
        loggingOut={loggingOut}
        onNavigate={() => setMenuOpen(false)}
        onLogout={() => void handleLogout()}
      />
      {menuOpen && (
        <div
          className="app-backdrop"
          aria-hidden="true"
          onClick={() => {
            setMenuOpen(false);
            menuButtonRef.current?.focus();
          }}
        />
      )}
      <div className="app-main">
        <header className="app-topbar">
          <div className="app-topbar-left">
            <button
              ref={menuButtonRef}
              type="button"
              className="app-menu-toggle"
              aria-controls={SIDEBAR_ID}
              aria-expanded={menuOpen}
              aria-label={menuOpen ? 'Đóng menu' : 'Mở menu'}
              onClick={() => setMenuOpen((v) => !v)}
            >
              {menuOpen ? <X size={20} /> : <Menu size={20} />}
            </button>
            {slotUsers === 0 && (
              <span className="app-topbar-title">{title}</span>
            )}
            <div className="app-topbar-slot" ref={setSlotElement} />
          </div>
          <div className="app-topbar-right">
            <NotificationBell />
          </div>
        </header>
        <DemoClockBar />
        <TopbarSlotContext.Provider value={slot}>
          <main
            key={demoClock ? `demo-${demoClock.date ?? 'real'}` : 'real-time'}
            className="app-content"
          >
            {children}
          </main>
        </TopbarSlotContext.Provider>
      </div>
      <AppToaster />
    </div>
  );
};

// Sinh viên đăng nhập hợp lệ trong khu vực của mình thì bọc ngữ cảnh đợt/đề tài cho menu và các trang con.
const StudentScope: React.FC<{
  area?: UserRole;
  deps?: StudentContextDeps;
  children: React.ReactNode;
}> = ({ area, deps, children }) => {
  const { session } = useSession();
  const active =
    session.status === 'authenticated' &&
    session.user.role === 'Student' &&
    !session.user.mustChangePassword &&
    (!area || area === 'Student');
  return active ? (
    <StudentContextProvider deps={deps}>{children}</StudentContextProvider>
  ) : (
    <>{children}</>
  );
};

export const AppShell: React.FC<AppShellProps> = ({
  authService,
  studentDeps,
  ...props
}) => (
  <SessionProvider authService={authService}>
    <StudentScope area={props.area} deps={studentDeps}>
      <ShellContent {...props} />
    </StudentScope>
  </SessionProvider>
);
