import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import React, { useState } from 'react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { currentUrl, resetNavigation, setUrl } from '@/test/navigationMock';
import { createRoundService } from '@/features/rounds/services/roundDemoService';
import { createTopicService } from '@/features/topics/services/topicDemoService';
import { seedTopics } from '@/features/topics/services/topicSeed';
import type { Round } from '@/types/round';
import { RoundTopicsTab } from './RoundTopicsTab';

vi.mock('next/navigation', async () => {
  const mod = await import('@/test/navigationMock');
  return mod.navigationModule;
});

beforeEach(() => resetNavigation('/giao-vu/dot/x'));
afterEach(cleanup);

const THS = 'r-ths-1-2026';
const VB1 = 'r-vb1-hk1';

// Giữ đợt trong state như RoundDetailPage để thấy kết quả công bố.
const Harness: React.FC<{
  initial: Round;
  props: Omit<React.ComponentProps<typeof RoundTopicsTab>, 'round'>;
}> = ({ initial, props }) => {
  const [round, setRound] = useState(initial);
  return <RoundTopicsTab round={round} {...props} onRoundChange={setRound} />;
};

const setup = async (
  id: string,
  today = '2026-10-26',
  limits?: { min: number; max: number },
  tweak?: (topics: ReturnType<typeof seedTopics>) => void,
) => {
  const roundService = createRoundService({ today });
  const topics = seedTopics();
  tweak?.(topics);
  // Chỉ fixture của màn công bố: có bản Thesis riêng đã chốt, độc lập báo cáo cuối kỳ.
  const publishable = topics.find((topic) => topic.code === 'VB1-16')!;
  const thesisVersion = publishable.submissions.length + 1;
  publishable.submissions.push({
    kind: 'Bản khóa luận',
    versionNo: thesisVersion,
    submittedBy: publishable.group[0].name,
    submittedAt: `${today}T09:00:00`,
    late: false,
    fileName: 'khoa-luan.pdf',
    note: 'Bản cuối',
  });
  publishable.finalLockedVersionNo = thesisVersion;
  const topicService = createTopicService({
    today,
    roundService,
    loadLimits: limits,
    topics,
  });
  const onGoToConfig = vi.fn();
  render(
    <Harness
      initial={await roundService.get(id)}
      props={{ roundService, topicService, onGoToConfig }}
    />,
  );
  await screen.findByRole('table', { name: 'Danh sách đề tài' });
  return { roundService, onGoToConfig };
};

const publishButton = () =>
  screen.queryByRole('button', {
    name: /^(Đóng & công bố|Đã công bố) danh sách$/,
  });
const strip = () =>
  screen.getByRole('note', { name: 'Tình trạng công bố danh sách' });

it('shows the sending strip and keeps publishing disabled until the deadline passes', async () => {
  // 10/08: giảng viên còn gửi đề tài đến 14/08.
  await setup(THS, '2026-08-10');
  expect(strip()).toHaveTextContent(
    'Giảng viên đang gửi đề tài đến 23:59 ngày 14/08/2026.',
  );
  expect(strip()).toHaveTextContent('công bố được sau khi hết hạn gửi');
  expect(publishButton()).toBeDisabled();
});

