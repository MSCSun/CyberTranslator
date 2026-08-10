import { defineStore } from 'pinia';
import { api } from '../api/http';
import { bindFace, faceLogin, getFaceStatus, unbindFace } from '../api/faceAuth';
import { resetAssistantHub } from './assistant';

interface UserProfile {
  id: string;
  email: string;
  nickName: string;
  role: string;
  emailVerified: boolean;
  roles?: string[];
  permissions?: string[];
  isGuest?: boolean;
}

interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  expiresAt: string;
  user: UserProfile;
}

const ACCESS_TOKEN_KEY = 'accessToken';
const REFRESH_TOKEN_KEY = 'refreshToken';
const TOKEN_EXPIRES_KEY = 'tokenExpiresAt';
const REMEMBER_KEY = 'authRemember';

const REFRESH_BUFFER_MS = 5 * 60 * 1000;

function readStored(key: string) {
  return localStorage.getItem(key) ?? sessionStorage.getItem(key) ?? '';
}

function readStoredToken() {
  return readStored(ACCESS_TOKEN_KEY);
}

function readStoredRefreshToken() {
  return readStored(REFRESH_TOKEN_KEY);
}

function readStoredExpiresAt() {
  const raw = readStored(TOKEN_EXPIRES_KEY);
  return raw ? Date.parse(raw) : 0;
}

function persistSession(
  accessToken: string,
  refreshToken: string,
  expiresAt: string,
  remember: boolean
) {
  localStorage.removeItem(ACCESS_TOKEN_KEY);
  sessionStorage.removeItem(ACCESS_TOKEN_KEY);
  localStorage.removeItem(REFRESH_TOKEN_KEY);
  sessionStorage.removeItem(REFRESH_TOKEN_KEY);
  localStorage.removeItem(TOKEN_EXPIRES_KEY);
  sessionStorage.removeItem(TOKEN_EXPIRES_KEY);

  const storage = remember ? localStorage : sessionStorage;
  storage.setItem(ACCESS_TOKEN_KEY, accessToken);
  storage.setItem(REFRESH_TOKEN_KEY, refreshToken);
  storage.setItem(TOKEN_EXPIRES_KEY, expiresAt);

  if (remember) {
    localStorage.setItem(REMEMBER_KEY, '1');
  } else {
    localStorage.removeItem(REMEMBER_KEY);
  }
}

function clearStoredSession() {
  localStorage.removeItem(ACCESS_TOKEN_KEY);
  sessionStorage.removeItem(ACCESS_TOKEN_KEY);
  localStorage.removeItem(REFRESH_TOKEN_KEY);
  sessionStorage.removeItem(REFRESH_TOKEN_KEY);
  localStorage.removeItem(TOKEN_EXPIRES_KEY);
  sessionStorage.removeItem(TOKEN_EXPIRES_KEY);
  localStorage.removeItem(REMEMBER_KEY);
}

export function validateEmail(value: string) {
  return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value.trim());
}

export function validatePassword(value: string) {
  if (value.length < 8) {
    return '密码至少 8 位';
  }
  if (!/[A-Z]/.test(value) || !/[a-z]/.test(value) || !/\d/.test(value)) {
    return '密码需包含大小写字母和数字';
  }
  if (!/[^A-Za-z0-9]/.test(value)) {
    return '密码需包含至少一个特殊字符';
  }
  return '';
}

let refreshPromise: Promise<string | null> | null = null;
let refreshTimer: ReturnType<typeof setTimeout> | null = null;

