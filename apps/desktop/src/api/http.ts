import axios from 'axios';
import { getApiBaseUrl } from './config';

export function getErrorMessage(e: unknown, fallback: string) {
  if (axios.isAxiosError(e)) {
    const data = e.response?.data as { message?: string } | string | undefined;
    if (typeof data === 'string') return data;
    if (data?.message) return data.message;
    if (e.response?.status) return `${fallback}：HTTP ${e.response.status}`;
  }
  if (e instanceof Error) {
    const msg = e.message;
    const hubDetail = msg.match(/HubException:\s*(.+)$/i)?.[1]?.trim();
    if (hubDetail) return hubDetail;
    const serverDetail = msg.match(/due to an error on the server\.?\s*(.+)$/i)?.[1]?.trim();
    if (serverDetail) return serverDetail;
    return msg;
  }
  return fallback;
}

let unauthorizedHandler: (() => void) | null = null;
let refreshHandler: (() => Promise<string | null>) | null = null;

export function setUnauthorizedHandler(handler: () => void) {
  unauthorizedHandler = handler;
}

export function setRefreshTokenHandler(handler: () => Promise<string | null>) {
  refreshHandler = handler;
}

export const api = axios.create({
  baseURL: getApiBaseUrl(),
  timeout: 300000
});

api.interceptors.request.use(async (config) => {
  if (
    config.url?.includes('/api/auth/refresh-token')
    || config.url?.includes('/api/auth/login')
    || config.url?.includes('/api/auth/register')
    || config.url?.includes('/api/auth/guest-login')
    || config.url?.includes('/api/auth/guest-access')
    || config.url?.includes('/api/auth/forgot-password')
    || config.url?.includes('/api/auth/reset-password')
    || config.url?.includes('/api/auth/face/login')
  ) {
    return config;
  }

  let token = localStorage.getItem('accessToken') ?? sessionStorage.getItem('accessToken');
  const expiresRaw = localStorage.getItem('tokenExpiresAt') ?? sessionStorage.getItem('tokenExpiresAt');
  const expiresAt = expiresRaw ? Date.parse(expiresRaw) : 0;
  const needsRefresh = expiresAt > 0 && expiresAt - Date.now() <= 5 * 60 * 1000;

  if (needsRefresh && refreshHandler) {
    try {
      const refreshed = await refreshHandler();
      if (refreshed) token = refreshed;
    } catch {
      /* 使用现有 token，401 时再处理 */
    }
  }

  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

api.interceptors.response.use(
  (response) => response,
  async (error) => {
    const original = error.config as (typeof error.config & { _retry?: boolean }) | undefined;

    if (
      axios.isAxiosError(error)
      && error.response?.status === 401
      && original
      && !original._retry
      && !original.url?.includes('/api/auth/refresh-token')
      && !original.url?.includes('/api/auth/login')
      && !original.url?.includes('/api/auth/guest-login')
      && !original.url?.includes('/api/auth/guest-access')
      && !original.url?.includes('/api/auth/forgot-password')
      && !original.url?.includes('/api/auth/reset-password')
      && refreshHandler
    ) {
      original._retry = true;
      try {
        const newToken = await refreshHandler();
        if (newToken) {
          original.headers = original.headers ?? {};
          original.headers.Authorization = `Bearer ${newToken}`;
          return api(original);
        }
      } catch {
        /* fall through to logout */
      }
    }

    if (axios.isAxiosError(error) && error.response?.status === 401) {
      localStorage.removeItem('accessToken');
      sessionStorage.removeItem('accessToken');
      localStorage.removeItem('refreshToken');
      sessionStorage.removeItem('refreshToken');
      localStorage.removeItem('tokenExpiresAt');
      sessionStorage.removeItem('tokenExpiresAt');
      if (unauthorizedHandler) {
        unauthorizedHandler();
      } else if (!window.location.pathname.startsWith('/login')) {
        window.location.href = `/login?redirect=${encodeURIComponent(window.location.pathname)}`;
      }
    }
    return Promise.reject(error);
  }
);