it('publishes after the lecturer deadline', async () => {
  const { roundService } = await setup(THS, '2026-08-20', { min: 3, max: 9 });
  expect(strip()).toHaveTextContent('Đã hết hạn giảng viên gửi đề tài');
  expect(strip()).toHaveTextContent(
    'để sinh viên đăng ký đến 23:59 ngày 28/08/2026.',
  );
  fireEvent.click(publishButton()!);
  const dialog = await screen.findByRole('dialog');
  expect(dialog).toHaveTextContent('Sinh viên còn 9 ngày');
  // Cảnh báo số đề tài tối thiểu vẫn có, không chặn.
  expect(dialog).toHaveTextContent(
    /giảng viên chưa đạt số đề tài tối thiểu. Vẫn công bố được/,
  );
  expect(dialog).toHaveTextContent('không hoàn tác được');
  fireEvent.click(
    within(dialog).getByRole('button', { name: 'Đóng và công bố' }),
  );
  await waitFor(() =>
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument(),
  );
  expect(strip()).toHaveTextContent('Đã công bố danh sách đề tài.');
  expect(strip()).toHaveTextContent(
    'đăng ký được đến 23:59 ngày 28/08/2026; hết hạn, đăng ký tự đóng.',
  );
  expect(publishButton()).toHaveTextContent('Đã công bố danh sách');
  expect(publishButton()).toBeDisabled();
  expect((await roundService.get(THS)).topicsPublishedAt).not.toBeNull();
});

it('blocks publishing after the registration deadline and leads to the config tab', async () => {
  const { onGoToConfig } = await setup(THS);
  expect(strip()).toHaveTextContent('Chưa công bố và hạn đăng ký đã qua');
  expect(strip()).toHaveTextContent('(23:59 ngày 28/08/2026)');
  fireEvent.click(
    within(strip()).getByRole('button', { name: 'Mở tab Cấu hình' }),
  );
  expect(onGoToConfig).toHaveBeenCalledTimes(1);

  fireEvent.click(publishButton()!);
  const dialog = await screen.findByRole('dialog');
  expect(within(dialog).getByRole('alert')).toHaveTextContent(
    'Hạn sinh viên đăng ký đã qua (23:59 ngày 28/08/2026)',
  );
  expect(dialog).not.toHaveTextContent('Sinh viên còn');
  expect(
    within(dialog).getByRole('button', { name: 'Đóng và công bố' }),
  ).toBeDisabled();
  fireEvent.click(
    within(dialog).getByRole('button', { name: 'Mở tab Cấu hình' }),
  );
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  expect(onGoToConfig).toHaveBeenCalledTimes(2);
});

it('extends registration with a reason and then allows publishing', async () => {
  const { roundService } = await setup(THS);
  expect(strip()).toHaveTextContent('Chưa công bố và hạn đăng ký đã qua');

  fireEvent.click(screen.getByRole('button', { name: 'Gia hạn đăng ký' }));
  const dialog = await screen.findByRole('dialog', {
    name: 'Gia hạn đăng ký đề tài',
  });
  expect(dialog).toHaveTextContent('hiện là 28/08/2026');

  // Chưa nhập gì: báo lỗi theo ô và không gọi dịch vụ.
  const spy = vi.spyOn(roundService, 'extendRegistration');
  fireEvent.click(within(dialog).getByRole('button', { name: 'Gia hạn' }));
  expect(within(dialog).getByText('Nhập hạn đăng ký mới.')).toBeInTheDocument();
  expect(within(dialog).getByText('Nhập lý do gia hạn.')).toBeInTheDocument();
  expect(spy).not.toHaveBeenCalled();

  // Hạn không sau hạn cũ bị chặn ngay trên form.
  fireEvent.change(within(dialog).getByLabelText('Hạn đăng ký mới'), {
    target: { value: '28/08/2026' },
  });
  fireEvent.click(within(dialog).getByRole('button', { name: 'Gia hạn' }));
  expect(
    within(dialog).getByText('Hạn mới phải sau hạn hiện tại (28/08/2026).'),
  ).toBeInTheDocument();
  expect(spy).not.toHaveBeenCalled();

  fireEvent.change(within(dialog).getByLabelText('Hạn đăng ký mới'), {
    target: { value: '05/11/2026' },
  });
  fireEvent.change(within(dialog).getByLabelText('Lý do gia hạn'), {
    target: { value: '  Lỡ công bố  ' },
  });
  fireEvent.click(within(dialog).getByRole('button', { name: 'Gia hạn' }));

  await waitFor(() =>
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument(),
  );
  expect(spy).toHaveBeenCalledWith(THS, '2026-11-05', 'Lỡ công bố');
  expect(strip()).toHaveTextContent('Đã hết hạn giảng viên gửi đề tài');
  expect(strip()).toHaveTextContent('đến 23:59 ngày 05/11/2026');
  expect(publishButton()).toBeEnabled();
});

