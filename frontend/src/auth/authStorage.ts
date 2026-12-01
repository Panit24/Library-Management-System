import type { AuthResponse } from '@/api/types';

const KEY = 'lms.auth';

/**
 * The session lives in memory (React state) and is mirrored to sessionStorage so a page refresh keeps
 * you signed in. sessionStorage is cleared when the tab closes, which limits exposure (see Phase 4, A11).
 */
export const authStorage = {
  load(): AuthResponse | null {
    try {
      const raw = sessionStorage.getItem(KEY);
      if (!raw) return null;
      const session = JSON.parse(raw) as AuthResponse;
      return new Date(session.expiresAt).getTime() > Date.now() ? session : null;
    } catch {
      return null;
    }
  },
  save(session: AuthResponse) {
    sessionStorage.setItem(KEY, JSON.stringify(session));
  },
  clear() {
    sessionStorage.removeItem(KEY);
  },
};
