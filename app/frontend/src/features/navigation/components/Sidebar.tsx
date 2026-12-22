'use client';

import React from 'react';
import Link from 'next/link';
import Image from 'next/image';
import { ROLE_HOME } from '@/features/auth/roles';
import {
  ROLE_MENUS,
  isNavItemActive,
  type NavSection,
} from '@/features/navigation/menuConfig';
import type { CurrentUser } from '@/types/auth';
import { AccountMenu } from './AccountMenu';

interface SidebarProps {
  id?: string;
  user: CurrentUser;
  pathname: string;
  // Menu của người dùng; bỏ trống thì dùng menu tĩnh theo vai trò (Sinh viên truyền menu động).
  sections?: NavSection[];
  open?: boolean;
  loggingOut?: boolean;
  onNavigate?: () => void;
  onLogout: () => void;
}

// Menu dựng từ vai trò của người dùng đã xác thực (user.role), không nhận vai
// trò từ URL hay input, nên không thể đổi sang menu của vai trò khác.
export const Sidebar: React.FC<SidebarProps> = ({
  id,
  user,
  pathname,
  sections,
  open = false,
  loggingOut,
  onNavigate,
  onLogout,
}) => {
  const home = ROLE_HOME[user.role];
  return (
    <aside
      id={id}
      className={`app-sidebar${open ? ' is-open' : ''}`}
      role={open ? 'dialog' : undefined}
      aria-modal={open ? 'true' : undefined}
      aria-label={open ? 'Menu điều hướng' : undefined}
    >
      <Link href={home} className="app-logo" onClick={onNavigate}>
        <Image src="/uit-mark.png" alt="" width={320} height={182} />
        QLKLTN
      </Link>

      <nav className="app-nav" aria-label="Điều hướng chính">
        {(sections ?? ROLE_MENUS[user.role]).map((section, index) => (
          <div className="app-nav-section" key={section.title ?? index}>
            {section.title && <p className="app-nav-title">{section.title}</p>}
            <ul>
              {section.items.map((item) => {
                const active = isNavItemActive(item, pathname, home);
                const Icon = item.icon;
                return (
                  <li key={item.href}>
                    <Link
                      href={item.href}
                      className={`app-nav-item${active ? ' is-active' : ''}`}
                      aria-current={active ? 'page' : undefined}
                      onClick={onNavigate}
                    >
                      <Icon size={20} strokeWidth={1.8} aria-hidden="true" />
                      {item.label}
                    </Link>
                  </li>
                );
              })}
            </ul>
          </div>
        ))}
      </nav>

      <AccountMenu user={user} onLogout={onLogout} loggingOut={loggingOut} />
    </aside>
  );
};
