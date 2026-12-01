'use client';

import { InfoTip } from '@/components/ui/InfoTip';
import {
  EditActions,
  ReadOnlyChip,
  useEditMode,
} from '@/components/ui/EditMode';
import React, { useEffect, useRef, useState } from 'react';
import toast from 'react-hot-toast';
import { Search } from 'lucide-react';
import '@/features/rounds/rounds.css';
import {
  AddParticipantsDialog,
  type AddMode,
} from '@/features/rounds/components/AddParticipantsDialog';
import { LecturerRoleImportDialog } from '@/features/rounds/components/LecturerRoleImportDialog';
import { RoundModal } from '@/features/rounds/components/RoundModal';
import { studentNoun } from '@/features/rounds/roundUtils';
import type { RoundService } from '@/features/rounds/services/roundService';
import type {
  AccountStatus,
  Participant,
  ParticipantKind,
  Round,
  RoundLecturerRole,
} from '@/types/round';

const ROLE_KEYS = ['isSupervisor', 'isReviewer', 'isCommittee'] as const;
type RoleKey = (typeof ROLE_KEYS)[number];

type RoleFilter = 'all' | 'supervisor' | 'reviewer' | 'committee';

interface RoundParticipantsTabProps {
  kind: ParticipantKind;
  round: Round;
  roundService: RoundService;
  onChanged: (round: Round) => void;
}

const NOTES: Record<ParticipantKind, string> = {
  lecturer:
    'Giảng viên được thêm từ tài khoản đã tạo ở trang Người dùng. Chỉ giảng viên có tên ở đây mới gửi đề tài, được sinh viên chọn hướng dẫn và được phân công phản biện, hội đồng trong đợt. Một giảng viên có thể tham gia nhiều đợt cùng lúc. Không thể gỡ giảng viên đã có dữ liệu nghiệp vụ liên quan trong đợt.',
  student:
    'Sinh viên được thêm từ tài khoản đã tạo ở trang Người dùng. Sinh viên chỉ thấy đợt mình được ghi danh và chỉ thuộc một đợt đang diễn ra. Chỉ gỡ khỏi đợt được sinh viên chưa có dữ liệu trong đợt; sinh viên đã có dữ liệu thì không gỡ được.',
};

const ACCOUNT_PILL: Record<AccountStatus, string> = {
  'Đang hoạt động': 'rnd-pill-ok',
  'Chưa đăng nhập': 'rnd-pill-warn',
  'Vô hiệu hóa': 'rnd-pill-neutral',
};

