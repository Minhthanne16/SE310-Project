import { roundService } from '@/features/rounds/services/roundService';
import { reservationService } from '@/features/topics/components/ReservationInvites';
import { studentTopicService } from '@/features/topics/services/topicApiService';
import {
  defaultWorkspaceService,
  type WorkspaceData,
} from '@/features/workspace/services/workspaceService';
import type { NotificationQuery, NotificationPage } from '@/types/round';
import type { MyReservation } from '@/types/topic';
import {
  loadStudentContext,
  type StudentContextData,
  type StudentContextDeps,
} from './studentContextData';

// Mỗi khối của khối "Khóa luận của bạn" tải riêng; lỗi một khối chỉ hiện tại chỗ (PDR-089).
export type Part<T> = { ok: true; value: T } | { ok: false; message: string };

export interface StudentHomeData extends StudentContextData {
  reservations: Part<MyReservation[]>;
  notifications: Part<NotificationPage>;
  // null khi nhóm chưa có đề tài dùng được.
  workspace: Part<WorkspaceData | null>;
}

export interface StudentHomeDeps extends StudentContextDeps {
  listReservations: (roundId: string) => Promise<MyReservation[]>;
  listNotifications: (query: NotificationQuery) => Promise<NotificationPage>;
  loadWorkspace: (topicId: string) => Promise<WorkspaceData>;
}

export const defaultStudentHomeDeps: StudentHomeDeps = {
  listRounds: () => studentTopicService.listRounds(),
  myRegistration: (roundId) => studentTopicService.myRegistration(roundId),
  listReservations: (roundId) => reservationService.listMine(roundId),
  listNotifications: (query) => roundService.listNotifications(query),
  loadWorkspace: (topicId) => defaultWorkspaceService.load(topicId),
};

const settle = async <T>(
  task: Promise<T>,
  fallback: string,
): Promise<Part<T>> =>
  task.then(
    (value): Part<T> => ({ ok: true, value }),
    (err: unknown): Part<T> => ({
      ok: false,
      message: err instanceof Error && err.message ? err.message : fallback,
    }),
  );

// Lỗi tải đợt làm hỏng cả khối (ném lên để hiện Thử lại); các phần còn lại tải song song.
export async function loadStudentHome(
  deps: StudentHomeDeps = defaultStudentHomeDeps,
): Promise<StudentHomeData> {
  const context = await loadStudentContext(deps);
  const { current, topic } = context;
  if (!current)
    return {
      ...context,
      reservations: { ok: true, value: [] },
      notifications: { ok: true, value: { items: [], total: 0 } },
      workspace: { ok: true, value: null },
    };
  const [reservations, notifications, workspace] = await Promise.all([
    settle(
      deps.listReservations(current.id),
      'Không tải được lời mời giữ chỗ.',
    ),
    settle(
      deps.listNotifications({ roundId: current.id, source: 'all', limit: 3 }),
      'Không tải được thông báo.',
    ),
    topic
      ? settle(deps.loadWorkspace(topic.id), 'Không tải được đề tài của nhóm.')
      : Promise.resolve<Part<WorkspaceData | null>>({ ok: true, value: null }),
  ]);
  return { ...context, reservations, notifications, workspace };
}
