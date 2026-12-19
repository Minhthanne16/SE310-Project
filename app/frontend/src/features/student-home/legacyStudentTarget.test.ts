import { describe, expect, it } from 'vitest';
import {
  legacyStudentHomeTarget,
  legacyStudentTarget,
} from './legacyStudentTarget';

const withRound = { currentRoundId: 'r1', topicId: null };
const withTopic = { currentRoundId: 'r1', topicId: 't1' };
const none = { currentRoundId: null, topicId: null };

describe('legacyStudentTarget', () => {
  it('maps the old pages to the tabs of the current round', () => {
    expect(legacyStudentTarget('dang-ky', withRound)).toBe(
      '/sv/dot/r1?tab=de-tai',
    );
    expect(legacyStudentTarget('don-dang-ky', withRound)).toBe(
      '/sv/dot/r1?tab=de-xuat',
    );
  });

  it('opens the topic workspace when the group has a usable topic', () => {
    expect(legacyStudentTarget('de-tai', withTopic)).toBe('/de-tai/t1');
  });

  it('falls back to the round page, then to the landing page', () => {
    expect(legacyStudentTarget('de-tai', withRound)).toBe('/sv/dot/r1');
    for (const kind of ['dang-ky', 'don-dang-ky', 'de-tai'] as const)
      expect(legacyStudentTarget(kind, none)).toBe('/');
  });
});

describe('legacyStudentHomeTarget', () => {
  it('sends /sv?dot= to the round page and /sv to the landing page', () => {
    expect(legacyStudentHomeTarget('r 1')).toBe('/sv/dot/r%201');
    expect(legacyStudentHomeTarget(['a', 'b'])).toBe('/sv/dot/a');
    expect(legacyStudentHomeTarget(undefined)).toBe('/');
    expect(legacyStudentHomeTarget(' ')).toBe('/');
  });
});
