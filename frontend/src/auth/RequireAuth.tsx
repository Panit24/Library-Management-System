import type { ReactNode } from 'react';
import { Navigate, useLocation } from 'react-router';
import type { Role } from '@/api/types';
import { useAuth } from './AuthContext';
import { ForbiddenPage } from '@/components/ForbiddenPage';

/**
 * Route guard. NOTE: this only improves UX (hides pages you can't use). The API enforces every rule
 * again; the frontend is never the security boundary.
 */
export function RequireAuth({ roles, children }: { roles?: Role[]; children: ReactNode }) {
  const { isAuthenticated, hasRole, signedOut } = useAuth();
  const location = useLocation();

  if (!isAuthenticated) {
    // Remember the page only for unplanned redirects (deep link, expired session), never after a deliberate
    // sign-out: otherwise the next person to log in on this browser would land on the previous user's page.
    return <Navigate to="/login" replace state={signedOut ? undefined : { from: location.pathname + location.search }} />;
  }
  if (roles && !hasRole(...roles)) {
    return <ForbiddenPage />;
  }
  return <>{children}</>;
}
