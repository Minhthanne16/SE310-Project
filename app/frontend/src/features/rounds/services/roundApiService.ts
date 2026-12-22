import { ApiError, apiRequest } from '@/api/request';
import { noticeService } from '@/features/notices/services/noticeService';
import {
  DuplicateRoundNameError,
  RoundNotFoundError,
  RoundRuleError,
  type AddParticipantsResult,
  type RoundService,
} from '@/features/rounds/services/roundService';
import type {
  Candidate,
  LecturerRolesImportResult,
  LecturerRolesPreviewResult,
  Milestone,
  LecturerHome,
  OverviewStatistics,
  Participant,
  ParticipantCheck,
  ParticipantKind,
  ReminderResult,
  Round,
  RoundFilters,
  RoundInput,
} from '@/types/round';
import { appToday } from '@/lib/demoClock';

const KIND_PATH: Record<ParticipantKind, string> = {
  lecturer: 'lecturers',
  student: 'students',
};

const enc = encodeURIComponent;

// Khai báo hàm (không phải const) vì roundService.ts và file này import nhau:
// roundService gọi createApiRoundService khi nạp module.
function localToday(): string {
  // Cùng múi giờ UTC+7 với RoundRules.TodayVietnam ở backend; theo giờ giả lập khi bật ở dev.
  return appToday();
}

// Tính khi gọi (không ở mức module) vì roundService.ts và file này import nhau.
const duplicateMessage = () => new DuplicateRoundNameError().message;

// 404 → không tìm thấy đợt; 409 → vi phạm quy tắc (hoặc trùng tên khi tạo/sửa).
// Lỗi khác (400, 401, mạng...) giữ nguyên ApiError để nơi gọi hiển thị message.
function mapError(err: unknown, allowDuplicate = false): never {
  if (err instanceof ApiError) {
    if (err.status === 404) throw new RoundNotFoundError();
    if (err.status === 409) {
      if (allowDuplicate && err.message.includes(duplicateMessage()))
        throw new DuplicateRoundNameError();
      throw new RoundRuleError(err.message);
    }
  }
  throw err;
}

const json = (method: string, body?: unknown): RequestInit => ({
  method,
  body: body === undefined ? undefined : JSON.stringify(body),
});

async function call<T>(
  path: string,
  init?: RequestInit,
  allowDuplicate = false,
): Promise<T> {
  try {
    return await apiRequest<T>(path, init);
  } catch (err: unknown) {
    return mapError(err, allowDuplicate);
  }
}

// RoundService gọi backend thật (RoundsController, /api/rounds/*); đây là cài
// đặt ứng dụng dùng, xem roundService.ts.
export function createApiRoundService(): RoundService {
  const service: RoundService = {
    get today() {
      return localToday();
    },

    list(filters: RoundFilters = {}) {
      const params: string[] = [];
      if (filters.status && filters.status !== 'Tất cả')
        params.push(`status=${enc(filters.status)}`);
      if (filters.program) params.push(`program=${enc(filters.program)}`);
      const search = filters.search?.trim();
      if (search) params.push(`search=${enc(search)}`);
      const query = params.join('&');
      return call<Round[]>(`/rounds${query ? `?${query}` : ''}`);
    },

    get: (id) => call<Round>(`/rounds/${enc(id)}`),

    create: (input: RoundInput) =>
      call<Round>('/rounds', json('POST', input), true),

    update: (id, input) =>
      call<Round>(
        `/rounds/${enc(id)}`,
        json('PUT', {
          name: input.name,
          program: input.program,
          periodLabel: input.periodLabel,
          lecturerLoadMin: input.lecturerLoadMin,
          lecturerLoadMax: input.lecturerLoadMax,
          maxGroupSize: input.maxGroupSize,
          saveGroupSizeAsProgramDefault: input.saveGroupSizeAsProgramDefault,
        }),
        true,
      ),

    open: (id) => call<Round>(`/rounds/${enc(id)}/open`, json('POST')),

    finish: (id) => call<Round>(`/rounds/${enc(id)}/finish`, json('POST')),

    async remove(id) {
      await call<boolean>(`/rounds/${enc(id)}`, json('DELETE'));
    },

    updateMilestones: (id, milestones: Milestone[]) =>
      call<Round>(`/rounds/${enc(id)}/milestones`, json('PUT', { milestones })),

    saveGrading: (id, input) =>
      call<Round>(`/rounds/${enc(id)}/grading`, json('PUT', input)),

    listParticipants: (kind) =>
      call<Participant[]>(`/rounds/people/${KIND_PATH[kind]}`),

    listCandidates: (id, kind) =>
      call<Candidate[]>(`/rounds/${enc(id)}/${KIND_PATH[kind]}/candidates`),

    checkParticipants: (id, kind, codes) =>
      call<ParticipantCheck[]>(
        `/rounds/${enc(id)}/${KIND_PATH[kind]}/check`,
        json('POST', { codes }),
      ),

    addParticipants: (id, kind, codes, roles) =>
      call<AddParticipantsResult>(
        `/rounds/${enc(id)}/${KIND_PATH[kind]}`,
        json('POST', {
          codes,
          isSupervisor: roles?.isSupervisor,
          isReviewer: roles?.isReviewer,
          isCommittee: roles?.isCommittee,
        }),
      ),

    removeParticipant: (id, kind, userId) =>
      call<Round>(
        `/rounds/${enc(id)}/${KIND_PATH[kind]}/${enc(userId)}`,
        json('DELETE'),
      ),

    updateLecturerRoles: (id, userId, roles) =>
      call<Round>(
        `/rounds/${enc(id)}/lecturers/${enc(userId)}/roles`,
        json('PUT', roles),
      ),

    previewLecturerRoles: (id, rows) =>
      call<LecturerRolesPreviewResult>(
        `/rounds/${enc(id)}/lecturers/roles/preview`,
        json('POST', rows),
      ),

    importLecturerRoles: async (id, rows) => {
      await call<LecturerRolesImportResult>(
        `/rounds/${enc(id)}/lecturers/roles/import`,
        json('POST', rows),
      );
      return service.get(id);
    },

    // Bảng thông báo của đợt (P08-S01): bài người xem nhận được và bài mình gửi chưa ẩn.
    listNotifications: (query) => noticeService.list(query),
    getOverview: () => call<OverviewStatistics>('/statistics/overview'),
    getLecturerHome: () => call<LecturerHome>('/lecturer/home'),
    markTopicsPublished: (id) =>
      call<Round>(`/rounds/${enc(id)}/topics/publish`, json('POST')),
    extendRegistration: (id, newEndDate, reason) =>
      call<Round>(
        `/rounds/${enc(id)}/extend-registration`,
        json('POST', { newEndDate, reason }),
      ),
    jumpToMilestone: (id, key) =>
      call<Round>(
        `/rounds/${enc(id)}/demo/current-milestone`,
        json('POST', { key }),
      ),
    remindUnassignedStudents: (id) =>
      call<ReminderResult>(
        `/rounds/${enc(id)}/reminders/unassigned-students`,
        json('POST'),
      ),
    remindLecturersBelowMin: (id) =>
      call<ReminderResult>(
        `/rounds/${enc(id)}/reminders/lecturers-below-min`,
        json('POST'),
      ),
  };
  return service;
}