// Tab Giảng viên / Sinh viên của chi tiết đợt: danh sách, tìm kiếm, thêm (chọn
// hoặc nhập mã) và gỡ khỏi đợt. Sinh viên đã có dữ liệu không gỡ được.
export const RoundParticipantsTab: React.FC<RoundParticipantsTabProps> = ({
  kind,
  round,
  roundService,
  onChanged,
}) => {
  const isStudent = kind === 'student';
  const noun = isStudent ? studentNoun(round.program) : 'giảng viên';
  const heading = isStudent
    ? noun === 'học viên'
      ? 'Học viên'
      : 'Sinh viên'
    : 'Giảng viên';
  const addLabel = isStudent ? `Thêm ${noun}` : 'Thêm giảng viên';
  const unitLabel = isStudent ? 'Lớp' : 'Bộ môn';

  const [everyone, setEveryone] = useState<Participant[]>([]);
  const [search, setSearch] = useState('');
  const [roleFilter, setRoleFilter] = useState<RoleFilter>('all');
  const [importingRoles, setImportingRoles] = useState(false);
  const [roleDraft, setRoleDraft] = useState<Record<string, RoundLecturerRole>>(
    {},
  );
  const [savingRoles, setSavingRoles] = useState(false);
  const roleDirty = Object.keys(roleDraft).length > 0;
  const readOnly = round.status === 'Đã kết thúc';
  const roleEdit = useEditMode({
    canEdit: !readOnly,
    dirty: roleDirty,
    onSave: () => saveRoles(),
    onDiscard: () => setRoleDraft({}),
  });
  const [adding, setAdding] = useState<AddMode | null>(null);
  const [removing, setRemoving] = useState<Participant | null>(null);
  const [busy, setBusy] = useState(false);
  const [removeError, setRemoveError] = useState<string | null>(null);
  const cancelRef = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    let cancelled = false;
    void roundService.listParticipants(kind).then((list) => {
      if (!cancelled) setEveryone(list);
    });
    return () => {
      cancelled = true;
    };
  }, [roundService, kind]);

  const getLecturerRole = (userId: string): RoundLecturerRole => {
    const found = round.lecturerRoles?.find((r) => r.userId === userId);
    return (
      found ?? {
        userId,
        code: '',
        name: '',
        email: '',
        unit: '',
        isSupervisor: true,
        isReviewer: true,
        isCommittee: true,
      }
    );
  };

  // Đổi vai trò vào bản nháp; chỉ gửi khi bấm Lưu (PDR-075).
  const draftRole = (userId: string) =>
    roleDraft[userId] ?? getLecturerRole(userId);

  const handleRoleToggle = (
    p: Participant,
    roleKey: RoleKey,
    checked: boolean,
  ) => {
    const next = { ...draftRole(p.id), [roleKey]: checked };
    if (!next.isSupervisor && !next.isReviewer && !next.isCommittee) {
      toast.error('Mỗi giảng viên phải có ít nhất 1 vai trò trong đợt.');
      return;
    }
    const saved = getLecturerRole(p.id);
    const unchanged = ROLE_KEYS.every((k) => next[k] === saved[k]);
    setRoleDraft((current) => {
      const { [p.id]: _old, ...rest } = current;
      return unchanged ? rest : { ...rest, [p.id]: next };
    });
  };

  const saveRoles = async () => {
    if (!roleDirty) return true;
    if (savingRoles) return false;
    setSavingRoles(true);
    const failed: Record<string, RoundLecturerRole> = {};
    const names: string[] = [];
    let latest: Round | null = null;
    // Gửi lần lượt: API cập nhật từng giảng viên; lỗi người nào giữ lại người đó.
    for (const [userId, role] of Object.entries(roleDraft)) {
      try {
        latest = await roundService.updateLecturerRoles(round.id, userId, {
          isSupervisor: role.isSupervisor,
          isReviewer: role.isReviewer,
          isCommittee: role.isCommittee,
        });
      } catch (err: unknown) {
        failed[userId] = role;
        const name = everyone.find((p) => p.id === userId)?.name ?? userId;
        names.push(
          err instanceof Error && err.message
            ? `${name} (${err.message})`
            : name,
        );
      }
    }
    setRoleDraft(failed);
    setSavingRoles(false);
    if (latest) onChanged(latest);
    if (names.length === 0) {
      toast.success('Đã lưu vai trò giảng viên.');
      roleEdit.finish();
    } else toast.error(`Chưa lưu được vai trò của: ${names.join(', ')}.`);
    return names.length === 0;
  };

  const ids = isStudent ? round.studentIds : round.lecturerIds;
  const keyword = search.trim().toLowerCase();
  const members = ids
    .map((id) => everyone.find((p) => p.id === id))
    .filter((p): p is Participant => !!p)
    .filter((p) => {
      if (isStudent || roleFilter === 'all') return true;
      const r = getLecturerRole(p.id);
      if (roleFilter === 'supervisor') return r.isSupervisor;
      if (roleFilter === 'reviewer') return r.isReviewer;
      if (roleFilter === 'committee') return r.isCommittee;
      return true;
    })
    .filter(
      (p) =>
        !keyword ||
        p.code.toLowerCase().includes(keyword) ||
        p.name.toLowerCase().includes(keyword) ||
        p.email.toLowerCase().includes(keyword) ||
        p.unit.toLowerCase().includes(keyword),
    );
  // Cả sinh viên và giảng viên có dữ liệu nghiệp vụ đều bị khóa (PDR-030).
  const isLocked = (p: Participant) =>
    isStudent
      ? round.lockedStudentIds.includes(p.id)
      : (round.lockedLecturerIds?.includes(p.id) ?? false);

  const confirmRemove = async () => {
    if (!removing || busy) return;
    setBusy(true);
    setRemoveError(null);
    try {
      const updated = await roundService.removeParticipant(
        round.id,
        kind,
        removing.id,
      );
      toast.success(
        `Đã gỡ ${removing.name} khỏi đợt. Có thể thêm lại bằng nút ${addLabel} nếu cần.`,
      );
      setRemoving(null);
      setRoleDraft(({ [removing.id]: _gone, ...rest }) => rest);
      onChanged(updated);
    } catch (err: unknown) {
      setRemoveError(
        err instanceof Error && err.message
          ? err.message
          : 'Không gỡ được. Thử lại sau.',
      );
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="rnd-panel" aria-label={`Danh sách ${noun}`}>
      {!isStudent && (
        <div className="app-edit-head">
          <div className="app-edit-title">
            <h2 className="rnd-eval-title">Vai trò giảng viên</h2>
            {!readOnly && <ReadOnlyChip edit={roleEdit} />}
          </div>
          {!readOnly && (
            <EditActions
              edit={roleEdit}
              label="vai trò giảng viên"
              saveLabel="Lưu vai trò"
              saveDisabled={!roleDirty}
              saving={savingRoles}
            />
          )}
        </div>
      )}
      <div className="rnd-people-tools">
        <div className="rnd-people-search">
          <Search size={20} strokeWidth={1.8} aria-hidden="true" />
          <input
            type="search"
            aria-label={`Tìm ${noun}`}
            placeholder={
              isStudent
                ? `Tìm ${noun} theo mã, họ tên, lớp`
                : 'Tìm giảng viên theo mã, họ tên, bộ môn'
            }
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
        </div>
        {!isStudent && (
          <div
            className="app-segmented"
            role="group"
            aria-label="Lọc theo vai trò"
          >
            <button
              type="button"
              aria-pressed={roleFilter === 'all'}
              onClick={() => setRoleFilter('all')}
            >
              Tất cả
            </button>
            <button
              type="button"
              aria-pressed={roleFilter === 'supervisor'}
              onClick={() => setRoleFilter('supervisor')}
            >
              Hướng dẫn
            </button>
            <button
              type="button"
              aria-pressed={roleFilter === 'reviewer'}
              onClick={() => setRoleFilter('reviewer')}
            >
              Phản biện
            </button>
            <button
              type="button"
              aria-pressed={roleFilter === 'committee'}
              onClick={() => setRoleFilter('committee')}
            >
              Hội đồng
            </button>
          </div>
        )}
        <InfoTip label="Giải thích danh sách ghi danh">{NOTES[kind]}</InfoTip>
        {!readOnly && (
          <>
            {!isStudent && (
              <button
                type="button"
                className="rnd-btn rnd-btn-lg"
                // Nhập Excel ghi đè vai trò nên chờ lưu hoặc hủy bản nháp.
                disabled={roleEdit.unsaved}
                aria-describedby={
                  roleEdit.unsaved ? 'role-draft-status' : undefined
                }
                onClick={() => setImportingRoles(true)}
              >
                Nhập vai trò từ Excel
              </button>
            )}
            <button
              type="button"
              className="rnd-btn rnd-btn-lg"
              aria-haspopup="dialog"
              onClick={() => setAdding('codes')}
            >
              Nhập theo mã
            </button>
            <button
              type="button"
              className="rnd-btn rnd-btn-lg rnd-btn-primary"
              aria-haspopup="dialog"
              onClick={() => setAdding('pick')}
            >
              {addLabel}
            </button>
          </>
        )}
      </div>

      {members.length === 0 ? (
        <section className="status-state app-empty">
          <h2>
            {ids.length === 0
              ? `Chưa có ${noun} trong đợt`
              : `Không có ${noun} phù hợp`}
          </h2>
          <p>
            {ids.length === 0
              ? readOnly
                ? 'Đợt đã kết thúc nên không thêm được nữa.'
                : `Bấm “${addLabel}” để chọn từ danh sách hoặc nhập mã.`
              : 'Thử đổi từ khóa tìm kiếm.'}
          </p>
        </section>
      ) : (
        <div ref={roleEdit.areaRef} className="rnd-people-box">
          <table className="rnd-table rnd-table-people">
            <thead>
              <tr>
                <th scope="col">{heading}</th>
                <th scope="col">{unitLabel}</th>
                {!isStudent && <th scope="col">Vai trò trong đợt</th>}
                <th scope="col">Tài khoản</th>
                <th scope="col">Trạng thái</th>
                {!readOnly && <th scope="col">Thao tác</th>}
              </tr>
            </thead>
            <tbody>
              {members.map((p) => {
                const blocker = round.removalBlockers?.[p.id];
                const locked = Boolean(blocker) || isLocked(p);
                const role = !isStudent ? draftRole(p.id) : null;
                return (
                  <tr key={p.id}>
                    <td>
                      <span className="rnd-person">
                        <b>{p.name}</b>
                        <span>{p.code}</span>
                        <span className="rnd-meta">{p.email}</span>
                      </span>
                    </td>
                    <td>{p.unit}</td>
                    {!isStudent && role && (
                      <td>
                        <div className="rnd-roles-cell">
                          <label className="rnd-check-label">
                            <input
                              type="checkbox"
                              checked={role.isSupervisor}
                              disabled={!roleEdit.editing || savingRoles}
                              onChange={(e) =>
                                handleRoleToggle(
                                  p,
                                  'isSupervisor',
                                  e.target.checked,
                                )
                              }
                            />
                            <span>Hướng dẫn</span>
                          </label>
                          <label className="rnd-check-label">
                            <input
                              type="checkbox"
                              checked={role.isReviewer}
                              disabled={!roleEdit.editing || savingRoles}
                              onChange={(e) =>
                                handleRoleToggle(
                                  p,
                                  'isReviewer',
                                  e.target.checked,
                                )
                              }
                            />
                            <span>Phản biện</span>
                          </label>
                          <label className="rnd-check-label">
                            <input
                              type="checkbox"
                              checked={role.isCommittee}
                              disabled={!roleEdit.editing || savingRoles}
                              onChange={(e) =>
                                handleRoleToggle(
                                  p,
                                  'isCommittee',
                                  e.target.checked,
                                )
                              }
                            />
                            <span>Hội đồng</span>
                          </label>
                        </div>
                      </td>
                    )}
                    <td>
                      <span
                        className={`rnd-pill ${ACCOUNT_PILL[p.accountStatus]}`}
                      >
                        {p.accountStatus}
                      </span>
                    </td>
                    <td>
                      <span
                        className={`rnd-pill ${
                          locked ? 'rnd-pill-purple' : 'rnd-pill-neutral'
                        }`}
                      >
                        {locked ? 'Đã có dữ liệu' : 'Chưa có dữ liệu'}
                      </span>
                    </td>
                    {!readOnly && (
                      <td>
                        <span className="rnd-remove-cell">
                          <button
                            type="button"
                            className="rnd-btn rnd-btn-danger-outline"
                            aria-haspopup="dialog"
                            aria-label={`Gỡ ${p.name} khỏi đợt`}
                            disabled={locked}
                            aria-describedby={
                              locked ? `locked-${p.id}` : undefined
                            }
                            onClick={() => {
                              setRemoveError(null);
                              setRemoving(p);
                            }}
                          >
                            Gỡ khỏi đợt
                          </button>
                          {locked && (
                            <small id={`locked-${p.id}`}>
                              {blocker ?? 'Đã có dữ liệu, không gỡ được'}
                            </small>
                          )}
                        </span>
                      </td>
                    )}
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}

      {roleEdit.editing && roleDirty && (
        <p id="role-draft-status" role="status" className="rnd-hint">
          {`${Object.keys(roleDraft).length} giảng viên có thay đổi chưa lưu.`}{' '}
          Lưu hoặc hủy trước khi nhập vai trò từ Excel.
        </p>
      )}
      {roleEdit.confirm}

      {adding && (
        <AddParticipantsDialog
          kind={kind}
          round={round}
          roundService={roundService}
          initialMode={adding}
          onClose={() => setAdding(null)}
          onAdded={(updated, added) => {
            setAdding(null);
            toast.success(
              `Đã thêm ${added} ${noun} vào đợt. ${
                round.status === 'Nháp'
                  ? 'Họ sẽ thấy đợt này khi đợt được mở.'
                  : 'Họ nhận thông báo và thấy đợt này ở lần đăng nhập tiếp theo.'
              }`,
            );
            onChanged(updated);
          }}
        />
      )}

      {importingRoles && (
        <LecturerRoleImportDialog
          round={round}
          roundService={roundService}
          onClose={() => setImportingRoles(false)}
          onImported={(updated) => {
            setImportingRoles(false);
            onChanged(updated);
          }}
        />
      )}

      {removing && (
        <RoundModal
          role="alertdialog"
          titleId="remove-participant-title"
          busy={busy}
          onClose={() => setRemoving(null)}
          initialFocusRef={cancelRef}
        >
          <h2 id="remove-participant-title">Gỡ {removing.name} khỏi đợt?</h2>
          <p className="rnd-modal-text">
            Người này không còn thấy đợt này.{' '}
            {isStudent
              ? 'Sinh viên này chưa có dữ liệu trong đợt. Có thể thêm lại sau nếu cần.'
              : 'Có thể thêm lại sau nếu cần.'}
          </p>
          {removeError && (
            <p role="alert" className="rnd-note rnd-note-bad">
              {removeError}
            </p>
          )}
          <div className="rnd-modal-actions">
            <button
              ref={cancelRef}
              type="button"
              className="rnd-btn"
              disabled={busy}
              onClick={() => setRemoving(null)}
            >
              Hủy
            </button>
            <button
              type="button"
              className="rnd-btn rnd-btn-danger"
              disabled={busy}
              aria-busy={busy}
              onClick={() => void confirmRemove()}
            >
              {busy ? 'Đang xử lý...' : 'Gỡ khỏi đợt'}
            </button>
          </div>
        </RoundModal>
      )}
    </div>
  );
};
