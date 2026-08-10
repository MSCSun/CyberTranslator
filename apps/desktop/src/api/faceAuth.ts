import { api } from './http';

export interface FaceStatusDto {
  bound: boolean;
  boundAt?: string | null;
}

export interface FaceBindResult {
  bound: boolean;
  boundAt: string;
  detectionScore: number;
}

export interface FaceAuthResponse {
  accessToken: string;
  refreshToken: string;
  expiresAt: string;
  user: {
    id: string;
    email: string;
    nickName: string;
    role: string;
    emailVerified: boolean;
    roles?: string[];
    permissions?: string[];
    isGuest?: boolean;
  };
}

export async function faceLogin(imageBase64: string) {
  const { data } = await api.post<FaceAuthResponse>('/api/auth/face/login', {
    imageBase64
  });
  return data;
}

export async function getFaceStatus() {
  const { data } = await api.get<FaceStatusDto>('/api/auth/face/status');
  return data;
}

export async function bindFace(imageBase64: string) {
  const { data } = await api.post<FaceBindResult>('/api/auth/face/bind', {
    imageBase64
  });
  return data;
}

export async function unbindFace() {
  await api.delete('/api/auth/face/bind');
}
