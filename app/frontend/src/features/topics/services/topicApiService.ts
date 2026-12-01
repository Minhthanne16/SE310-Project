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
import type {
  LecturerLoad,
  LecturerLoadDto,
  LecturerProposals,
  LecturerTopicList,
  MyRegistration,
  ProposalInput,
  ProposalUpdateInput,
  RoundTopicList,
  StudentProposals,
  TopicPerson,
  ApiScoreRole,
  ScoreRole,
  Topic,
  TopicDetailDto,
  TopicDto,
  TopicInput,
  TopicResultDto,
} from '@/types/topic';

function enc(value: string): string {
  return encodeURIComponent(value);
}

// Khai báo hàm (không phải const) vì topicService.ts và file này import nhau:
// topicService gọi createApiTopicService khi nạp module.
function localToday(): string {
  const d = new Date();
  const p = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`;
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

const ROLE_OF: Record<ApiScoreRole, ScoreRole> = {
  Chair: 'CTHĐ',
  Secretary: 'TKHĐ',
  Supervisor: 'CBHD',
  Reviewer: 'CBPB',
};

// TopicDto.result (P07-S03) → điểm, cấu hình đợt và điều kiện xử lý kết quả.
function toResult(
  result: TopicResultDto | null | undefined,
): Pick<Topic, 'scores' | 'grading' | 'result'> {
  if (!result) return { scores: [] };
  return {
    scores: result.students.map((s) => ({
      studentId: s.studentId,
      code: s.code,
      name: s.name,
      scores: {
        CTHĐ: s.chair,
        TKHĐ: s.secretary,
        CBHD: s.supervisor,
        CBPB: s.reviewer,
      },
      total: s.total,
      grade: s.grade,
      deviations: s.deviations.map((d) => ({
        role: ROLE_OF[d.role],
        diff: d.difference,
      })),
    })),
    grading: {
      weightChair: result.weightChair,
      weightSecretary: result.weightSecretary,
      weightSupervisor: result.weightSupervisor,
      weightReviewer: result.weightReviewer,
      deviationThreshold: result.deviationThreshold,
    },
    result: {
      confirmBlocker: result.confirmBlocker,
      publishBlocker: result.publishBlocker,
      remindBlocker: result.remindBlocker,
      reminderRecipients: result.reminderRecipients,
      chair: result.chair?.name ?? null,
      secretary: result.secretary?.name ?? null,
    },
  };
}

// TopicDto có phần đề tài (P03-S01), nhóm (P03-S02), đề cương (P04-S01), phản biện (P05-S02), lịch bảo vệ
// (P06, chỉ ở chi tiết) và kết quả (P07-S03, chỉ Giáo vụ).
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
    ...toResult(dto.result),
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

// Thao tác trên một đề tài: lỗi quy tắc (400/404/409) thành kết quả bị từ chối
// kèm lý do của máy chủ.
async function resultAction(
  topicId: string,
  path: string,
  body: unknown,
  prefix = '',
): Promise<ResultOutcome> {
  try {
    return await apiRequest<ResultOutcome>(path, json('POST', body));
  } catch (err: unknown) {
    if (err instanceof ApiError && [400, 404, 409].includes(err.status))
      return {
        topicId,
        code: '',
        title: '',
        ok: false,
        message: `${prefix}${err.message}`,
      };
    throw err;
  }
}

// TopicService của các màn Giáo vụ trên /api/topics.
export function createApiTopicService(
  rounds: RoundService = defaultRoundService,
): TopicService {
  return {
    today: localToday(),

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

    // POST /api/topics/results/confirm|publish { topicIds } → kết quả từng đề tài.
    confirmResults: (ids) =>
      call<ResultOutcome[]>(
        '/topics/results/confirm',
        json('POST', { topicIds: ids }),
      ),
    publishResults: (ids) =>
      call<ResultOutcome[]>(
        '/topics/results/publish',
        json('POST', { topicIds: ids }),
      ),

    unconfirmResult: (id, reason) =>
      resultAction(id, `/topics/${enc(id)}/results/unconfirm`, { reason }),

    // Mỗi đề tài một yêu cầu, lần lượt để báo cáo theo từng đề tài.
    async remindDeviations(ids, message) {
      const outcomes: ResultOutcome[] = [];
      for (const id of ids)
        outcomes.push(
          await resultAction(
            id,
            `/topics/${enc(id)}/deviation-reminders`,
            { message: message?.trim() || null },
            'Bỏ qua: ',
          ),
        );
      return outcomes;
    },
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
}

const topicBody = (input: TopicInput) => ({
  title: input.title,
  field: input.field,
  description: input.description,
  requirements: input.requirements.trim() || null,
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
  // Người gọi là đại diện; memberCode là mã sinh viên thành viên thứ hai (rỗng nếu đăng ký một mình
  // hoặc ghi danh lại bằng nhóm cũ).
  register(topicId: string, memberCode: string): Promise<MyRegistration>;
  // Bất kỳ thành viên nào hủy cho cả nhóm (PDR-047).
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
    register: (topicId, memberCode) =>
      registrationCall(
        `/topics/${enc(topicId)}/registration`,
        json('POST', {
          memberCodes: memberCode.trim() ? [memberCode.trim()] : [],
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
  supervisorId: input.supervisorId,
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