it('shows the service error inside the extend dialog and keeps it open', async () => {
  const { roundService } = await setup(THS);
  vi.spyOn(roundService, 'extendRegistration').mockRejectedValue(
    new Error('Hạn mới sau ngày bắt đầu mốc “Đề cương”.'),
  );
  fireEvent.click(screen.getByRole('button', { name: 'Gia hạn đăng ký' }));
  const dialog = await screen.findByRole('dialog');
  fireEvent.change(within(dialog).getByLabelText('Hạn đăng ký mới'), {
    target: { value: '05/11/2026' },
  });
  fireEvent.change(within(dialog).getByLabelText('Lý do gia hạn'), {
    target: { value: 'Lỡ công bố' },
  });
  fireEvent.click(within(dialog).getByRole('button', { name: 'Gia hạn' }));

  expect(await within(dialog).findByRole('alert')).toHaveTextContent(
    'Hạn mới sau ngày bắt đầu mốc “Đề cương”.',
  );
  expect(screen.getByRole('dialog')).toBeInTheDocument();
});

it('offers no registration extension once topics are published', async () => {
  await setup(VB1);
  expect(
    screen.queryByRole('button', { name: 'Gia hạn đăng ký' }),
  ).not.toBeInTheDocument();
});

it('shows the published strip with the auto-closed registration and the new statuses', async () => {
  await setup(VB1);
  expect(strip()).toHaveTextContent('Đã công bố danh sách ngày 21/09/2026.');
  expect(strip()).toHaveTextContent(
    'Đăng ký đã tự đóng lúc 23:59 ngày 02/10/2026',
  );
  expect(strip()).toHaveTextContent('chuyển sang Không có nhóm');
  expect(publishButton()).toBeDisabled();
  const filter = screen.getByRole('combobox', { name: 'Lọc theo trạng thái' });
  expect(
    within(filter).getByRole('option', { name: 'Không có nhóm (5)' }),
  ).toBeInTheDocument();
  fireEvent.change(filter, { target: { value: 'Không có nhóm' } });
  expect(screen.getAllByRole('row')).toHaveLength(6);
});

// PDR-079 (P6b): xuất danh sách chuyển sang "Xuất hồ sơ đợt" ở đầu trang đợt.
it('hides publishing for draft and finished rounds and has no old export button', async () => {
  await setup('r-vb1-hk2-2025');
  expect(publishButton()).not.toBeInTheDocument();
  expect(
    screen.queryByRole('note', { name: 'Tình trạng công bố danh sách' }),
  ).not.toBeInTheDocument();
  expect(screen.queryByRole('button', { name: 'Xuất danh sách' })).toBeNull();
  expect(screen.getByText('Không đủ điều kiện công bố')).toBeInTheDocument();
});

it('shows the empty state without publishing when the round has no topics', async () => {
  const roundService = createRoundService();
  render(
    <RoundTopicsTab
      round={await roundService.get('r-vb2-hk2-nhap')}
      roundService={roundService}
      topicService={createTopicService({ roundService })}
    />,
  );
  await screen.findByText('Chưa có đề tài nào trong đợt');
  expect(publishButton()).not.toBeInTheDocument();
});

it('shows the service error inside the publish dialog', async () => {
  const { roundService } = await setup(THS, '2026-08-20');
  vi.spyOn(roundService, 'markTopicsPublished').mockRejectedValue(
    new Error('Máy chủ từ chối.'),
  );
  fireEvent.click(publishButton()!);
  fireEvent.click(
    within(await screen.findByRole('dialog')).getByRole('button', {
      name: 'Đóng và công bố',
    }),
  );
  expect(await screen.findAllByRole('alert')).not.toHaveLength(0);
  expect(screen.getByRole('dialog')).toHaveTextContent('Máy chủ từ chối.');
});

