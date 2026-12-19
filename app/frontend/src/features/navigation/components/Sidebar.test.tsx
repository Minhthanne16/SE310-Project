import {
  cleanup,
  fireEvent,
  render,
  screen,
  within,
} from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ROLE_MENUS, studentMenu } from '@/features/navigation/menuConfig';
import type { CurrentUser, UserRole } from '@/types/auth';
import { Sidebar } from './Sidebar';

afterEach(cleanup);

const userWithRole = (role: UserRole): CurrentUser => ({
  id: role,
  userCode: 'X001',
  fullName: 'Nguyễn Văn An',
  email: 'a@truong.edu.vn',
  role,
  mustChangePassword: false,
});

const labels = (role: UserRole) =>
  ROLE_MENUS[role].flatMap((s) => s.items.map((i) => i.href));

const renderSidebar = (role: UserRole, pathname: string) =>
  render(
    <Sidebar
      user={userWithRole(role)}
      pathname={pathname}
      onLogout={vi.fn()}
    />,
  );

describe.each<[UserRole, string, string[]]>([
  ['Lecturer', '/gv', ['Đề tài', 'Đánh giá']],
  ['AcademicAffairs', '/giao-vu', ['Quản lý', 'Báo cáo']],
])('menu for %s', (role, home, groups) => {
  it('shows only the links of that role', () => {
    renderSidebar(role, home);
    const nav = screen.getByRole('navigation', { name: 'Điều hướng chính' });
    const hrefs = within(nav)
      .getAllByRole('link')
      .map((a) => a.getAttribute('href'));
    expect(hrefs).toEqual(labels(role));
    expect(hrefs.every((h) => h?.startsWith(home))).toBe(true);
    for (const group of groups) {
      expect(within(nav).getByText(group)).toBeInTheDocument();
    }
  });
});

describe('student menu (PDR-089)', () => {
  const round = { id: 'r1' } as never;
  const topic = { id: 't1' } as never;
  const links = (sections: ReturnType<typeof studentMenu>, path: string) => {
    render(
      <Sidebar
        user={userWithRole('Student')}
        pathname={path}
        sections={sections}
        onLogout={vi.fn()}
      />,
    );
    return within(
      screen.getByRole('navigation', { name: 'Điều hướng chính' }),
    ).queryAllByRole('link');
  };

  it('has no static items; the logo goes back to the landing page', () => {
    expect(ROLE_MENUS.Student).toEqual([]);
    expect(links([], '/sv/dot/r1')).toEqual([]);
    expect(screen.getByRole('link', { name: /QLKLTN/ })).toHaveAttribute(
      'href',
      '/',
    );
  });

  it('shows the round, and the workspace only when the group has a topic', () => {
    expect(
      studentMenu({ current: round, topic: null })
        .flatMap((s) => s.items)
        .map((i) => [i.label, i.href]),
    ).toEqual([['Đợt khóa luận', '/sv/dot/r1']]);
    expect(
      studentMenu({ current: round, topic })
        .flatMap((s) => s.items)
        .map((i) => [i.label, i.href]),
    ).toEqual([
      ['Đợt khóa luận', '/sv/dot/r1'],
      ['Không gian đề tài', '/de-tai/t1'],
    ]);
    expect(studentMenu({ current: null, topic: null })).toEqual([]);
    expect(studentMenu(null)).toEqual([]);
  });

  it('keeps "Đợt khóa luận" active on the topic list and detail pages', () => {
    const sections = studentMenu({ current: round, topic });
    const found = links(sections, '/sv/dang-ky/abc');
    expect(found[0]).toHaveAttribute('aria-current', 'page');
    expect(found[1]).not.toHaveAttribute('aria-current');
  });

  it('marks the workspace active on its sub pages', () => {
    const found = links(studentMenu({ current: round, topic }), '/de-tai/t1');
    expect(found[0]).not.toHaveAttribute('aria-current');
    expect(found[1]).toHaveAttribute('aria-current', 'page');
  });
});

it('gives AcademicAffairs only the six pages of PDR-079', () => {
  renderSidebar('AcademicAffairs', '/giao-vu');
  const nav = screen.getByRole('navigation', { name: 'Điều hướng chính' });
  expect(
    within(nav)
      .getAllByRole('link')
      .map((a) => [a.textContent, a.getAttribute('href')]),
  ).toEqual([
    ['Trang chủ', '/giao-vu'],
    ['Đợt khóa luận', '/giao-vu/dot'],
    ['Phiếu đánh giá', '/giao-vu/phieu-danh-gia'],
    ['Người dùng', '/giao-vu/nguoi-dung'],
    ['Đề tài', '/giao-vu/de-tai'],
    ['Thống kê', '/giao-vu/thong-ke'],
  ]);
});

it('marks the current page and keeps the home link exact', () => {
  renderSidebar('Lecturer', '/gv/de-xuat');
  expect(screen.getByRole('link', { name: 'Đề xuất từ SV' })).toHaveAttribute(
    'aria-current',
    'page',
  );
  expect(screen.getByRole('link', { name: 'Trang chủ' })).not.toHaveAttribute(
    'aria-current',
  );
});

it('keeps a section active on its sub pages', () => {
  renderSidebar('AcademicAffairs', '/giao-vu/dot/123');
  expect(screen.getByRole('link', { name: 'Đợt khóa luận' })).toHaveAttribute(
    'aria-current',
    'page',
  );
});

it('opens the account menu with profile and logout', () => {
  const onLogout = vi.fn();
  render(
    <Sidebar
      user={userWithRole('Student')}
      pathname="/sv/dot/r1"
      onLogout={onLogout}
    />,
  );
  const trigger = screen.getByRole('button', {
    name: 'Tài khoản: Nguyễn Văn An, Sinh viên',
  });
  expect(trigger).toHaveAttribute('aria-expanded', 'false');
  fireEvent.click(trigger);
  expect(trigger).toHaveAttribute('aria-expanded', 'true');

  const menu = screen.getByRole('menu');
  expect(
    within(menu).getByRole('menuitem', { name: 'Xem hồ sơ' }),
  ).toHaveAttribute('href', '/ho-so');
  fireEvent.click(within(menu).getByRole('menuitem', { name: 'Đăng xuất' }));
  expect(onLogout).toHaveBeenCalled();
  expect(screen.queryByRole('menu')).not.toBeInTheDocument();
});
