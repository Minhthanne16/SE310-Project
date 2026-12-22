'use client';

import React, { useCallback, useEffect, useRef, useState } from 'react';
import Link from 'next/link';
import { useRouter } from 'next/navigation';
import toast from 'react-hot-toast';
import { ArrowLeft, Info } from 'lucide-react';
import '@/features/topics/topics.css';
import '@/features/rounds/rounds.css';
import { useSession } from '@/features/auth/session/SessionProvider';
import { useOptionalStudentContext } from '@/features/student-home/StudentContextProvider';
import { RoundModal } from '@/features/rounds/components/RoundModal';
import {
  effectiveMaxGroupSize,
  formatDate,
} from '@/features/rounds/roundUtils';
import { TopicStatusChip } from '@/features/topics/components/TopicChips';
import {
  RegistrationError,
  studentTopicService as defaultService,
  type StudentTopicService,
} from '@/features/topics/services/topicApiService';
import { TopicNotFoundError } from '@/features/topics/services/topicService';
import type {
  MyRegistration,
  TopicDetailDto,
  TopicMember,
} from '@/types/topic';

interface StudentTopicDetailPageProps {
  topicId: string;
  // Id tài khoản đang đăng nhập, để biết mình có là đại diện nhóm không.
  viewerId: string;
  service?: StudentTopicService;
}

type LoadState =
  | { kind: 'loading' }
  | { kind: 'not-found' }
  | { kind: 'error'; message: string }
  | { kind: 'ready'; topic: TopicDetailDto; mine: MyRegistration };

// Chi tiết đề tài vẫn ở /sv/dang-ky/{id} để ghi danh; danh sách đề tài nằm ở tab Đề tài của trang
// đợt (PDR-089). Đề tài nhóm đang giữ thì mở Không gian đề tài (PDR-089).
const workspaceHref = (topicId: string) =>
  `/de-tai/${encodeURIComponent(topicId)}`;
const roundTopicsHref = (roundId: string) =>
  `/sv/dot/${encodeURIComponent(roundId)}?tab=de-tai`;

const errorText = (err: unknown, fallback: string) =>
  err instanceof Error && err.message ? err.message : fallback;

const MemberList: React.FC<{ members: TopicMember[] }> = ({ members }) => (
  <ul className="tpc-members" aria-label="Thành viên nhóm">
    {members.map((m) => (
      <li key={m.id}>
        <strong>{m.name}</strong>
        <span className="tpc-sub">{`${m.code} · ${m.className || 'Chưa có lớp'}`}</span>
        {m.representative && <span className="tpc-rep">Đại diện</span>}
      </li>
    ))}
  </ul>
);

