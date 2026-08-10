import { api } from './http';
import type { GenerateLyricsRequest } from './musicHub';

export type { GenerateLyricsRequest };

export interface MusicProjectSummary {
  id: string;
  title: string;
  genre?: string;
  moodTags?: string;
  skillId?: string;
  skillName?: string;
  status: number;
  trackCount: number;
  readyTrackCount: number;
  createdAt: string;
  updatedAt?: string;
}

export interface MusicTrackSummary {
  id: string;
  projectId: string;
  title: string;
  sectionType?: string;
  version: number;
  status: number;
  durationMs: number;
  hasAudio: boolean;
  createdAt: string;
  updatedAt?: string;
}

export interface MusicGenerationJobSummary {
  id: string;
  trackId: string;
  providerName: string;
  status: number;
  progress: number;
  currentStep?: string;
  errorMessage?: string;
  createdAt: string;
  completedAt?: string;
}

export interface MusicProjectDetail {
  id: string;
  userId: string;
  title: string;
  genre?: string;
  moodTags?: string;
  description?: string;
  linkedNovelId?: string;
  skillId?: string;
  skillName?: string;
  status: number;
  createdAt: string;
  updatedAt?: string;
  tracks: MusicTrackSummary[];
}

export interface SunoGenerationOptions {
  model?: string;
  instrumental?: boolean;
  styleTags?: string;
  negativeTags?: string;
  songTitle?: string;
  description?: string;
}

export interface MusicSunoDefaultsResponse {
  defaults: SunoGenerationOptions;
  skillName?: string;
  usesCustomMode: boolean;
}

export interface MusicTrackDetail {
  id: string;
  projectId: string;
  title: string;
  sectionType?: string;
  lyrics?: string;
  stylePrompt?: string;
  version: number;
  status: number;
  durationMs: number;
  audioUrl?: string;
  lastError?: string;
  activeJob?: MusicGenerationJobSummary;
  createdAt: string;
  updatedAt?: string;
}

export interface MusicProviderItem {
  id: string;
  providerName: string;
  apiBaseUrl: string;
  modelName?: string;
  apiKeyMasked?: string;
  isEnabled: boolean;
  priority: number;
  timeoutSeconds: number;
  createdAt: string;
}

export interface PagedMusicProjects {
  items: MusicProjectSummary[];
  total: number;
  page: number;
  pageSize: number;
}

export async function listMusicProjects(page = 1, pageSize = 20): Promise<MusicProjectSummary[]> {
  const { data } = await api.get<PagedMusicProjects>('/api/music/projects', { params: { page, pageSize } });
  return data.items ?? [];
}

export async function createMusicProject(payload: {
  title: string;
  genre?: string;
  moodTags?: string;
  description?: string;
  linkedNovelId?: string;
  skillId?: string;
}): Promise<MusicProjectDetail> {
  const { data } = await api.post<MusicProjectDetail>('/api/music/projects', payload);
  return data;
}

export interface GeneratedMusicProjectIdea {
  title: string;
  genre?: string;
  moodTags?: string;
  description?: string;
}

export async function generateMusicProjectIdea(payload: {
  hint?: string;
  genrePreference?: string;
  moodPreference?: string;
  skillId?: string;
} = {}): Promise<GeneratedMusicProjectIdea> {
  const { data } = await api.post<GeneratedMusicProjectIdea>('/api/music/projects/generate-idea', payload);
  return data;
}

export async function generateMusicTrackLyrics(
  projectId: string,
  trackId: string,
  payload: GenerateLyricsRequest = {}
): Promise<{ lyrics: string }> {
  const { data } = await api.post<{ lyrics: string }>(
    `/api/music/projects/${projectId}/tracks/${trackId}/generate-lyrics`,
    payload
  );
  return data;
}

export async function generateMusicStylePrompt(
  projectId: string,
  trackId: string
): Promise<{ stylePrompt: string }> {
  const { data } = await api.post<{ stylePrompt: string }>(
    `/api/music/projects/${projectId}/tracks/${trackId}/generate-style-prompt`
  );
  return data;
}

export async function getMusicSunoDefaults(
  projectId: string,
  trackId: string
): Promise<MusicSunoDefaultsResponse> {
  const { data } = await api.get<MusicSunoDefaultsResponse>(
    `/api/music/projects/${projectId}/tracks/${trackId}/suno-defaults`
  );
  return data;
}

export async function getMusicProject(projectId: string): Promise<MusicProjectDetail> {
  const { data } = await api.get<MusicProjectDetail>(`/api/music/projects/${projectId}`);
  return data;
}

export async function updateMusicProject(
  projectId: string,
  payload: Partial<{
    title: string;
    genre: string;
    moodTags: string;
    description: string;
    status: number;
    linkedNovelId: string;
  }>
): Promise<MusicProjectDetail> {
  const { data } = await api.patch<MusicProjectDetail>(`/api/music/projects/${projectId}`, payload);
  return data;
}

export async function deleteMusicProject(projectId: string): Promise<void> {
  await api.delete(`/api/music/projects/${projectId}`);
}

export async function createMusicTrack(
  projectId: string,
  payload: { title: string; sectionType?: string; lyrics?: string; stylePrompt?: string }
): Promise<MusicTrackDetail> {
  const { data } = await api.post<MusicTrackDetail>(`/api/music/projects/${projectId}/tracks`, payload);
  return data;
}

