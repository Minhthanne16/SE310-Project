import type { Participant } from '@/types/round';
import type { LecturerLoadDto, TopicDto } from '@/types/topic';
import {
  REGISTRATION_HEADER,
  TOPIC_LIST_HEADER,
  buildRegistrationTable,
} from '@/features/topics/topicExport';
import { toTopic } from '@/features/topics/services/topicApiService';
import type { XlsxTable } from '@/lib/xlsx';

export const STAGES = [
  'Đăng ký',
  'Đề cương',
  'Giữa kỳ',
  'Cuối kỳ',
  'Đánh giá',
  'Kết quả',
] as const;

export interface TopicStatisticsRow {
  topic: TopicDto;
  stages: boolean[];
  progress: string;
}

export interface StatisticsLoad extends LecturerLoadDto {
  lecturerCode: string;
  lecturerName: string;
}

export interface RoundStatistics {
  roundId: string;
  roundName: string;
  roundStatus: string;
  snapshotAt: string;
  items: TopicStatisticsRow[];
  loads: StatisticsLoad[];
  students: Participant[];
  // Bảng điểm PDR-078: mỗi SV của đề tài Đã xác nhận/Đã hoàn tất một dòng.
  grades: GradeRow[];
  gradeDistribution: GradeDistribution;
}

export interface GradeRow {
  studentId: string;
  studentCode: string;
  studentName: string;
  className: string;
  topicId: string;
  topicCode: string;
  topicTitle: string;
  supervisor: string;
  reviewer: string;
  council: string;
  chair: number | null;
  secretary: number | null;
  supervisorScore: number | null;
  reviewerScore: number | null;
  total: number | null;
  grade: string;
  status: string;
  confirmedAt: string | null;
  publishedAt: string | null;
}

// Một mức xếp loại của đợt: from ≤ điểm < to.
export interface GradeBucket {
  grade: string;
  from: number | null;
  to: number | null;
  count: number;
}

export interface GradeDistribution {
  topics: number;
  students: number;
  average: number | null;
  highest: number | null;
  lowest: number | null;
  buckets: GradeBucket[];
}

// Cùng cột và cách ghi với grades.csv của backend (StatisticsExport.GradeHeader).
export const GRADE_HEADER = [
  'MSSV',
  'Họ tên',
  'Lớp',
  'Mã đề tài',
  'Tên đề tài',
  'GV hướng dẫn',
  'GV phản biện',
  'Hội đồng',
  'CTHĐ',
  'TKHĐ',
  'CBHD',
  'CBPB',
  'Điểm KL',
  'Xếp loại',
  'Trạng thái',
  'Ngày xác nhận',
  'Ngày công bố',
];

// 8.5 → "8,5"; tối đa hai chữ số thập phân, bỏ số 0 thừa (như ResultRules.Format).
export function formatScore(value: number | null | undefined): string {
  if (value === null || value === undefined) return '';
  return String(Math.round(value * 100) / 100).replace('.', ',');
}

// Ngày giờ Việt Nam (UTC+7) dạng dd/MM/yyyy HH:mm, không phụ thuộc múi giờ máy.
export function formatVietnamDateTime(iso: string | null): string {
  if (!iso) return '';
  const time = Date.parse(iso);
  if (Number.isNaN(time)) return '';
  const d = new Date(time + 7 * 60 * 60 * 1000);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${pad(d.getUTCDate())}/${pad(d.getUTCMonth() + 1)}/${d.getUTCFullYear()} ${pad(d.getUTCHours())}:${pad(d.getUTCMinutes())}`;
}

export function gradeStatisticsTable(rows: GradeRow[]): XlsxTable {
  return {
    sheetName: 'Bảng điểm',
    header: GRADE_HEADER,
    rows: rows.map((r) => [
      r.studentCode,
      r.studentName,
      r.className,
      r.topicCode,
      r.topicTitle,
      r.supervisor,
      r.reviewer,
      r.council,
      formatScore(r.chair),
      formatScore(r.secretary),
      formatScore(r.supervisorScore),
      formatScore(r.reviewerScore),
      formatScore(r.total),
      r.grade,
      r.status,
      formatVietnamDateTime(r.confirmedAt),
      formatVietnamDateTime(r.publishedAt),
    ]),
  };
}

// "≥ 9", "8 – < 9", "< 5" theo cận xếp loại của đợt.
export function bucketRange(bucket: GradeBucket): string {
  if (bucket.from === null) return `< ${formatScore(bucket.to)}`;
  if (bucket.to === null) return `≥ ${formatScore(bucket.from)}`;
  return `${formatScore(bucket.from)} – < ${formatScore(bucket.to)}`;
}

export interface StatisticsFilters {
  status: string;
  search: string;
  supervisorId: string;
}

export function filterStatistics(
  rows: TopicStatisticsRow[],
  filters: StatisticsFilters,
): TopicStatisticsRow[] {
  const search = filters.search.trim().toLocaleLowerCase('vi');
  return rows
    .filter(
      ({ topic }) =>
        (!filters.status || topic.status === filters.status) &&
        (!filters.supervisorId ||
          topic.supervisor.id === filters.supervisorId) &&
        (!search ||
          [
            topic.code,
            topic.title,
            topic.supervisor.code,
            topic.supervisor.name,
            ...topic.group.flatMap((member) => [member.code, member.name]),
          ].some((value) => value.toLocaleLowerCase('vi').includes(search))),
    )
    .sort((a, b) => a.topic.code.localeCompare(b.topic.code));
}

export function topicStatisticsTable(rows: TopicStatisticsRow[]): XlsxTable {
  return {
    sheetName: 'Đề tài',
    header: TOPIC_LIST_HEADER,
    rows: rows.map(({ topic, progress }) => [
      topic.code,
      topic.title,
      topic.field,
      topic.supervisor.name,
      topic.group.map((member) => `${member.code} ${member.name}`).join('; '),
      topic.source,
      topic.status,
      progress,
    ]),
  };
}

export function registrationStatisticsTable(data: RoundStatistics): XlsxTable {
  const topics = [...data.items].sort((a, b) =>
    a.topic.code.localeCompare(b.topic.code),
  );
  const table = buildRegistrationTable(
    data.students,
    topics.map((item) => toTopic(item.topic)),
  );
  return { ...table, header: REGISTRATION_HEADER };
}
