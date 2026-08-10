import { api } from './http';

export interface LoginSessionItem {
  id: string;
  userId: string;
  email: string;
  nickName: string;
  ipAddress?: string;
  clientSource?: string;
  userAgent?: string;
  loginLocation?: string;
  country?: string;
  region?: string;
  city?: string;
  status: string;
  isOnline: boolean;
  loginAt: string;
  lastActiveAt?: string;
  logoutAt?: string;
}

export interface PagedLoginSessionsResponse {
  items: LoginSessionItem[];
  page: number;
  pageSize: number;
  total: number;
  onlineCount: number;
}

export async function listLoginSessions(params: {
  page?: number;
  pageSize?: number;
  keyword?: string;
  status?: '' | 'online' | 'offline' | 'revoked';
}): Promise<PagedLoginSessionsResponse> {
  const { data } = await api.get<PagedLoginSessionsResponse>('/api/system/login-sessions', {
    params: {
      page: params.page ?? 1,
      pageSize: params.pageSize ?? 20,
      keyword: params.keyword || undefined,
      status: params.status || undefined
    }
  });
  return data;
}

export async function revokeLoginSession(sessionId: string): Promise<void> {
  await api.post(`/api/system/login-sessions/${sessionId}/revoke`);
}

export async function revokeAllLoginSessionsForUser(userId: string): Promise<void> {
  await api.post(`/api/system/login-sessions/user/${userId}/revoke-all`);
}