export async function getMusicTrack(projectId: string, trackId: string): Promise<MusicTrackDetail> {
  const { data } = await api.get<MusicTrackDetail>(`/api/music/projects/${projectId}/tracks/${trackId}`);
  return data;
}

export async function updateMusicTrack(
  projectId: string,
  trackId: string,
  payload: Partial<{ title: string; sectionType: string; lyrics: string; stylePrompt: string }>
): Promise<MusicTrackDetail> {
  const { data } = await api.patch<MusicTrackDetail>(
    `/api/music/projects/${projectId}/tracks/${trackId}`,
    payload
  );
  return data;
}

export async function deleteMusicTrack(projectId: string, trackId: string): Promise<void> {
  await api.delete(`/api/music/projects/${projectId}/tracks/${trackId}`);
}

export async function generateMusicTrack(
  projectId: string,
  trackId: string,
  payload: {
    providerName?: string;
    durationSeconds?: number;
    suno?: SunoGenerationOptions;
  } = {}
): Promise<MusicGenerationJobSummary> {
  const { data } = await api.post<MusicGenerationJobSummary>(
    `/api/music/projects/${projectId}/tracks/${trackId}/generate`,
    payload
  );
  return data;
}

export async function trimMusicTrack(
  projectId: string,
  trackId: string,
  payload: { startSeconds: number; endSeconds: number; fadeIn: boolean; fadeOut: boolean }
): Promise<MusicTrackDetail> {
  const { data } = await api.post<MusicTrackDetail>(
    `/api/music/projects/${projectId}/tracks/${trackId}/trim`,
    payload
  );
  return data;
}

export interface GenerateMusicLrcResponse {
  lrc: string;
  source: string;
  lineCount: number;
  whisperConfigured: boolean;
}

export async function generateMusicTrackLrc(
  projectId: string,
  trackId: string
): Promise<GenerateMusicLrcResponse> {
  const { data } = await api.post<GenerateMusicLrcResponse>(
    `/api/music/projects/${projectId}/tracks/${trackId}/generate-lrc`
  );
  return data;
}

export function lrcSourceLabel(source: string): string {
  switch (source) {
    case 'suno-timing':
      return 'Suno 时间轴';
    case 'deepseek-align':
      return 'DeepSeek 智能对齐';
    case 'whisper-aligned':
      return 'Whisper 歌词对齐';
    case 'whisper':
      return 'Whisper 音频转写';
    case 'vocal-detect':
      return '人声检测对齐';
    case 'estimated':
      return '时长智能估算';
    default:
      return source;
  }
}

export async function getMusicJob(jobId: string): Promise<MusicGenerationJobSummary> {
  const { data } = await api.get<MusicGenerationJobSummary>(`/api/music/jobs/${jobId}`);
  return data;
}

export async function cancelMusicJob(jobId: string): Promise<void> {
  await api.post(`/api/music/jobs/${jobId}/cancel`);
}

export async function generateMusicFromNovelChapter(
  projectId: string,
  novelId: string,
  chapterId: string
): Promise<MusicTrackDetail> {
  const { data } = await api.post<MusicTrackDetail>(
    `/api/music/projects/${projectId}/from-novel/${novelId}/chapters/${chapterId}`
  );
  return data;
}

export function getMusicAudioUrl(projectId: string, trackId: string): string {
  const base = api.defaults.baseURL ?? '';
  return `${base}/api/music/projects/${projectId}/tracks/${trackId}/audio`;
}

export async function listMusicProviders(): Promise<MusicProviderItem[]> {
  const { data } = await api.get<MusicProviderItem[]>('/api/music/providers');
  return data;
}

export async function createMusicProvider(payload: {
  providerName: string;
  apiBaseUrl: string;
  apiKey?: string;
  modelName?: string;
  isEnabled?: boolean;
  priority?: number;
  timeoutSeconds?: number;
}): Promise<MusicProviderItem> {
  const { data } = await api.post<MusicProviderItem>('/api/music/providers', payload);
  return data;
}

export async function updateMusicProvider(
  providerId: string,
  payload: {
    providerName: string;
    apiBaseUrl: string;
    apiKey?: string;
    modelName?: string;
    isEnabled?: boolean;
    priority?: number;
    timeoutSeconds?: number;
  }
): Promise<MusicProviderItem> {
  const { data } = await api.put<MusicProviderItem>(`/api/music/providers/${providerId}`, payload);
  return data;
}

export async function deleteMusicProvider(providerId: string): Promise<void> {
  await api.delete(`/api/music/providers/${providerId}`);
}

export const MusicTrackStatus = {
  Draft: 0,
  Generating: 1,
  Ready: 2,
  Failed: 3
} as const;

export const MusicJobStatus = {
  Pending: 0,
  Running: 1,
  Completed: 2,
  Failed: 3,
  Cancelled: 4
} as const;

export function trackStatusLabel(status: number): string {
  switch (status) {
    case MusicTrackStatus.Generating:
      return '生成中';
    case MusicTrackStatus.Ready:
      return '就绪';
    case MusicTrackStatus.Failed:
      return '失败';
    default:
      return '草稿';
  }
}
