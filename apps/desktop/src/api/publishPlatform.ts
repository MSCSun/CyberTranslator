import { api } from './http';

export interface PublishPlatformCredentialStatus {
  platform: string;
  configured: boolean;
  isExpired: boolean;
  expiresAt?: string;
  updatedAt?: string;
  hint?: string;
}

export interface PublishPlatformTaskItem {
  id: string;
  platform: string;
  mode: string;
  status: number;
  chapterTitle?: string;
  remoteItemId?: string;
  wordCount: number;
  lastError?: string;
  retryCount: number;
  scheduledUploadAt: string;
  createdAt: string;
  completedAt?: string;
}

export function listPublishPlatformCredentials() {
  return api.get<PublishPlatformCredentialStatus[]>('/api/publish-platform/credentials').then(r => r.data);
}

export function saveWeChatMpCredential(request: {
  appId: string;
  appSecret: string;
  authorName?: string;
  defaultThumbMediaId?: string;
}) {
  return api.put('/api/publish-platform/credentials/wechat-mp', request);
}

export function bindPublishPlatform(novelId: string, platform: string, request: {
  remoteId: string;
  remoteName?: string;
  remoteMetaJson?: string;
}) {
  return api.post(`/api/publish-platform/novel/${novelId}/${platform}/bind`, request);
}

export function submitPlatformPublish(novelId: string, platform: string, mode: 'draft' | 'immediate') {
  return api.post<{ taskCount: number; tasks: PublishPlatformTaskItem[] }>(
    `/api/publish-platform/novel/${novelId}/${platform}/publish`,
    { mode }
  ).then(r => r.data);
}

export function listPlatformPublishTasks(novelId: string, platform?: string) {
  return api.get<PublishPlatformTaskItem[]>(`/api/publish-platform/novel/${novelId}/tasks`, {
    params: platform ? { platform } : undefined
  }).then(r => r.data);
}

export function platformLabel(platform: string): string {
  const map: Record<string, string> = {
    fanqie: '番茄',
    wechat_mp: '公众号'
  };
  return map[platform] ?? platform;
}

export function publishTaskStatusLabel(status: number): string {
  const map: Record<number, string> = {
    0: '排队中',
    1: '执行中',
    2: '成功',
    3: '失败',
    4: '已取消'
  };
  return map[status] ?? String(status);
}
