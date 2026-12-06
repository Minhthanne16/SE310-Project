import type { Participant } from '@/types/round';
import type { LecturerLoadDto, TopicDto } from '@/types/topic';
import { formatDecimal } from '@/lib/number';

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

// 8.5 → "8.5"; tối đa hai chữ số thập phân, bỏ số 0 thừa (như ResultRules.Format).
export function formatScore(value: number | null | undefined): string {
  return formatDecimal(value, 2, '');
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