// Dòng của bảng chứa mã đề tài.
const rowOf = (code: string) =>
  screen
    .getAllByRole('row')
    .find((r) => within(r).queryByText(new RegExp(`^${code} ·`)) !== null)!;
const hasCode = (code: string) =>
  screen
    .queryAllByRole('row')
    .some((r) => within(r).queryByText(new RegExp(`^${code} ·`)) !== null);
const expand = async (code: string) => {
  fireEvent.click(
    within(rowOf(code)).getByRole('button', { name: /Chi tiết/ }),
  );
  return screen.findByLabelText(`Chi tiết kết quả ${code}`);
};

it('hides rejected proposals after the registration deadline and keeps them in the note', async () => {
  // 26/10: đăng ký của VB1 đã đóng từ 02/10.
  await setup(VB1);
  expect(hasCode('VB1-12')).toBe(false);
  expect(screen.getByText(/17 \/ 17 đề tài/)).toBeInTheDocument();
  const filter = screen.getByRole('combobox', { name: 'Lọc theo trạng thái' });
  expect(
    within(filter).queryByRole('option', { name: /Bị từ chối/ }),
  ).not.toBeInTheDocument();
  // Đã đăng ký / Chờ GV duyệt hiển thị là Đang thực hiện.
  expect(
    within(filter).queryByRole('option', { name: /Chờ GV duyệt|Đã đăng ký/ }),
  ).not.toBeInTheDocument();
  expect(
    within(filter).getByRole('option', { name: 'Đang thực hiện (6)' }),
  ).toBeInTheDocument();
  expect(
    screen.getByText(
      /Đã gỡ 1 đề xuất bị từ chối .* vẫn xem được trong lịch sử đề tài/,
    ),
  ).toBeInTheDocument();
  expect(
    screen.getByText(/Kết quả xác nhận và công bố theo cả nhóm đề tài\./),
  ).toBeInTheDocument();
});

it('still shows rejected proposals before the registration deadline', async () => {
  // 01/10: VB1 đã công bố, đăng ký còn đến 02/10.
  await setup(VB1, '2026-10-01');
  expect(hasCode('VB1-12')).toBe(true);
  expect(screen.getByText(/18 \/ 18 đề tài/)).toBeInTheDocument();
  expect(screen.queryByText(/Đã gỡ/)).not.toBeInTheDocument();
  expect(
    within(
      screen.getByRole('combobox', { name: 'Lọc theo trạng thái' }),
    ).getByRole('option', { name: 'Bị từ chối (1)' }),
  ).toBeInTheDocument();
});

it('has no selection or action columns when no topic has results', async () => {
  await setup(THS, '2026-08-10');
  // Ô lọc của khối "Theo giảng viên" không phải cột chọn của bảng đề tài.
  expect(
    within(screen.getByRole('table', { name: 'Danh sách đề tài' })).queryByRole(
      'checkbox',
    ),
  ).not.toBeInTheDocument();
  expect(
    screen.queryByRole('columnheader', { name: 'Thao tác' }),
  ).not.toBeInTheDocument();
});

