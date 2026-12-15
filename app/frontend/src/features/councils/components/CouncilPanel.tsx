'use client';

import React, { useCallback, useEffect, useMemo, useState } from 'react';
import Link from 'next/link';
import toast from 'react-hot-toast';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { DataTable, type DataTableColumn } from '@/components/ui/DataTable';
import { StatCards } from '@/components/ui/StatCards';
import '@/features/topics/topics.css';
import '@/features/councils/councils.css';
import {
  draftFromCouncil,
  fieldErrors,
  formatDay,
  newDraft,
  slotErrors,
  span,
  toInput,
  type CouncilDraft,
} from '@/features/councils/councilDraft';
import { statusChipClass } from '@/features/councils/components/CouncilDetail';
import { CouncilDrawer } from '@/features/councils/components/CouncilDrawer';
import { CouncilPool } from '@/features/councils/components/CouncilPool';
import { CouncilReasonDialog } from '@/features/councils/components/CouncilReasonDialog';
import {
  councilService as defaultCouncilService,
  CouncilConflictError,
  type CouncilService,
} from '@/features/councils/services/councilService';
import type {
  Council,
  CouncilBoard,
  CouncilPoolTopic,
  CouncilPublishResult,
} from '@/types/council';

// Nhúng trong tab Đánh giá của trang đợt (PDR-079): đợt gắn sẵn, không còn trang lẻ ?dot= (P10).
export interface CouncilPanelProps {
  mode?: 'edit' | 'view';
  roundId: string;
  service?: CouncilService;
  checkDelayMs?: number;
}

type DialogState = 'publish' | 'delete' | 'cancel' | 'correct' | null;

const errorText = (err: unknown, fallback: string) =>
  err instanceof Error && err.message ? err.message : fallback;

const councilColumns = (isViewOnly: boolean): DataTableColumn[] => [
  { key: 'name', header: 'Hội đồng', width: '140px' },
  { key: 'when', header: 'Ngày, giờ, phòng' },
  { key: 'people', header: 'Chủ tịch · Thư ký', width: '180px' },
  { key: 'count', header: 'Đề tài', width: '112px' },
  { key: 'status', header: 'Trạng thái', width: '120px' },
  {
    key: 'action',
    header: 'Thao tác',
    // Trang chỉ xem có liên kết "Mở tab Đánh giá" dài hơn nút "Xem".
    width: isViewOnly ? '152px' : '96px',
    align: 'end',
    hideHeader: true,
  },
];

