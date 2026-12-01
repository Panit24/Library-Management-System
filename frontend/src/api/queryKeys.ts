import type { BookSearchParams, LoanSearchParams } from './endpoints';

/**
 * Centralised TanStack Query keys. Hierarchical keys let one mutation invalidate a whole family,
 * e.g. after a return: invalidate ['loans'], ['books'] and ['dashboard'].
 */
export const queryKeys = {
  books: ['books'] as const,
  bookSearch: (params: BookSearchParams) => ['books', 'search', params] as const,
  book: (id: number) => ['books', 'detail', id] as const,
  loans: ['loans'] as const,
  myLoans: (params: LoanSearchParams) => ['loans', 'mine', params] as const,
  loanHistory: (params: LoanSearchParams) => ['loans', 'history', params] as const,
  dashboard: ['dashboard'] as const,
  users: (params: object) => ['users', params] as const,
  authors: ['authors'] as const,
  publishers: ['publishers'] as const,
  categories: ['categories'] as const,
  shelves: ['shelves'] as const,
};
