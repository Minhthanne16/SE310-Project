import { expect, it } from 'vitest';
import {
  LECTURER_LOAD_MAX,
  LECTURER_LOAD_MIN,
  avatarInitials,
  confirmResultBlocker,
  FINAL_NOT_LOCKED,
  deviationRecipients,
  displayStatus,
  gradingStatus,
  publishResultBlocker,
  remindDeviationBlocker,
  countsTowardLoad,
  dateOf,
  formatComponentScore,
  formatScore,
  lecturerLoads,
  loadLevel,
  shortName,
  thesisCell,
  timeOf,
  thesisProgress,
  scoreDeviations,
  studentDeviations,
  studentTotal,
  totalScore,
} from '@/features/topics/topicUtils';
import { seedTopics } from '@/features/topics/services/topicSeed';
import type { Topic } from '@/types/topic';

const find = (code: string): Topic =>
  seedTopics().find((t) => t.code === code)!;

it('computes the weighted total with two-decimal rounding', () => {
  // (8 + 8.5 + 18 + 17) / 6 = 8.5833...
  expect(totalScore({ CTHĐ: 8, TKHĐ: 8.5, CBHD: 9, CBPB: 8.5 })).toBe(8.6);
  // 50 / 6 = 8.3333...
  expect(totalScore({ CTHĐ: 7, TKHĐ: 8, CBHD: 8.5, CBPB: 9 })).toBe(8.3);
  // 11 / 6 = 1.8333...
  expect(totalScore({ CTHĐ: 0, TKHĐ: 1, CBHD: 2, CBPB: 3 })).toBe(1.8);
  // Hòa ở nửa trăm: (705 + 800 + 1700 + 1700) / 6 = 817.5 → 8.2.
  expect(totalScore({ CTHĐ: 7.05, TKHĐ: 8, CBHD: 8.5, CBPB: 8.5 })).toBe(8.2);
  expect(totalScore({ CTHĐ: 5, TKHĐ: 5, CBHD: 5, CBPB: 5 })).toBe(5);
  expect(totalScore({ CTHĐ: 10, TKHĐ: 10, CBHD: 10, CBPB: 10 })).toBe(10);
});

it('returns null unless all four scores are present', () => {
  expect(totalScore({ CTHĐ: null, TKHĐ: 8, CBHD: 9, CBPB: 8 })).toBeNull();
  expect(totalScore({ CTHĐ: 8, TKHĐ: 8, CBHD: 9, CBPB: null })).toBeNull();
  // 0 là điểm hợp lệ, không phải thiếu.
  expect(totalScore({ CTHĐ: 0, TKHĐ: 0, CBHD: 0, CBPB: 0 })).toBe(0);
});

it('formats scores with a decimal point', () => {
  expect(formatScore(8.5)).toBe('8.5');
  expect(formatScore(null)).toBe('—');
});

it('classifies the lecturer load against the given min and max', () => {
  expect(loadLevel(7, 2, 6)).toBe('over');
  expect(loadLevel(6, 2, 6)).toBe('ok');
  expect(loadLevel(2, 2, 6)).toBe('ok');
  expect(loadLevel(1, 2, 6)).toBe('below');
});

it('does not warn while the limits are unset (0)', () => {
  expect(LECTURER_LOAD_MIN).toBe(0);
  expect(LECTURER_LOAD_MAX).toBe(0);
  expect(loadLevel(0)).toBe('ok');
  expect(loadLevel(99)).toBe('ok');
});

it('counts GV topics and accepted SV proposals only', () => {
  expect(countsTowardLoad(find('VB1-01'))).toBe(true);
  expect(countsTowardLoad(find('VB1-07'))).toBe(true); // SV đề xuất, đã đăng ký
  expect(countsTowardLoad(find('VB1-11'))).toBe(false); // Chờ GV duyệt
  expect(countsTowardLoad(find('VB1-12'))).toBe(false); // Bị từ chối
  const loads = lecturerLoads(
    seedTopics().filter((t) => t.roundId === 'r-vb1-hk1'),
    ['CB101', 'CB102', 'CB103'],
    { min: 2, max: 6 },
  );
  expect(loads.CB101).toMatchObject({ count: 8, level: 'over' });
  expect(loads.CB102).toMatchObject({ count: 6, level: 'ok' });
  expect(loads.CB103).toMatchObject({ count: 2, level: 'ok' });
});

it('describes thesis progress', () => {
  expect(thesisProgress(find('VB1-01'))).toBe('—'); // Không có nhóm
  expect(thesisProgress(find('VB1-03'))).toBe('Chờ nộp đề cương');
  expect(thesisProgress(find('VB1-04'))).toBe('Giữa kỳ · v2');
  expect(thesisProgress(find('VB1-25-01'))).toBe('Bản khóa luận · v4');
});

it('formats component scores with one decimal, keeping hundredths', () => {
  expect(formatComponentScore(8)).toBe('8.0');
  expect(formatComponentScore(8.5)).toBe('8.5');
  expect(formatComponentScore(7.05)).toBe('7.05');
  expect(formatComponentScore(null)).toBe('—');
});

