import { api } from './http';

export interface FanqieCredentialStatus {
  configured: boolean;
  isExpired: boolean;
  expiresAt?: string;
  updatedAt?: string;
}

export interface FanqieBookSummary {
  bookId: string;
  bookName: string;
  wordCount?: number;
  readCount?: number;
  creationStatus?: number;
}

export interface FanqieCategoryItem {
  categoryId: number;
  name: string;
}

export interface FanqieBookBindingItem {
  id: string;
  novelId: string;
  fanqieBookId: string;
  fanqieBookName?: string;
  defaultVolumeId?: string;
  defaultVolumeName?: string;
  contentKind?: number;
  createdAt: string;
  lastSyncedAt?: string;
}

export interface FanqieShortStorySummary {
  storyId: string;
  title: string;
  wordCount?: number;
}

export interface FanqieChapterRemoteItem {
  itemId: string;
  title?: string;
  status?: number;
  publishTime?: number;
}

export interface FanqiePublishTaskItem {
  id: string;
  chapterId: string;
  chapterNumber: number;
  chapterTitle?: string;
  mode: string;
  status: number;
  scheduledUploadAt: string;
  fanqiePublishAt?: string;
  fanqieItemId?: string;
  wordCount: number;
  lastError?: string;
  retryCount: number;
  createdAt: string;
  completedAt?: string;
}

export interface FanqiePublishBatchResult {
  created: number;
  tasks: FanqiePublishTaskItem[];
}

export async function saveFanqieCredential(payload: {
  cookie: string;
  csrfToken: string;
  expiresAt?: string;
}): Promise<FanqieCredentialStatus> {
  const { data } = await api.put<FanqieCredentialStatus>('/api/fanqie/credential', payload);
  return data;
}

export async function getFanqieCredentialStatus(): Promise<FanqieCredentialStatus> {
  const { data } = await api.get<FanqieCredentialStatus>('/api/fanqie/credential/status');
  return data;
}

export async function listFanqieBooks(): Promise<FanqieBookSummary[]> {
  const { data } = await api.get<FanqieBookSummary[]>('/api/fanqie/books');
  return data;
}

export async function listFanqieCategories(): Promise<FanqieCategoryItem[]> {
  const { data } = await api.get<FanqieCategoryItem[]>('/api/fanqie/categories');
  return data;
}

export async function createFanqieBook(payload: {
  title: string;
  categoryId?: number;
  gender?: number;
}): Promise<FanqieBookSummary> {
  const { data } = await api.post<FanqieBookSummary>('/api/fanqie/books', payload);
  return data;
}

export async function bindFanqieBook(
  novelId: string,
  payload: { fanqieBookId: string; fanqieBookName?: string }
): Promise<FanqieBookBindingItem> {
  const { data } = await api.post<FanqieBookBindingItem>(`/api/novel/${novelId}/fanqie/bind`, payload);
  return data;
}

export async function getFanqieBinding(novelId: string): Promise<FanqieBookBindingItem | null> {
  const { data } = await api.get<FanqieBookBindingItem | null>(`/api/novel/${novelId}/fanqie/binding`);
  return data;
}

export async function syncFanqieRemoteChapters(novelId: string): Promise<FanqieChapterRemoteItem[]> {
  const { data } = await api.get<FanqieChapterRemoteItem[]>(`/api/novel/${novelId}/fanqie/remote-chapters`);
  return data;
}

export async function submitFanqiePublish(
  novelId: string,
  payload: {
    chapterIds: string[];
    mode: 'draft' | 'immediate' | 'scheduled';
    firstPublishAt?: string;
    intervalHours?: number;
    allowRepublish?: boolean;
  }
): Promise<FanqiePublishBatchResult> {
  const { data } = await api.post<FanqiePublishBatchResult>(`/api/novel/${novelId}/fanqie/publish`, payload);
  return data;
}

export async function listFanqiePublishTasks(novelId: string): Promise<FanqiePublishTaskItem[]> {
  const { data } = await api.get<FanqiePublishTaskItem[]>(`/api/novel/${novelId}/fanqie/tasks`);
  return data;
}

export async function cancelFanqiePublishTask(taskId: string): Promise<void> {
  await api.delete(`/api/fanqie/tasks/${taskId}`);
}

export interface FanqieShortStoryPathProbeItem {
  operation: string;
  path: string;
  status: string;
  apiCode?: number;
  message: string;
  isConfigured: boolean;
}

export interface FanqieShortStoryProbeResult {
  credentialValid: boolean;
  results: FanqieShortStoryPathProbeItem[];
  configHint: string;
}

export async function probeFanqieShortStoryPaths(): Promise<FanqieShortStoryProbeResult> {
  const { data } = await api.get<FanqieShortStoryProbeResult>('/api/fanqie/short-story/probe');
  return data;
}

export async function listFanqieRemoteShortStoriesForNovel(novelId: string): Promise<FanqieShortStorySummary[]> {
  const { data } = await api.get<FanqieShortStorySummary[]>(`/api/novel/${novelId}/fanqie/short-story/remote-stories`);
  return data;
}

export async function bindFanqieShortStory(
  novelId: string,
  payload: {
    fanqieStoryId?: string;
    fanqieStoryName?: string;
    createTitle?: string;
    categoryId?: number;
    gender?: number;
  }
): Promise<FanqieBookBindingItem> {
  const { data } = await api.post<FanqieBookBindingItem>(`/api/novel/${novelId}/fanqie/short-story/bind`, payload);
  return data;
}

export async function submitFanqieShortStoryPublish(
  novelId: string,
  mode: 'draft' | 'immediate'
): Promise<FanqiePublishBatchResult> {
  const { data } = await api.post<FanqiePublishBatchResult>(`/api/novel/${novelId}/fanqie/short-story/publish`, { mode });
  return data;
}

export function fanqieTaskStatusLabel(status: number): string {
  const labels = ['待执行', '执行中', '成功', '失败', '已取消'];
  return labels[status] ?? '未知';
}

export function fanqiePublishModeLabel(mode: string): string {
  if (mode === 'immediate') return '立即发布';
  if (mode === 'scheduled') return '定时发布';
  return '草稿上传';
}