it('selects rows, counts eligible topics per bulk action and reports mixed outcomes', async () => {
  await setup(VB1);
  expect(
    screen.queryByRole('toolbar', { name: 'Thao tác theo lô' }),
  ).not.toBeInTheDocument();
  fireEvent.click(
    screen.getByRole('checkbox', { name: 'Chọn tất cả đề tài đang hiển thị' }),
  );
  const bar = screen.getByRole('toolbar', { name: 'Thao tác theo lô' });
  expect(bar).toHaveTextContent('Đã chọn 17 đề tài');
  expect(
    within(bar).getByRole('button', { name: 'Xác nhận kết quả (1)' }),
  ).toBeEnabled();
  expect(
    within(bar).getByRole('button', { name: 'Công bố kết quả (1)' }),
  ).toBeEnabled();
  expect(
    within(bar).getByRole('button', { name: 'Nhắc lệch điểm (1)' }),
  ).toBeEnabled();

  fireEvent.click(
    within(bar).getByRole('button', { name: 'Xác nhận kết quả (1)' }),
  );
  const report = await screen.findByRole('region', {
    name: 'Báo cáo thao tác theo lô',
  });
  expect(report).toHaveTextContent(
    'Xác nhận kết quả: 1 thành công, 16 bị bỏ qua',
  );
  expect(within(report).getAllByText('Thành công')).toHaveLength(1);
  expect(within(report).getAllByText('Bỏ qua')).toHaveLength(16);
  expect(report).toHaveTextContent('Còn điểm lệch so với điểm khóa luận');
  expect(report).toHaveTextContent('Chưa đủ điểm');
  // Đề tài vừa xác nhận chuyển Đã xác nhận; lựa chọn được bỏ.
  expect(within(rowOf('VB1-08')).getByText('Đã xác nhận')).toBeInTheDocument();
  expect(
    screen.queryByRole('toolbar', { name: 'Thao tác theo lô' }),
  ).not.toBeInTheDocument();
});

it('never reports full success when a publish batch skips a topic', async () => {
  await setup(VB1);
  for (const code of ['VB1-15', 'VB1-16'])
    fireEvent.click(
      within(rowOf(code)).getByRole('checkbox', {
        name: `Chọn đề tài ${code}`,
      }),
    );
  const bar = screen.getByRole('toolbar', { name: 'Thao tác theo lô' });
  fireEvent.click(
    within(bar).getByRole('button', { name: 'Công bố kết quả (1)' }),
  );
  const ask = screen.getByRole('alertdialog', {
    name: 'Công bố kết quả cho 1 đề tài?',
  });
  expect(ask).toHaveTextContent('1 đề tài chưa đủ điều kiện sẽ bị bỏ qua');
  fireEvent.click(within(ask).getByRole('button', { name: 'Công bố' }));
  const report = await screen.findByRole('region', {
    name: 'Báo cáo thao tác theo lô',
  });
  expect(report).toHaveTextContent(
    'Công bố kết quả: 1 thành công, 1 bị bỏ qua',
  );
  expect(report).toHaveTextContent('chưa nộp báo cáo cuối kỳ');
  expect(within(rowOf('VB1-16')).getByText('Đã hoàn tất')).toBeInTheDocument();
  expect(within(rowOf('VB1-15')).getByText('Đã xác nhận')).toBeInTheDocument();
});

