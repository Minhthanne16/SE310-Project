'use client';

import React, { useEffect, useMemo, useState } from 'react';
import { Search } from 'lucide-react';
import '@/features/rounds/rounds.css';
import { DataTable, type DataTableColumn } from '@/components/ui/DataTable';
import { FilterPopover, type FilterGroup } from '@/components/ui/FilterPopover';
import {
  roundMemberService as defaultService,
  type RoundMemberService,
} from '@/features/rounds/services/roundMemberService';
import type { RoundMemberLecturer, RoundMembers } from '@/types/round';

type View = 'lecturers' | 'students';

const ALL_DEPARTMENTS = '';

const LECTURER_COLUMNS: DataTableColumn[] = [
  { key: 'name', header: 'Giảng viên' },
  { key: 'department', header: 'Bộ môn' },
  { key: 'roles', header: 'Vai trò' },
];

const STUDENT_COLUMNS: DataTableColumn[] = [
  { key: 'name', header: 'Sinh viên' },
  { key: 'class', header: 'Lớp' },
];

// Tìm không phân biệt hoa thường và dấu (đ → d).
const fold = (text: string) =>
  text
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/đ/g, 'd')
    .replace(/Đ/g, 'D')
    .toLowerCase()
    .trim();

const rolesOf = (l: RoundMemberLecturer): string[] =>
  [
    l.isSupervisor && 'Hướng dẫn',
    l.isReviewer && 'Phản biện',
    l.isCommittee && 'Hội đồng',
  ].filter(Boolean) as string[];

interface RoundMembersTabProps {
  roundId: string;
  service?: RoundMemberService;
}

// Tab Thành viên của trang đợt Sinh viên (PDR-089): Giảng viên và Sinh viên cùng
// đợt trong một tab, tìm theo tên hoặc mã, lọc Giảng viên theo bộ môn.
export const RoundMembersTab: React.FC<RoundMembersTabProps> = ({
  roundId,
  service = defaultService,
}) => {
  const [members, setMembers] = useState<RoundMembers | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reload, setReload] = useState(0);
  const [view, setView] = useState<View>('lecturers');
  const [search, setSearch] = useState('');
  const [department, setDepartment] = useState(ALL_DEPARTMENTS);

  useEffect(() => {
    let cancelled = false;
    setMembers(null);
    setError(null);
    service
      .list(roundId)
      .then((result) => {
        if (!cancelled) setMembers(result);
      })
      .catch((err: unknown) => {
        if (!cancelled)
          setError(
            err instanceof Error && err.message
              ? err.message
              : 'Không tải được danh sách thành viên.',
          );
      });
    return () => {
      cancelled = true;
    };
  }, [service, roundId, reload]);

  const keyword = fold(search);
  const matches = (name: string, code: string) =>
    !keyword || fold(name).includes(keyword) || fold(code).includes(keyword);

  const departments = useMemo(
    () =>
      Array.from(
        new Set(
          (members?.lecturers ?? []).map((l) => l.department).filter(Boolean),
        ),
      ).sort((a, b) => a.localeCompare(b, 'vi')),
    [members],
  );

  const lecturers = (members?.lecturers ?? []).filter(
    (l) =>
      matches(l.name, l.code) &&
      (department === ALL_DEPARTMENTS || l.department === department),
  );
  const students = (members?.students ?? []).filter((s) =>
    matches(s.name, s.code),
  );

  const filterGroups: FilterGroup[] = [
    {
      key: 'department',
      label: 'Bộ môn',
      value: department,
      options: [
        { value: ALL_DEPARTMENTS, label: 'Tất cả bộ môn' },
        ...departments.map((d) => ({ value: d, label: d })),
      ],
    },
  ];

  if (error)
    return (
      <div role="alert" className="rnd-note rnd-note-bad">
        <p>{error}</p>
        <button
          type="button"
          className="app-button app-button-small"
          onClick={() => setReload((n) => n + 1)}
        >
          Thử lại
        </button>
      </div>
    );
  if (!members)
    return (
      <p role="status" className="app-muted">
        Đang tải thành viên...
      </p>
    );

  return (
    <section className="rnd-stack-18" aria-label="Thành viên của đợt">
      <div
        className="rnd-people-tools"
        role="search"
        aria-label="Tìm thành viên"
      >
        <div className="rnd-people-search">
          <Search size={20} aria-hidden="true" />
          <label htmlFor="sv-round-member-q" className="app-visually-hidden">
            Tìm thành viên theo tên hoặc mã
          </label>
          <input
            id="sv-round-member-q"
            type="search"
            placeholder="Tìm theo tên hoặc mã"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
        </div>
        {view === 'lecturers' && departments.length > 0 && (
          <FilterPopover
            groups={filterGroups}
            onChange={(_key, value) => setDepartment(value)}
            onClear={() => setDepartment(ALL_DEPARTMENTS)}
          />
        )}
      </div>

      <div className="app-segmented" role="group" aria-label="Nhóm thành viên">
        <button
          type="button"
          aria-pressed={view === 'lecturers'}
          onClick={() => setView('lecturers')}
        >
          {`Giảng viên (${members.lecturers.length})`}
        </button>
        <button
          type="button"
          aria-pressed={view === 'students'}
          onClick={() => setView('students')}
        >
          {`Sinh viên (${members.students.length})`}
        </button>
      </div>

      {view === 'lecturers' ? (
        <DataTable
          aria-label="Giảng viên của đợt"
          columns={LECTURER_COLUMNS}
          minWidth={640}
          empty={{
            title: 'Không có giảng viên phù hợp',
            description: 'Thử từ khóa hoặc bộ môn khác.',
          }}
        >
          {lecturers.map((l) => {
            const roles = rolesOf(l);
            return (
              <tr key={l.id}>
                <td>
                  <b>
                    {l.academicTitle ? `${l.academicTitle} ${l.name}` : l.name}
                  </b>
                  <span className="rnd-member-sub">{l.code}</span>
                </td>
                <td>{l.department || '—'}</td>
                <td>
                  {roles.length === 0
                    ? '—'
                    : roles.map((role) => (
                        <span key={role} className="app-chip app-chip-info">
                          {role}
                        </span>
                      ))}
                </td>
              </tr>
            );
          })}
        </DataTable>
      ) : (
        <DataTable
          aria-label="Sinh viên của đợt"
          columns={STUDENT_COLUMNS}
          minWidth={480}
          empty={{
            title: 'Không có sinh viên phù hợp',
            description: 'Thử từ khóa khác.',
          }}
        >
          {students.map((s) => (
            <tr key={s.id}>
              <td>
                <b>{s.name}</b>
                <span className="rnd-member-sub">{s.code}</span>
              </td>
              <td>{s.className || '—'}</td>
            </tr>
          ))}
        </DataTable>
      )}
    </section>
  );
};
