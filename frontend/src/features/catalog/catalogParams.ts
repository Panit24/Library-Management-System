import type { BookSearchParams, BookSort } from '@/api/endpoints';
import type { CopyStatus } from '@/api/types';

export const SORT_OPTIONS: { value: BookSort; label: string }[] = [
  { value: 'title_asc', label: 'Title (A–Z)' },
  { value: 'title_desc', label: 'Title (Z–A)' },
  { value: 'author_last_asc', label: 'Author last name (A–Z)' },
  { value: 'author_last_desc', label: 'Author last name (Z–A)' },
  { value: 'author_full_asc', label: 'Author full name (A–Z)' },
  { value: 'author_full_desc', label: 'Author full name (Z–A)' },
];

export const STATUS_OPTIONS: { value: CopyStatus; label: string }[] = [
  { value: 'Available', label: 'Available' },
  { value: 'OnLoan', label: 'On loan' },
  { value: 'Maintenance', label: 'Maintenance' },
  { value: 'Lost', label: 'Lost' },
];

export const PAGE_SIZE = 12;

const ids = (sp: URLSearchParams, key: string) =>
  sp.getAll(key).map(Number).filter((n) => Number.isInteger(n) && n > 0);

const text = (sp: URLSearchParams, key: string) => sp.get(key)?.trim() || undefined;

/**
 * URL ⇄ search parameters. The URL is the single source of truth for the catalog: results are
 * bookmarkable/shareable, and Back/Forward restore previous searches.
 */
export function parseCatalogParams(sp: URLSearchParams): BookSearchParams {
  const sort = sp.get('sort');
  const page = Number(sp.get('page'));
  const statuses = sp.getAll('statuses').filter((s): s is CopyStatus => STATUS_OPTIONS.some((o) => o.value === s));
  return {
    q: text(sp, 'q'),
    title: text(sp, 'title'),
    author: text(sp, 'author'),
    isbn: text(sp, 'isbn'),
    categoriesAny: ids(sp, 'categoriesAny'),
    categoriesAll: ids(sp, 'categoriesAll'),
    categoriesExclude: ids(sp, 'categoriesExclude'),
    statuses,
    sort: SORT_OPTIONS.some((o) => o.value === sort) ? (sort as BookSort) : 'title_asc',
    page: Number.isInteger(page) && page > 0 ? page : 1,
    pageSize: PAGE_SIZE,
  };
}

export function toSearchParams(params: BookSearchParams): URLSearchParams {
  const sp = new URLSearchParams();
  for (const key of ['q', 'title', 'author', 'isbn'] as const) {
    const value = params[key]?.trim();
    if (value) sp.set(key, value);
  }
  for (const key of ['categoriesAny', 'categoriesAll', 'categoriesExclude'] as const) {
    params[key]?.forEach((id) => sp.append(key, String(id)));
  }
  params.statuses?.forEach((s) => sp.append('statuses', s));
  if (params.sort && params.sort !== 'title_asc') sp.set('sort', params.sort);
  if (params.page && params.page > 1) sp.set('page', String(params.page));
  return sp;
}

export function activeFilterCount(p: BookSearchParams): number {
  return [p.title, p.author, p.isbn].filter(Boolean).length
    + (p.categoriesAny?.length ?? 0) + (p.categoriesAll?.length ?? 0) + (p.categoriesExclude?.length ?? 0)
    + (p.statuses?.length ?? 0);
}
