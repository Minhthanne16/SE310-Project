import { addDays } from '@/features/rounds/roundUtils';
import {
  DEFAULT_GRADE_BOUNDS,
  MILESTONE_DEFS,
  TOPIC_STATUSES,
  isSettledTopicStatus,
  type AccountStatus,
  type Milestone,
  type Participant,
  type ParticipantKind,
  type Round,
  type RoundNotification,
  type TopicStatus,
  type TopicSummary,
} from '@/types/round';

// Ngày "hôm nay" cố định của dữ liệu demo (thứ Hai); dữ liệu mẫu tính quanh
// ngày này để màn hình luôn có đợt đang diễn ra, sắp tới và đã qua.
export const DEMO_TODAY = '2026-10-26';

type DatePair = [string, string] | null;

export function buildMilestones(dates: DatePair[]): Milestone[] {
  return MILESTONE_DEFS.map((def, index) => ({
    key: def.key,
    name: def.name,
    startDate: dates[index]?.[0] ?? '',
    endDate: dates[index]?.[1] ?? '',
    notifyAudience: 'Tất cả',
    allowLate: def.hasLateToggle ? def.key !== 'finalize' : null,
    remindDaysBefore: def.key === 'final' ? 7 : 3,
    // PDR-041: mốc bật nộp trễ có hạn trễ riêng, ở dữ liệu mẫu là 3 ngày sau hạn thường.
    ...(def.hasLateToggle && def.key !== 'finalize' && dates[index]?.[1]
      ? { lateEndDate: addDays(dates[index]![1], 3) }
      : {}),
  }));
}

// Tài khoản mẫu đa số đang hoạt động; vài người chưa đăng nhập lần đầu.
const NOT_LOGGED_IN = new Set(['CB106', '22520012', '22520030', '22520031']);
const accountOf = (code: string): AccountStatus =>
  NOT_LOGGED_IN.has(code) ? 'Chưa đăng nhập' : 'Đang hoạt động';

const lecturer = (code: string, name: string, unit: string): Participant => ({
  id: code,
  code,
  name,
  unit,
  email: `${code.toLowerCase()}@truong.edu.vn`,
  accountStatus: accountOf(code),
});

const student = (code: string, name: string, unit: string): Participant => ({
  id: code,
  code,
  name,
  unit,
  email: `${code}@student.truong.edu.vn`,
  accountStatus: accountOf(code),
});

export function seedParticipants(): Record<ParticipantKind, Participant[]> {
  return {
    lecturer: [
      lecturer('CB101', 'Nguyễn Thị Hương', 'Công nghệ phần mềm'),
      lecturer('CB102', 'Trần Quốc Bảo', 'Hệ thống thông tin'),
      lecturer('CB103', 'Vũ Đức Anh', 'Mạng máy tính'),
      lecturer('CB104', 'Lê Minh Tuấn', 'Khoa học máy tính'),
      lecturer('CB105', 'Phan Thị Lan', 'Công nghệ phần mềm'),
      lecturer('CB106', 'Đặng Văn Hải', 'An toàn thông tin'),
    ],
    student: [
      student('22520001', 'Nguyễn Văn An', 'KTPM2022'),
      student('22520002', 'Lê Thị Bình', 'KTPM2022'),
      student('22520003', 'Hoàng Gia Huy', 'HTTT2022'),
      student('22520004', 'Đỗ Thu Trang', 'ATTT2022'),
      student('22520005', 'Phạm Quốc Khánh', 'KTPM2022'),
      student('22520006', 'Bùi Thị Mai', 'HTTT2022'),
      student('22520007', 'Ngô Thanh Sơn', 'KHMT2022'),
      student('22520008', 'Trịnh Hoài Nam', 'KHMT2022'),
      student('22520009', 'Võ Ngọc Ánh', 'ATTT2022'),
      student('22520010', 'Đinh Công Minh', 'KTPM2021'),
      student('22520011', 'Lý Thùy Dung', 'HTTT2021'),
      student('22520012', 'Dương Quang Vinh', 'KTPM2021'),
      // 13–30: sinh viên của đợt VB1 HK1 2026–2027 (đủ để mỗi đề tài mẫu có nhóm).
      student('22520013', 'Nguyễn Hoàng Long', 'KTPM2022'),
      student('22520014', 'Trần Thị Thu Hà', 'HTTT2022'),
      student('22520015', 'Lê Minh Quân', 'KHMT2022'),
      student('22520016', 'Phạm Ngọc Diệp', 'ATTT2022'),
      student('22520017', 'Vũ Anh Tuấn', 'KTPM2022'),
      student('22520018', 'Đặng Khánh Linh', 'KTPM2022'),
      student('22520019', 'Hoàng Đức Thịnh', 'HTTT2022'),
      student('22520020', 'Bùi Phương Nhi', 'KHMT2022'),
      student('22520021', 'Ngô Quốc Việt', 'ATTT2022'),
      student('22520022', 'Đỗ Hải Yến', 'KTPM2022'),
      student('22520023', 'Lý Gia Bảo', 'HTTT2022'),
      student('22520024', 'Phan Thanh Tâm', 'KHMT2022'),
      student('22520025', 'Võ Minh Khôi', 'KTPM2022'),
      student('22520026', 'Trịnh Thùy Linh', 'ATTT2022'),
      student('22520027', 'Đinh Quang Huy', 'KTPM2022'),
      student('22520028', 'Dương Bảo Ngọc', 'HTTT2022'),
      student('22520029', 'Mai Văn Phúc', 'KHMT2022'),
      student('22520030', 'Cao Thị Hồng', 'KTPM2022'),
      // 31: sinh viên đợt VB1 HK2 2025–2026 có đề tài Không đủ điều kiện công bố.
      student('22520031', 'Nguyễn Minh Tú', 'KTPM2021'),
    ],
  };
}

