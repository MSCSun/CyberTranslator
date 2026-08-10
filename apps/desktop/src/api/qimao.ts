import { api } from './http';

export interface QimaoCredentialStatus {
  configured: boolean;
  isExpired: boolean;
  expiresAt?: string;
  updatedAt?: string;
}

export interface QimaoBookSummary {
  bookId: string;
  bookName: string;
  wordCount?: number;
  readCount?: number;
  creationStatus?: number;
}

export interface QimaoCategoryItem {
  categoryId: number;
  name: string;
}

export interface QimaoBookBindingItem {
  id: string;
  novelId: string;
  qimaoBookId: string;
  qimaoBookName?: string;
  defaultVolumeId?: string;
  defaultVolumeName?: string;
  contentKind?: number;
  createdAt: string;
  lastSyncedAt?: string;
}

export interface QimaoShortStorySummary {
  storyId: string;
  title: string;
  wordCount?: number;
}

export interface QimaoPublishTaskItem {
  id: string;
  chapterId: string;
  chapterNumber: number;
  chapterTitle?: string;
  mode: string;
  status: number;
  scheduledUploadAt: string;
  qimaoItemId?: string;
  wordCount: number;
  lastError?: string;
  retryCount: number;
  createdAt: string;
  completedAt?: string;
}

export interface QimaoPublishBatchResult {
  created: number;
  tasks: QimaoPublishTaskItem[];
}

export interface QimaoPathProbeItem {
  operation: string;
  path: string;
  status: string;
  apiCode?: number;
  message: string;
  isConfigured: boolean;
}

export interface QimaoPathProbeResult {
  credentialValid: boolean;
  results: QimaoPathProbeItem[];
  configHint: string;
}

export async function saveQimaoCredential(payload: {
  cookie: string;
  csrfToken: string;
  expiresAt?: string;
}): Promise<QimaoCredentialStatus> {
  const { data } = await api.put<QimaoCredentialStatus>('/api/qimao/credential', payload);
  return data;
}

export async function getQimaoCredentialStatus(): Promise<QimaoCredentialStatus> {
  const { data } = await api.get<QimaoCredentialStatus>('/api/qimao/credential/status');
  return data;
}

export async function listQimaoBooks(): Promise<QimaoBookSummary[]> {
  const { data } = await api.get<QimaoBookSummary[]>('/api/qimao/books');
  return data;
}

export async function listQimaoCategories(): Promise<QimaoCategoryItem[]> {
  const { data } = await api.get<QimaoCategoryItem[]>('/api/qimao/categories');
  return data;
}

export async function createQimaoBook(payload: {
  title: string;
  categoryId?: number;
  gender?: number;
}): Promise<QimaoBookSummary> {
  const { data } = await api.post<QimaoBookSummary>('/api/qimao/books', payload);
  return data;
}

export async function bindQimaoBook(
  novelId: string,
  payload: { qimaoBookId: string; qimaoBookName?: string }
): Promise<QimaoBookBindingItem> {
  const { data } = await api.post<QimaoBookBindingItem>(`/api/novel/${novelId}/qimao/bind`, payload);
  return data;
}

export async function bindQimaoBookManual(
  novelId: string,
  payload: { qimaoBookName: string; qimaoBookId?: string }
): Promise<QimaoBookBindingItem> {
  const { data } = await api.post<QimaoBookBindingItem>(`/api/novel/${novelId}/qimao/bind-manual`, payload);
  return data;
}

export async function getQimaoBinding(novelId: string): Promise<QimaoBookBindingItem | null> {
  const { data } = await api.get<QimaoBookBindingItem | null>(`/api/novel/${novelId}/qimao/binding`);
  return data;
}

export async function submitQimaoPublish(
  novelId: string,
  payload: {
    chapterIds: string[];
    mode?: 'draft';
    allowRepublish?: boolean;
  }
): Promise<QimaoPublishBatchResult> {
  const { data } = await api.post<QimaoPublishBatchResult>(`/api/novel/${novelId}/qimao/publish`, {
    mode: 'draft',
    ...payload
  });
  return data;
}

