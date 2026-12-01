import { describe, expect, it } from 'vitest';
import { activeFilterCount, parseCatalogParams, toSearchParams } from './catalogParams';

describe('catalog URL parameters', () => {
  it('round-trips every filter through the URL', () => {
    const params = {
      q: 'dune', title: 'arr', author: 'herbert', isbn: '978',
      categoriesAny: [1, 2], categoriesAll: [3, 4], categoriesExclude: [5],
      statuses: ['Available', 'OnLoan'] as const, sort: 'author_last_desc' as const, page: 3, pageSize: 12,
    };

    const url = toSearchParams({ ...params, statuses: [...params.statuses] });

    expect(url.getAll('categoriesAll')).toEqual(['3', '4']);
    expect(url.getAll('statuses')).toEqual(['Available', 'OnLoan']);
    expect(parseCatalogParams(url)).toEqual({ ...params, statuses: ['Available', 'OnLoan'] });
  });

  it('ignores invalid values instead of sending them to the API', () => {
    const parsed = parseCatalogParams(new URLSearchParams('sort=hacker&page=-4&statuses=Borrowed&categoriesAny=abc&categoriesAny=7'));

    expect(parsed.sort).toBe('title_asc');
    expect(parsed.page).toBe(1);
    expect(parsed.statuses).toEqual([]);
    expect(parsed.categoriesAny).toEqual([7]);
  });

  it('keeps default values out of the URL', () => {
    expect(toSearchParams({ sort: 'title_asc', page: 1, q: '  ' }).toString()).toBe('');
  });

  it('counts active filters for the mobile badge', () => {
    expect(activeFilterCount({ author: 'x', categoriesAll: [1, 2], statuses: ['Lost'] })).toBe(4);
  });
});