it('expands a deviating topic inline with red cells, blocked confirm and a composer', async () => {
  await setup(VB1);
  const toggle = within(rowOf('VB1-13')).getByRole('button', {
    name: /Chi tiết/,
  });
  expect(toggle).toHaveAttribute('aria-expanded', 'false');
  const panel = await expand('VB1-13');
  expect(toggle).toHaveAttribute('aria-expanded', 'true');
  expect(toggle).toHaveTextContent('Thu gọn');

  const grid = within(panel).getByRole('table');
  for (const h of ['HD', 'PB', 'CT', 'TK', 'Điểm KL'])
    expect(
      within(grid).getByRole('columnheader', { name: h }),
    ).toBeInTheDocument();
  // PDR-066: Điểm KL 7,33, chỉ CTHĐ 5 lệch 2.33; ô lệch có lớp đỏ.
  expect(grid.querySelectorAll('.rnd-score-dev')).toHaveLength(1);
  expect(
    within(panel).getByText(
      'Cờ lệch điểm (so với điểm khóa luận, theo ngưỡng của đợt)',
    ),
  ).toBeVisible();
  expect(panel).toHaveTextContent('CTHĐ 5.0 lệch 2.33 so với điểm khóa luận');
  expect(panel).toHaveTextContent('CBHD');
  expect(panel).toHaveTextContent('Khóa luận:');

  const confirm = within(panel).getByRole('button', {
    name: 'Xác nhận kết quả',
  });
  expect(confirm).toBeDisabled();
  expect(panel).toHaveTextContent(
    'Còn điểm lệch so với điểm khóa luận. Giảng viên sửa phiếu hết lệch mới xác nhận được.',
  );

  fireEvent.click(within(panel).getByRole('button', { name: 'Gửi thông báo' }));
  const composer = within(panel).getByRole('group', {
    name: 'Soạn thông báo lệch điểm',
  });
  expect(composer).toHaveTextContent('Không gửi cho sinh viên');
  // Lệch điểm hội đồng: gửi cả Chủ tịch và Thư ký.
  expect(composer).toHaveTextContent('Gửi đến 2 giảng viên có điểm lệch');
  expect(
    (within(composer).getByRole('textbox') as HTMLTextAreaElement).value,
  ).toContain('VB1-13');
  fireEvent.click(within(composer).getByRole('button', { name: 'Gửi' }));
  expect(
    // Kết quả hiện bằng toast, nằm ngoài panel.
    await screen.findByText(/Đã gửi nhắc cho 2 giảng viên/),
  ).toBeInTheDocument();

  fireEvent.click(toggle);
  expect(screen.queryByLabelText('Chi tiết kết quả VB1-13')).toBeNull();
});

it('confirms a graded group from its panel and shows missing scores for an incomplete one', async () => {
  await setup(VB1);
  const partial = await expand('VB1-06');
  expect(
    within(partial).getByRole('button', { name: 'Xác nhận kết quả' }),
  ).toBeDisabled();
  expect(partial).toHaveTextContent('Chưa đủ điểm. Thiếu CTHĐ, TKHĐ');
  expect(partial).toHaveTextContent('Không có điểm lệch.');

  const ok = await expand('VB1-08');
  fireEvent.click(within(ok).getByRole('button', { name: 'Xác nhận kết quả' }));
  expect(
    await within(rowOf('VB1-08')).findByText('Đã xác nhận'),
  ).toBeInTheDocument();
  expect(
    within(screen.getByLabelText('Chi tiết kết quả VB1-08')).getByRole(
      'button',
      { name: 'Hủy xác nhận' },
    ),
  ).toBeInTheDocument();
});

it('requires a reason to unconfirm and blocks publishing without a final lock', async () => {
  await setup(VB1);
  const panel = await expand('VB1-15');
  const publish = within(panel).getByRole('button', {
    name: 'Công bố kết quả',
  });
  expect(publish).toBeDisabled();
  expect(panel).toHaveTextContent(
    'Nhóm chưa nộp báo cáo cuối kỳ; chờ Giáo vụ xử lý ngoại lệ.',
  );

  fireEvent.click(within(panel).getByRole('button', { name: 'Hủy xác nhận' }));
  const go = within(panel).getByRole('button', {
    name: 'Hủy xác nhận kết quả',
  });
  expect(go).toBeDisabled();
  fireEvent.change(within(panel).getByRole('textbox'), {
    target: { value: 'Sai điểm phản biện' },
  });
  expect(go).toBeEnabled();
  fireEvent.click(go);
  expect(
    await within(rowOf('VB1-15')).findByText('Đã cho điểm'),
  ).toBeInTheDocument();
  // Nhóm chưa có bản cuối nên chưa xác nhận lại được (PDR-090).
  const again = screen.getByLabelText('Chi tiết kết quả VB1-15');
  expect(
    within(again).getByRole('button', { name: 'Xác nhận kết quả' }),
  ).toBeDisabled();
  expect(again).toHaveTextContent('Nhóm chưa chốt bản cuối');
});

