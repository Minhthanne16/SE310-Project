// Giờ giả lập để demo các mốc (chỉ có ở máy dev). Backend trả 404 ở /api/demo/clock khi tính năng tắt
// (production luôn tắt), khi đó mọi hàm ở đây trả giờ thật của trình duyệt.

export interface DemoClockInfo {
  // Ngày giả (yyyy-MM-dd); null khi đã về giờ thật.
  date: string | null;
  // "Hôm nay" theo giờ Việt Nam do máy chủ tính.
  today: string;
}

const DAY = 86_400_000;
const VN_OFFSET = 7 * 60 * 60 * 1000;

let info: DemoClockInfo | null = null;
let pending: Promise<DemoClockInfo | null> | null = null;
const listeners = new Set<() => void>();

export function isDemoClockEnabled(): boolean {
  return info !== null;
}

export function getDemoClock(): DemoClockInfo | null {
  return info;
}

// Ngày giả được giữ cố định, giờ trong ngày chạy theo đồng hồ thật (giống DemoTimeProvider ở backend).
export function appNow(): Date {
  const real = Date.now();
  if (!info?.date) return new Date(real);
  const dayStart = Date.parse(`${info.date}T00:00:00Z`);
  const timeOfDay = (((real + VN_OFFSET) % DAY) + DAY) % DAY;
  return new Date(dayStart + timeOfDay - VN_OFFSET);
}

// Cùng múi giờ UTC+7 với RoundRules.TodayVietnam ở backend.
export function appToday(): string {
  return new Date(appNow().getTime() + VN_OFFSET).toISOString().slice(0, 10);
}

export function subscribeDemoClock(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

function set(next: DemoClockInfo | null) {
  info = next;
  listeners.forEach((l) => l());
}

async function call(
  method: string,
  date?: string,
): Promise<DemoClockInfo | null> {
  try {
    const response = await fetch('/api/demo/clock', {
      method,
      headers: { 'Content-Type': 'application/json' },
      cache: 'no-store',
      ...(date ? { body: JSON.stringify({ date }) } : {}),
    });
    if (!response.ok) return null;
    const body = (await response.json()) as { data?: DemoClockInfo };
    return body.data ?? null;
  } catch {
    return null;
  }
}

// Gọi một lần mỗi lần tải trang; lỗi hay 404 nghĩa là không có giờ giả lập.
export function loadDemoClock(): Promise<DemoClockInfo | null> {
  pending ??= call('GET').then((result) => {
    if (result) set(result);
    return result;
  });
  return pending;
}

// Chỉ Giáo vụ; máy chủ trả 403 cho vai trò khác.
export async function setDemoClockDate(date: string): Promise<DemoClockInfo> {
  const result = await call('PUT', date);
  if (!result) throw new Error('Không đổi được ngày giả lập.');
  pending = Promise.resolve(result);
  set(result);
  return result;
}

export async function resetDemoClock(): Promise<DemoClockInfo> {
  const result = await call('DELETE');
  if (!result) throw new Error('Không về được giờ thật.');
  pending = Promise.resolve(result);
  set(result);
  return result;
}

// Nhiều tab hoặc nhiều máy dùng chung một máy chủ: ai đổi ngày thì các nơi còn lại tự tải lại để nhảy theo.
export function startDemoClockSync(
  onChanged: () => void,
  intervalMs = 10_000,
): () => void {
  const timer = setInterval(() => {
    if (!info) return;
    void call('GET').then((latest) => {
      if (latest && latest.date !== info?.date) {
        set(latest);
        onChanged();
      }
    });
  }, intervalMs);
  return () => clearInterval(timer);
}

export function resetDemoClockForTests() {
  info = null;
  pending = null;
  listeners.clear();
}
