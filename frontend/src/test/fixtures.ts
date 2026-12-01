import type { AuthResponse, BookDetails, BookSummary, PagedResult } from '@/api/types';

export function signInAs(role: 'Admin' | 'Librarian' | 'Member') {
  const session: AuthResponse = {
    accessToken: 't',
    expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
    user: { id: 1, email: 'x@y.z', firstName: 'Test', lastName: role, fullName: `Test ${role}`, role, isActive: true, createdAt: '' },
  };
  sessionStorage.setItem('lms.auth', JSON.stringify(session));
}

export function paged<T>(items: T[], page = 1, pageSize = 12, totalCount = items.length): PagedResult<T> {
  const totalPages = Math.ceil(totalCount / pageSize);
  return { items, page, pageSize, totalCount, totalPages, hasNextPage: page < totalPages, hasPreviousPage: page > 1 };
}

export const dune: BookSummary = {
  id: 1, isbn: '9780441172719', title: 'Dune', authors: ['Frank Herbert'], publisher: 'Ace', publicationYear: 1965,
  categories: [{ id: 2, name: 'Science Fiction', slug: 'science-fiction' }], totalCopies: 2, availableCopies: 1, availability: 'Available',
};

export function bookDetails(overrides: Partial<BookDetails> = {}): BookDetails {
  return {
    id: 1, isbn: '9780441172719', title: 'Dune', description: 'Desert planet.', publicationYear: 1965,
    publisher: { id: 1, name: 'Ace' },
    authors: [{ id: 1, firstName: 'Frank', lastName: 'Herbert', fullName: 'Frank Herbert' }],
    categories: [{ id: 2, name: 'Science Fiction', slug: 'science-fiction' }],
    totalCopies: 1, availableCopies: 1, availability: 'Available',
    copies: [{ id: 10, barcode: 'LIB-000001', status: 'Available', shelfId: 1, shelfCode: 'A-02', shelfName: 'SF', acquiredOn: '2024-01-01' }],
    createdAt: '', updatedAt: '',
    ...overrides,
  };
}
