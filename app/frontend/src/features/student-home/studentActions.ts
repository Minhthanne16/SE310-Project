import { daysBetween, isIsoDate } from '@/features/rounds/roundUtils';
import { formatDateOrDash } from '@/lib/date';
import type { Round } from '@/types/round';
import type { TopicSubmissions } from '@/types/submission';
import type { Outline } from '@/types/outline';
import type {
  MyRegistration,
  MyReservation,
  TopicDetailDto,
} from '@/types/topic';
import { usableTopic } from './studentContextData';

// Ngưỡng "sắp đến hạn" của khối Việc cần làm (OQ-045(b), tạm).
export const TODO_WINDOW_DAYS = 7;

export const roundHref = (roundId: string, tab?: string) =>
  `/sv/dot/${encodeURIComponent(roundId)}${tab ? `?tab=${tab}` : ''}`;

export interface NextAction {
  label: string;
  href: string;
  // Dòng chú thích dưới nút (ví dụ hạn xác nhận).
  note?: string;
}

export interface NextActionInput {
  round: Round;
  registration: MyRegistration | null;
  reservations: MyReservation[];
}

// Một nút chính theo giai đoạn (PDR-089), ưu tiên từ trên xuống.
export function nextAction({
  round,
  registration,
  reservations,
}: NextActionInput): NextAction {
  const invite = reservations.find(
    (r) => r.status === 'Pending' && r.canRespond,
  );
  if (invite)
    return {
      label: 'Xác nhận lời mời',
      href: roundHref(round.id, 'de-tai'),
      note: invite.deadline
        ? `Hạn xác nhận ${formatDateOrDash(invite.deadline)}`
        : undefined,
    };
  const topic = usableTopic(registration);
  if (topic?.status === 'Đã hoàn tất')
    return { label: 'Xem điểm', href: `/de-tai/${topic.id}?tab=diem-so` };
  if (topic)
    return { label: 'Vào không gian đề tài', href: `/de-tai/${topic.id}` };
  if (registration?.topic?.status === 'Chờ GV duyệt')
    return { label: 'Xem đề xuất', href: roundHref(round.id, 'de-xuat') };
  if (registration?.registrationOpen)
    return { label: 'Đăng ký đề tài', href: roundHref(round.id, 'de-tai') };
  return { label: 'Mở trang đợt', href: roundHref(round.id) };
}

export type TodoKind =
  'Lời mời' | 'Đăng ký' | 'Nộp bài' | 'Chỉnh sửa' | 'Bảo vệ';

export interface Todo {
  id: string;
  kind: TodoKind;
  text: string;
  href: string;
  // yyyy-MM-dd; null khi việc không có hạn.
  due: string | null;
}

export interface TodoInput {
  round: Round;
  registration: MyRegistration | null;
  reservations: MyReservation[];
  // Dữ liệu không gian đề tài khi nhóm có đề tài dùng được (có thể thiếu từng phần).
  workspace?: {
    topic: TopicDetailDto;
    outline: Outline | null;
    submissions: TopicSubmissions | null;
  } | null;
  today: string;
}

const within = (due: string, today: string) =>
  isIsoDate(due) &&
  daysBetween(today, due) >= 0 &&
  daysBetween(today, due) <= TODO_WINDOW_DAYS;

const dm = (iso: string) => {
  const [, m, d] = iso.split('-');
  return `${d}/${m}`;
};

export function buildTodos({
  round,
  registration,
  reservations,
  workspace,
  today,
}: TodoInput): Todo[] {
  const todos: Todo[] = [];
  const topic = usableTopic(registration);

  for (const r of reservations) {
    if (r.status !== 'Pending' || !r.canRespond) continue;
    todos.push({
      id: `invite-${r.id}`,
      kind: 'Lời mời',
      text: `Xác nhận lời mời giữ chỗ đề tài ${r.topicCode} · ${r.topicTitle}`,
      href: roundHref(round.id, 'de-tai'),
      due:
        r.deadline && isIsoDate(r.deadline.slice(0, 10))
          ? r.deadline.slice(0, 10)
          : null,
    });
  }

  const regEnd = registration?.round.registrationEnd ?? '';
  if (!topic && registration?.registrationOpen && within(regEnd, today))
    todos.push({
      id: 'register',
      kind: 'Đăng ký',
      text: `Đăng ký đề tài trước ${dm(regEnd)}`,
      href: roundHref(round.id, 'de-tai'),
      due: regEnd,
    });

  if (topic && workspace) {
    const activity = `/de-tai/${topic.id}?tab=hoat-dong`;
    const { outline, submissions } = workspace;
    if (
      outline &&
      outline.submissions.length === 0 &&
      within(outline.deadline, today)
    )
      todos.push({
        id: 'outline',
        kind: 'Nộp bài',
        text: `Nộp đề cương trước ${dm(outline.deadline)}`,
        href: activity,
        due: outline.deadline,
      });
    for (const k of submissions?.kinds ?? []) {
      if (
        k.window !== 'closed' &&
        k.versions.length === 0 &&
        within(k.deadline, today)
      )
        todos.push({
          id: `submit-${k.kind}`,
          kind: 'Nộp bài',
          text: `Nộp ${k.name.toLowerCase()} trước ${dm(k.deadline)}`,
          href: activity,
          due: k.deadline,
        });
    }
    const open =
      (outline?.requests ?? []).filter((q) => q.status === 'open').length +
      (submissions?.kinds ?? []).reduce(
        (n, k) => n + k.requests.filter((q) => q.status === 'open').length,
        0,
      );
    if (open > 0)
      todos.push({
        id: 'revisions',
        kind: 'Chỉnh sửa',
        text: `${open} yêu cầu chỉnh sửa đang mở`,
        href: activity,
        due: null,
      });
    const defense = workspace.topic.defense;
    const date = defense?.date ?? '';
    if (defense?.councilPublished && within(date, today))
      todos.push({
        id: 'defense',
        kind: 'Bảo vệ',
        text: `Bảo vệ khóa luận ngày ${dm(date)}`,
        href: `/de-tai/${topic.id}?tab=tong-quan`,
        due: date,
      });
  }

  // Hạn gần nhất trước; việc không có hạn ở cuối.
  return todos.sort((a, b) => {
    if (a.due === b.due) return 0;
    if (a.due === null) return 1;
    if (b.due === null) return -1;
    return a.due < b.due ? -1 : 1;
  });
}