function topics(
  counts: Partial<Record<TopicStatus, number>>,
  finished = false,
): TopicSummary {
  const byStatus: Record<TopicStatus, number> = {
    'Chưa đăng ký': 0,
    'Chờ GV duyệt': 0,
    'Đã đăng ký': 0,
    'Bị từ chối': 0,
    'Đã hủy': 0,
    'Đang thực hiện': 0,
    'Đang cho điểm': 0,
    'Đã cho điểm': 0,
    'Có lệch điểm': 0,
    'Đã xác nhận': 0,
    'Đã hoàn tất': 0,
    'Không đủ điều kiện công bố': 0,
    'Không có nhóm': 0,
    ...counts,
  };
  const total = Object.values(byStatus).reduce((sum, n) => sum + n, 0);
  // Đợt đã kết thúc không còn đề tài chờ kết quả (PDR-031) dù dữ liệu mẫu cũ
  // còn một đề tài Đã cho điểm để minh họa phiếu chưa chốt bản cuối.
  const pendingResultCount = finished
    ? 0
    : TOPIC_STATUSES.filter((s) => !isSettledTopicStatus(s)).reduce(
        (sum, s) => sum + byStatus[s],
        0,
      );
  return { total, pendingResultCount, byStatus };
}

// topicSummary khớp kho đề tài mẫu (features/topics/services/topicSeed.ts),
// có test giữ đồng bộ; pendingResultCount = số đề tài chưa ở trạng thái kết
// thúc (0 với đợt đã kết thúc).
// Bốn đợt mẫu của canvas (vb1, vb2, ths, vb1o) cộng một đợt Nháp.
const DEFAULT_GRADING = {
  weightChair: 1,
  weightSecretary: 1,
  weightSupervisor: 2,
  weightReviewer: 2,
  deviationThreshold: 2,
  ...DEFAULT_GRADE_BOUNDS,
};

