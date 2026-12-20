import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { replace, resetNavigation } from '@/test/navigationMock';
import type { Round } from '@/types/round';
import type { MyRegistration } from '@/types/topic';
import { StudentContextProvider } from './StudentContextProvider';
import type { StudentContextDeps } from './studentContextData';
import { StudentLegacyRedirect } from './StudentLegacyRedirect';

vi.mock('next/navigation', async () => {
  const mod = await import('@/test/navigationMock');
  return mod.navigationModule;
});

beforeEach(() => resetNavigation('/sv/dang-ky'));
afterEach(cleanup);

const running = {
  id: 'r1',
  status: 'Đang diễn ra',
  milestones: [],
} as unknown as Round;

const deps = (
  topic: { id: string; status: string } | null,
  fail = false,
): StudentContextDeps => ({
  listRounds: fail
    ? vi.fn().mockRejectedValue(new Error('x'))
    : vi.fn().mockResolvedValue([running]),
  myRegistration: vi.fn().mockResolvedValue({
    registrationOpen: true,
    group: null,
    topic,
    canCancel: false,
    history: [],
  } as unknown as MyRegistration),
});

const renderRedirect = (
  kind: Parameters<typeof StudentLegacyRedirect>[0]['kind'],
  d: StudentContextDeps,
) =>
  render(
    <StudentContextProvider deps={d}>
      <StudentLegacyRedirect kind={kind} />
    </StudentContextProvider>,
  );

it('waits with a status message, then goes to the tab of the current round', async () => {
  renderRedirect('dang-ky', deps(null));

  expect(screen.getByRole('status')).toHaveTextContent('Đang chuyển trang…');
  await vi.waitFor(() =>
    expect(replace).toHaveBeenCalledWith('/sv/dot/r1?tab=de-tai'),
  );
});

it('sends /sv/de-tai to the topic workspace when the group has a usable topic', async () => {
  renderRedirect('de-tai', deps({ id: 't1', status: 'Đang thực hiện' }));
  await vi.waitFor(() => expect(replace).toHaveBeenCalledWith('/de-tai/t1'));
});

it('does not treat a waiting proposal as a topic', async () => {
  renderRedirect('de-tai', deps({ id: 't1', status: 'Chờ GV duyệt' }));
  await vi.waitFor(() => expect(replace).toHaveBeenCalledWith('/sv/dot/r1'));
});

it('falls back to the landing page when the API fails', async () => {
  renderRedirect('don-dang-ky', deps(null, true));
  await vi.waitFor(() => expect(replace).toHaveBeenCalledWith('/'));
});
