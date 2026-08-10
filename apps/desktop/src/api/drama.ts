import { api } from './http';

export const DramaProjectStatus = { Draft: 0, Active: 1, Archived: 2 } as const;
export const DramaEpisodeStatus = { Draft: 0, Generating: 1, Ready: 2, Failed: 3 } as const;
export const DramaJobStatus = { Pending: 0, Running: 1, Completed: 2, Failed: 3, Cancelled: 4 } as const;
export const DramaJobType = {
  Script: 0,
  Storyboard: 1,
  CharacterSheet: 2,
  CharacterPortrait: 3,
  Keyframe: 4,
  Render: 5,
  Motion: 6
} as const;

export const DramaProviderPurpose = { Image: 'Image', Video: 'Video' } as const;

export interface DramaEmotionPrompts {
  neutral?: string;
  happy?: string;
  sad?: string;
  angry?: string;
  surprised?: string;
}

export interface DramaScriptCharacter {
  name: string;
  role?: string;
  appearance?: string;
  clothing?: string;
  features?: string;
  voiceHint?: string;
  imagePrompt?: string;
  emotionPrompts?: DramaEmotionPrompts;
  referenceImagePaths?: string[];
  appearanceHint?: string;
}

export interface DramaScriptDialogueLine {
  speaker: string;
  text: string;
}

export interface DramaScriptShot {
  index: number;
  durationSec: number;
  narration?: string;
  dialogue?: DramaScriptDialogueLine[];
  visualPrompt?: string;
  shotSize?: string;
  cameraMove?: string;
  sfx?: string;
  characterNames?: string[];
  keyframePath?: string;
  camera?: string;
  clipPath?: string;
}

export interface DramaScriptDocument {
  synopsis: string;
  characters: DramaScriptCharacter[];
  shots: DramaScriptShot[];
}

export interface DramaProjectSummary {
  id: string;
  title: string;
  novelId: string;
  novelTitle?: string;
  skillId?: string;
  skillName?: string;
  status: number;
  episodeCount: number;
  readyEpisodeCount: number;
  createdAt: string;
  updatedAt?: string;
}

export interface DramaEpisodeSummary {
  id: string;
  projectId: string;
  title: string;
  targetDurationSeconds: number;
  status: number;
  hasVideo: boolean;
  shotCount: number;
  createdAt: string;
  updatedAt?: string;
}

export interface DramaGenerationJobSummary {
  id: string;
  episodeId: string;
  jobType: number;
  providerName: string;
  status: number;
  progress: number;
  currentStep?: string;
  errorMessage?: string;
  createdAt: string;
  completedAt?: string;
}

export interface DramaProjectDetail {
  id: string;
  userId: string;
  title: string;
  novelId: string;
  novelTitle?: string;
  chapterFromId?: string;
  chapterToId?: string;
  skillId?: string;
  skillName?: string;
  description?: string;
  contextSummary?: string;
  status: number;
  createdAt: string;
  updatedAt?: string;
  episodes: DramaEpisodeSummary[];
}

export interface DramaEpisodeDetail {
  id: string;
  projectId: string;
  title: string;
  targetDurationSeconds: number;
  script?: DramaScriptDocument | null;
  status: number;
  videoUrl?: string;
  lastError?: string;
  activeJob?: DramaGenerationJobSummary | null;
  createdAt: string;
  updatedAt?: string;
}

export interface DramaProviderItem {
  id: string;
  providerName: string;
  purpose: string;
  apiBaseUrl: string;
  modelName?: string;
  apiKeyMasked?: string;
  hasApiSecret: boolean;
  isEnabled: boolean;
  priority: number;
  timeoutSeconds: number;
  createdAt: string;
}

export interface PagedDramaProjects {
  items: DramaProjectSummary[];
  total: number;
  page: number;
  pageSize: number;
}

export function episodeStatusLabel(status: number): string {
  switch (status) {
    case DramaEpisodeStatus.Generating:
      return '生成中';
    case DramaEpisodeStatus.Ready:
      return '就绪';
    case DramaEpisodeStatus.Failed:
      return '失败';
    default:
      return '草稿';
  }
}

export function jobTypeLabel(jobType: number): string {
  switch (jobType) {
    case DramaJobType.Script:
      return '剧本';
    case DramaJobType.Storyboard:
      return '分镜';
    case DramaJobType.CharacterSheet:
      return '人物表';
    case DramaJobType.CharacterPortrait:
      return '情绪版';
    case DramaJobType.Keyframe:
      return '分镜图';
    case DramaJobType.Motion:
      return '动态镜头';
    case DramaJobType.Render:
      return '成片';
    default:
      return '任务';
  }
}

