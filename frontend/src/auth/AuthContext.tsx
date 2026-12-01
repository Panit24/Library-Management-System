import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { authApi } from '@/api/endpoints';
import { configureAuth } from '@/api/httpClient';
import type { AuthResponse, Role, User } from '@/api/types';
import { authStorage } from './authStorage';

interface AuthContextValue {
  user: User | null;
  isAuthenticated: boolean;
  isStaff: boolean;
  isAdmin: boolean;
  /** Set when the session ended because the token expired or was rejected. */
  sessionExpired: boolean;
  /** Set when the user clicked "Sign out" (the next login should start fresh, not resume the old page). */
  signedOut: boolean;
  login: (email: string, password: string) => Promise<User>;
  register: (input: { email: string; password: string; firstName: string; lastName: string }) => Promise<User>;
  logout: () => void;
  hasRole: (...roles: Role[]) => boolean;
}

const AuthContext = createContext<AuthContextValue | null>(null);

/**
 * Auth is the only truly GLOBAL client state, so React Context is enough. Server data (books, loans…)
 * lives in TanStack Query instead, which is why no Redux-style store is needed.
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const [session, setSession] = useState<AuthResponse | null>(() => authStorage.load());
  const [sessionExpired, setSessionExpired] = useState(false);
  const [signedOut, setSignedOut] = useState(false);

  const endSession = useCallback(
    (expired: boolean) => {
      authStorage.clear();
      setSession(null);
      setSessionExpired(expired);
      setSignedOut(!expired);
      queryClient.clear(); // never show the previous user's cached data to the next one
    },
    [queryClient],
  );

  const startSession = useCallback((response: AuthResponse) => {
    authStorage.save(response);
    setSession(response);
    setSessionExpired(false);
    setSignedOut(false);
    return response.user;
  }, []);

  useEffect(() => {
    configureAuth({ getToken: () => authStorage.load()?.accessToken ?? null, onUnauthorized: () => endSession(true) });
  }, [endSession]);

  // Log out automatically when the token's lifetime ends while the app is open.
  useEffect(() => {
    if (!session) return;
    const ms = new Date(session.expiresAt).getTime() - Date.now();
    const timer = window.setTimeout(() => endSession(true), Math.max(ms, 0));
    return () => window.clearTimeout(timer);
  }, [session, endSession]);

  const value = useMemo<AuthContextValue>(() => {
    const user = session?.user ?? null;
    const hasRole = (...roles: Role[]) => !!user && roles.includes(user.role);
    return {
      user,
      isAuthenticated: !!user,
      isStaff: hasRole('Admin', 'Librarian'),
      isAdmin: hasRole('Admin'),
      sessionExpired,
      signedOut,
      hasRole,
      login: async (email, password) => startSession(await authApi.login(email, password)),
      register: async (input) => startSession(await authApi.register(input)),
      logout: () => endSession(false),
    };
  }, [session, sessionExpired, signedOut, startSession, endSession]);

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) throw new Error('useAuth must be used inside <AuthProvider>.');
  return context;
}
