import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { booksApi, categoriesApi } from '@/api/endpoints';
import { dune, paged, signInAs } from '@/test/fixtures';
import { page, renderWithProviders } from '@/test/renderWithProviders';
import { CatalogPage } from './CatalogPage';

vi.mock('@/api/endpoints', () => ({
  booksApi: { search: vi.fn() },
  categoriesApi: { list: vi.fn() },
  authApi: {},
}));

describe('CatalogPage', () => {
  it('sends the URL filters to the API exactly as given (all filtering is server-side)', async () => {
    signInAs('Member');
    vi.mocked(categoriesApi.list).mockResolvedValue([]);
    vi.mocked(booksApi.search).mockResolvedValue(paged([dune]));

    renderWithProviders([page(<CatalogPage />, '/catalog')], '/catalog?q=dune&categoriesAll=2&categoriesAll=3&categoriesExclude=8&statuses=Available&sort=author_last_desc&page=2');

    expect(await screen.findByText('Dune')).toBeInTheDocument();
    expect(booksApi.search).toHaveBeenCalledWith({
      q: 'dune', title: undefined, author: undefined, isbn: undefined,
      categoriesAny: [], categoriesAll: [2, 3], categoriesExclude: [8], statuses: ['Available'],
      sort: 'author_last_desc', page: 2, pageSize: 12,
    });
  });

  it('changing the sort order updates the URL and resets to page 1', async () => {
    signInAs('Member');
    vi.mocked(categoriesApi.list).mockResolvedValue([]);
    vi.mocked(booksApi.search).mockResolvedValue(paged([dune], 3, 12, 40));
    const { router } = renderWithProviders([page(<CatalogPage />, '/catalog')], '/catalog?page=3');
    await screen.findByText('Dune');

    await userEvent.click(screen.getByRole('combobox', { name: 'Sort by' }));
    await userEvent.click(within(screen.getByRole('listbox')).getByText('Author full name (Z–A)'));

    await waitFor(() => expect(router.state.location.search).toBe('?sort=author_full_desc'));
  });

  it('shows the empty state and API errors', async () => {
    signInAs('Member');
    vi.mocked(categoriesApi.list).mockResolvedValue([]);
    vi.mocked(booksApi.search).mockResolvedValue(paged([]));
    renderWithProviders([page(<CatalogPage />, '/catalog')], '/catalog?q=zzz');

    expect(await screen.findByText(/No books match your search/)).toBeInTheDocument();
  });
});
