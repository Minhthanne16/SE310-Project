'use client';

import { InfoTip } from '@/components/ui/InfoTip';
import {
  EditActions,
  ReadOnlyChip,
  useEditMode,
} from '@/components/ui/EditMode';
import { FilterPopover } from '@/components/ui/FilterPopover';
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
import {
  acceptedCount,
  heldTopic,
  loadFlag,
  loadRange,
  rejectedProposal,
} from '@/features/rounds/peopleTopics';
import { registrationClosed, studentNoun } from '@/features/rounds/roundUtils';
import { TopicStatusChip } from '@/features/topics/components/TopicChips';
import {
  topicService as defaultTopicService,
  type TopicService,
} from '@/features/topics/services/topicService';
import { displayStatus } from '@/features/topics/topicUtils';
import type { Topic } from '@/types/topic';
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

const ROLE_FILTERS = [
  { value: 'all', label: 'Tất cả' },
  { value: 'isSupervisor', label: 'Hướng dẫn' },
  { value: 'isReviewer', label: 'Phản biện' },
  { value: 'isCommittee', label: 'Hội đồng' },
];

type RoleFilter = 'all' | RoleKey;

interface RoundParticipantsTabProps {
  kind: ParticipantKind;
  round: Round;
  roundService: RoundService;
  topicService?: TopicService;
  onChanged: (round: Round) => void;
  // ?loc= của trang đợt, chỉ dùng cho tab Sinh viên; giá trị lạ thì bỏ qua.
  loc?: string | null;
  onClearLoc?: () => void;
}

// Lọc sẵn từ khối Cần xử lý (QA-03): cùng điều kiện với số đếm ở máy chủ.
const STUDENT_PRESETS = {
  'chua-co-de-tai': {
    label: 'Chưa có nhóm',
    match: (topics: Topic[], id: string) => !heldTopic(topics, id),
  },
  'giu-cho': {
    label: 'Giữ chỗ chưa xác nhận',
    match: (topics: Topic[], id: string) =>
      topics.some((t) =>
        t.reservations?.some(
          (r) => r.studentId === id && r.status === 'Pending',
        ),
      ),
  },
};

const NOTES: Record<ParticipantKind, string> = {
  lecturer:
    'Giảng viên được thêm từ tài khoản đã tạo ở trang Người dùng. Chỉ giảng viên có tên ở đây mới gửi đề tài, được sinh viên chọn hướng dẫn và được phân công phản biện, hội đồng trong đợt. Một giảng viên có thể tham gia nhiều đợt cùng lúc. Không thể gỡ giảng viên đã có dữ liệu nghiệp vụ liên quan trong đợt.',
  student:
    'Sinh viên được thêm từ tài khoản đã tạo ở trang Người dùng. Sinh viên chỉ thấy đợt mình được ghi danh và chỉ thuộc một đợt đang diễn ra. Chỉ gỡ khỏi đợt được sinh viên chưa có dữ liệu trong đợt; sinh viên đã có dữ liệu thì không gỡ được.',
};

const ACCOUNT_PILL: Record<AccountStatus, string> = {
  'Đang hoạt động': 'app-chip-active',
  'Chưa đăng nhập': 'app-chip-pending',
  'Vô hiệu hóa': 'app-chip-disabled',
};

