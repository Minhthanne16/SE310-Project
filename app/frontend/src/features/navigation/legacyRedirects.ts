// Chuyển hướng route Giáo vụ cũ sang trang đợt /giao-vu/dot/{id} (PDR-079, P1).
// OQ-041(g): tạm dùng bảng mặc định của plan dot-gv-giao-vu-06-12.md.

export type LegacyGiaoVuRoute =
  | '/giao-vu'
  | '/giao-vu/phan-bien'
  | '/giao-vu/hoi-dong'
  | '/giao-vu/ket-qua'
  | '/giao-vu/thong-bao/gui';

const TAB_QUERY: Partial<Record<LegacyGiaoVuRoute, string>> = {
  '/giao-vu/phan-bien': '?tab=danh-gia&muc=phan-bien',
  '/giao-vu/hoi-dong': '?tab=danh-gia&muc=hoi-dong',
  '/giao-vu/ket-qua': '?tab=de-tai',
  '/giao-vu/thong-bao/gui': '?tab=thong-bao',
};

// Trả về đường dẫn đích, hoặc null khi không cần chuyển hướng (chỉ áp cho
// chính /giao-vu khi có ?dot=). Không có ?dot= thì route đã bỏ về /giao-vu.
export function legacyGiaoVuTarget(
  route: LegacyGiaoVuRoute,
  dot: string | string[] | undefined,
): string | null {
  const id = (Array.isArray(dot) ? dot[0] : dot)?.trim();
  if (route === '/giao-vu') {
    return id ? `/giao-vu/dot/${encodeURIComponent(id)}` : null;
  }
  if (!id) return '/giao-vu';
  return `/giao-vu/dot/${encodeURIComponent(id)}${TAB_QUERY[route] ?? ''}`;
}