export const useAuthStore = defineStore('auth', {
  state: () => ({
    accessToken: readStoredToken(),
    refreshToken: readStoredRefreshToken(),
    tokenExpiresAt: readStoredExpiresAt(),
    user: null as UserProfile | null,
    permissions: [] as string[],
    roles: [] as string[],
    isBootstrapping: false,
    rememberMe: localStorage.getItem(REMEMBER_KEY) === '1'
  }),
  getters: {
    isAuthenticated: (state) => Boolean(state.accessToken),
    hasPermission: (state) => (code: string) => state.permissions.includes(code)
  },
  actions: {
    async login(email: string, password: string, remember = true) {
      const { data } = await api.post<AuthResponse>('/api/auth/login', { email, password });
      this.rememberMe = remember;
      this.setSession(data.accessToken, data.refreshToken, data.expiresAt, data.user, remember);
    },
    async faceLogin(imageBase64: string, remember = true) {
      const data = await faceLogin(imageBase64);
      this.rememberMe = remember;
      this.setSession(data.accessToken, data.refreshToken, data.expiresAt, data.user, remember);
    },
    async getFaceStatus() {
      return getFaceStatus();
    },
    async bindFace(imageBase64: string) {
      return bindFace(imageBase64);
    },
    async unbindFace() {
      await unbindFace();
    },
    async guestLogin() {
      const { data } = await api.post<AuthResponse>('/api/auth/guest-login');
      this.rememberMe = false;
      this.setSession(data.accessToken, data.refreshToken, data.expiresAt, data.user, false);
    },
    async register(email: string, password: string, nickName: string, remember = true) {
      const { data } = await api.post<AuthResponse>('/api/auth/register', { email, password, nickName });
      this.rememberMe = remember;
      this.setSession(data.accessToken, data.refreshToken, data.expiresAt, data.user, remember);
    },
    async forgotPassword(email: string) {
      const { data } = await api.post<{
        message: string;
        delivery: string;
        devCode?: string | null;
      }>('/api/auth/forgot-password', { email });
      return data;
    },
    async resetPassword(email: string, code: string, newPassword: string) {
      await api.post('/api/auth/reset-password', { email, code, newPassword });
    },
    async fetchCurrentUser() {
      const { data } = await api.get<UserProfile>('/api/users/me');
      this.user = data;
      this.roles = data.roles ?? [data.role];
      this.permissions = data.permissions ?? [];
    },
    async bootstrap() {
      if (!this.accessToken) {
        return;
      }

      try {
        await this.ensureValidToken();
      } catch {
        this.logout();
        return;
      }

      if (this.user) {
        return;
      }

      this.isBootstrapping = true;
      try {
        await this.fetchCurrentUser();
      } catch {
        this.logout();
      } finally {
        this.isBootstrapping = false;
      }
    },
    setSession(
      accessToken: string,
      refreshToken: string,
      expiresAt: string,
      user: UserProfile,
      remember?: boolean
    ) {
      const shouldRemember = remember ?? this.rememberMe;
      this.rememberMe = shouldRemember;
      this.accessToken = accessToken;
      this.refreshToken = refreshToken;
      this.tokenExpiresAt = Date.parse(expiresAt);
      this.user = user;
      this.roles = user.roles ?? [user.role];
      this.permissions = user.permissions ?? [];
      persistSession(accessToken, refreshToken, expiresAt, shouldRemember);
      this.scheduleTokenRefresh();
    },
    async refreshAccessToken() {
      if (!this.refreshToken) {
        throw new Error('缺少刷新令牌');
      }

      if (refreshPromise) {
        return refreshPromise;
      }

      refreshPromise = (async () => {
        try {
          const { data } = await api.post<AuthResponse>('/api/auth/refresh-token', {
            refreshToken: this.refreshToken
          });
          this.setSession(
            data.accessToken,
            data.refreshToken,
            data.expiresAt,
            data.user,
            this.rememberMe
          );
          return data.accessToken;
        } finally {
          refreshPromise = null;
        }
      })();

      return refreshPromise;
    },
    async ensureValidToken() {
      if (!this.accessToken) {
        throw new Error('未登录');
      }

      const expiresAt = this.tokenExpiresAt || readStoredExpiresAt();
      if (!expiresAt) {
        return this.accessToken;
      }

      if (expiresAt - Date.now() > REFRESH_BUFFER_MS) {
        return this.accessToken;
      }

      if (!this.refreshToken) {
        throw new Error('令牌已过期');
      }

      await this.refreshAccessToken();
      return this.accessToken;
    },
    getAccessToken() {
      return this.accessToken || readStoredToken();
    },
    scheduleTokenRefresh() {
      if (refreshTimer) {
        clearTimeout(refreshTimer);
        refreshTimer = null;
      }

      const expiresAt = this.tokenExpiresAt || readStoredExpiresAt();
      if (!expiresAt || !this.refreshToken) {
        return;
      }

      const delay = Math.max(expiresAt - Date.now() - REFRESH_BUFFER_MS, 10_000);
      refreshTimer = setTimeout(() => {
        void this.refreshAccessToken().catch(() => {
          /* 静默失败，下次 API 调用会再尝试 */
        });
      }, delay);
    },
    async logout() {
      const token = this.refreshToken || readStoredRefreshToken();
      if (token) {
        try {
          await api.post('/api/auth/logout', { refreshToken: token });
        } catch {
          /* ignore */
        }
      }

      if (refreshTimer) {
        clearTimeout(refreshTimer);
        refreshTimer = null;
      }

      this.accessToken = '';
      this.refreshToken = '';
      this.tokenExpiresAt = 0;
      this.user = null;
      this.roles = [];
      this.permissions = [];
      resetAssistantHub();
      clearStoredSession();
    }
  }
});
