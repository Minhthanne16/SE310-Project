// Số liệu người tham gia suy từ danh sách đề tài của đợt (artboard
// GiaoVu-DotKhoaLuan). Cùng quy tắc với ReminderRules ở backend (PDR-077).
import type { Round } from '@/types/round';
import type { Topic } from '@/types/topic';

const DROPPED = new Set<Topic['status']>(['Bị từ chối', 'Đã hủy']);

const hasMember = (topic: Topic, studentId: string) =>
  topic.group.some((m) => m.id === studentId);

// Đề tài sinh viên đang giữ (đề xuất đang chờ duyệt vẫn tính).
export const heldTopic = (topics: Topic[], studentId: string) =>
  topics.find((t) => !DROPPED.has(t.status) && hasMember(t, studentId));

export const rejectedProposal = (topics: Topic[], studentId: string) =>
  topics.some((t) => t.status === 'Bị từ chối' && hasMember(t, studentId));

// Đề tài giảng viên đã nhận: đề tài GV gửi và đề xuất đã chấp nhận.
export const acceptedCount = (topics: Topic[], lecturerId: string) =>
  topics.filter(
    (t) =>
      t.supervisor.id === lecturerId &&
      t.status !== 'Đã hủy' &&
      (t.source === 'GV công bố' ||
        (t.status !== 'Chờ GV duyệt' && !DROPPED.has(t.status))),
  ).length;

// 0 = chưa đặt mức.
export function loadRange(round: Round): string {
  const { lecturerLoadMin: min, lecturerLoadMax: max } = round;
  if (min > 0 && max > 0) return `${min}–${max}`;
  if (min > 0) return `≥ ${min}`;
  if (max > 0) return `≤ ${max}`;
  return '';
}

export type LoadFlag = 'Chưa gửi đề tài' | 'Dưới tối thiểu' | 'Vượt tối đa';

export function loadFlag(count: number, round: Round): LoadFlag | null {
  if (count === 0) return 'Chưa gửi đề tài';
  if (count < round.lecturerLoadMin) return 'Dưới tối thiểu';
  if (round.lecturerLoadMax > 0 && count > round.lecturerLoadMax)
    return 'Vượt tối đa';
  return null;
}