// SV-ChiTietDeTai (P03-S02): xem đề tài và ghi danh (người bấm là đại diện, PDR-054). Đề tài nhóm
// đang giữ (kể cả ngay sau khi ghi danh) chuyển sang Không gian đề tài, nơi có hủy ghi danh và lịch
// sử ghi danh (PDR-089). Mọi quy tắc được máy chủ kiểm lại; màn hình chỉ chọn trạng thái hiển thị
// và luôn tải lại sau lỗi tranh chấp.
export const StudentTopicDetailPage: React.FC<StudentTopicDetailPageProps> = ({
  topicId,
  viewerId,
  service = defaultService,
}) => {
  const studentContext = useOptionalStudentContext();
  const [state, setState] = useState<LoadState>({ kind: 'loading' });
  const [memberCodes, setMemberCodes] = useState<string[]>([]);
  const [memberError, setMemberError] = useState<string | null>(null);
  const [dialog, setDialog] = useState<'register' | null>(null);
  const [busy, setBusy] = useState(false);
  const confirmRef = useRef<HTMLButtonElement>(null);
  const router = useRouter();

  const load = useCallback(async () => {
    try {
      const topic = await service.get(topicId);
      const mine = await service.myRegistration(topic.roundId);
      setState({ kind: 'ready', topic, mine });
    } catch (err: unknown) {
      if (err instanceof TopicNotFoundError) setState({ kind: 'not-found' });
      else
        setState({
          kind: 'error',
          message: errorText(err, 'Không tải được đề tài.'),
        });
    }
  }, [service, topicId]);

  useEffect(() => {
    void load();
  }, [load]);

  const ownTopicId =
    state.kind === 'ready' && state.mine.topic?.id === state.topic.id
      ? state.topic.id
      : null;
  useEffect(() => {
    if (ownTopicId) router.replace(workspaceHref(ownTopicId));
  }, [ownTopicId, router]);

  const act = async (run: () => Promise<MyRegistration>, success: string) => {
    setBusy(true);
    setMemberError(null);
    try {
      // Máy chủ trả tình trạng nhóm mới; đọc lại đề tài để có trạng thái hiện hành.
      const next = await run();
      const fresh = await service.get(topicId);
      setDialog(null);
      setMemberCodes([]);
      toast.success(success);
      setState({ kind: 'ready', topic: fresh, mine: next });
      void studentContext?.refresh();
    } catch (err: unknown) {
      setDialog(null);
      if (err instanceof RegistrationError && err.kind === 'member') {
        setMemberError(err.message);
      } else {
        // Đề tài vừa có nhóm khác nhận, hết hạn, hủy lặp...: báo đúng lời máy chủ rồi tải lại
        // để màn hình phản ánh trạng thái thật.
        toast.error(
          errorText(err, 'Không thực hiện được thao tác. Thử lại sau.'),
        );
        await load();
      }
    } finally {
      setBusy(false);
    }
  };

  const listHref =
    state.kind === 'ready' ? roundTopicsHref(state.topic.roundId) : '/';
  const back = (
    <nav className="tpc-crumb" aria-label="Điều hướng">
      <Link href={listHref} className="tpc-crumb-back">
        <ArrowLeft size={16} aria-hidden="true" />{' '}
        {state.kind === 'ready' ? 'Đề tài của đợt' : 'Về trang chủ'}
      </Link>
    </nav>
  );

  if (state.kind === 'loading' || ownTopicId)
    return (
      <p role="status" className="app-muted">
        Đang tải đề tài...
      </p>
    );
  if (state.kind === 'not-found')
    return (
      <div className="tpc-page">
        {back}
        <section className="status-state app-empty">
          <h2>Không tìm thấy đề tài</h2>
          <p>
            Đề tài không tồn tại, chưa được công bố hoặc không thuộc đợt của
            bạn.
          </p>
        </section>
      </div>
    );
  if (state.kind === 'error')
    return (
      <div className="tpc-page">
        {back}
        <section className="status-state" role="alert">
          <h2>Không tải được đề tài</h2>
          <p>{state.message}</p>
        </section>
      </div>
    );

  const { topic, mine } = state;
  const group = mine.group;
  const maxSize = effectiveMaxGroupSize(mine.round.maxGroupSize); // PDR-069, PDR-084
  // Đề tài của nhóm đã chuyển sang Không gian đề tài ở trên, nên đây luôn là đề tài khác.
  const otherTopic = mine.topic;
  const available = topic.status === 'Chưa đăng ký';
  // QA-13: còn lời mời giữ chỗ hiệu lực thì máy chủ trả 409 khi ghi danh, nên khóa thao tác.
  const reserved = available && topic.reserved === true;
  const isRepresentative = group?.representativeId === viewerId;
  const representative = group?.members.find(
    (m) => m.id === group.representativeId,
  );
  const ownMembers = group?.members ?? [];

  const registerPanel = () => {
    if (otherTopic)
      return (
        <section className="tpc-reg-card" aria-labelledby="reg-title">
          <h2 id="reg-title">Bạn đã có nhóm</h2>
          <p>
            Nhóm của bạn đang ghi danh đề tài{' '}
            <Link href={workspaceHref(otherTopic.id)} className="tpc-reg-link">
              {`${otherTopic.code} · ${otherTopic.title}`}
            </Link>
            . Muốn chọn đề tài khác, đại diện nhóm hủy ghi danh trong Không gian
            đề tài đó trước.
          </p>
          <MemberList members={ownMembers} />
        </section>
      );
    if (!available)
      return (
        <section className="tpc-reg-card" aria-labelledby="reg-title">
          <h2 id="reg-title">Đề tài đã có nhóm</h2>
          <p>Đề tài này đã có nhóm nhận. Hãy chọn đề tài khác còn trống.</p>
          <div className="tpc-actions">
            <Link href={listHref} className="rnd-btn">
              Về danh sách đề tài
            </Link>
          </div>
        </section>
      );
    if (reserved)
      return (
        <section className="tpc-reg-card" aria-labelledby="reg-title">
          <h2 id="reg-title">Đề tài đang được giữ chỗ</h2>
          <p className="tpc-note">
            <Info size={16} aria-hidden="true" />
            Giảng viên đã mời sinh viên giữ chỗ ở đề tài này nên tạm không nhận
            ghi danh. Nếu bạn là người được mời, hãy xác nhận lời mời ở tab Đề
            tài của đợt.
          </p>
          <div className="tpc-actions">
            <Link href={listHref} className="rnd-btn">
              Xem lời mời giữ chỗ
            </Link>
            <Link href={listHref} className="rnd-btn">
              Về danh sách đề tài
            </Link>
          </div>
        </section>
      );
    if (!mine.registrationOpen)
      return (
        <section className="tpc-reg-card" aria-labelledby="reg-title">
          <h2 id="reg-title">Ghi danh</h2>
          <p className="tpc-note">
            <Info size={16} aria-hidden="true" />
            Đã hết thời gian đăng ký đề tài của đợt.
          </p>
        </section>
      );
    if (group && !isRepresentative)
      return (
        <section className="tpc-reg-card" aria-labelledby="reg-title">
          <h2 id="reg-title">Ghi danh</h2>
          <MemberList members={ownMembers} />
          <p className="tpc-note">
            <Info size={16} aria-hidden="true" />
            {`Chỉ đại diện nhóm (${representative?.name ?? 'đại diện'}) được ghi danh cho nhóm. Nhóm giữ nguyên thành viên sau khi hủy ghi danh.`}
          </p>
        </section>
      );
    if (group)
      return (
        <section className="tpc-reg-card" aria-labelledby="reg-title">
          <h2 id="reg-title">Ghi danh</h2>
          <p>
            Nhóm của bạn giữ nguyên thành viên và đại diện từ lần ghi danh
            trước; bạn là đại diện nên ghi danh lại được cho cả nhóm.
          </p>
          <MemberList members={ownMembers} />
          <div className="tpc-actions">
            <button
              type="button"
              className="rnd-btn rnd-btn-primary"
              onClick={() => setDialog('register')}
            >
              Ghi danh bằng nhóm này
            </button>
          </div>
        </section>
      );
    return (
      <section className="tpc-reg-card" aria-labelledby="reg-title">
        <h2 id="reg-title">Ghi danh</h2>
        <p>
          Bạn sẽ là đại diện nhóm. Nhóm có 1–{maxSize} sinh viên; nhập MSSV nếu
          đăng ký cùng bạn trong đợt. Thành viên được nhập vào nhóm ngay và nhận
          thông báo.
        </p>
        <form
          className="tpc-reg-form"
          onSubmit={(e) => {
            e.preventDefault();
            setMemberError(null);
            setDialog('register');
          }}
        >
          {Array.from({ length: maxSize - 1 }, (_, i) => (
            <React.Fragment key={i}>
              <label className="rnd-label" htmlFor={`reg-member-${i}`}>
                {`MSSV thành viên thứ ${i === 0 ? 'hai' : i + 2} (không bắt buộc)`}
              </label>
              <input
                id={`reg-member-${i}`}
                className="rnd-input"
                value={memberCodes[i] ?? ''}
                maxLength={100}
                autoComplete="off"
                placeholder="Ví dụ 22520002"
                aria-invalid={memberError ? 'true' : undefined}
                aria-describedby={memberError ? 'reg-member-error' : undefined}
                onChange={(e) => {
                  setMemberCodes((cur) => {
                    const next = [...cur];
                    next[i] = e.target.value;
                    return next;
                  });
                  setMemberError(null);
                }}
              />
            </React.Fragment>
          ))}
          {memberError && (
            <p id="reg-member-error" className="rnd-field-err">
              {memberError}
            </p>
          )}
          <div className="tpc-actions">
            <button type="submit" className="rnd-btn rnd-btn-primary">
              Ghi danh
            </button>
          </div>
        </form>
      </section>
    );
  };

  const partnerCodes = memberCodes.map((c) => c.trim()).filter(Boolean);

  return (
    <div className="tpc-page">
      {back}
      <div className="tpc-head">
        <div className="tpc-head-text">
          <h1>{topic.title}</h1>
          <p>{`${topic.code} · ${topic.field} · GV hướng dẫn ${topic.supervisor.name}`}</p>
        </div>
        <div className="tpc-meta">
          <TopicStatusChip status={topic.status} />
          {reserved && (
            <span className="tpc-chip tpc-chip-pending">Đang giữ chỗ</span>
          )}
        </div>
      </div>

      <div className="tpc-reg-grid">
        <section className="tpc-reg-card" aria-labelledby="topic-info-title">
          <h2 id="topic-info-title">Thông tin đề tài</h2>
          <dl className="tpc-topic-detail">
            <dt>Mô tả</dt>
            <dd>{topic.description}</dd>
            <dt>Yêu cầu</dt>
            <dd>{topic.requirements || 'Không có yêu cầu riêng.'}</dd>
            <dt>Giảng viên hướng dẫn</dt>
            <dd>{`${topic.supervisor.name} (${topic.supervisor.code})`}</dd>
            <dt>Hạn đăng ký</dt>
            <dd>
              {mine.round.registrationEnd
                ? `23:59 ngày ${formatDate(mine.round.registrationEnd)}`
                : 'Chưa đặt'}
            </dd>
          </dl>
        </section>
        {registerPanel()}
      </div>

      {dialog === 'register' && (
        <RoundModal
          titleId="reg-confirm-title"
          size="md"
          busy={busy}
          onClose={() => setDialog(null)}
          initialFocusRef={confirmRef}
        >
          <h2 id="reg-confirm-title">Xác nhận ghi danh</h2>
          <p className="rnd-modal-text">{`${topic.code} · ${topic.title}`}</p>
          {group ? (
            <MemberList members={ownMembers} />
          ) : (
            <ul className="tpc-members">
              <li>
                <strong>Bạn</strong>
                <span className="tpc-rep">Đại diện</span>
              </li>
              {partnerCodes.length > 0 ? (
                partnerCodes.map((code) => (
                  <li key={code}>{`MSSV ${code} (thành viên)`}</li>
                ))
              ) : (
                <li className="tpc-sub">Đăng ký một mình (nhóm 1 sinh viên)</li>
              )}
            </ul>
          )}
          <p className="rnd-note rnd-note-grey">
            Đề tài được giao cho nhóm đầu tiên ghi danh hợp lệ. Sau khi ghi
            danh, nhóm giữ nguyên thành viên và đại diện trong đợt.
          </p>
          <div className="rnd-modal-actions">
            <button
              type="button"
              className="rnd-btn"
              onClick={() => setDialog(null)}
              disabled={busy}
            >
              Quay lại
            </button>
            <button
              ref={confirmRef}
              type="button"
              className="rnd-btn rnd-btn-primary"
              disabled={busy}
              aria-busy={busy}
              onClick={() =>
                void act(
                  () => service.register(topic.id, group ? [] : partnerCodes),
                  'Đã ghi danh đề tài.',
                )
              }
            >
              {busy ? 'Đang ghi danh...' : 'Xác nhận ghi danh'}
            </button>
          </div>
        </RoundModal>
      )}
    </div>
  );
};

// Route /sv/dang-ky/[id]: lấy id tài khoản từ phiên đăng nhập.
export const StudentTopicDetail: React.FC<{ topicId: string }> = ({
  topicId,
}) => {
  const { session } = useSession();
  if (session.status !== 'authenticated') return null;
  return (
    <StudentTopicDetailPage topicId={topicId} viewerId={session.user.id} />
  );
};
