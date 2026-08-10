import { api } from './http';

export interface ShortStoryBatchTopicInput {
  title: string;
  overview: string;
  genre?: string;
  tags?: string;
}

export interface CreateShortStoryBatchRequest {
  name?: string;
  targetCount?: number;
  items?: ShortStoryBatchTopicInput[];
  skillIds?: string[];
  audienceGender?: number;
  maxWordCount?: number;
  concurrency?: number;
  autoPolish?: boolean;
  autoPublishPlatforms?: string[];
  publishIntervalMinutes?: number;
}

export interface ShortStoryBatchSummary {
  id: string;
  name: string;
  targetCount: number;
  status: number;
  pendingCount: number;
  runningCount: number;
  doneCount: number;
  failedCount: number;
  createdAt: string;
  startedAt?: string;
  completedAt?: string;
}

export interface ShortStoryBatchDetail extends ShortStoryBatchSummary {
  audienceGender: number;
  maxWordCount: number;
  concurrency: number;
  autoPolish: boolean;
  autoPublishPlatforms: string[];
  publishIntervalMinutes: number;
  skillIds: string[];
  needsReviewCount: number;
}

export interface ShortStoryBatchItemDto {
  id: string;
  sortOrder: number;
  title: string;
  overview: string;
  genre?: string;
  tags?: string;
  novelId?: string;
  status: number;
  error?: string;
  createdAt: string;
  completedAt?: string;
}

export function createShortStoryBatch(request: CreateShortStoryBatchRequest) {
  return api.post<ShortStoryBatchDetail>('/api/short-story/batch', request).then(r => r.data);
}

export function listShortStoryBatches(page = 1, pageSize = 20) {
  return api.get<ShortStoryBatchSummary[]>('/api/short-story/batch', { params: { page, pageSize } }).then(r => r.data);
}

export function getShortStoryBatch(id: string) {
  return api.get<ShortStoryBatchDetail>(`/api/short-story/batch/${id}`).then(r => r.data);
}

export function listShortStoryBatchItems(id: string) {
  return api.get<ShortStoryBatchItemDto[]>(`/api/short-story/batch/${id}/items`).then(r => r.data);
}

export function startShortStoryBatch(id: string) {
  return api.post(`/api/short-story/batch/${id}/start`);
}

export function pauseShortStoryBatch(id: string) {
  return api.post(`/api/short-story/batch/${id}/pause`);
}

export function retryFailedShortStoryBatch(id: string) {
  return api.post(`/api/short-story/batch/${id}/retry-failed`);
}

export function retryShortStoryBatchItem(batchId: string, itemId: string) {
  return api.post(`/api/short-story/batch/${batchId}/items/${itemId}/retry`);
}

export function importShortStoryTopicsCsv(csvText: string) {
  return api.post<{ items: ShortStoryBatchTopicInput[]; count: number }>(
    '/api/short-story/batch/import-topics',
    csvText,
    { headers: { 'Content-Type': 'application/json' } }
  ).then(r => r.data);
}

export interface SuggestShortStoryTopicsRequest {
  material: string;
  count?: number;
  audienceGender?: number;
  genreHint?: string;
}

export interface SuggestShortStoryTopicsResult {
  topics: ShortStoryBatchTopicInput[];
  interactionText: string;
}

export function suggestShortStoryTopics(request: SuggestShortStoryTopicsRequest) {
  return api.post<SuggestShortStoryTopicsResult>('/api/short-story/batch/suggest-topics', request).then(r => r.data);
}

export function exportShortStoryTopicsCsv(items: ShortStoryBatchTopicInput[]) {
  return api.post<{ csvText: string }>('/api/short-story/batch/export-topics', { items }).then(r => r.data);
}

export function topicsToCsvText(items: ShortStoryBatchTopicInput[]): string {
  const escape = (value: string) => {
    if (/[",\n\r]/.test(value)) return `"${value.replace(/"/g, '""')}"`;
    return value;
  };
  const lines = ['title,overview,genre,tags'];
  for (const item of items) {
    lines.push([
      escape(item.title),
      escape(item.overview),
      escape(item.genre ?? ''),
      escape(item.tags ?? '')
    ].join(','));
  }
  return lines.join('\n');
}

function getAuthToken(): string | null {
  return localStorage.getItem('accessToken') ?? sessionStorage.getItem('accessToken');
}

export async function streamSuggestShortStoryTopics(
  request: SuggestShortStoryTopicsRequest,
  onChunk: (chunk: string) => void
): Promise<string> {
  const { getApiBaseUrl } = await import('./config');
  const token = getAuthToken();
  const res = await fetch(`${getApiBaseUrl()}/api/short-story/batch/suggest-topics/stream`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {})
    },
    body: JSON.stringify(request)
  });
  if (!res.ok) {
    const text = await res.text();
    throw new Error(text || `HTTP ${res.status}`);
  }
  if (!res.body) throw new Error('流式响应不可用');

  const reader = res.body.getReader();
  const decoder = new TextDecoder();
  let full = '';
  while (true) {
    const { done, value } = await reader.read();
    if (done) break;
    const chunk = decoder.decode(value, { stream: true });
    full += chunk;
    onChunk(chunk);
  }
  return full;
}

export function publishBatchCampaign(batchId: string, platforms: string[], publishIntervalMinutes = 30) {
  return api.post<{ tasksCreated: number; novelCount: number }>(
    `/api/short-story/batch/${batchId}/publish-campaign`,
    { platforms, publishIntervalMinutes }
  ).then(r => r.data);
}

export function parseTopicsFromInteraction(rawText: string): ShortStoryBatchTopicInput[] {
  const text = rawText.trim();
  if (!text) return [];

  const objectMatch = text.match(/\{[\s\S]*\}/);
  const arrayMatch = text.match(/\[[\s\S]*\]/);
  const candidate = objectMatch?.[0] ?? arrayMatch?.[0];
  if (!candidate) return [];

  try {
    const parsed = JSON.parse(candidate) as unknown;
    const arr = Array.isArray(parsed)
      ? parsed
      : (parsed as { topics?: unknown }).topics;
    if (!Array.isArray(arr)) return [];

    return arr
      .map((row): ShortStoryBatchTopicInput | null => {
        const item = row as Record<string, unknown>;
        const title = String(item.title ?? '').trim();
        const overview = String(item.overview ?? '').trim();
        if (!title || !overview) return null;
        return {
          title,
          overview,
          genre: item.genre ? String(item.genre).trim() : undefined,
          tags: item.tags ? String(item.tags).trim() : undefined
        };
      })
      .filter((x): x is ShortStoryBatchTopicInput => x !== null);
  } catch {
    return [];
  }
}

export function batchItemStatusLabel(status: number): string {
  const map: Record<number, string> = {
    0: '待处理',
    1: '创建中',
    2: '生成中',
    3: '润色中',
    4: '已完成',
    5: '失败',
    6: '待审核'
  };
  return map[status] ?? String(status);
}

export function batchRunStatusLabel(status: number): string {
  const map: Record<number, string> = {
    0: '草稿',
    1: '运行中',
    2: '已暂停',
    3: '已完成',
    4: '已取消'
  };
  return map[status] ?? String(status);
}