it('asks for confirmation before publishing a locked group, then becomes read-only', async () => {
  await setup(VB1);
  const panel = await expand('VB1-16');
  fireEvent.click(
    within(panel).getByRole('button', { name: 'Công bố kết quả' }),
  );
  expect(
    within(panel).getByText('Công bố kết quả cho 1 sinh viên của nhóm?'),
  ).toBeInTheDocument();
  fireEvent.click(within(panel).getByRole('button', { name: 'Công bố' }));
  expect(
    await within(rowOf('VB1-16')).findByText('Đã hoàn tất'),
  ).toBeInTheDocument();
  const after = screen.getByLabelText('Chi tiết kết quả VB1-16');
  expect(after).toHaveTextContent('Kết quả đã công bố cho cả nhóm');
  expect(
    within(after).queryByRole('button', { name: 'Hủy xác nhận' }),
  ).not.toBeInTheDocument();
  expect(after).toHaveTextContent('Chốt bản cuối');
});

it('keeps the finished round read-only without selection', async () => {
  await setup('r-vb1-hk2-2025');
  expect(screen.queryByRole('checkbox')).not.toBeInTheDocument();
  const panel = await expand('VB1-25-03');
  expect(panel).toHaveTextContent('Đợt đã kết thúc nên kết quả chỉ để xem.');
  expect(
    within(panel).queryByRole('button', { name: 'Xác nhận kết quả' }),
  ).not.toBeInTheDocument();
});

// PDR-079 (P3): Trang chủ Giáo vụ mở tab Đề tài đã lọc sẵn bằng ?loc= và ?topic=.
const bodyRows = () =>
  within(screen.getByRole('table', { name: 'Danh sách đề tài' }))
    .getAllByRole('row')
    .slice(1);

it('opens with the deviation preset from ?loc=lech-diem and clears it', async () => {
  setUrl('/giao-vu/dot/x?tab=de-tai&loc=lech-diem');
  await setup(VB1);
  const chip = screen.getByRole('status', { name: 'Bộ lọc đang áp' });
  expect(chip).toHaveTextContent(/^Có lệch điểm \(\d+\)/);
  const rows = bodyRows().filter((r) => r.querySelector('td'));
  expect(rows.length).toBeGreaterThan(0);
  for (const row of rows.filter((r) => !r.querySelector('[colspan]')))
    expect(row).toHaveTextContent('Có lệch điểm');

  fireEvent.click(screen.getByRole('button', { name: 'Bỏ lọc' }));
  expect(currentUrl()).toBe('/giao-vu/dot/x?tab=de-tai');
});

it('filters late unreviewed topics with ?loc=nop-tre and opens ?topic=', async () => {
  let lateId = '';
  setUrl('/giao-vu/dot/x?tab=de-tai&loc=nop-tre');
  await setup(VB1, '2026-10-26', undefined, (topics) => {
    const late = topics.find((t) => t.roundId === VB1)!;
    late.lateUnreviewed = true;
    lateId = late.id;
  });
  expect(screen.getByText('Nộp trễ chưa nhận xét (1)')).toBeInTheDocument();
  const rows = bodyRows().filter((r) => !r.querySelector('[colspan]'));
  expect(rows).toHaveLength(1);
  expect(lateId).not.toBe('');
});

it('opens the result row named by ?topic=', async () => {
  let code = '';
  await setup(VB1, '2026-10-26', undefined, (topics) => {
    const target = topics.find(
      (t) => t.roundId === VB1 && t.status === 'Có lệch điểm',
    )!;
    code = target.code;
    setUrl(`/giao-vu/dot/x?tab=de-tai&topic=${target.id}`);
  });
  expect(
    await screen.findByRole('button', { name: `Thu gọn ${code}` }),
  ).toHaveAttribute('aria-expanded', 'true');
});

it('ignores an unknown ?loc= value', async () => {
  setUrl('/giao-vu/dot/x?tab=de-tai&loc=khong-co');
  await setup(VB1);
  expect(screen.queryByRole('button', { name: 'Bỏ lọc' })).toBeNull();
});