it('builds the thesis cell, abbreviated names and initials', () => {
  const topics = seedTopics();
  const none = topics.find((t) => t.submissions.length === 0)!;
  expect(thesisCell(none)).toEqual({
    label: 'Chưa nộp',
    sub: 'Chưa có báo cáo cuối kỳ',
    tone: 'none',
  });
  expect(thesisCell({ ...none, thesisWaitingException: true }).label).toBe(
    'Chờ ngoại lệ',
  );
  const done = topics.find((t) => t.status === 'Đã hoàn tất')!;
  expect(thesisCell(done).label).toBe('Chốt bản cuối');
  expect(thesisCell(done).sub).toBe(
    `${done.submissions.filter((s) => s.kind === 'Bản khóa luận').length} phiên bản`,
  );
  expect(shortName('Nguyễn Văn An')).toBe('N.V. An');
  expect(avatarInitials('TS. Trần Minh Khoa')).toBe('TK');
  expect(avatarInitials('Nguyễn Thị Hương')).toBe('NH');
  expect(dateOf('2026-10-26T08:05:00')).toBe('26/10/2026');
  expect(timeOf('2026-10-26T08:05:00')).toBe('08:05');
});

const sc = (
  CTHĐ: number | null,
  TKHĐ: number | null,
  CBHD: number | null,
  CBPB: number | null,
) => ({ CTHĐ, TKHĐ, CBHD, CBPB });

it('flags a score whose gap to the unrounded thesis score reaches the threshold (PDR-066)', () => {
  // Điểm KL = (c + 40) / 6: c = 5.6 cách đúng 2.00 → lệch; 5.61 cách 1.99 → không.
  const at = scoreDeviations(sc(5.6, 8, 8, 8));
  expect(at.items).toEqual([{ role: 'CTHĐ', diff: 2 }]);
  expect([...at.roles]).toEqual(['CTHĐ']);
  expect(scoreDeviations(sc(5.61, 8, 8, 8)).items).toHaveLength(0);
});

it('follows the PDR-066 example and skips incomplete sheets', () => {
  // CBHD 8, CBPB 8, CTHĐ 5, TKHĐ 7 → Điểm KL 7.3; chỉ CTHĐ lệch 2.33.
  expect(scoreDeviations(sc(5, 7, 8, 8)).items).toEqual([
    { role: 'CTHĐ', diff: 2.33 },
  ]);
  expect(totalScore(sc(5, 7, 8, 8))).toBe(7.3);
  expect(scoreDeviations(sc(5, null, null, 9)).items).toHaveLength(0);
  expect(scoreDeviations(sc(7, 7, 7, 7)).items).toHaveLength(0);
});

it('uses the round weights and threshold', () => {
  const cfg = {
    chair: 1,
    secretary: 1,
    supervisor: 1,
    reviewer: 1,
    deviationThreshold: 1.5,
  };
  // Điểm KL 7.5: CTHĐ 6 cách đúng 1.5 → lệch.
  expect(scoreDeviations(sc(6, 8, 8, 8), cfg).items).toEqual([
    { role: 'CTHĐ', diff: 1.5 },
  ]);
  expect(totalScore(sc(6.1, 8, 8, 8), cfg)).toBe(7.5);
});

it('prefers the totals and deviations computed by the server', () => {
  const row = {
    studentId: 's',
    code: 'SV1',
    name: 'A',
    scores: sc(8, 8, 8, 8),
    total: 7.9,
    deviations: [{ role: 'CBPB' as const, diff: 2.1 }],
  };
  expect(studentTotal(row)).toBe(7.9);
  expect(studentDeviations(row)).toEqual([{ role: 'CBPB', diff: 2.1 }]);
  expect(studentTotal({ ...row, total: undefined })).toBe(8);
});

// Nhóm của đề tài mẫu với điểm tùy chọn cho từng sinh viên.
const graded = (
  rows: ReturnType<typeof sc>[],
  status: Topic['status'] = 'Đang thực hiện',
): Topic => {
  const base = find('VB1-13');
  return {
    ...base,
    status,
    finalLockedVersionNo: 1,
    scores: base.group.slice(0, rows.length).map((m, i) => ({
      studentId: m.id,
      code: m.code,
      name: m.name,
      scores: rows[i],
    })),
  };
};
const none = sc(null, null, null, null);
const good = sc(8, 8, 8, 8);

it('keeps the stored status while no score exists', () => {
  expect(gradingStatus(graded([]))).toBe('Đang thực hiện');
  expect(gradingStatus(graded([none, none]))).toBe('Đang thực hiện');
});

it('derives Đang cho điểm when any student still lacks one of the four scores', () => {
  expect(gradingStatus(graded([sc(null, null, 8, null)]))).toBe(
    'Đang cho điểm',
  );
  // Sinh viên thứ hai chưa có dòng điểm nào.
  expect(gradingStatus(graded([good]))).toBe('Đang cho điểm');
  expect(gradingStatus(graded([good, sc(8, 8, 8, null)]))).toBe(
    'Đang cho điểm',
  );
});

