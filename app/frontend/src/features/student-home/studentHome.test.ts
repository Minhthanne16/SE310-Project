import { describe, expect, it, vi } from 'vitest';
import type { Round } from '@/types/round';
import type { MyRegistration } from '@/types/topic';
import { loadStudentHome, type StudentHomeDeps } from './studentHome';

const round = {
  id: 'r1',
  status: 'Đang diễn ra',
  milestones: [],
} as unknown as Round;
const registration = (status: string | null) =>
  ({
    registrationOpen: true,
    group: null,
    topic: status ? { id: 't1', status } : null,
    canCancel: false,
    history: [],
  }) as unknown as MyRegistration;

const deps = (over: Partial<StudentHomeDeps> = {}): StudentHomeDeps => ({
  listRounds: vi.fn().mockResolvedValue([round]),
  myRegistration: vi.fn().mockResolvedValue(registration('Đang thực hiện')),
  listReservations: vi.fn().mockResolvedValue([]),
  listNotifications: vi.fn().mockResolvedValue({ items: [], total: 0 }),
  loadWorkspace: vi.fn().mockResolvedValue({ topic: { id: 't1' } }),
  ...over,
});

describe('loadStudentHome', () => {
  it('asks for the three latest notices and the workspace of a usable topic', async () => {
    const d = deps();
    const data = await loadStudentHome(d);

    expect(d.listNotifications).toHaveBeenCalledWith({
      roundId: 'r1',
      source: 'all',
      limit: 3,
    });
    expect(d.loadWorkspace).toHaveBeenCalledWith('t1');
    expect(data.workspace.ok).toBe(true);
  });

  it('skips the workspace for a waiting proposal', async () => {
    const d = deps({
      myRegistration: vi.fn().mockResolvedValue(registration('Chờ GV duyệt')),
    });
    const data = await loadStudentHome(d);

    expect(d.loadWorkspace).not.toHaveBeenCalled();
    expect(data.workspace).toEqual({ ok: true, value: null });
  });

  it('keeps each part separate when one of them fails', async () => {
    const data = await loadStudentHome(
      deps({
        listNotifications: vi
          .fn()
          .mockRejectedValue(new Error('Hỏng thông báo')),
        listReservations: vi.fn().mockRejectedValue('lạ'),
      }),
    );

    expect(data.notifications).toEqual({
      ok: false,
      message: 'Hỏng thông báo',
    });
    expect(data.reservations).toEqual({
      ok: false,
      message: 'Không tải được lời mời giữ chỗ.',
    });
    expect(data.workspace.ok).toBe(true);
    expect(data.current?.id).toBe('r1');
  });

  it('fails as a whole when the rounds cannot be loaded', async () => {
    await expect(
      loadStudentHome(
        deps({ listRounds: vi.fn().mockRejectedValue(new Error('x')) }),
      ),
    ).rejects.toThrow('x');
  });

  it('returns empty parts without a round', async () => {
    const d = deps({ listRounds: vi.fn().mockResolvedValue([]) });
    const data = await loadStudentHome(d);

    expect(data.current).toBeNull();
    expect(d.listNotifications).not.toHaveBeenCalled();
    expect(data.reservations).toEqual({ ok: true, value: [] });
  });
});