export async function listDramaProjects(page = 1, pageSize = 20): Promise<DramaProjectSummary[]> {
  const { data } = await api.get<PagedDramaProjects>('/api/drama/projects', { params: { page, pageSize } });
  return data.items ?? [];
}

export async function createDramaProject(payload: {
  title: string;
  novelId: string;
  chapterFromId?: string;
  chapterToId?: string;
  skillId?: string;
  description?: string;
  contextSummary?: string;
}): Promise<DramaProjectDetail> {
  const { data } = await api.post<DramaProjectDetail>('/api/drama/projects', payload);
  return data;
}

export async function getDramaProject(projectId: string): Promise<DramaProjectDetail> {
  const { data } = await api.get<DramaProjectDetail>(`/api/drama/projects/${projectId}`);
  return data;
}

export async function updateDramaProject(
  projectId: string,
  payload: {
    title?: string;
    chapterFromId?: string;
    chapterToId?: string;
    skillId?: string;
    description?: string;
    contextSummary?: string;
    status?: number;
  }
): Promise<DramaProjectDetail> {
  const { data } = await api.patch<DramaProjectDetail>(`/api/drama/projects/${projectId}`, payload);
  return data;
}

export async function deleteDramaProject(projectId: string): Promise<void> {
  await api.delete(`/api/drama/projects/${projectId}`);
}

export async function createDramaEpisode(
  projectId: string,
  payload: { title: string; targetDurationSeconds?: number; sourceChapterId?: string }
): Promise<DramaEpisodeDetail> {
  const { data } = await api.post<DramaEpisodeDetail>(`/api/drama/projects/${projectId}/episodes`, payload);
  return data;
}

export async function getDramaEpisode(projectId: string, episodeId: string): Promise<DramaEpisodeDetail> {
  const { data } = await api.get<DramaEpisodeDetail>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}`
  );
  return data;
}

export async function updateDramaEpisode(
  projectId: string,
  episodeId: string,
  payload: { title?: string; targetDurationSeconds?: number; script?: DramaScriptDocument | null }
): Promise<DramaEpisodeDetail> {
  const { data } = await api.patch<DramaEpisodeDetail>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}`,
    payload
  );
  return data;
}

export async function deleteDramaEpisode(projectId: string, episodeId: string): Promise<void> {
  await api.delete(`/api/drama/projects/${projectId}/episodes/${episodeId}`);
}

export interface DramaLlmOptions {
  temperature?: number;
  extraHint?: string;
  maxShots?: number;
  sourceChapterId?: string;
}

export interface DramaMediaOptions {
  providerName?: string;
  aspectRatio?: string;
  imageSize?: string;
  clipDurationSec?: number;
  generateAudio?: boolean;
  characterName?: string;
  shotIndexes?: number[];
}

export async function generateDramaScript(
  projectId: string,
  episodeId: string,
  payload: DramaLlmOptions = {}
): Promise<DramaGenerationJobSummary> {
  const { data } = await api.post<DramaGenerationJobSummary>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}/generate-script`,
    payload
  );
  return data;
}

export async function generateDramaStoryboard(
  projectId: string,
  episodeId: string,
  payload: DramaLlmOptions = {}
): Promise<DramaGenerationJobSummary> {
  const { data } = await api.post<DramaGenerationJobSummary>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}/generate-storyboard`,
    payload
  );
  return data;
}

export async function generateDramaCharacters(
  projectId: string,
  episodeId: string,
  payload: Pick<DramaLlmOptions, 'extraHint' | 'temperature'> = {}
): Promise<DramaGenerationJobSummary> {
  const { data } = await api.post<DramaGenerationJobSummary>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}/generate-characters`,
    payload
  );
  return data;
}

export async function generateDramaCharacterPortraits(
  projectId: string,
  episodeId: string,
  payload: DramaMediaOptions = {}
): Promise<DramaGenerationJobSummary> {
  const { data } = await api.post<DramaGenerationJobSummary>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}/generate-character-portraits`,
    payload
  );
  return data;
}

export async function generateDramaKeyframes(
  projectId: string,
  episodeId: string,
  payload: DramaMediaOptions = {}
): Promise<DramaGenerationJobSummary> {
  const { data } = await api.post<DramaGenerationJobSummary>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}/generate-keyframes`,
    payload
  );
  return data;
}

export async function generateDramaMotion(
  projectId: string,
  episodeId: string,
  payload: DramaMediaOptions = {}
): Promise<DramaGenerationJobSummary> {
  const { data } = await api.post<DramaGenerationJobSummary>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}/generate-motion`,
    payload
  );
  return data;
}

