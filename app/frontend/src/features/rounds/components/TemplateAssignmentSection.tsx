'use client';

import React, { useEffect, useState } from 'react';
import Link from 'next/link';
import { X } from 'lucide-react';
import toast from 'react-hot-toast';
import { useDialogFocus } from '@/lib/useDialogFocus';
import {
  GRADING_ROLE_LABEL,
  GRADING_ROLES,
  type EvaluationTemplate,
  type GradingRole,
  type TemplateAssignment,
} from '@/types/evaluation';
import { TemplateDrawer } from '@/features/evaluations/components/TemplateDrawer';
import type { EvaluationService } from '@/features/evaluations/services/evaluationService';
import {
  TEMPLATE_SCALE,
  templateOptionLabel,
  formatScore,
  newDraft,
  toHundredths,
  uniqueName,
} from '@/features/evaluations/templateValidation';
import type { Round } from '@/types/round';

const templateTotal = (t: EvaluationTemplate) =>
  (t.criteria ?? []).reduce(
    (sum, c) => sum + (toHundredths(String(c.maxScore)) ?? 0),
    0,
  );

const ROLE_DESC: Record<GradingRole, string> = {
  Supervisor: 'Phiếu chấm dành cho Giảng viên hướng dẫn',
  Reviewer: 'Phiếu chấm dành cho Giảng viên phản biện',
  Committee: 'Phiếu chấm dùng chung cho Chủ tịch và Thư ký hội đồng',
};

interface TemplateAssignmentSectionProps {
  round: Round;
  evaluationService: EvaluationService;
}

export const TemplateAssignmentSection: React.FC<
  TemplateAssignmentSectionProps
> = ({ round, evaluationService }) => {
  // PDR-026: đổi được mẫu của một vai trò cho tới phiếu điểm đầu tiên của vai
  // trò đó (máy chủ trả 409 kèm lý do); đợt đã kết thúc thì chỉ xem.
  const canAssign = round.status !== 'Đã kết thúc';
  const [templates, setTemplates] = useState<EvaluationTemplate[]>([]);
  const [assignments, setAssignments] = useState<TemplateAssignment[]>([]);
  const [loading, setLoading] = useState(true);
  const [selectedRole, setSelectedRole] = useState<GradingRole | null>(null);

  useEffect(() => {
    let cancelled = false;
    const load = async () => {
      try {
        setLoading(true);
        const [tplList, assignList] = await Promise.all([
          evaluationService.list(),
          evaluationService.listAssignments(round.id),
        ]);
        if (!cancelled) {
          setTemplates(tplList);
          setAssignments(
            assignList.filter(
              (a: TemplateAssignment) => a.roundId === round.id,
            ),
          );
        }
      } catch {
        if (!cancelled) {
          toast.error('Không tải được danh sách mẫu phiếu đánh giá.');
        }
      } finally {
        if (!cancelled) setLoading(false);
      }
    };
    void load();
    return () => {
      cancelled = true;
    };
  }, [evaluationService, round.id]);

  const getAssignment = (role: GradingRole) =>
    assignments.find((a) => a.role === role);

  return (
    <div className="rnd-templates-section" aria-label="Mẫu phiếu đánh giá">
      {!canAssign && (
        <p className="app-lock-note">
          Đợt đã kết thúc nên mẫu áp dụng đã khóa, chỉ xem.
        </p>
      )}

      {loading ? (
        <p role="status" className="app-muted">
          Đang tải danh sách mẫu phiếu...
        </p>
      ) : (
        <ul className="rnd-tpl-cards" aria-label="Gán mẫu phiếu theo vai trò">
          {GRADING_ROLES.map((role) => {
            const a = getAssignment(role);
            const name =
              a &&
              (a.templateName ||
                templates.find((t) => t.id === a.templateId)?.name ||
                'Mẫu phiếu');
            return (
              <li key={role}>
                <button
                  type="button"
                  className="rnd-tpl-card"
                  aria-haspopup="dialog"
                  onClick={() => setSelectedRole(role)}
                >
                  <span className="rnd-eyebrow">
                    {GRADING_ROLE_LABEL[role].toUpperCase()}
                  </span>
                  <span className="rnd-tpl-card-text">
                    <b>{name || 'Chưa gán mẫu phiếu'}</b>
                    <span className="data-table-sub">
                      {a ? ROLE_DESC[role] : 'Cần gán để giảng viên chấm được.'}
                    </span>
                  </span>
                  <span className="rnd-tpl-card-action">
                    {canAssign ? 'Xem và sửa' : 'Xem'}
                  </span>
                </button>
              </li>
            );
          })}
        </ul>
      )}

      {selectedRole && (
        <RoleAssignmentDrawer
          role={selectedRole}
          round={round}
          canAssign={canAssign}
          templates={templates.filter((t) => t.status === 'Active')}
          allTemplates={templates}
          onTemplateCreated={(t) => setTemplates((prev) => [...prev, t])}
          currentAssignment={getAssignment(selectedRole)}
          evaluationService={evaluationService}
          onClose={() => setSelectedRole(null)}
          onChanged={(saved) => {
            if (saved) {
              setAssignments((prev) => [
                ...prev.filter((a) => a.role !== selectedRole),
                saved,
              ]);
            } else {
              setAssignments((prev) =>
                prev.filter((a) => a.role !== selectedRole),
              );
            }
            setSelectedRole(null);
          }}
        />
      )}
    </div>
  );
};