export const CouncilPanel: React.FC<CouncilPanelProps> = ({
  mode = 'edit',
  roundId,
  service = defaultCouncilService,
  checkDelayMs = 400,
}) => {
  const isViewOnly = mode === 'view';

  const [board, setBoard] = useState<CouncilBoard | null>(null);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [draft, setDraft] = useState<CouncilDraft | null>(null);
  const [submitted, setSubmitted] = useState(false);
  const [problems, setProblems] = useState<string[] | null>(null);
  const [checking, setChecking] = useState(false);
  const [dialog, setDialog] = useState<DialogState>(null);
  const [dialogError, setDialogError] = useState<string | null>(null);
  const [publishReport, setPublishReport] =
    useState<CouncilPublishResult | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(
    async (id: string, select?: string | null) => {
      try {
        setError(null);
        const next = await service.board(id);
        setBoard(next);
        if (select !== undefined) {
          setSelectedId(select);
        } else {
          setSelectedId((prev) =>
            prev && next.councils.some((c) => c.id === prev) ? prev : null,
          );
        }
      } catch (err: unknown) {
        setError(errorText(err, 'Không tải được danh sách hội đồng.'));
      }
    },
    [service],
  );

  useEffect(() => {
    if (!roundId) return;
    setBoard(null);
    setSelectedId(null);
    setDrawerOpen(false);
    setDraft(null);
    setSubmitted(false);
    setProblems(null);
    setPublishReport(null);
    void load(roundId);
  }, [roundId, load]);

  const current = board && board.round.id === roundId ? board : null;
  const selected = useMemo<Council | null>(
    () => current?.councils.find((c) => c.id === selectedId) ?? null,
    [current, selectedId],
  );

  const editPool = useMemo<CouncilPoolTopic[]>(() => {
    if (!current || !draft) return [];
    const inDraft = new Set(draft.slots.map((s) => s.topicId));
    const original = current.councils.find((c) => c.id === draft.id);
    const returned: CouncilPoolTopic[] = (original?.slots ?? [])
      .filter((s) => !inDraft.has(s.topicId))
      .map((s) => ({
        topicId: s.topicId,
        code: s.code,
        title: s.title,
        group: s.group,
        supervisor: s.supervisor,
        reviewer: s.reviewer,
        thesisVersionCount: s.thesisVersionCount,
        eligible: true,
        blockedReason: null,
      }));
    return [
      ...current.pool.filter((p) => p.eligible && !inDraft.has(p.topicId)),
      ...returned,
    ];
  }, [current, draft]);

  // Kiểm tra xung đột trước khi lưu
  useEffect(() => {
    setProblems(null);
    setChecking(false);
    if (!draft || !current || isViewOnly) return;
    const local = fieldErrors({
      ...draft,
      reason: draft.published ? 'tam' : '',
    });
    if (Object.keys(local).length > 0) return;
    let cancelled = false;
    const timer = setTimeout(async () => {
      setChecking(true);
      try {
        const input = toInput(draft, current.round.id);
        const result = await service.check(input, draft.id);
        if (!cancelled) setProblems(result.problems);
      } catch {
        if (!cancelled) setProblems(null);
      } finally {
        if (!cancelled) setChecking(false);
      }
    }, checkDelayMs);
    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [draft, current, service, checkDelayMs, isViewOnly]);

  const openDrawerForView = (c: Council) => {
    setSelectedId(c.id);
    setDraft(null);
    setDrawerOpen(true);
  };

  const openDrawerForCreate = () => {
    if (!current || isViewOnly) return;
    setSelectedId(null);
    setDraft(newDraft(current));
    setSubmitted(false);
    setProblems(null);
    setDrawerOpen(true);
  };

  const startEdit = (next: CouncilDraft) => {
    if (isViewOnly) return;
    setDraft(next);
    setSubmitted(false);
    setProblems(null);
  };

  const save = async () => {
    if (!draft || !current || busy || isViewOnly) return;
    setSubmitted(true);
    if (
      Object.keys(fieldErrors(draft)).length > 0 ||
      Object.keys(slotErrors(draft)).length > 0
    )
      return;
    setBusy(true);
    try {
      const input = toInput(draft, current.round.id);
      const saved = draft.id
        ? await service.update(draft.id, input)
        : await service.create(input);
      toast.success(
        saved.status === 'Đã công bố'
          ? `Đã lưu ${saved.name} và gửi thông báo thay đổi lịch cho người bị ảnh hưởng.`
          : `Đã lưu ${saved.name}. Lịch chỉ gửi đi khi bấm “Công bố lịch bảo vệ”.`,
      );
      setDraft(null);
      await load(current.round.id, saved.id);
    } catch (err: unknown) {
      toast.error(errorText(err, 'Không lưu được hội đồng.'));
      if (err instanceof CouncilConflictError) {
        const result = await service
          .check(toInput(draft, current.round.id), draft.id)
          .catch(() => null);
        if (result) setProblems(result.problems);
      }
    } finally {
      setBusy(false);
    }
  };

  const runDialog = async (action: () => Promise<void>) => {
    setBusy(true);
    setDialogError(null);
    try {
      await action();
      setDialog(null);
    } catch (err: unknown) {
      setDialogError(errorText(err, 'Thao tác không thành công. Thử lại sau.'));
    } finally {
      setBusy(false);
    }
  };

  const publish = () =>
    runDialog(async () => {
      if (!current || isViewOnly) return;
      const result = await service.publish(current.round.id);
      setPublishReport(result);
      const slotResults = result.slotResults ?? [];
      const failedSlots = slotResults.filter((s) => !s.ok);
      const publishedSlots =
        result.publishedSlots ?? slotResults.filter((s) => s.published).length;
      const failed = result.results.filter((r) => !r.ok);
      if (failed.length === 0 && failedSlots.length === 0)
        toast.success(
          result.published > 0 || publishedSlots > 0
            ? slotResults.length > 0
              ? `Đã công bố lịch bảo vệ ${publishedSlots} lượt; thông báo đã gửi cho hội đồng, GVHD, GVPB và các nhóm.`
              : `Đã công bố lịch bảo vệ của ${result.published} hội đồng; thông báo đã gửi cho hội đồng, GVHD, GVPB và các nhóm.`
            : 'Không có hội đồng Nháp nào để công bố.',
        );
      else if (failedSlots.length > 0)
        toast.error(
          `Đã công bố ${publishedSlots} lượt; ${failedSlots.length} lượt giữ Nháp (${failedSlots
            .map((f) => f.topicCode)
            .join(', ')}).`,
        );
      else
        toast.error(
          `Đã công bố ${result.published} hội đồng; ${failed.length} hội đồng chưa công bố được: ${failed
            .map((f) => `${f.name} (${f.message})`)
            .join('; ')}`,
        );
      await load(current.round.id);
    });

  const remove = (reason?: string) =>
    runDialog(async () => {
      if (!current || !selected || isViewOnly) return;
      await (reason
        ? service.remove(selected.id, reason)
        : service.remove(selected.id));
      toast.success(`Đã xóa ${selected.name}.`);
      setDrawerOpen(false);
      await load(current.round.id, null);
    });

  const cancelSchedule = (reason: string) =>
    runDialog(async () => {
      if (!current || !selected || isViewOnly) return;
      await service.cancel(selected.id, reason);
      toast.success(
        `Đã hủy lịch ${selected.name} và thông báo cho người bị ảnh hưởng.`,
      );
      await load(current.round.id, selected.id);
    });

  const correct = (content: string, reason: string) =>
    runDialog(async () => {
      if (!current || !selected || isViewOnly) return;
      await service.correct(selected.id, content, reason);
      toast.success('Đã ghi đính chính; lịch gốc được giữ nguyên.');
      await load(current.round.id, selected.id);
    });

  if (error && !current)
    return (
      <section className="status-state" role="alert">
        <h2>Không tải được hội đồng bảo vệ</h2>
        <p>{error}</p>
      </section>
    );

  const drafts =
    current?.councils.filter(
      (c) => c.status === 'Nháp' || Boolean(c.hasUnpublishedSlots),
    ) ?? [];
  const actions = !isViewOnly && (
    <div className="app-edit-actions">
      <button
        type="button"
        className="app-button"
        disabled={!current || busy || current.round.status !== 'Đang diễn ra'}
        onClick={openDrawerForCreate}
      >
        Tạo hội đồng
      </button>
      <button
        type="button"
        className="app-button app-button-primary"
        disabled={!current || busy || drafts.length === 0}
        onClick={() => {
          setDialogError(null);
          setDialog('publish');
        }}
      >
        Công bố lịch bảo vệ
      </button>
    </div>
  );

  return (
    <div className="cnc-page">
      {
        <>
          {!current ? (
            <p role="status" className="app-muted">
              Đang tải danh sách hội đồng…
            </p>
          ) : (
            <>
              <StatCards
                items={[
                  { label: 'Hội đồng', value: current.stats.councils },
                  {
                    label: 'Đề tài đã xếp lịch',
                    value: `${current.stats.scheduled}/${current.stats.total}`,
                  },
                  {
                    label: 'Chưa xếp hội đồng',
                    value: current.stats.unscheduled,
                    tone: current.stats.unscheduled > 0 ? 'warn' : undefined,
                  },
                  {
                    label: 'Xung đột',
                    value: current.stats.conflicts,
                    tone: current.stats.conflicts > 0 ? 'danger' : undefined,
                  },
                ]}
              />

              {publishReport &&
                (publishReport.slotResults?.length ?? 0) > 0 && (
                  <section
                    className="app-card"
                    role="region"
                    aria-label="Kết quả công bố theo lượt"
                  >
                    <div className="app-card-header">
                      <h2>Kết quả công bố theo lượt</h2>
                      <button
                        type="button"
                        className="app-button app-button-small"
                        onClick={() => setPublishReport(null)}
                      >
                        Đóng
                      </button>
                    </div>
                    <p role="note" className="cnc-note">
                      {`Đã công bố ${publishReport.publishedSlots ?? publishReport.slotResults!.filter((s) => s.published).length} lượt · giữ Nháp ${publishReport.skippedSlots ?? publishReport.slotResults!.filter((s) => !s.ok).length} lượt.`}
                    </p>
                    <ul className="cnc-log">
                      {publishReport.slotResults!.map((item) => {
                        const hasOtherBlockers =
                          !item.published &&
                          item.reasons.some(
                            (reason) => !reason.includes('báo cáo cuối kỳ'),
                          );
                        return (
                          <li key={item.slotId}>
                            <div className="app-chip-row">
                              <strong>{`${item.topicCode} · ${item.councilName}`}</strong>
                              {item.published ? (
                                <span className="app-chip app-chip-active">
                                  Đã công bố
                                </span>
                              ) : (
                                <>
                                  {item.missingFinalReport && (
                                    <span className="app-chip app-chip-pending">
                                      Thiếu báo cáo cuối kỳ
                                    </span>
                                  )}
                                  {(!item.missingFinalReport ||
                                    hasOtherBlockers) && (
                                    <span className="app-chip app-chip-error">
                                      Thiếu điều kiện khác
                                    </span>
                                  )}
                                </>
                              )}
                            </div>
                            <span>{item.message}</span>
                          </li>
                        );
                      })}
                    </ul>
                  </section>
                )}

              <section className="app-card">
                <div className="app-card-header">
                  <h2>Danh sách hội đồng</h2>
                  {actions}
                </div>
                {current.councils.length === 0 ? (
                  <section className="status-state app-empty">
                    <h3>Chưa có hội đồng</h3>
                    <p>
                      {isViewOnly
                        ? 'Đợt này chưa có hội đồng bảo vệ nào.'
                        : 'Bấm “Tạo hội đồng” để lập hội đồng đầu tiên của đợt.'}
                    </p>
                  </section>
                ) : (
                  <DataTable
                    aria-label="Danh sách hội đồng"
                    columns={councilColumns(isViewOnly)}
                    // Giữ cột ngày, giờ, phòng tối thiểu khoảng 160px.
                    minWidth={isViewOnly ? 864 : 808}
                  >
                    {current.councils.map((c) => {
                      const when = span(c.slots);
                      return (
                        <tr
                          key={c.id}
                          className="rnd-clickable-row"
                          onClick={() => openDrawerForView(c)}
                        >
                          <td>
                            <b>{c.name}</b>
                          </td>
                          <td>
                            <span>{`${formatDay(c.date)} · ${when ?? (c.slots.length > 0 ? 'chưa xếp giờ' : 'chưa có đề tài')} · ${c.room || '—'}`}</span>
                          </td>
                          <td>
                            <span className="cnc-list-people">
                              <span>{`CT ${c.chair.name}`}</span>
                              <span>{`TK ${c.secretary.name}`}</span>
                            </span>
                          </td>
                          <td>
                            <span className="cnc-list-people">
                              <span>{`${c.slots.length} đề tài`}</span>
                              {c.conflicts.length > 0 && (
                                <span className="app-chip app-chip-error">
                                  {`${c.conflicts.length} xung đột`}
                                </span>
                              )}
                            </span>
                          </td>
                          <td>
                            <span className="cnc-list-people">
                              <span className={statusChipClass(c.status)}>
                                {c.status}
                              </span>
                              {c.status === 'Đã công bố' &&
                                c.hasUnpublishedSlots && (
                                  <span className="app-chip app-chip-pending">
                                    Còn lượt Nháp
                                  </span>
                                )}
                            </span>
                          </td>
                          <td className="data-table-end">
                            {isViewOnly ? (
                              <Link
                                href={`/giao-vu/dot/${encodeURIComponent(roundId)}?tab=danh-gia&muc=hoi-dong`}
                                className="app-button app-button-small"
                                onClick={(e) => e.stopPropagation()}
                              >
                                Mở tab Đánh giá
                              </Link>
                            ) : (
                              <button
                                type="button"
                                className="app-button app-button-small"
                                aria-haspopup="dialog"
                                aria-label={`Xem ${c.name}`}
                                onClick={(e) => {
                                  e.stopPropagation();
                                  openDrawerForView(c);
                                }}
                              >
                                Xem
                              </button>
                            )}
                          </td>
                        </tr>
                      );
                    })}
                  </DataTable>
                )}
              </section>

              {/* Có hội đồng thì kho đề tài nằm trong ngăn kéo (artboard). */}
              {current.councils.length === 0 && current.pool.length > 0 && (
                <section className="app-card" aria-label="Đề tài chưa xếp">
                  <CouncilPool topics={current.pool} />
                </section>
              )}
            </>
          )}
        </>
      }

      {drawerOpen && current && (
        <CouncilDrawer
          council={selected}
          draft={draft}
          board={current}
          pool={editPool}
          problems={problems}
          checking={checking}
          busy={busy}
          submitted={submitted}
          readOnly={isViewOnly}
          onClose={() => {
            setDrawerOpen(false);
            setDraft(null);
          }}
          onEdit={() => selected && startEdit(draftFromCouncil(selected))}
          onCancelEdit={() => {
            if (draft?.id === null) {
              setDrawerOpen(false);
            }
            setDraft(null);
          }}
          onChangeDraft={setDraft}
          onSaveDraft={() => void save()}
          onDelete={() => {
            setDialogError(null);
            setDialog('delete');
          }}
          onCancelSchedule={() => {
            setDialogError(null);
            setDialog('cancel');
          }}
          onCorrect={() => {
            setDialogError(null);
            setDialog('correct');
          }}
        />
      )}

      {dialog === 'publish' && (
        <ConfirmDialog
          title="Công bố lịch bảo vệ?"
          description={`Công bố ${drafts.length} hội đồng Nháp của đợt (${drafts.map((d) => d.name).join(', ')}). Hệ thống kiểm tra lại xung đột, gửi lịch cho hội đồng, GVHD, GVPB và các nhóm.`}
          cancelLabel="Hủy"
          confirmLabel="Công bố lịch"
          busy={busy}
          error={dialogError}
          onCancel={() => setDialog(null)}
          onConfirm={() => void publish()}
        />
      )}
      {dialog === 'delete' &&
        selected &&
        (selected.deleteRequiresReason ? (
          <CouncilReasonDialog
            title={`Xóa ${selected.name}?`}
            description={`${selected.slots.length} đề tài của hội đồng sẽ quay về danh sách chưa xếp hội đồng. Hội đồng đã có đủ thành viên, đề tài và lịch nên cần ghi lý do và thông báo cho giảng viên hội đồng.`}
            cancelLabel="Hủy"
            confirmLabel="Xóa hội đồng"
            danger
            busy={busy}
            error={dialogError}
            onCancel={() => setDialog(null)}
            onConfirm={({ reason }) => void remove(reason)}
          />
        ) : (
          <ConfirmDialog
            title={`Xóa ${selected.name}?`}
            description={`${selected.slots.length > 0 ? `${selected.slots.length} đề tài của hội đồng sẽ quay về danh sách chưa xếp hội đồng.` : 'Hội đồng chưa có đề tài nào.'} Chỉ hội đồng Nháp mới xóa được; hội đồng đã công bố được giữ lại để lưu vết.`}
            cancelLabel="Hủy"
            confirmLabel="Xóa hội đồng"
            busy={busy}
            error={dialogError}
            onCancel={() => setDialog(null)}
            onConfirm={() => void remove()}
          />
        ))}
      {dialog === 'cancel' && selected && (
        <CouncilReasonDialog
          title={`Hủy lịch ${selected.name}?`}
          description="Lịch không còn hiệu lực nhưng vẫn được giữ trong lịch sử; các đề tài quay về danh sách chưa xếp. Hệ thống thông báo cho hội đồng, GVHD, GVPB và các nhóm."
          cancelLabel="Giữ lịch"
          confirmLabel="Hủy lịch"
          danger
          busy={busy}
          error={dialogError}
          onCancel={() => setDialog(null)}
          onConfirm={({ reason }) => void cancelSchedule(reason)}
        />
      )}
      {dialog === 'correct' && selected && (
        <CouncilReasonDialog
          title={`Ghi đính chính cho ${selected.name}`}
          description="Hội đồng đã có phiếu điểm nên lịch gốc được giữ nguyên. Đính chính hiện cho người có quyền xem lịch và được gửi thông báo."
          withContent
          cancelLabel="Quay lại"
          confirmLabel="Ghi đính chính"
          busy={busy}
          error={dialogError}
          onCancel={() => setDialog(null)}
          onConfirm={({ content, reason }) => void correct(content, reason)}
        />
      )}
    </div>
  );
};
