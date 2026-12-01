import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  checkSheet,
  criterionTotal,
  isDirty,
  parseScore,
  toInput,
} from './scoreSheet';
import { createScoreService } from './services/scoreService';
import type { ScoreEntry, ScoreTemplate } from '@/types/score';

// "Nội dung" 4 (2 + 2), "Trình bày" 6 (một hạng mục 6).
const template: ScoreTemplate = {
  id: 't1',
  name: 'Mẫu HD',
  maxScore: 10,
  criteria: [
    {
      id: 'c1',
      name: 'Nội dung',
      description: null,
      maxScore: 4,
      items: [
        { id: 'i1', name: 'Phương pháp', maxScore: 2 },
        { id: 'i2', name: 'Kết quả', maxScore: 2 },
      ],
    },
    {
      id: 'c2',
      name: 'Trình bày',
      description: null,
      maxScore: 6,
      items: [{ id: 'i3', name: 'Báo cáo', maxScore: 6 }],
    },
  ],
};

describe('scoreSheet', () => {
  it('reads Vietnamese decimal commas and rejects non-numbers', () => {
    expect(parseScore(' 1,5 ')).toBe(1.5);
    expect(parseScore('')).toBeNull();
    expect(parseScore('-1')).toBeNaN();
    expect(parseScore('abc')).toBeNaN();
  });

  it('sums only leaf items so parent criteria are not counted twice', () => {
    const check = checkSheet(template, { i1: '1,5', i2: '2', i3: '5' });

    expect(check.missing).toEqual([]);
    expect(check.invalid).toEqual({});
    expect(check.total).toBe(8.5);
    expect(criterionTotal(template, 'c1', { i1: '1,5', i2: '2' })).toBe(3.5);
  });

  it('lists blank items and flags scores over the item maximum', () => {
    const check = checkSheet(template, { i1: '2,5', i3: '6' });

    expect(check.missing).toEqual(['Nội dung › Kết quả']);
    expect(check.invalid).toEqual({ i1: 'Tối đa 2.' });
    expect(
      checkSheet(template, { i1: '1.255', i2: '1', i3: '1' }).invalid,
    ).toEqual({ i1: 'Tối đa hai chữ số thập phân.' });
  });

  it('builds the request body in template order and knows when nothing changed', () => {
    const draft = { i1: '2', i2: '1', i3: '6' };
    expect(toInput(template, draft, 3)).toEqual({
      version: 3,
      items: [
        { itemId: 'i1', score: 2 },
        { itemId: 'i2', score: 1 },
        { itemId: 'i3', score: 6 },
      ],
    });
    const entry = {
      sheet: {
        items: [
          { itemId: 'i1', score: 2 },
          { itemId: 'i2', score: 1 },
          { itemId: 'i3', score: 6 },
        ],
      },
    } as ScoreEntry;
    expect(isDirty(entry, draft)).toBe(false);
    expect(isDirty(entry, { ...draft, i2: '1,5' })).toBe(true);
    expect(isDirty({ sheet: null } as ScoreEntry, draft)).toBe(true);
  });
});

describe('scoreService', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('calls the score sheet endpoints of the topic', async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => ({ success: true, message: '', data: null }),
    });
    vi.stubGlobal('fetch', fetchMock);
    const service = createScoreService();
    const input = { version: null, items: [{ itemId: 'i1', score: 2 }] };

    await service.get('top 1');
    await service.save('top-1', 'sv-1', 'Secretary', input);

    expect(
      fetchMock.mock.calls.map(([url, init]) => [
        url,
        init?.method ?? 'GET',
        init?.body,
      ]),
    ).toEqual([
      ['/api/topics/top%201/score-sheets', 'GET', undefined],
      [
        '/api/topics/top-1/score-sheets/sv-1/Secretary',
        'PUT',
        JSON.stringify(input),
      ],
    ]);
  });
});
