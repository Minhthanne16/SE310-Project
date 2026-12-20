import { afterEach, expect, it, vi } from 'vitest';
import {
  appNow,
  appToday,
  loadDemoClock,
  resetDemoClock,
  resetDemoClockForTests,
  startDemoClockSync,
  setDemoClockDate,
} from './demoClock';

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  resetDemoClockForTests();
});

const respond = (status: number, data?: unknown) =>
  vi.fn().mockResolvedValue({
    ok: status < 400,
    status,
    json: async () => ({ success: status < 400, data }),
  });

it('dùng giờ thật khi backend trả 404 (production)', async () => {
  vi.stubGlobal('fetch', respond(404));
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(new Date('2026-12-30T05:30:00Z'));
  expect(await loadDemoClock()).toBeNull();
  expect(appToday()).toBe('2026-12-30');
  expect(appNow().toISOString()).toBe('2026-12-30T05:30:00.000Z');
});

it('không lỗi khi không gọi được mạng', async () => {
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new Error('down')));
  expect(await loadDemoClock()).toBeNull();
});

it('giữ cố định ngày giả, giờ trong ngày theo giờ thật (UTC+7)', async () => {
  vi.stubGlobal(
    'fetch',
    respond(200, { date: '2026-12-20', today: '2026-12-20' }),
  );
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(new Date('2026-12-30T05:30:00Z'));
  await loadDemoClock();
  expect(appToday()).toBe('2026-12-20');
  expect(appNow().toISOString()).toBe('2026-12-20T05:30:00.000Z');
  // Qua nửa đêm giờ VN thật (00:30 ngày 31/12 = 17:30Z) thì ngày giả vẫn không đổi.
  vi.setSystemTime(new Date('2026-12-30T17:30:00Z'));
  expect(appToday()).toBe('2026-12-20');
  expect(appNow().toISOString()).toBe('2026-12-19T17:30:00.000Z');
});

it('đổi ngày và về giờ thật cập nhật ngay', async () => {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(new Date('2026-12-30T05:30:00Z'));
  vi.stubGlobal(
    'fetch',
    respond(200, { date: '2027-01-17', today: '2027-01-17' }),
  );
  await setDemoClockDate('2027-01-17');
  expect(appToday()).toBe('2027-01-17');
  vi.stubGlobal('fetch', respond(200, { date: null, today: '2026-12-30' }));
  await resetDemoClock();
  expect(appToday()).toBe('2026-12-30');
});

it('tự báo khi nơi khác đổi ngày giả (nhiều tab hoặc nhiều máy)', async () => {
  vi.useFakeTimers({ toFake: ['Date', 'setInterval', 'clearInterval'] });
  vi.stubGlobal(
    'fetch',
    respond(200, { date: '2026-12-20', today: '2026-12-20' }),
  );
  await loadDemoClock();
  const changed = vi.fn();
  const stop = startDemoClockSync(changed, 1000);
  await vi.advanceTimersByTimeAsync(1000);
  expect(changed).not.toHaveBeenCalled();
  vi.stubGlobal(
    'fetch',
    respond(200, { date: '2027-01-17', today: '2027-01-17' }),
  );
  await vi.advanceTimersByTimeAsync(1000);
  expect(changed).toHaveBeenCalledTimes(1);
  expect(appToday()).toBe('2027-01-17');
  stop();
});