// Tab Giảng viên / Sinh viên của chi tiết đợt: danh sách, tìm kiếm, thêm (chọn
// hoặc nhập mã) và gỡ khỏi đợt. Sinh viên đã có dữ liệu không gỡ được.
export const RoundParticipantsTab: React.FC<RoundParticipantsTabProps> = ({
  kind,
  round,
  roundService,
  topicService = defaultTopicService,
  onChanged,
  loc,
  onClearLoc,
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

  // null khi đang tải; lỗi tải giữ riêng để không hiện nhầm "không có ai".
  const [people, setPeople] = useState<Participant[] | null>(null);
  const [peopleError, setPeopleError] = useState<string | null>(null);
  const [reload, setReload] = useState(0);
  const everyone = people ?? [];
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
  // Đề tài của đợt cho các cột đề tài; null khi đang tải hoặc tải lỗi.
  const [topics, setTopics] = useState<Topic[] | null>(null);
  const [topicsFailed, setTopicsFailed] = useState(false);
  const [topicsReload, setTopicsReload] = useState(0);
  const [reminding, setReminding] = useState(false);
  const [reminded, setReminded] = useState(false);

  useEffect(() => {
    let cancelled = false;
    setTopics(null);
    setTopicsFailed(false);
    topicService
      .list({ roundId: round.id })
      .then((result) => {
        if (!cancelled) setTopics(result.items);
      })
      .catch(() => {
        if (!cancelled) setTopicsFailed(true);
      });
    return () => {
      cancelled = true;
    };
  }, [topicService, round.id, topicsReload]);

  const registrationOver =
    round.topicsPublishedAt !== null &&
    registrationClosed(round, roundService.today);
  const unassignedCount =
    isStudent && topics
      ? // Như máy chủ: tài khoản vô hiệu hóa không được nhắc.
        round.studentIds.filter(
          (id) =>
            !heldTopic(topics, id) &&
            everyone.find((p) => p.id === id)?.accountStatus !== 'Vô hiệu hóa',
        ).length
      : 0;
  const pendingCell = topicsFailed ? '—' : '…';

  const remindUnassigned = async () => {
    if (reminding) return;
    setReminding(true);
    try {
      const result = await roundService.remindUnassignedStudents(round.id);
      setReminded(true);
      toast.success(`Đã gửi nhắc cho ${result.sent} ${noun} chưa có đề tài.`);
    } catch (err: unknown) {
      toast.error(
        err instanceof Error && err.message
          ? err.message
          : 'Không gửi được nhắc. Thử lại sau.',
      );
    } finally {
      setReminding(false);
    }
  };

  useEffect(() => {
    let cancelled = false;
    setPeople(null);
    setPeopleError(null);
    roundService
      .listParticipants(kind)
      .then((list) => {
        if (!cancelled) setPeople(list);
      })
      .catch((err: unknown) => {
        if (!cancelled)
          setPeopleError(
            err instanceof Error && err.message ? err.message : 'Thử lại sau.',
          );
      });
    return () => {
      cancelled = true;
    };
  }, [roundService, kind, reload]);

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
  const preset =
    isStudent && (loc === 'chua-co-de-tai' || loc === 'giu-cho')
      ? STUDENT_PRESETS[loc]
      : null;
  // Bộ lọc dựa trên đề tài: chưa tải xong (hoặc tải lỗi) thì chưa lọc được.
  const presetPending = preset !== null && topics === null;
  const members = ids
    .map((id) => everyone.find((p) => p.id === id))
    .filter((p): p is Participant => !!p)
    .filter(
      (p) =>
        isStudent || roleFilter === 'all' || getLecturerRole(p.id)[roleFilter],
    )
    .filter(
      (p) =>
        !keyword ||
        p.code.toLowerCase().includes(keyword) ||
        p.name.toLowerCase().includes(keyword) ||
        p.email.toLowerCase().includes(keyword) ||
        p.unit.toLowerCase().includes(keyword),
    )
    .filter((p) => !preset || !topics || preset.match(topics, p.id));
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
        <>
          <div className="app-edit-head">
            <div className="app-edit-title">
              <h2 className="rnd-eval-title">Vai trò giảng viên</h2>
              <ReadOnlyChip edit={roleEdit} />
            </div>
            <EditActions
              edit={roleEdit}
              label="vai trò giảng viên"
              saveLabel="Lưu vai trò"
              saveDisabled={!roleDirty}
              saving={savingRoles}
              lockedReasonId={readOnly ? 'round-role-lock' : undefined}
            />
          </div>
          {readOnly && (
            <p id="round-role-lock" className="app-lock-note">
              Đợt đã kết thúc nên không đổi vai trò giảng viên.
            </p>
          )}
        </>
      )}
      <div className="rnd-people-tools">
        <div className="rnd-people-search">
          <Search size={20} strokeWidth={1.8} aria-hidden="true" />
          <input
            type="search"
            aria-label={`Tìm ${noun}`}
            placeholder={
              isStudent
                ? `Tìm ${noun} theo MSSV, họ tên, lớp`
                : 'Tìm giảng viên theo tên, email, bộ môn'
            }
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
        </div>
        {!isStudent && (
          <FilterPopover
            groups={[
              {
                key: 'role',
                label: 'Vai trò trong đợt',
                value: roleFilter,
                options: ROLE_FILTERS,
              },
            ]}
            onChange={(_key, value) => setRoleFilter(value as RoleFilter)}
            onClear={() => setRoleFilter('all')}
          />
        )}
        <InfoTip label="Giải thích danh sách ghi danh">{NOTES[kind]}</InfoTip>
        {preset && !topicsFailed && (
          <span className="rnd-actions">
            <span className="app-chip app-chip-info">
              Đang lọc: {preset.label}
            </span>
            <button
              type="button"
              className="app-button app-button-small"
              onClick={onClearLoc}
            >
              Bỏ lọc
            </button>
          </span>
        )}
        {isStudent && round.status === 'Đang diễn ra' && (
          <button
            type="button"
            className="app-button"
            disabled={reminding || reminded || unassignedCount === 0}
            aria-busy={reminding}
            title={
              reminded
                ? 'Đã nhắc hôm nay.'
                : topics && unassignedCount === 0
                  ? `Không còn ${noun} chưa có đề tài.`
                  : undefined
            }
            onClick={() => void remindUnassigned()}
          >
            Nhắc {noun} chưa có đề tài
          </button>
        )}
        {!readOnly && (
          <>
            {!isStudent && (
              <button
                type="button"
                className="app-button"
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
              className="app-button"
              aria-haspopup="dialog"
              onClick={() => setAdding('codes')}
            >
              {isStudent ? 'Nhập theo mã / Excel' : 'Nhập theo mã'}
            </button>
            <button
              type="button"
              className="app-button app-button-primary"
              aria-haspopup="dialog"
              onClick={() => setAdding('pick')}
            >
              {addLabel}
            </button>
          </>
        )}
      </div>

      {topicsFailed && (
        <div role="alert" className="rnd-strip rnd-strip-red">
          <p>Không tải được đề tài của đợt nên chưa hiện cột đề tài.</p>
          <button
            type="button"
            className="app-button"
            onClick={() => setTopicsReload((n) => n + 1)}
          >
            Tải lại đề tài
          </button>
        </div>
      )}

      {peopleError ? (
        <section className="status-state" role="alert">
          <h2>Không tải được danh sách {noun}</h2>
          <p>{peopleError}</p>
          <button
            type="button"
            className="app-button"
            onClick={() => setReload((n) => n + 1)}
          >
            Thử lại
          </button>
        </section>
      ) : people === null || (presetPending && !topicsFailed) ? (
        <p role="status" className="rnd-hint">
          Đang tải danh sách {noun}...
        </p>
      ) : members.length === 0 ? (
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
              : preset
                ? 'Thử đổi từ khóa tìm kiếm hoặc bỏ lọc.'
                : roleFilter === 'all'
                  ? 'Thử đổi từ khóa tìm kiếm.'
                  : 'Thử đổi từ khóa tìm kiếm hoặc bộ lọc.'}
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
                {!isStudent && <th scope="col">Đề tài nhận / mức</th>}
                {isStudent && (
                  <th scope="col" className="rnd-cell-nowrap">
                    Đề tài
                  </th>
                )}
                {isStudent && <th scope="col">Đăng ký</th>}
                {isStudent && <th scope="col">Trạng thái đề tài</th>}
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
                const held =
                  isStudent && topics ? heldTopic(topics, p.id) : undefined;
                // Mức và cờ theo vai trò đã lưu, không theo bản nháp.
                const supervises =
                  !isStudent && getLecturerRole(p.id).isSupervisor;
                const count =
                  !isStudent && topics ? acceptedCount(topics, p.id) : null;
                const range = supervises ? loadRange(round) : '';
                const flag =
                  supervises && count !== null && round.status !== 'Nháp'
                    ? loadFlag(count, round)
                    : null;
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
                    {!isStudent && (
                      <td>
                        <span className="rnd-load-cell">
                          <span>
                            {count === null
                              ? pendingCell
                              : range
                                ? `${count} / ${range}`
                                : count}
                          </span>
                          {flag && (
                            <span className="rnd-load-flag">{flag}</span>
                          )}
                        </span>
                      </td>
                    )}
                    {isStudent && (
                      <>
                        <td className="rnd-cell-nowrap">
                          {!topics
                            ? pendingCell
                            : held
                              ? `${held.code} · ${
                                  held.status === 'Chờ GV duyệt'
                                    ? 'đề xuất'
                                    : held.group.length > 1
                                      ? `nhóm ${held.group.length} người`
                                      : '1 người'
                                }`
                              : rejectedProposal(topics, p.id)
                                ? 'Đề xuất bị từ chối'
                                : 'Chưa đăng ký'}
                        </td>
                        <td>
                          {!topics
                            ? pendingCell
                            : held
                              ? 'Trong hạn'
                              : round.topicsPublishedAt === null
                                ? '—'
                                : registrationOver
                                  ? 'Hết hạn đăng ký'
                                  : 'Trong hạn'}
                        </td>
                        <td>
                          {!topics ? (
                            pendingCell
                          ) : held ? (
                            <TopicStatusChip
                              status={displayStatus(
                                held.status,
                                registrationOver,
                              )}
                            />
                          ) : (
                            <span className="app-chip app-chip-pending">
                              Chưa có đề tài
                            </span>
                          )}
                        </td>
                      </>
                    )}
                    <td>
                      <span
                        className={`app-chip ${ACCOUNT_PILL[p.accountStatus]}`}
                      >
                        {p.accountStatus}
                      </span>
                    </td>
                    <td>
                      <span
                        className={`app-chip ${
                          locked ? 'app-chip-doing' : 'app-chip-disabled'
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
                            className="app-button app-button-danger"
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
              className="app-button"
              disabled={busy}
              onClick={() => setRemoving(null)}
            >
              Hủy
            </button>
            <button
              type="button"
              className="app-button app-button-danger"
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