export function seedRounds(): Round[] {
  const withAudience = (ms: Milestone[]): Milestone[] =>
    ms.map((m) => ({
      ...m,
      notifyAudience:
        m.key === 'topicSubmission'
          ? 'Giảng viên'
          : m.key === 'topicRegistration'
            ? 'Sinh viên'
            : 'Tất cả',
    }));

  const list: Omit<Round, 'maxGroupSize' | 'grading'>[] = [
    {
      id: 'r-vb1-hk1',
      name: 'Văn bằng 1 · HK1 2026–2027',
      program: 'Văn bằng 1',
      periodLabel: 'HK1 2026–2027',
      status: 'Đang diễn ra',
      lecturerLoadMin: 0,
      lecturerLoadMax: 0,
      // Công bố đầu mốc "Công bố đề tài · SV đăng ký".
      topicsPublishedAt: '2026-09-21T08:00:00.000Z',
      milestones: withAudience(
        buildMilestones([
          ['2026-09-07', '2026-09-18'],
          ['2026-09-21', '2026-10-02'],
          ['2026-10-05', '2026-10-16'],
          ['2026-10-19', '2026-10-30'],
          ['2026-11-23', '2026-12-04'],
          ['2026-12-07', '2026-12-11'],
          ['2026-12-14', '2026-12-23'],
          ['2026-12-21', '2026-12-31'],
          ['2027-01-04', '2027-01-15'],
        ]),
      ),
      lecturerIds: ['CB101', 'CB102', 'CB103'],
      studentIds: [
        '22520001',
        '22520002',
        '22520003',
        '22520004',
        ...Array.from({ length: 18 }, (_, i) => `225200${13 + i}`),
      ],
      // Mọi sinh viên có trong nhóm của một đề tài (kể cả đề xuất bị từ chối).
      lockedStudentIds: [
        '22520001',
        '22520002',
        '22520003',
        '22520004',
        ...Array.from({ length: 17 }, (_, i) => `225200${13 + i}`),
      ],
      // Đăng ký đã đóng (02/10): đề tài GV gửi chưa có nhóm là Không có nhóm.
      topicSummary: topics({
        'Không có nhóm': 5,
        'Chờ GV duyệt': 1,
        'Đã đăng ký': 3,
        'Bị từ chối': 1,
        'Đang thực hiện': 2,
        'Đang cho điểm': 2,
        'Đã cho điểm': 1,
        'Có lệch điểm': 1,
        'Đã xác nhận': 2,
      }),
    },
    {
      id: 'r-vb2-hk1',
      name: 'Văn bằng 2 · HK1 2026–2027',
      program: 'Văn bằng 2',
      periodLabel: 'HK1 2026–2027',
      status: 'Đang diễn ra',
      lecturerLoadMin: 0,
      lecturerLoadMax: 0,
      topicsPublishedAt: '2026-09-28T08:00:00.000Z',
      milestones: withAudience(
        buildMilestones([
          ['2026-09-14', '2026-09-25'],
          ['2026-09-28', '2026-10-09'],
          ['2026-10-12', '2026-11-06'],
          ['2026-11-09', '2026-11-27'],
          ['2026-11-30', '2026-12-18'],
          ['2026-12-21', '2026-12-25'],
          ['2027-01-04', '2027-01-15'],
          ['2027-01-11', '2027-01-22'],
          ['2027-01-25', '2027-02-05'],
        ]),
      ),
      lecturerIds: ['CB102', 'CB104'],
      studentIds: ['22520005', '22520006', '22520007'],
      lockedStudentIds: ['22520005', '22520006', '22520007'],
      topicSummary: topics({ 'Đã đăng ký': 2, 'Chờ GV duyệt': 1 }),
    },
    {
      id: 'r-ths-1-2026',
      name: 'Thạc sĩ · Đợt 1/2026',
      program: 'Thạc sĩ',
      periodLabel: 'Đợt 1/2026',
      status: 'Đang diễn ra',
      lecturerLoadMin: 0,
      lecturerLoadMax: 0,
      // Chưa công bố dù đăng ký đã hết hạn (28/08): chặn công bố, cần lùi mốc.
      topicsPublishedAt: null,
      milestones: withAudience(
        buildMilestones([
          ['2026-08-03', '2026-08-14'],
          ['2026-08-17', '2026-08-28'],
          ['2026-08-31', '2026-09-18'],
          ['2026-09-21', '2026-10-09'],
          ['2026-10-12', '2026-11-13'],
          ['2026-11-16', '2026-11-20'],
          ['2026-11-23', '2026-12-04'],
          ['2026-12-01', '2026-12-11'],
          ['2026-12-14', '2026-12-23'],
        ]),
      ),
      lecturerIds: ['CB101', 'CB105', 'CB106'],
      studentIds: ['22520008', '22520009'],
      lockedStudentIds: ['22520008', '22520009'],
      topicSummary: topics({
        'Chưa đăng ký': 4,
        'Chờ GV duyệt': 1,
        'Bị từ chối': 1,
      }),
    },
    {
      id: 'r-vb2-hk2-nhap',
      name: 'Văn bằng 2 · HK2 2026–2027',
      program: 'Văn bằng 2',
      periodLabel: 'HK2 2026–2027',
      status: 'Nháp',
      lecturerLoadMin: 0,
      lecturerLoadMax: 0,
      topicsPublishedAt: null,
      // Mới có hai mốc đầu có ngày: mở đợt sẽ hiện cảnh báo việc chưa xong.
      milestones: buildMilestones([
        ['2027-02-01', '2027-02-12'],
        ['2027-02-15', '2027-02-26'],
      ]),
      lecturerIds: ['CB103', 'CB104'],
      studentIds: [],
      lockedStudentIds: [],
      topicSummary: topics({}),
    },
    {
      id: 'r-vb1-hk2-2025',
      name: 'Văn bằng 1 · HK2 2025–2026',
      program: 'Văn bằng 1',
      periodLabel: 'HK2 2025–2026',
      status: 'Đã kết thúc',
      lecturerLoadMin: 0,
      lecturerLoadMax: 0,
      topicsPublishedAt: '2026-02-16T08:00:00.000Z',
      milestones: withAudience(
        buildMilestones([
          ['2026-02-02', '2026-02-13'],
          ['2026-02-16', '2026-02-27'],
          ['2026-03-02', '2026-03-13'],
          ['2026-03-30', '2026-04-10'],
          ['2026-05-04', '2026-05-15'],
          ['2026-05-18', '2026-05-22'],
          ['2026-05-25', '2026-06-05'],
          ['2026-06-01', '2026-06-12'],
          ['2026-06-15', '2026-06-26'],
        ]),
      ),
      lecturerIds: ['CB101', 'CB102', 'CB103', 'CB104'],
      studentIds: ['22520010', '22520011', '22520012', '22520031'],
      lockedStudentIds: ['22520010', '22520011', '22520012', '22520031'],
      topicSummary: topics(
        {
          'Đã cho điểm': 1,
          'Đã hoàn tất': 2,
          'Không đủ điều kiện công bố': 1,
          'Không có nhóm': 1,
        },
        true,
      ),
    },
  ];

  const participants = seedParticipants();
  return list.map((r) => ({
    ...r,
    maxGroupSize: 2,
    grading: DEFAULT_GRADING,
    lecturerRoles: r.lecturerIds.map((id) => {
      const p = participants.lecturer.find((l: Participant) => l.id === id);
      return {
        userId: id,
        code: p?.code ?? id,
        name: p?.name ?? id,
        email: p?.email ?? '',
        unit: p?.unit ?? '',
        isSupervisor: true,
        isReviewer: true,
        isCommittee: true,
      };
    }),
  }));
}

