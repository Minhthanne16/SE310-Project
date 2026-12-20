import { describe, expect, it, vi } from 'vitest';
import type { Round } from '@/types/round';
import type { MyRegistration, TopicDto } from '@/types/topic';
import {
  loadStudentContext,
  pickCurrentRound,
  usableTopic,
} from './studentContextData';

const round = (
  id: string,
  status: Round['status'],
  start = '2026-09-07',
  end = '2026-12-20',
): Round =>
  ({
    id,
    name: id,
    status,
    milestones: [{ key: 'topicSubmission', startDate: start, endDate: end }],
  }) as unknown as Round;

const registration = (topic: Partial<TopicDto> | null): MyRegistration =>
  ({
    registrationOpen: true,
    group: null,
    topic: topic as TopicDto | null,
    canCancel: false,
    history: [],
  }) as unknown as MyRegistration;

describe('pickCurrentRound', () => {
  it('prefers the running round', () => {
    const rounds = [round('old', 'Đã kết thúc'), round('now', 'Đang diễn ra')];
    expect(pickCurrentRound(rounds)?.id).toBe('now');
  });

  it('falls back to the finished round that ended last', () => {
    const rounds = [
      round('a', 'Đã kết thúc', '2025-02-03', '2025-06-01'),
      round('b', 'Đã kết thúc', '2026-02-02', '2026-06-01'),
      round('c', 'Đã kết thúc', '2024-02-05', '2024-06-01'),
    ];
    expect(pickCurrentRound(rounds)?.id).toBe('b');
  });

  it('never picks a draft and returns null without rounds', () => {
    expect(pickCurrentRound([round('d', 'Nháp')])).toBeNull();
    expect(pickCurrentRound([])).toBeNull();
  });
});

describe('usableTopic', () => {
  it('ignores pending and rejected proposals', () => {
    expect(usableTopic(registration({ id: 't', status: 'Chờ GV duyệt' }))).toBe(
      null,
    );
    expect(usableTopic(registration({ id: 't', status: 'Bị từ chối' }))).toBe(
      null,
    );
    expect(usableTopic(null)).toBeNull();
    expect(usableTopic(registration(null))).toBeNull();
  });

  it('keeps registered and later topics', () => {
    expect(
      usableTopic(registration({ id: 't', status: 'Đang thực hiện' }))?.id,
    ).toBe('t');
  });
});

describe('loadStudentContext', () => {
  it('loads the registration of the current round', async () => {
    const reg = registration({ id: 't1', status: 'Đã đăng ký' });
    const myRegistration = vi.fn().mockResolvedValue(reg);
    const data = await loadStudentContext({
      listRounds: vi.fn().mockResolvedValue([round('r1', 'Đang diễn ra')]),
      myRegistration,
    });
    expect(myRegistration).toHaveBeenCalledWith('r1');
    expect(data.current?.id).toBe('r1');
    expect(data.topic?.id).toBe('t1');
  });

  it('keeps going when the registration cannot be read', async () => {
    const data = await loadStudentContext({
      listRounds: vi.fn().mockResolvedValue([round('r1', 'Đang diễn ra')]),
      myRegistration: vi.fn().mockRejectedValue(new Error('x')),
    });
    expect(data.current?.id).toBe('r1');
    expect(data.registration).toBeNull();
    expect(data.topic).toBeNull();
  });

  it('does not ask for a registration without a round', async () => {
    const myRegistration = vi.fn();
    const data = await loadStudentContext({
      listRounds: vi.fn().mockResolvedValue([]),
      myRegistration,
    });
    expect(data.current).toBeNull();
    expect(myRegistration).not.toHaveBeenCalled();
  });
});