interface RoleAssignmentDrawerProps {
  role: GradingRole;
  round: Round;
  canAssign: boolean;
  // Mẫu đủ điều kiện sử dụng (chọn được).
  templates: EvaluationTemplate[];
  // Mọi mẫu trong thư viện, để xem chi tiết mẫu đang gán và kiểm tra trùng tên.
  allTemplates: EvaluationTemplate[];
  onTemplateCreated: (template: EvaluationTemplate) => void;
  currentAssignment?: TemplateAssignment;
  evaluationService: EvaluationService;
  onClose: () => void;
  onChanged: (assignment: TemplateAssignment | null) => void;
}

const RoleAssignmentDrawer: React.FC<RoleAssignmentDrawerProps> = ({
  role,
  round,
  canAssign,
  templates,
  allTemplates,
  onTemplateCreated,
  currentAssignment,
  evaluationService,
  onClose,
  onChanged,
}) => {
  const [selectedId, setSelectedId] = useState(
    currentAssignment?.templateId ?? '',
  );
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  // Đang tạo mẫu mới ngay trong panel (trình sửa mẫu nhúng bên dưới).
  const [creating, setCreating] = useState(false);
  const drawerRef = useDialogFocus<HTMLElement>();
  const selected = allTemplates.find((t) => t.id === selectedId);

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      // Khi tạo mẫu, trình sửa tự xử lý Escape (hỏi bỏ thay đổi chưa lưu).
      if (e.key === 'Escape' && !busy && !creating) onClose();
    };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [onClose, busy, creating]);

  const handleCreated = (saved: EvaluationTemplate) => {
    onTemplateCreated(saved);
    setCreating(false);
    if (saved.status === 'Active' && canAssign) {
      setSelectedId(saved.id);
      toast.success(
        `Đã lưu mẫu «${saved.name}» vào thư viện và chọn cho ${GRADING_ROLE_LABEL[role]}. Bấm Lưu để gán cho đợt.`,
      );
    } else if (saved.status === 'Active') {
      toast.success(
        `Đã lưu mẫu «${saved.name}» vào thư viện. Đợt đã kết thúc nên mẫu chưa đổi; dùng cho đợt khác.`,
      );
    } else {
      toast.success(
        `Đã lưu mẫu «${saved.name}» (Nháp) vào thư viện. Hoàn thiện ở trang Phiếu đánh giá để gán được.`,
      );
    }
  };

  const handleSave = async () => {
    if (busy || !canAssign) return;
    if (!selectedId) {
      if (currentAssignment) {
        handleUnassign();
      }
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const saved = await evaluationService.assign(round.id, role, selectedId);
      toast.success(`Đã gán mẫu cho ${GRADING_ROLE_LABEL[role]}.`);
      onChanged(saved);
    } catch (err: unknown) {
      const msg =
        err instanceof Error && err.message
          ? err.message
          : 'Không thể gán mẫu phiếu.';
      setError(msg);
      toast.error(msg);
    } finally {
      setBusy(false);
    }
  };

  const handleUnassign = async () => {
    if (busy || !canAssign) return;
    setBusy(true);
    setError(null);
    try {
      await evaluationService.unassign(round.id, role);
      toast.success(`Đã gỡ mẫu phiếu của ${GRADING_ROLE_LABEL[role]}.`);
      onChanged(null);
    } catch (err: unknown) {
      const msg =
        err instanceof Error && err.message
          ? err.message
          : 'Không thể gỡ mẫu phiếu.';
      setError(msg);
      toast.error(msg);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div
      className="app-drawer-backdrop"
      onMouseDown={(e) => {
        if (e.target === e.currentTarget && !busy) onClose();
      }}
    >
      <aside
        ref={drawerRef}
        role="dialog"
        aria-modal="true"
        aria-labelledby="role-drawer-title"
        className="app-drawer eval-drawer"
      >
        {creating ? (
          <TemplateDrawer
            embedded
            mode="create"
            initialDraft={newDraft(
              uniqueName(
                'Mẫu phiếu mới',
                allTemplates.map((t) => t.name),
              ),
            )}
            otherNames={allTemplates.map((t) => t.name)}
            usage={[]}
            evaluationService={evaluationService}
            onClose={() => setCreating(false)}
            onSaved={handleCreated}
            onRemove={() => {}}
          />
        ) : (
          <>
            <header className="app-drawer-header">
              <div className="eval-drawer-title">
                <h2 id="role-drawer-title">
                  Mẫu phiếu của {GRADING_ROLE_LABEL[role].toLowerCase()}
                </h2>
                <span className="app-muted eval-small">{round.name}</span>
              </div>
              <button
                type="button"
                className="app-icon-button"
                aria-label="Đóng"
                onClick={onClose}
                disabled={busy}
              >
                <X size={20} aria-hidden="true" />
              </button>
            </header>

            <div className="app-drawer-body">
              <p className="app-muted eval-small">{ROLE_DESC[role]}</p>

              <div className="eval-field rnd-mt-4">
                <label htmlFor="select-template">
                  Mẫu phiếu áp dụng cho đợt
                </label>
                <select
                  id="select-template"
                  className="app-select"
                  value={selectedId}
                  disabled={busy || !canAssign}
                  onChange={(e) => setSelectedId(e.target.value)}
                >
                  <option value="">— Chưa gán mẫu —</option>
                  {templates.map((t) => {
                    // Mẫu tổng khác 10 không gán mới được; vẫn liệt kê để thấy lý do.
                    const current = t.id === currentAssignment?.templateId;
                    return (
                      <option
                        key={t.id}
                        value={t.id}
                        disabled={!current && t.maxScore !== TEMPLATE_SCALE}
                      >
                        {current ? t.name : templateOptionLabel(t)}
                      </option>
                    );
                  })}
                </select>
              </div>

              {!canAssign ? (
                <p role="note" className="app-lock-note">
                  Đợt đã kết thúc nên mẫu áp dụng đã khóa, chỉ xem. Bạn vẫn tạo
                  được mẫu mới để dùng cho đợt khác.
                </p>
              ) : (
                round.status === 'Đang diễn ra' && (
                  <p className="app-muted eval-small">
                    Đổi được mẫu cho tới khi có phiếu điểm đầu tiên của vai trò
                    này trong đợt.
                  </p>
                )
              )}

              <section className="rnd-tpl-detail" aria-label="Chi tiết mẫu">
                <div className="rnd-tpl-detail-head">
                  <h3>Chi tiết mẫu</h3>
                  {selected && (
                    <span className="app-chip">
                      Tổng {formatScore(templateTotal(selected))} / 10
                    </span>
                  )}
                </div>
                {selected ? (
                  <>
                    <p className="app-muted eval-small">
                      {selected.description || 'Không có mô tả.'}
                    </p>
                    <ol className="rnd-tpl-criteria">
                      {(selected.criteria ?? []).map((c) => (
                        <li key={c.id}>
                          <span className="rnd-tpl-criterion">
                            <span>{c.name}</span>
                            <span>
                              {formatScore(
                                toHundredths(String(c.maxScore)) ?? 0,
                              )}{' '}
                              điểm
                            </span>
                          </span>
                          {c.subCriteria.length > 0 && (
                            <ul className="rnd-tpl-subs">
                              {c.subCriteria.map((sc) => (
                                <li key={sc.id}>
                                  <span>{sc.name}</span>
                                  <span>
                                    {formatScore(
                                      toHundredths(String(sc.maxScore)) ?? 0,
                                    )}
                                  </span>
                                </li>
                              ))}
                            </ul>
                          )}
                        </li>
                      ))}
                    </ol>
                  </>
                ) : (
                  <p className="rnd-tpl-empty">
                    Chưa gán mẫu phiếu cho vai trò này. Chọn một mẫu ở trên hoặc
                    tạo mẫu mới.
                  </p>
                )}
              </section>

              <div>
                <button
                  type="button"
                  className="app-button"
                  disabled={busy}
                  onClick={() => setCreating(true)}
                >
                  + Tạo mẫu phiếu mới
                </button>
                <p className="app-muted eval-small rnd-mt-2">
                  Mẫu mới lưu vào thư viện mẫu phiếu và chọn lại được cho mọi
                  đợt khác.
                </p>
                <Link className="app-link" href="/giao-vu/phieu-danh-gia">
                  Mở trang Phiếu đánh giá
                </Link>
              </div>

              {error && (
                <p role="alert" className="eval-field-error">
                  {error}
                </p>
              )}

              {allTemplates.length === 0 && (
                <p className="app-muted eval-small">
                  Chưa có mẫu phiếu nào trong thư viện. Tạo mẫu mới ở trên.
                </p>
              )}
            </div>

            <footer className="app-drawer-footer">
              {currentAssignment && canAssign && (
                <button
                  type="button"
                  className="app-button eval-delete"
                  disabled={busy}
                  onClick={() => void handleUnassign()}
                >
                  Gỡ mẫu
                </button>
              )}
              <span className="rnd-spacer-flex" />
              <button
                type="button"
                className="app-button"
                disabled={busy}
                onClick={onClose}
              >
                {canAssign ? 'Hủy' : 'Đóng'}
              </button>
              {canAssign && (
                <button
                  type="button"
                  className="app-button app-button-primary"
                  disabled={busy || (!selectedId && !currentAssignment)}
                  onClick={() => void handleSave()}
                >
                  {busy ? 'Đang lưu...' : 'Lưu'}
                </button>
              )}
            </footer>
          </>
        )}
      </aside>
    </div>
  );
};
