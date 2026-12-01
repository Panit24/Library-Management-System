import { http } from './httpClient';
import type {
  Author,
  AuthResponse,
  BookDetails,
  BookSummary,
  Category,
  CopyStatus,
  DashboardSummary,
  Loan,
  LoanStatus,
  PagedResult,
  Publisher,
  Role,
  Shelf,
  User,
} from './types';

// One function per endpoint. Components never build URLs; they call these through TanStack Query hooks.

export type BookSort = 'title_asc' | 'title_desc' | 'author_last_asc' | 'author_last_desc' | 'author_full_asc' | 'author_full_desc';

export interface BookSearchParams {
  q?: string;
  title?: string;
  author?: string;
  isbn?: string;
  categoriesAny?: number[];
  categoriesAll?: number[];
  categoriesExclude?: number[];
  statuses?: CopyStatus[];
  sort?: BookSort;
  page?: number;
  pageSize?: number;
}

export interface LoanSearchParams {
  userId?: number;
  bookId?: number;
  status?: LoanStatus;
  from?: string;
  to?: string;
  q?: string;
  sort?: 'newest' | 'oldest' | 'due_asc';
  page?: number;
  pageSize?: number;
}

export interface BookInput {
  isbn: string;
  title: string;
  publisherId: number;
  publicationYear: number;
  description?: string | null;
  authorIds: number[];
  categoryIds: number[];
  copies?: { barcode: string; shelfId: number }[];
}

const data = <T,>(promise: Promise<{ data: T }>) => promise.then((r) => r.data);

export const authApi = {
  login: (email: string, password: string) => data(http.post<AuthResponse>('/auth/login', { email, password })),
  register: (body: { email: string; password: string; firstName: string; lastName: string }) =>
    data(http.post<AuthResponse>('/auth/register', body)),
  me: () => data(http.get<User>('/auth/me')),
};

export const booksApi = {
  search: (params: BookSearchParams) => data(http.get<PagedResult<BookSummary>>('/books', { params })),
  get: (id: number) => data(http.get<BookDetails>(`/books/${id}`)),
  create: (body: BookInput) => data(http.post<BookDetails>('/books', body)),
  update: (id: number, body: BookInput) => data(http.put<BookDetails>(`/books/${id}`, body)),
  remove: (id: number) => http.delete(`/books/${id}`),
  addCopy: (bookId: number, body: { barcode: string; shelfId: number }) => data(http.post<BookDetails>(`/books/${bookId}/copies`, body)),
  updateCopy: (copyId: number, body: { shelfId: number; status: Exclude<CopyStatus, 'OnLoan'> }) =>
    data(http.put<BookDetails>(`/copies/${copyId}`, body)),
  removeCopy: (copyId: number) => http.delete(`/copies/${copyId}`),
};

/** The four reference tables share one REST shape, so they share one small factory. */
function lookupApi<T, TInput>(resource: string) {
  return {
    list: () => data(http.get<T[]>(`/${resource}`)),
    create: (body: TInput) => data(http.post<T>(`/${resource}`, body)),
    update: (id: number, body: TInput) => data(http.put<T>(`/${resource}/${id}`, body)),
    remove: (id: number) => http.delete(`/${resource}/${id}`),
  };
}

export const authorsApi = lookupApi<Author, { firstName: string | null; lastName: string }>('authors');
export const publishersApi = lookupApi<Publisher, { name: string }>('publishers');
export const categoriesApi = lookupApi<Category, { name: string; slug?: string | null }>('categories');
export const shelvesApi = lookupApi<Shelf, { code: string; name: string; floor?: string | null; section?: string | null }>('shelves');

export const loansApi = {
  borrow: (bookId: number) => data(http.post<Loan>('/loans/borrow', { bookId })),
  assign: (body: { userId: number; copyId?: number; barcode?: string }) => data(http.post<Loan>('/loans', body)),
  return: (loanId: number) => data(http.post<Loan>(`/loans/${loanId}/return`)),
  mine: (params: LoanSearchParams) => data(http.get<PagedResult<Loan>>('/loans/me', { params })),
  history: (params: LoanSearchParams) => data(http.get<PagedResult<Loan>>('/loans', { params })),
};

export const usersApi = {
  search: (params: { search?: string; role?: Role; isActive?: boolean; page?: number; pageSize?: number }) =>
    data(http.get<PagedResult<User>>('/users', { params })),
  create: (body: { email: string; password: string; firstName: string; lastName: string; role: Role }) =>
    data(http.post<User>('/users', body)),
  update: (id: number, body: { role?: Role; isActive?: boolean }) => data(http.patch<User>(`/users/${id}`, body)),
};

export const dashboardApi = {
  summary: () => data(http.get<DashboardSummary>('/dashboard/summary')),
};
