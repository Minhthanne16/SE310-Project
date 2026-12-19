import { describe, expect, it } from 'vitest';
import type { Outline } from '@/types/outline';
import type { Round } from '@/types/round';
import type { SubmissionKindState, TopicSubmissions } from '@/types/submission';
import type {
  MyRegistration,
  MyReservation,
  TopicDetailDto,
} from '@/types/topic';
import { buildTodos, nextAction } from './studentActions';

const round = { id: 'r1', name: 'Đợt 1' } as Round;
const TODAY = '2026-12-01';

const reg = (
  topicStatus: string | null,
  registrationOpen = false,
  registrationEnd = '2026-12-05',
): MyRegistration =>
  ({
    round: { registrationEnd },
    registrationOpen,
    group: null,
    topic: topicStatus
      ? { id: 't1', code: 'DT-001', status: topicStatus }
      : null,
    canCancel: false,
    history: [],
  }) as unknown as MyRegistration;

const invite = (over: Partial<MyReservation> = {}): MyReservation => ({
  id: 'v1',
  topicId: 't9',
  topicCode: 'DT-009',
  topicTitle: 'Đề tài mời',
  supervisor: 'GV A',
  status: 'Pending',
  createdAt: '2026-11-20T00:00:00Z',
  deadline: '2026-12-04',
  canRespond: true,
  ...over,
});

describe('nextAction', () => {
  const base = { round, registration: null, reservations: [] };

  it('puts a pending invitation first, with its deadline', () => {
    const action = nextAction({
      ...base,
      registration: reg('Đang thực hiện'),
      reservations: [invite()],
    });
    expect(action).toEqual({
      label: 'Xác nhận lời mời',
      href: '/sv/dot/r1?tab=de-tai',
      note: 'Hạn xác nhận 04/12/2026',
    });
  });

  it('ignores invitations that cannot be answered', () => {
    const action = nextAction({
      ...base,
      registration: reg('Đang thực hiện'),
      reservations: [
        invite({ canRespond: false }),
        invite({ status: 'Expired' }),
      ],
    });
    expect(action.label).toBe('Vào không gian đề tài');
  });

  it('shows the grade once the result is published', () => {
    expect(
      nextAction({ ...base, registration: reg('Đã hoàn tất') }),
    ).toMatchObject({ label: 'Xem điểm', href: '/de-tai/t1?tab=diem-so' });
  });

  it('opens the topic workspace when a usable topic exists', () => {
    expect(
      nextAction({ ...base, registration: reg('Đã đăng ký') }),
    ).toMatchObject({ label: 'Vào không gian đề tài', href: '/de-tai/t1' });
  });

  it('sends a waiting proposal to the proposals tab', () => {
    expect(
      nextAction({ ...base, registration: reg('Chờ GV duyệt', true) }),
    ).toMatchObject({ label: 'Xem đề xuất', href: '/sv/dot/r1?tab=de-xuat' });
  });

  it('treats a rejected proposal as having no topic', () => {
    expect(
      nextAction({ ...base, registration: reg('Bị từ chối', true) }).label,
    ).toBe('Đăng ký đề tài');
    expect(
      nextAction({ ...base, registration: reg('Bị từ chối', false) }).label,
    ).toBe('Mở trang đợt');
  });

  it('asks to register while registration is open and there is no topic', () => {
    expect(
      nextAction({ ...base, registration: reg(null, true) }),
    ).toMatchObject({ label: 'Đăng ký đề tài', href: '/sv/dot/r1?tab=de-tai' });
  });

  it('falls back to the round page', () => {
    expect(nextAction(base)).toMatchObject({
      label: 'Mở trang đợt',
      href: '/sv/dot/r1',
    });
  });
});

describe('buildTodos', () => {
  const outline = (over: Partial<Outline> = {}): Outline =>
    ({
      deadline: '2026-12-03',
      submissions: [],
      requests: [],
      ...over,
    }) as unknown as Outline;
  const kind = (over: Partial<SubmissionKindState> = {}): SubmissionKindState =>
    ({
      kind: 'midterm',
      name: 'Báo cáo giữa kỳ',
      deadline: '2026-12-06',
      window: 'onTime',
      versions: [],
      requests: [],
      ...over,
    }) as unknown as SubmissionKindState;
  const workspace = (
    o: Outline | null,
    kinds: SubmissionKindState[],
    defense: TopicDetailDto['defense'] = null,
  ) => ({
    topic: { id: 't1', defense } as unknown as TopicDetailDto,
    outline: o,
    submissions: { kinds } as unknown as TopicSubmissions,
  });

  it('lists invitations and the registration deadline, nearest first', () => {
    const todos = buildTodos({
      round,
      registration: reg(null, true, '2026-12-03'),
      reservations: [invite({ deadline: '2026-12-04' })],
      today: TODAY,
    });
    expect(todos.map((t) => t.kind)).toEqual(['Đăng ký', 'Lời mời']);
    expect(todos[0].text).toBe('Đăng ký đề tài trước 03/12');
  });

  it('skips registration when it ends beyond the 7 day window', () => {
    expect(
      buildTodos({
        round,
        registration: reg(null, true, '2026-12-20'),
        reservations: [],
        today: TODAY,
      }),
    ).toEqual([]);
  });

  it('adds due submissions without a version and open revision requests', () => {
    const todos = buildTodos({
      round,
      registration: reg('Đang thực hiện'),
      reservations: [],
      workspace: workspace(
        outline({
          requests: [{ status: 'open' }, { status: 'resolved' }] as never,
        }),
        [
          kind(),
          kind({
            kind: 'final',
            deadline: '2026-12-05',
            versions: [{}] as never,
          }),
          kind({ kind: 'thesis', window: 'closed' }),
        ],
      ),
      today: TODAY,
    });
    expect(todos.map((t) => t.id)).toEqual([
      'outline',
      'submit-midterm',
      'revisions',
    ]);
    expect(todos[0].href).toBe('/de-tai/t1?tab=hoat-dong');
    expect(todos[2].text).toBe('1 yêu cầu chỉnh sửa đang mở');
  });

  it('adds a published defense within the window only', () => {
    const defense = { councilPublished: true, date: '2026-12-04' };
    const near = buildTodos({
      round,
      registration: reg('Đang thực hiện'),
      reservations: [],
      workspace: workspace(null, [], defense as never),
      today: TODAY,
    });
    expect(near).toHaveLength(1);
    expect(near[0]).toMatchObject({
      kind: 'Bảo vệ',
      href: '/de-tai/t1?tab=tong-quan',
    });
    const draft = buildTodos({
      round,
      registration: reg('Đang thực hiện'),
      reservations: [],
      workspace: workspace(null, [], {
        ...defense,
        councilPublished: false,
      } as never),
      today: TODAY,
    });
    expect(draft).toEqual([]);
  });

  it('ignores workspace data when the proposal is only pending', () => {
    expect(
      buildTodos({
        round,
        registration: reg('Chờ GV duyệt'),
        reservations: [],
        workspace: workspace(outline(), []),
        today: TODAY,
      }),
    ).toEqual([]);
  });
});