export async function listQimaoPublishTasks(novelId: string): Promise<QimaoPublishTaskItem[]> {
  const { data } = await api.get<QimaoPublishTaskItem[]>(`/api/novel/${novelId}/qimao/tasks`);
  return data;
}

export async function cancelQimaoPublishTask(taskId: string): Promise<void> {
  await api.delete(`/api/qimao/tasks/${taskId}`);
}

export async function probeQimaoPaths(): Promise<QimaoPathProbeResult> {
  const { data } = await api.get<QimaoPathProbeResult>('/api/qimao/probe');
  return data;
}

export async function listQimaoRemoteShortStoriesForNovel(novelId: string): Promise<QimaoShortStorySummary[]> {
  const { data } = await api.get<QimaoShortStorySummary[]>(`/api/novel/${novelId}/qimao/short-story/remote-stories`);
  return data;
}

export async function bindQimaoShortStory(
  novelId: string,
  payload: {
    qimaoStoryId?: string;
    qimaoStoryName?: string;
    createTitle?: string;
    categoryId?: number;
    gender?: number;
  }
): Promise<QimaoBookBindingItem> {
  const { data } = await api.post<QimaoBookBindingItem>(`/api/novel/${novelId}/qimao/short-story/bind`, payload);
  return data;
}

export async function submitQimaoShortStoryPublish(novelId: string): Promise<QimaoPublishBatchResult> {
  const { data } = await api.post<QimaoPublishBatchResult>(`/api/novel/${novelId}/qimao/short-story/publish`, {
    mode: 'draft'
  });
  return data;
}

export interface QimaoBrowserPublishChapterItem {
  chapterId: string;
  chapterNumber: number;
  title: string;
  content: string;
  wordCount: number;
}

export interface QimaoBrowserPublishPayload {
  novelId: string;
  novelTitle: string;
  fictionFormat: number;
  qimaoBookId?: string;
  qimaoBookName?: string;
  contentKind: number;
  chapters: QimaoBrowserPublishChapterItem[];
  playwrightHint: string;
}

export interface QimaoBrowserPublishExportResult {
  payload: QimaoBrowserPublishPayload;
  fileName: string;
  savedFilePath: string;
  publishCommand: string;
}

export async function buildQimaoBrowserPublishPayload(
  novelId: string,
  chapterIds: string[]
): Promise<QimaoBrowserPublishPayload> {
  const { data } = await api.post<QimaoBrowserPublishPayload>(
    `/api/novel/${novelId}/qimao/browser-publish-payload`,
    { chapterIds }
  );
  return data;
}

export async function exportQimaoBrowserPublish(
  novelId: string,
  chapterIds: string[]
): Promise<QimaoBrowserPublishExportResult> {
  const { data } = await api.post<QimaoBrowserPublishExportResult>(
    `/api/novel/${novelId}/qimao/browser-publish-export`,
    { chapterIds }
  );
  return data;
}

export function downloadQimaoBrowserPublishPayload(payload: QimaoBrowserPublishPayload) {
  const blob = new Blob([JSON.stringify(payload, null, 2)], { type: 'application/json' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  const stamp = new Date().toISOString().replace(/[:.]/g, '-').slice(0, 19);
  a.href = url;
  a.download = `qimao-publish-${payload.novelId.slice(0, 8)}-${stamp}.json`;
  a.click();
  URL.revokeObjectURL(url);
}

export function qimaoBrowserPublishCommand(toolDirectory: string, payloadFilePath: string) {
  return `cd "${toolDirectory}"\nnpm install\nnpm run login\nnpm run publish -- --payload "${payloadFilePath}"`;
}

export function qimaoTaskStatusLabel(status: number): string {
  const labels = ['待执行', '执行中', '成功', '失败', '已取消'];
  return labels[status] ?? '未知';
}
