import { createBrowserRouter } from 'react-router';
import { AppLayout } from '@/components/AppLayout';
import { NotFoundPage } from '@/components/ForbiddenPage';
import { RequireAuth } from '@/auth/RequireAuth';
import { LoginPage } from '@/features/auth/LoginPage';
import { RegisterPage } from '@/features/auth/RegisterPage';
import { DashboardPage } from '@/features/dashboard/DashboardPage';
import { CatalogPage } from '@/features/catalog/CatalogPage';
import { BookDetailsPage } from '@/features/catalog/BookDetailsPage';
import { MyLoansPage } from '@/features/loans/MyLoansPage';
import type { Role } from '@/api/types';
import type { ComponentType } from 'react';

const STAFF: Role[] = ['Admin', 'Librarian'];

/**
 * Staff-only screens are code-split: their JavaScript is downloaded only when a librarian opens them,
 * so members (the majority of users) load a smaller bundle.
 */
function staffRoute(path: string, roles: Role[], load: () => Promise<ComponentType>) {
  return {
    path,
    lazy: async () => {
      const Page = await load();
      return { element: <RequireAuth roles={roles}><Page /></RequireAuth> };
    },
  };
}

export const router = createBrowserRouter([
  { path: '/login', element: <LoginPage /> },
  { path: '/register', element: <RegisterPage /> },
  {
    element: (
      <RequireAuth>
        <AppLayout />
      </RequireAuth>
    ),
    children: [
      { index: true, element: <DashboardPage /> },
      { path: 'catalog', element: <CatalogPage /> },
      { path: 'catalog/:bookId', element: <BookDetailsPage /> },
      { path: 'my-loans', element: <RequireAuth roles={['Member']}><MyLoansPage /></RequireAuth> },
      staffRoute('circulation', STAFF, () => import('@/features/circulation/CirculationDeskPage').then((m) => m.CirculationDeskPage)),
      staffRoute('history', STAFF, () => import('@/features/circulation/TransactionHistoryPage').then((m) => m.TransactionHistoryPage)),
      staffRoute('inventory', STAFF, () => import('@/features/inventory/InventoryPage').then((m) => m.InventoryPage)),
      staffRoute('reference-data', STAFF, () => import('@/features/inventory/ReferenceDataPage').then((m) => m.ReferenceDataPage)),
      staffRoute('users', ['Admin'], () => import('@/features/users/UsersPage').then((m) => m.UsersPage)),
      { path: '*', element: <NotFoundPage /> },
    ],
  },
]);
