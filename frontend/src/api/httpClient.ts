import axios from 'axios';
import { ApiError } from './apiError';

/**
 * Single Axios instance for the whole app.
 *  - baseURL "/api/v1": same origin; Vite (dev) and nginx (Docker) proxy it to the API.
 *  - request interceptor: attaches the Bearer token.
 *  - response interceptor: converts every failure to ApiError and reports 401s (expired/invalid token).
 */
export const http = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL ?? '/api/v1',
  timeout: 15_000,
  // Arrays as repeated keys (categoriesAny=1&categoriesAny=2): what ASP.NET Core model binding expects.
  paramsSerializer: { indexes: null },
});

let getToken: () => string | null = () => null;
let onUnauthorized: () => void = () => {};

/** Wired by AuthProvider: keeps this module free of React. */
export function configureAuth(options: { getToken: () => string | null; onUnauthorized: () => void }) {
  getToken = options.getToken;
  onUnauthorized = options.onUnauthorized;
}

http.interceptors.request.use((config) => {
  const token = getToken();
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});

http.interceptors.response.use(
  (response) => response,
  (error: unknown) => {
    const apiError = ApiError.from(error);
    const hadToken = axios.isAxiosError(error) && Boolean(error.config?.headers?.Authorization);
    if (apiError.status === 401 && hadToken) onUnauthorized();
    return Promise.reject(apiError);
  },
);
