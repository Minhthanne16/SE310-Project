import { describe, expect, it } from 'vitest';
import { legacyGiaoVuTarget } from './legacyRedirects';

describe('legacyGiaoVuTarget', () => {
  it('sends /giao-vu?dot= straight to the round page', () => {
    expect(legacyGiaoVuTarget('/giao-vu', 'r-vb1-hk1')).toBe(
      '/giao-vu/dot/r-vb1-hk1',
    );
    expect(legacyGiaoVuTarget('/giao-vu', ['a', 'b'])).toBe('/giao-vu/dot/a');
  });

  it('keeps the home page when there is no dot', () => {
    expect(legacyGiaoVuTarget('/giao-vu', undefined)).toBeNull();
    expect(legacyGiaoVuTarget('/giao-vu', ' ')).toBeNull();
  });

  it('maps removed pages to the matching tab of the round page', () => {
    expect(legacyGiaoVuTarget('/giao-vu/phan-bien', 'r1')).toBe(
      '/giao-vu/dot/r1?tab=danh-gia&muc=phan-bien',
    );
    expect(legacyGiaoVuTarget('/giao-vu/hoi-dong', 'r1')).toBe(
      '/giao-vu/dot/r1?tab=danh-gia&muc=hoi-dong',
    );
    expect(legacyGiaoVuTarget('/giao-vu/ket-qua', 'r 1')).toBe(
      '/giao-vu/dot/r%201?tab=de-tai',
    );
  });

  it('sends removed pages without dot back to the home page', () => {
    for (const route of [
      '/giao-vu/phan-bien',
      '/giao-vu/hoi-dong',
      '/giao-vu/ket-qua',
      '/giao-vu/thong-bao/gui',
    ] as const) {
      expect(legacyGiaoVuTarget(route, undefined)).toBe('/giao-vu');
    }
  });

  it('sends the notice page to the notice tab of the round page', () => {
    expect(legacyGiaoVuTarget('/giao-vu/thong-bao/gui', 'r1')).toBe(
      '/giao-vu/dot/r1?tab=thong-bao',
    );
  });
});
