import { ApiError, apiRequest } from '@/api/request';
import {
  roundService as defaultRoundService,
  type RoundService,
} from '@/features/rounds/services/roundService';
import {
  TopicNotFoundError,
  type ResultOutcome,
  type TopicService,
} from '@/features/topics/services/topicService';
import { filterTopics } from '@/features/topics/topicUtils';
import type { Round } from '@/types/round';
import { appToday } from '@/lib/demoClock';
import { SCORE_ROLES } from '@/types/topic';
import type {
  LecturerLoad,
  LecturerLoadDto,
  LecturerProposals,
  LecturerTopicList,
  MyRegistration,
  ProposalInput,
  ProposalUpdateInput,
  RoleScores,
  RoundTopicList,
  StudentProposals,
  TopicPerson,
  Topic,
  TopicDetailDto,
  TopicDto,
  TopicImportResult,
  TopicImportRow,
  TopicInput,
} from '@/types/topic';

function enc(value: string): string {
  return encodeURIComponent(value);
}

// Khai báo hàm (không phải const) vì topicService.ts và file này import nhau:
// topicService gọi createApiTopicService khi nạp module.
function localToday(): string {
  // Theo UTC+7 như backend (và giờ giả lập khi bật ở dev).
  return appToday();
}

// Lỗi quy tắc của /api/topics (409) hoặc không có quyền (403); message lấy từ máy chủ.
export class TopicRuleError extends Error {
  constructor(message: string) {
    super(message);
    this.name = 'TopicRuleError';
  }
}

async function call<T>(path: string, init?: RequestInit): Promise<T> {
  try {
    return await apiRequest<T>(path, init);
  } catch (err: unknown) {
    if (err instanceof ApiError) {
      if (err.status === 404) throw new TopicNotFoundError();
      if (err.status === 403 || err.status === 409)
        throw new TopicRuleError(err.message);
    }
    throw err;
  }
}

const json = (method: string, body?: unknown): RequestInit => ({
  method,
  body: body === undefined ? undefined : JSON.stringify(body),
});

// TopicDto có phần đề tài (P03-S01), nhóm (P03-S02), đề cương (P04-S01), phản biện (P05-S02), lịch bảo vệ
// (P06, chỉ ở chi tiết) và điểm từng sinh viên (P07, chỉ Giáo vụ nhận).
export function toTopic(dto: TopicDto | TopicDetailDto): Topic {
  return {
    id: dto.id,
    roundId: dto.roundId,
    code: dto.code,
    title: dto.title,
    description: dto.description,
    requirements: dto.requirements ?? '',
    field: dto.field,
    supervisor: dto.supervisor,
    source: dto.source,
    status: dto.status,
    createdAt: dto.createdAt,
    group: (dto.group ?? []).map((m) => ({ ...m })),
    reviewer: dto.reviewer ?? null,
    // Chi tiết đề tài có lịch bảo vệ; danh sách của đợt chỉ có tên hội đồng.
    council:
      ('defense' in dto ? dto.defense?.council : undefined) ??
      dto.council ??
      null,
    defense: 'defense' in dto ? (dto.defense ?? null) : null,
    outlineApprovedAt: dto.outlineApprovedAt ?? null,
    finalLockedVersionNo: dto.finalLockedVersionNo ?? null,
    thesisVersionCount: dto.thesisVersionCount,
    thesisWaitingException: dto.thesisWaitingException,
    lateUnreviewed: dto.lateUnreviewed ?? false,
    reservations: dto.reservations ?? [],
    reserved: dto.reserved ?? false,
    submissions:
      'submissions' in dto
        ? dto.submissions.map((s) => ({
            id: s.id,
            versionNo: s.versionNo,
            kind: s.kind,
            submittedBy: s.submittedBy,
            submittedAt: s.submittedAt,
            late: s.late,
            fileName: s.fileName,
            note: s.note ?? '',
          }))
        : [],
    scores: (dto.scores ?? []).map((row) => ({
      studentId: row.studentId,
      code: row.code,
      name: row.name,
      scores: Object.fromEntries(
        SCORE_ROLES.map((role) => [role, row.scores[role] ?? null]),
      ) as RoleScores,
      total: row.total,
      deviations: row.deviations,
    })),
    history:
      'history' in dto
        ? dto.history.map((h) => ({
            id: h.id,
            at: h.at,
            actor: h.actor,
            category: h.category,
            action: h.action,
            detail: h.detail ?? undefined,
          }))
        : [],
  };
}

const toLoads = (loads: LecturerLoadDto[]): Record<string, LecturerLoad> =>
  Object.fromEntries(loads.map((l) => [l.lecturerId, { ...l }]));

