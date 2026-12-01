import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { booksApi, loansApi } from '@/api/endpoints';
import { bookDetails, signInAs } from '@/test/fixtures';
import { page, renderWithProviders } from '@/test/renderWithProviders';
import { BookDetailsPage } from './BookDetailsPage';

vi.mock('@/api/endpoints', () => ({
  booksApi: { get: vi.fn(), remove: vi.fn(), removeCopy: vi.fn(), addCopy: vi.fn(), updateCopy: vi.fn(), create: vi.fn(), update: vi.fn() },
  loansApi: { borrow: vi.fn(), assign: vi.fn() },
  authorsApi: { list: vi.fn().mockResolvedValue([]) },
  categoriesApi: { list: vi.fn().mockResolvedValue([]) },
  publishersApi: { list: vi.fn().mockResolvedValue([]) },
  shelvesApi: { list: vi.fn().mockResolvedValue([]) },
  usersApi: { search: vi.fn() },
  authApi: {},
}));

const route = [page(<BookDetailsPage />, '/catalog/:bookId')];

describe('BookDetailsPage', () => {
  it('lets a member borrow an available book and reports the due date', async () => {
    signInAs('Member');
    vi.mocked(booksApi.get).mockResolvedValue(bookDetails());
    vi.mocked(loansApi.borrow).mockResolvedValue({ copyBarcode: 'LIB-000001', dueAt: '2026-12-15T00:00:00Z' } as never);
    renderWithProviders(route, '/catalog/1');

    await userEvent.click(await screen.findByRole('button', { name: 'Borrow this book' }));

    await waitFor(() => expect(loansApi.borrow).toHaveBeenCalledWith(1));
    expect(await screen.findByText(/Borrowed! Copy LIB-000001/)).toBeInTheDocument();
  });

  it('disables borrowing when the API reports no available copies', async () => {
    signInAs('Member');
    vi.mocked(booksApi.get).mockResolvedValue(bookDetails({ availableCopies: 0, availability: 'Unavailable' }));
    renderWithProviders(route, '/catalog/1');

    expect(await screen.findByRole('button', { name: 'Borrow this book' })).toBeDisabled();
  });

  it('shows the API reason when borrowing is refused', async () => {
    signInAs('Member');
    vi.mocked(booksApi.get).mockResolvedValue(bookDetails());
    const { ApiError } = await import('@/api/apiError');
    vi.mocked(loansApi.borrow).mockRejectedValue(new ApiError('The user already has an active loan of this book.', 409));
    renderWithProviders(route, '/catalog/1');

    await userEvent.click(await screen.findByRole('button', { name: 'Borrow this book' }));

    expect(await screen.findByText('The user already has an active loan of this book.')).toBeInTheDocument();
  });

  it('shows staff actions instead of the borrow button to librarians', async () => {
    signInAs('Librarian');
    vi.mocked(booksApi.get).mockResolvedValue(bookDetails());
    renderWithProviders(route, '/catalog/1');

    expect(await screen.findByRole('button', { name: 'Edit' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Add copy' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Borrow this book' })).not.toBeInTheDocument();
  });
});