export function seedNotifications(): RoundNotification[] {
  const row = (
    id: string,
    roundId: string,
    createdAt: string,
    title: string,
    sender: string,
    source: RoundNotification['source'],
    mine: boolean,
    body: string,
  ): RoundNotification => ({
    id,
    roundId,
    createdAt,
    title,
    sender,
    source,
    mine,
    body,
  });
  const me = 'Phạm Minh Châu';
  return [
    row(
      'n-01',
      'r-vb1-hk1',
      '2026-10-26T08:30:00',
      'Nhắc hạn nộp báo cáo giữa kỳ',
      me,
      'Từ giáo vụ',
      true,
      'Hạn nộp báo cáo giữa kỳ là 30/10/2026. Nhóm nộp trễ cần báo giảng viên hướng dẫn.',
    ),
    row(
      'n-02',
      'r-vb1-hk1',
      '2026-10-23T14:10:00',
      'Cập nhật mẫu báo cáo giữa kỳ',
      'Lê Hoàng Nam',
      'Từ giáo vụ',
      false,
      'Mẫu báo cáo giữa kỳ đã được cập nhật phần đánh giá rủi ro. Dùng bản mới khi nộp.',
    ),
    row(
      'n-03',
      'r-vb1-hk1',
      '2026-10-20T09:00:00',
      'Lịch họp nhóm hướng dẫn tuần 8',
      'Nguyễn Thị Hương',
      'Từ giảng viên',
      false,
      'Các nhóm do cô hướng dẫn họp vào thứ Năm, 14:00, phòng B3.02.',
    ),
    row(
      'n-04',
      'r-vb1-hk1',
      '2026-10-16T16:45:00',
      'Hạn chót nộp đề cương',
      me,
      'Từ giáo vụ',
      true,
      'Hôm nay là hạn cuối nộp đề cương. Hệ thống vẫn nhận bài nộp trễ.',
    ),
    row(
      'n-05',
      'r-vb1-hk1',
      '2026-10-05T10:20:00',
      'Mở nộp đề cương',
      me,
      'Từ giáo vụ',
      true,
      'Sinh viên nộp đề cương tại mục Đề tài của tôi từ hôm nay đến 16/10/2026.',
    ),
    row(
      'n-06',
      'r-vb1-hk1',
      '2026-09-21T08:00:00',
      'Công bố danh sách đề tài',
      'Lê Hoàng Nam',
      'Từ giáo vụ',
      false,
      'Danh sách đề tài đã công bố. Sinh viên đăng ký đến hết 02/10/2026.',
    ),
    row(
      'n-07',
      'r-vb1-hk1',
      '2026-09-07T08:00:00',
      'Bắt đầu đợt khóa luận HK1 2026–2027',
      me,
      'Từ giáo vụ',
      true,
      'Đợt khóa luận đã mở. Giảng viên gửi đề tài trước 18/09/2026.',
    ),
    row(
      'n-08',
      'r-ths-1-2026',
      '2026-10-22T11:00:00',
      'Nhắc nộp báo cáo cuối kỳ',
      me,
      'Từ giáo vụ',
      true,
      'Báo cáo cuối kỳ nộp trước 13/11/2026.',
    ),
    row(
      'n-09',
      'r-ths-1-2026',
      '2026-10-12T09:30:00',
      'Hướng dẫn trình bày luận văn',
      'Phan Thị Lan',
      'Từ giảng viên',
      false,
      'Luận văn trình bày theo mẫu của khoa, tối đa 80 trang.',
    ),
    row(
      'n-10',
      'r-vb2-hk1',
      '2026-10-12T08:00:00',
      'Mở nộp đề cương đợt Văn bằng 2',
      me,
      'Từ giáo vụ',
      true,
      'Nộp đề cương từ 12/10 đến 06/11/2026.',
    ),
  ];
}