// TopicService của các màn Giáo vụ trên /api/topics. Xác nhận/công bố/nhắc lệch theo lô
// trả kết quả từng đề tài (PDR-049); máy chủ tính lại điều kiện từ phiếu điểm.
export function createApiTopicService(
  rounds: RoundService = defaultRoundService,
): TopicService {
  return {
    // Getter: tính khi dùng (giờ giả lập nạp sau) và vì topicService.ts import vòng với file này.
    get today() {
      return localToday();
    },

    async roundState(roundId) {
      const round: Round = await rounds.get(roundId);
      return { roundId, roundName: round.name, roundStatus: round.status };
    },

    // GET /api/topics?roundId= → { round, items, loads }; lọc ở client như kho demo.
    async list(filters) {
      const data = await call<RoundTopicList>(
        `/topics?roundId=${enc(filters.roundId)}`,
      );
      const all = data.items.map(toTopic);
      return {
        round: {
          roundId: data.round.roundId,
          roundName: data.round.roundName,
          roundStatus: data.round.roundStatus,
        },
        items: filterTopics(all, filters),
        roundTotal: all.length,
        loads: toLoads(data.loads),
      };
    },

    // GET /api/topics/{id} → TopicDetailDto kèm lịch sử; 404 khi không có.
    async get(id) {
      return toTopic(await call<TopicDetailDto>(`/topics/${enc(id)}`));
    },

    async listSupervisors(roundId) {
      const round = await rounds.get(roundId);
      const people = await rounds.listParticipants('lecturer');
      return people
        .filter((p) => round.lecturerIds.includes(p.id))
        .map((p) => ({ id: p.id, code: p.code, name: p.name }));
    },

    confirmResults: (ids) =>
      call<ResultOutcome[]>(
        '/topics/results/confirm',
        json('POST', { topicIds: ids }),
      ),

    // 409 (đã công bố, chưa xác nhận) trả thành kết quả bị bỏ qua để màn hình hiện lý do.
    async unconfirmResult(id, reason) {
      try {
        return await call<ResultOutcome>(
          `/topics/${enc(id)}/results/unconfirm`,
          json('POST', { reason }),
        );
      } catch (err: unknown) {
        if (err instanceof TopicRuleError || err instanceof ApiError)
          return {
            topicId: id,
            code: '',
            title: '',
            ok: false,
            message: err.message,
          };
        throw err;
      }
    },

    publishResults: (ids) =>
      call<ResultOutcome[]>(
        '/topics/results/publish',
        json('POST', { topicIds: ids }),
      ),

    remindDeviations: (ids, message) =>
      call<ResultOutcome[]>(
        '/topics/results/remind',
        json('POST', { topicIds: ids, message: message ?? null }),
      ),
  };
}

// --- Giảng viên: Đề tài của tôi ---

export interface LecturerTopicService {
  // Đợt GV tham gia (không gồm Nháp), mới nhất trước.
  listRounds(): Promise<Round[]>;
  listMine(roundId: string): Promise<LecturerTopicList>;
  // Vượt mức đề tài chỉ cảnh báo: màn hình đọc lại load sau khi lưu.
  create(roundId: string, input: TopicInput): Promise<TopicDto>;
  update(id: string, input: TopicInput): Promise<TopicDto>;
  remove(id: string): Promise<void>;
  // PDR-092: dryRun = chỉ kiểm tra; ngược lại gửi các dòng hợp lệ, dòng lỗi bỏ qua.
  importTopics(
    roundId: string,
    rows: TopicImportRow[],
    dryRun: boolean,
  ): Promise<TopicImportResult>;
}

const topicBody = (input: TopicInput) => ({
  title: input.title,
  field: input.field,
  description: input.description,
  requirements: input.requirements.trim() || null,
  ...(input.reservedStudentIds
    ? { reservedStudentIds: input.reservedStudentIds }
    : {}),
});

export function createLecturerTopicService(): LecturerTopicService {
  return {
    listRounds: () => call<Round[]>('/rounds'),

    listMine: (roundId) =>
      call<LecturerTopicList>(`/topics/mine?roundId=${enc(roundId)}`),

    create: (roundId, input) =>
      call<TopicDto>('/topics', json('POST', { roundId, ...topicBody(input) })),

    update: (id, input) =>
      call<TopicDto>(`/topics/${enc(id)}`, json('PUT', topicBody(input))),

    async remove(id) {
      await call<boolean>(`/topics/${enc(id)}`, json('DELETE'));
    },

    importTopics: (roundId, rows, dryRun) =>
      call<TopicImportResult>(
        dryRun ? '/topics/import/preview' : '/topics/import',
        json('POST', { roundId, rows }),
      ),
  };
}

export const lecturerTopicService: LecturerTopicService =
  createLecturerTopicService();

// --- Sinh viên: danh sách đề tài đã công bố và ghi danh nhóm (PDR-053, PDR-054) ---

// Lỗi khi ghi danh/hủy. kind = 'member' (400: mã thành viên không hợp lệ, hiện dưới ô nhập);
// 'rule' (403/409: đề tài vừa có nhóm khác nhận, hết hạn đăng ký, hủy lặp...). message lấy từ máy chủ.
export class RegistrationError extends Error {
  readonly kind: 'member' | 'rule';

  constructor(message: string, kind: 'member' | 'rule') {
    super(message);
    this.name = 'RegistrationError';
    this.kind = kind;
  }
}

