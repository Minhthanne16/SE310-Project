import { addDays, roundSpan } from '@/features/rounds/roundUtils';
import type { Round } from '@/types/round';
import type { MyRegistration, TopicDto } from '@/types/topic';

// Ngữ cảnh Sinh viên (PDR-089): đợt hiện tại, nhóm và đề tài dùng được. Dùng cho
// sidebar, landing và các trang chuyển hướng route cũ.
export interface StudentContextData {
  rounds: Round[];
  current: Round | null;
  registration: MyRegistration | null;
  // Đề tài dùng được: không tính đề xuất còn "Chờ GV duyệt" hoặc "Bị từ chối".
  topic: TopicDto | null;
}

export interface StudentContextDeps {
  listRounds: () => Promise<Round[]>;
  myRegistration: (roundId: string) => Promise<MyRegistration>;
}

const roundEnd = (round: Round): string => {
  const span = roundSpan(round.milestones);
  return span ? addDays(span.start, span.weeks * 7) : '';
};

// Đợt Đang diễn ra; không có thì đợt Đã kết thúc muộn nhất; Nháp không bao giờ được chọn.
export function pickCurrentRound(rounds: Round[]): Round | null {
  const running = rounds.find((r) => r.status === 'Đang diễn ra');
  if (running) return running;
  const finished = rounds.filter((r) => r.status === 'Đã kết thúc');
  if (finished.length === 0) return null;
  return finished.reduce((latest, r) =>
    roundEnd(r) > roundEnd(latest) ? r : latest,
  );
}

const UNUSABLE_STATUSES = ['Chờ GV duyệt', 'Bị từ chối'];

export function usableTopic(
  registration: MyRegistration | null | undefined,
): TopicDto | null {
  const topic = registration?.topic ?? null;
  return topic && !UNUSABLE_STATUSES.includes(topic.status) ? topic : null;
}

export async function loadStudentContext(
  deps: StudentContextDeps,
): Promise<StudentContextData> {
  const rounds = await deps.listRounds();
  const current = pickCurrentRound(rounds);
  const registration = current
    ? await deps.myRegistration(current.id).catch(() => null)
    : null;
  return { rounds, current, registration, topic: usableTopic(registration) };
}
