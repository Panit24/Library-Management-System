// TypeScript mirrors of the API's DTOs (see Swagger: /swagger). Kept in one place so a backend change
// breaks the build in exactly the components that depend on it.

export type Role = 'Admin' | 'Librarian' | 'Member';
export type CopyStatus = 'Available' | 'OnLoan' | 'Maintenance' | 'Lost';
export type BookAvailability = 'Available' | 'Unavailable';
export type LoanStatus = 'Active' | 'Overdue' | 'Returned';

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNextPage: boolean;
  hasPreviousPage: boolean;
}

export interface User {
  id: number;
  email: string;
  firstName: string;
  lastName: string;
  fullName: string;
  role: Role;
  isActive: boolean;
  createdAt: string;
}

export interface AuthResponse {
  accessToken: string;
  expiresAt: string;
  user: User;
}

export interface Author {
  id: number;
  firstName: string | null;
  lastName: string;
  fullName: string;
}

export interface Publisher {
  id: number;
  name: string;
}

export interface Category {
  id: number;
  name: string;
  slug: string;
}

export interface Shelf {
  id: number;
  code: string;
  name: string;
  floor: string | null;
  section: string | null;
}

export interface BookSummary {
  id: number;
  isbn: string;
  title: string;
  authors: string[];
  publisher: string;
  publicationYear: number;
  categories: Category[];
  totalCopies: number;
  availableCopies: number;
  availability: BookAvailability;
}

export interface BookCopy {
  id: number;
  barcode: string;
  status: CopyStatus;
  shelfId: number;
  shelfCode: string;
  shelfName: string;
  acquiredOn: string;
}

export interface BookDetails {
  id: number;
  isbn: string;
  title: string;
  description: string | null;
  publicationYear: number;
  publisher: Publisher;
  authors: Author[];
  categories: Category[];
  totalCopies: number;
  availableCopies: number;
  availability: BookAvailability;
  copies: BookCopy[];
  createdAt: string;
  updatedAt: string;
}

export interface Loan {
  id: number;
  bookId: number;
  bookTitle: string;
  bookIsbn: string;
  copyId: number;
  copyBarcode: string;
  borrowerId: number;
  borrowerName: string;
  borrowerEmail: string;
  issuedById: number;
  issuedByName: string;
  returnedToId: number | null;
  returnedToName: string | null;
  borrowedAt: string;
  dueAt: string;
  returnedAt: string | null;
  status: LoanStatus;
}

export interface MemberDashboard {
  activeLoans: number;
  overdueLoans: number;
  dueSoon: number;
  returnedLoans: number;
  maxActiveLoans: number;
  currentLoans: Loan[];
}

export interface StaffDashboard {
  totalTitles: number;
  totalCopies: number;
  availableCopies: number;
  copiesOnLoan: number;
  copiesUnavailable: number;
  activeLoans: number;
  overdueLoans: number;
  activeMembers: number;
  loansLast30Days: number;
  recentTransactions: Loan[];
  overdueLoansList: Loan[];
}

export interface DashboardSummary {
  role: Role;
  member: MemberDashboard | null;
  staff: StaffDashboard | null;
}