async function registrationCall(
  path: string,
  init: RequestInit,
): Promise<MyRegistration> {
  try {
    return await apiRequest<MyRegistration>(path, init);
  } catch (err: unknown) {
    if (err instanceof ApiError) {
      if (err.status === 404) throw new TopicNotFoundError();
      if (err.status === 400)
        throw new RegistrationError(err.message, 'member');
      if (err.status === 403 || err.status === 409)
        throw new RegistrationError(err.message, 'rule');
    }
    throw err;
  }
}

export interface StudentTopicService {
  listRounds(): Promise<Round[]>;
  // 409 (TopicRuleError) khi Giáo vụ chưa công bố danh sách.
  listPublished(roundId: string): Promise<RoundTopicList>;
  // 404 (TopicNotFoundError) cả khi sinh viên không được xem đề tài.
  get(id: string): Promise<TopicDetailDto>;
  // Nhóm, đề tài đang giữ và lịch sử ghi danh của sinh viên trong đợt.
  myRegistration(roundId: string): Promise<MyRegistration>;
  // Người gọi là đại diện; memberCodes là mã các thành viên còn lại (rỗng nếu đăng ký một mình
  // hoặc ghi danh lại bằng nhóm cũ); tối đa MaxGroupSize - 1 mã (PDR-069).
  register(topicId: string, memberCodes: string[]): Promise<MyRegistration>;
  // Đại diện nhóm hủy cho cả nhóm (PDR-047, sửa 2026-12-12).
  cancel(topicId: string): Promise<MyRegistration>;
}

export function createStudentTopicService(): StudentTopicService {
  return {
    listRounds: () => call<Round[]>('/rounds'),
    listPublished: (roundId) =>
      call<RoundTopicList>(`/topics/published?roundId=${enc(roundId)}`),
    get: (id) => call<TopicDetailDto>(`/topics/${enc(id)}`),
    myRegistration: (roundId) =>
      call<MyRegistration>(`/topics/my-registration?roundId=${enc(roundId)}`),
    register: (topicId, memberCodes) =>
      registrationCall(
        `/topics/${enc(topicId)}/registration`,
        json('POST', {
          memberCodes: memberCodes.map((c) => c.trim()).filter(Boolean),
        }),
      ),
    cancel: (topicId) =>
      registrationCall(`/topics/${enc(topicId)}/registration`, json('DELETE')),
  };
}

export const studentTopicService: StudentTopicService =
  createStudentTopicService();

// --- Đề xuất đề tài (P03-S03) ---

const proposalBody = (input: ProposalInput | ProposalUpdateInput) => ({
  ...('roundId' in input ? { roundId: input.roundId } : {}),
  supervisorIds: input.supervisorIds,
  title: input.title,
  field: input.field,
  description: input.description,
  requirements: input.requirements.trim() || null,
  ...('memberCodes' in input ? { memberCodes: input.memberCodes } : {}),
});

export interface StudentProposalService {
  listRounds(): Promise<Round[]>;
  listMine(roundId: string): Promise<StudentProposals>;
  listSupervisors(roundId: string): Promise<TopicPerson[]>;
  create(input: ProposalInput): Promise<TopicDto>;
  update(id: string, input: ProposalUpdateInput): Promise<TopicDto>;
  cancel(id: string): Promise<TopicDto>;
}

export function createStudentProposalService(): StudentProposalService {
  return {
    listRounds: () => call<Round[]>('/rounds'),
    listMine: (roundId) =>
      call<StudentProposals>(`/topics/my-proposals?roundId=${enc(roundId)}`),
    listSupervisors: (roundId) =>
      call<TopicPerson[]>(
        `/topics/proposal-supervisors?roundId=${enc(roundId)}`,
      ),
    create: (input) =>
      call<TopicDto>('/topics/proposals', json('POST', proposalBody(input))),
    update: (id, input) =>
      call<TopicDto>(
        `/topics/proposals/${enc(id)}`,
        json('PUT', proposalBody(input)),
      ),
    cancel: (id) =>
      call<TopicDto>(`/topics/proposals/${enc(id)}`, json('DELETE')),
  };
}

export const studentProposalService: StudentProposalService =
  createStudentProposalService();

export interface LecturerProposalService {
  listRounds(): Promise<Round[]>;
  list(roundId: string): Promise<LecturerProposals>;
  accept(id: string): Promise<TopicDto>;
  // Lý do không bắt buộc (PDR-092).
  reject(id: string, reason: string): Promise<TopicDto>;
}

export function createLecturerProposalService(): LecturerProposalService {
  return {
    listRounds: () => call<Round[]>('/rounds'),
    list: (roundId) =>
      call<LecturerProposals>(`/topics/proposals?roundId=${enc(roundId)}`),
    accept: (id) =>
      call<TopicDto>(`/topics/proposals/${enc(id)}/accept`, json('POST')),
    reject: (id, reason) =>
      call<TopicDto>(
        `/topics/proposals/${enc(id)}/reject`,
        json('POST', { reason }),
      ),
  };
}

export const lecturerProposalService: LecturerProposalService =
  createLecturerProposalService();