export async function renderDramaEpisode(
  projectId: string,
  episodeId: string,
  payload: {
    providerName?: string;
    enableTts?: boolean;
    enableBgm?: boolean;
    bgmMusicProjectId?: string;
    enableSfx?: boolean;
    autoMatchBgm?: boolean;
    materialsOnly?: boolean;
  } = {}
): Promise<DramaGenerationJobSummary> {
  const { data } = await api.post<DramaGenerationJobSummary>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}/render`,
    payload
  );
  return data;
}

export interface DramaMaterialFileItem {
  relativePath: string;
  role: string;
  exists: boolean;
}

export interface DramaMaterialShotItem {
  index: number;
  durationSec: number;
  narration?: string;
  hasKeyframe: boolean;
  hasClip: boolean;
  hasTts: boolean;
  hasSfx: boolean;
  files: DramaMaterialFileItem[];
}

export interface DramaMaterialManifest {
  projectTitle: string;
  episodeTitle: string;
  episodeId: string;
  hasScript: boolean;
  shots: DramaMaterialShotItem[];
  characters: DramaMaterialFileItem[];
  hasFinalVideo: boolean;
  hasSubtitles: boolean;
}

export async function getDramaMaterials(
  projectId: string,
  episodeId: string
): Promise<DramaMaterialManifest> {
  const { data } = await api.get<DramaMaterialManifest>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}/materials`
  );
  return data;
}

/** 下载整集或单镜素材 ZIP（含脚本/关键帧/动态/TTS/SFX）。 */
export function dramaMaterialsExportPath(
  projectId: string,
  episodeId: string,
  shotIndex?: number
): string {
  const q = shotIndex != null ? `?shotIndex=${shotIndex}` : '';
  return `/api/drama/projects/${projectId}/episodes/${episodeId}/export-materials${q}`;
}

export async function exportDramaMarkdown(
  projectId: string,
  episodeId: string
): Promise<{ markdown: string }> {
  const { data } = await api.get<{ markdown: string }>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}/export-markdown`
  );
  return data;
}

export async function listDramaProviders(): Promise<DramaProviderItem[]> {
  const { data } = await api.get<DramaProviderItem[]>('/api/drama/providers');
  return data;
}

export async function createDramaProvider(payload: {
  providerName: string;
  purpose?: string;
  apiBaseUrl: string;
  apiKey?: string;
  apiSecret?: string;
  modelName?: string;
  isEnabled: boolean;
  priority: number;
  timeoutSeconds: number;
}): Promise<DramaProviderItem> {
  const { data } = await api.post<DramaProviderItem>('/api/drama/providers', payload);
  return data;
}

export async function updateDramaProvider(
  providerId: string,
  payload: {
    providerName: string;
    purpose?: string;
    apiBaseUrl: string;
    apiKey?: string;
    apiSecret?: string;
    modelName?: string;
    isEnabled: boolean;
    priority: number;
    timeoutSeconds: number;
  }
): Promise<DramaProviderItem> {
  const { data } = await api.put<DramaProviderItem>(`/api/drama/providers/${providerId}`, payload);
  return data;
}

export async function deleteDramaProvider(providerId: string): Promise<void> {
  await api.delete(`/api/drama/providers/${providerId}`);
}

export function dramaVideoPath(projectId: string, episodeId: string): string {
  return `/api/drama/projects/${projectId}/episodes/${episodeId}/video`;
}

export function dramaAssetPath(projectId: string, episodeId: string, relativePath: string): string {
  return `/api/drama/projects/${projectId}/episodes/${episodeId}/assets?path=${encodeURIComponent(relativePath)}`;
}

export async function deleteDramaAsset(
  projectId: string,
  episodeId: string,
  relativePath: string
): Promise<DramaEpisodeDetail> {
  const { data } = await api.delete<DramaEpisodeDetail>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}/assets`,
    { params: { path: relativePath } }
  );
  return data;
}

export async function clearDramaVideo(
  projectId: string,
  episodeId: string
): Promise<DramaEpisodeDetail> {
  const { data } = await api.delete<DramaEpisodeDetail>(
    `/api/drama/projects/${projectId}/episodes/${episodeId}/video`
  );
  return data;
}

/** SignalR JobProgress 推送载荷 */
export interface DramaJobProgressPayload {
  jobId: string;
  episodeId: string;
  progress: number;
  step?: string;
  message?: string;
  assetKind?: string;
  relativePath?: string;
  shotIndex?: number;
  characterName?: string;
  scriptUpdated?: boolean;
}
