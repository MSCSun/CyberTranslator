import { api } from './http';

export interface UserListItem {
  id: string;
  email: string;
  nickName: string;
  role: string;
  status: number;
  emailVerified: boolean;
  createdAt: string;
  roles?: string[];
  isGuest?: boolean;
}

export interface PagedUsersResponse {
  items: UserListItem[];
  page: number;
  pageSize: number;
  total: number;
}

export interface UpdateProfileRequest {
  nickName?: string;
  email?: string;
}

export interface AdminUpdateUserRequest {
  nickName?: string;
  email?: string;
  role?: string;
  status?: number;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}

export interface AdminResetPasswordRequest {
  newPassword: string;
}

export async function listUsers(page = 1, pageSize = 20, keyword?: string): Promise<PagedUsersResponse> {
  const { data } = await api.get<PagedUsersResponse>('/api/users', {
    params: { page, pageSize, keyword: keyword || undefined }
  });
  return data;
}

export async function updateMyProfile(req: UpdateProfileRequest): Promise<void> {
  await api.put('/api/users/me', req);
}

export async function updateUser(id: string, req: AdminUpdateUserRequest): Promise<UserListItem> {
  const { data } = await api.put<UserListItem>(`/api/users/${id}`, req);
  return data;
}

export async function changeMyPassword(req: ChangePasswordRequest): Promise<void> {
  await api.post('/api/users/me/change-password', req);
}

export async function resetUserPassword(id: string, req: AdminResetPasswordRequest): Promise<void> {
  await api.post(`/api/users/${id}/reset-password`, req);
}