it('derives Đã cho điểm or Có lệch điểm from complete sheets at the 1.99 / 2.00 boundary', () => {
  expect(gradingStatus(graded([good, good]))).toBe('Đã cho điểm');
  // Lệch 1.99 chưa tính; đúng 2.00 thì lệch.
  expect(gradingStatus(graded([good, sc(5.61, 8, 8, 8)]))).toBe('Đã cho điểm');
  expect(gradingStatus(graded([good, sc(5.6, 8, 8, 8)]))).toBe('Có lệch điểm');
  // Sửa hết lệch thì về Đã cho điểm.
  expect(gradingStatus(graded([good, sc(7, 8, 8, 8)], 'Có lệch điểm'))).toBe(
    'Đã cho điểm',
  );
});

it('lets confirmed, completed and terminal stored statuses win over the scores', () => {
  for (const status of [
    'Đã xác nhận',
    'Đã hoàn tất',
    'Không đủ điều kiện công bố',
    'Không có nhóm',
  ] as const)
    expect(gradingStatus(graded([sc(2, 8, 8, 8), good], status))).toBe(status);
});

it('explains why a result cannot be confirmed, published or reminded', () => {
  expect(confirmResultBlocker(graded([good, good]))).toBeNull();
  expect(
    confirmResultBlocker({
      ...graded([good, good]),
      finalLockedVersionNo: null,
    }),
  ).toBe(FINAL_NOT_LOCKED);
  expect(confirmResultBlocker(graded([sc(5, 8, 8, 8), good]))).toMatch(
    /Còn điểm lệch so với điểm khóa luận/,
  );
  expect(confirmResultBlocker(graded([sc(null, null, 8, null)]))).toMatch(
    /Chưa đủ điểm\. Thiếu CTHĐ, TKHĐ, CBPB của .*; Thiếu CTHĐ, TKHĐ, CBHD, CBPB của /,
  );
  expect(confirmResultBlocker(graded([], 'Đang thực hiện'))).toBe(
    'Chưa có điểm.',
  );
  expect(confirmResultBlocker(graded([good, good], 'Đã xác nhận'))).toBe(
    'Đã xác nhận rồi.',
  );

  const confirmed = {
    ...graded([good, good], 'Đã xác nhận'),
    finalLockedVersionNo: null,
    submissions: [
      {
        versionNo: 1,
        kind: 'Bản khóa luận' as const,
        submittedBy: 'SV',
        submittedAt: '2026-10-01T00:00:00',
        late: false,
        fileName: 'thesis.pdf',
        note: '',
      },
    ],
  };
  // Có bản nhưng chưa chốt: chờ hết hạn chốt bản cuối mới công bố.
  expect(publishResultBlocker(confirmed, false)).toBe(
    'Nhóm chưa chốt bản cuối và chưa hết hạn nộp báo cáo cuối kỳ.',
  );
  expect(publishResultBlocker(confirmed, true)).toBeNull();
  expect(
    publishResultBlocker(
      { ...confirmed, submissions: [], finalLockedVersionNo: null },
      true,
    ),
  ).toBe('Nhóm chưa nộp báo cáo cuối kỳ; chờ Giáo vụ xử lý ngoại lệ.');
  expect(
    publishResultBlocker({ ...confirmed, thesisVersionCount: 0 }, true),
  ).toBe('Nhóm chưa nộp báo cáo cuối kỳ; chờ Giáo vụ xử lý ngoại lệ.');
  expect(
    publishResultBlocker({ ...confirmed, finalLockedVersionNo: 3 }, false),
  ).toBeNull();
  expect(publishResultBlocker(graded([good, good]), true)).toMatch(
    /^Chưa xác nhận kết quả/,
  );

  expect(remindDeviationBlocker(graded([good, good]))).toBe(
    'Không có điểm lệch.',
  );
  expect(remindDeviationBlocker(graded([sc(5, 8, 8, 8), good]))).toBeNull();
});

it('lists the graders with deviating scores, both council members for a council score', () => {
  const t = graded([sc(5.5, 8, 8, 8), good]);
  const defense = { ...find('VB1-13').defense!, chair: 'TS. Chủ Tịch' };
  // Chỉ CTHĐ lệch (2.08); lệch hội đồng thì báo cả Chủ tịch và Thư ký (PDR-066).
  expect(deviationRecipients({ ...t, defense })).toEqual([
    'TS. Chủ Tịch',
    defense.secretary,
  ]);
  const hd = graded([sc(8, 8, 5, 8), good]);
  expect(deviationRecipients({ ...hd, defense })).toEqual([hd.supervisor.name]);
  expect(deviationRecipients(graded([good, good]))).toEqual([]);
});

it('shows Đã đăng ký and Chờ GV duyệt as Đang thực hiện once registration is over', () => {
  expect(displayStatus('Đã đăng ký', true)).toBe('Đang thực hiện');
  expect(displayStatus('Chờ GV duyệt', true)).toBe('Đang thực hiện');
  expect(displayStatus('Chờ GV duyệt', false)).toBe('Chờ GV duyệt');
  expect(displayStatus('Bị từ chối', true)).toBe('Bị từ chối');
});
