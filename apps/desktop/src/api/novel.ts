import { api } from './http';
import { getSharedNovelHub } from './novelHub';

// ─── Types ────────────────────────────────────────────────

export interface NovelSummary {
  id: string;
  title: string;
  genre?: string;
  status: number;
  serialStatus: number;
  publishMark: number;
  chapterCount: number;
  generatedChapterCount: number;
  protagonistName?: string;
  synopsisPreview?: string;
  projectType: number;
  parseStatus: number;
  fictionFormat: number;
  audienceGender: number;
  contentTags?: string;
  maxWordCount: number;
  totalWordCount: number;
  coverImageUrl?: string;
  createdAt: string;
  updatedAt?: string;
}

export interface NovelDetail {
  id: string;
  userId: string;
  title: string;
  genre?: string;
  userDescription?: string;
  referenceFileName?: string;
  outlineFilePath?: string;
  skillFilePath?: string;
  status: number;
  serialStatus: number;
  publishMark: number;
  projectType: number;
  sourceReferenceId?: string;
  stylePreset?: string;
  parseStatus: number;
  fictionFormat: number;
  audienceGender: number;
  contentTags?: string;
  maxWordCount: number;
  coverImageUrl?: string;
  createdAt: string;
  updatedAt?: string;
  publishedAt?: string;
}

export interface NovelBookProfile {
  id: string;
  title: string;
  genre?: string;
  status: number;
  serialStatus: number;
  publishMark: number;
  chapterCount: number;
  generatedChapterCount: number;
  protagonistName?: string;
  protagonistDescription?: string;
  synopsis?: string;
  outlinePreview?: string;
  worldbuildingPreview?: string;
  fictionFormat: number;
  audienceGender: number;
  contentTags?: string;
  maxWordCount: number;
  totalWordCount: number;
  coverImageUrl?: string;
  createdAt: string;
  updatedAt?: string;
  publishedAt?: string;
  chapters: NovelChapterItem[];
}

export interface CreateFromBriefRequest {
  title: string;
  overview: string;
  style: string;
  genre?: string;
  audienceGender?: number;
}

export interface CreateShortStoryRequest {
  title: string;
  overview: string;
  genre?: string;
  audienceGender: number;
  contentTags?: string[];
  skillIds?: string[];
  maxWordCount?: number;
}

export interface ShortStoryCreateResult {
  novelId: string;
  chapterId: string;
  novel: NovelDetail;
  chapter: NovelChapterItem;
}

export interface CreateFromReferenceRequest {
  referenceId: string;
  creativeBrief?: string;
  newTitle?: string;
  chapterCount?: number;
  wordCountPerChapter?: number;
  audienceGender?: number;
}

export interface ReferenceSummary {
  id: string;
  title: string;
  parseStatus: number;
  chapterCount: number;
  characterCount: number;
  sampledChapterCount: number;
  createdAt: string;
  updatedAt?: string;
}

export interface ReferenceDetail {
  id: string;
  title: string;
  parseStatus: number;
  chapterCount: number;
  characterCount: number;
  sampledChapterCount: number;
  outlinePreview?: string;
  worldbuildingPreview?: string;
  analysisPreview?: string;
  createdAt: string;
  updatedAt?: string;
}

export interface ReferenceChapterItem {
  id: string;
  chapterNumber: number;
  title?: string;
  summary?: string;
  isSampled: boolean;
  analyzedAt?: string;
}

export interface ReferenceCharacterItem {
  id: string;
  name: string;
  alias?: string;
  role?: string;
  description?: string;
  personality?: string;
  speakingStyle?: string;
  habitualActions?: string;
  relationships?: string;
  plotState?: string;
  mdContent?: string;
  sortOrder: number;
}

export interface ParseResult {
  styleAnalysis: string;
  structureAnalysis: string;
  outlineMarkdown: string;
  skillMarkdown: string;
  analysisMarkdown: string;
}

export interface CreativeFrameworkRequest {
  creativeBrief: string;
  chapterCount: number;
  wordCountPerChapter: number;
}

export interface CreativeFrameworkResult {
  outlineMarkdown: string;
  worldbuildingMarkdown: string;
  characterMarkdown: string;
  frameworkMarkdown: string;
  chapters: NovelChapterItem[];
  newTitle?: string;
  novelId?: string;
}

export interface ChapterConsistencyResult {
  passed: boolean;
  reportMarkdown: string;
}

export interface ChapterPolishResult {
  chapterId: string;
  content: string;
  wordCount: number;
  reportMarkdown: string;
}

export interface TypoSuggestionItem {
  id: string;
  original: string;
  suggestion: string;
  reason?: string;
  contextSnippet?: string;
}

export interface ChapterTypoResult {
  chapterId: string;
  chapterNumber: number;
  title?: string;
  typos: TypoSuggestionItem[];
}

export interface DetectTyposBatchResult {
  chapters: ChapterTypoResult[];
  totalTypoCount: number;
}

export interface TypoFixDecision {
  chapterId: string;
  typoId: string;
  original: string;
  suggestion: string;
  accept: boolean;
  contextSnippet?: string;
}

export interface ChapterTypoApplyResult {
  chapterId: string;
  appliedCount: number;
  skippedCount: number;
  content?: string;
}

export interface ApplyTypoFixesResult {
  chapters: ChapterTypoApplyResult[];
  totalApplied: number;
}

export interface SensitiveWordHitItem {
  id: string;
  word: string;
  canonicalWord?: string;
  categoryId: string;
  categoryName: string;
  severity: string;
  replacement?: string;
  replacementReason?: string;
  contextSnippet: string;
  position: number;
}

export interface ChapterSensitiveWordResult {
  chapterId: string;
  chapterNumber: number;
  title?: string;
  hits: SensitiveWordHitItem[];
}

export interface SensitiveWordCategorySummary {
  id: string;
  name: string;
  severity: string;
  wordCount: number;
}

export interface SensitiveWordCatalogInfo {
  configPath: string;
  categories: SensitiveWordCategorySummary[];
  totalWordCount: number;
}

export interface CheckSensitiveWordsBatchResult {
  chapters: ChapterSensitiveWordResult[];
  totalHitCount: number;
  catalog: SensitiveWordCatalogInfo;
}

export interface SensitiveWordFixDecision {
  chapterId: string;
  hitId: string;
  word: string;
  replacement: string;
  accept: boolean;
  position?: number;
  contextSnippet?: string;
}

export interface ChapterSensitiveWordApplyResult {
  chapterId: string;
  appliedCount: number;
  skippedCount: number;
  remainingHitCount: number;
  content?: string;
}

export interface ApplySensitiveWordFixesResult {
  chapters: ChapterSensitiveWordApplyResult[];
  totalApplied: number;
  totalSkipped: number;
  totalRemainingHits: number;
}

export interface NovelCharacterItem {
  id: string;
  name: string;
  alias?: string;
  role?: string;
  description?: string;
  personality?: string;
  backstory?: string;
  appearance?: string;
  goal?: string;
  speakingStyle?: string;
  habitualActions?: string;
  relationships?: string;
  plotState?: string;
  mdFilePath?: string;
  isFromReference: boolean;
  sortOrder: number;
}

export interface CharacterNode {
  id: string;
  name: string;
  role?: string;
  importance: number;
}

export interface CharacterEdge {
  sourceId: string;
  targetId: string;
  relationType?: string;
  strength: number;
}

export interface CharacterGraphData {
  nodes: CharacterNode[];
  edges: CharacterEdge[];
}

export interface NovelChapterItem {
  id: string;
  chapterNumber: number;
  title?: string;
  description?: string;
  status: number;
  wordCountTarget?: number;
}

export interface NovelVolumeItem {
  id: string;
  volumeNumber: number;
  name: string;
  description?: string;
  mainPlot?: string;
  emotionalArc?: string;
  chapterStart: number;
  chapterEnd: number;
  volumeSkill?: string;
  status: number;
}

export interface NovelContentItem {
  chapterId: string;
  chapterNumber: number;
  title?: string;
  content?: string;
  tokenCount?: number;
  aiModel?: string;
}

export interface PublishResult {
  novelId: string;
  finalFilePath: string;
  totalChapters: number;
  totalTokens: number;
}

export interface NovelExportResult {
  id: string;
  novelId: string;
  format: string;
  filePath: string;
  fileName: string;
  totalChapters: number;
  createdAt: string;
}

export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

// ─── API 方法 ─────────────────────────────────────────────

export async function createFromBrief(request: CreateFromBriefRequest): Promise<NovelDetail> {
  const { data } = await api.post<NovelDetail>('/api/novel/create-from-brief', request);
  return data;
}

export async function createShortStory(request: CreateShortStoryRequest): Promise<ShortStoryCreateResult> {
  const { data } = await api.post<ShortStoryCreateResult>('/api/novel/short-story/create', request);
  return data;
}

export async function createFromReference(request: CreateFromReferenceRequest): Promise<CreativeFrameworkResult> {
  const { data } = await api.post<CreativeFrameworkResult>('/api/novel/create-from-reference', request, {
    timeout: 600000
  });
  return data;
}

export async function createReference(title: string, referenceFile: File): Promise<ReferenceDetail> {
  const formData = new FormData();
  formData.append('title', title);
  formData.append('referenceFile', referenceFile);
  const { data } = await api.post<ReferenceDetail>('/api/novel/reference', formData);
  return data;
}

export async function listReferences(page = 1, pageSize = 20): Promise<ReferenceSummary[]> {
  const { data } = await api.get<ReferenceSummary[]>('/api/novel/reference', { params: { page, pageSize } });
  return data;
}

export async function getReference(id: string): Promise<ReferenceDetail> {
  const { data } = await api.get<ReferenceDetail>(`/api/novel/reference/${id}`);
  return data;
}

export async function parseReference(id: string): Promise<void> {
  await api.post(`/api/novel/reference/${id}/parse`, undefined, { timeout: 600000 });
}

export async function getReferenceChapters(id: string): Promise<ReferenceChapterItem[]> {
  const { data } = await api.get<ReferenceChapterItem[]>(`/api/novel/reference/${id}/chapters`);
  return data;
}

export async function getReferenceCharacters(id: string): Promise<ReferenceCharacterItem[]> {
  const { data } = await api.get<ReferenceCharacterItem[]>(`/api/novel/reference/${id}/characters`);
  return data;
}

export async function createNovel(
  title: string,
  userDescription?: string,
  genre?: string,
  referenceFile?: File,
  audienceGender = 3
): Promise<NovelDetail> {
  const formData = new FormData();
  formData.append('title', title);
  if (userDescription) formData.append('userDescription', userDescription);
  if (genre) formData.append('genre', genre);
  formData.append('audienceGender', String(audienceGender));
  if (referenceFile) formData.append('referenceFile', referenceFile);

  const { data } = await api.post<NovelDetail>('/api/novel', formData);
  return data;
}

export async function listNovels(page = 1, pageSize = 10, fictionFormat?: number): Promise<PagedResult<NovelSummary>> {
  const params: Record<string, string | number> = { page, pageSize };
  if (fictionFormat !== undefined) params.fictionFormat = fictionFormat;
  const { data } = await api.get<PagedResult<NovelSummary>>('/api/novel', { params });
  return data;
}

export interface NovelDailyGenerationStatItem {
  date: string;
  count: number;
}

export interface NovelDailyGenerationStatsResult {
  days: NovelDailyGenerationStatItem[];
  totalCount: number;
  maxDailyCount: number;
  activeDays: number;
}

export async function getDailyGenerationStats(days = 365): Promise<NovelDailyGenerationStatsResult> {
  const { data } = await api.get<NovelDailyGenerationStatsResult>('/api/novel/stats/daily-generation', {
    params: { days }
  });
  return data;
}

export async function getNovel(id: string): Promise<NovelDetail> {
  const { data } = await api.get<NovelDetail>(`/api/novel/${id}`);
  return data;
}

export async function getNovelBookProfile(id: string): Promise<NovelBookProfile> {
  const { data } = await api.get<NovelBookProfile>(`/api/novel/${id}/book-profile`);
  return data;
}

export async function updateNovelBook(
  id: string,
  payload: { serialStatus?: number; publishMark?: number; audienceGender?: number }
): Promise<NovelDetail> {
  const { data } = await api.patch<NovelDetail>(`/api/novel/${id}`, payload);
  return data;
}

export async function deleteNovel(id: string): Promise<void> {
  await api.delete(`/api/novel/${id}`);
}

export async function parseNovel(id: string): Promise<ParseResult> {
  const { data } = await api.post<ParseResult>(`/api/novel/${id}/parse`, undefined, {
    timeout: 600000 // 10 minutes for LLM analysis
  });
  return data;
}

export async function generateCreativeFramework(
  id: string,
  request: CreativeFrameworkRequest
): Promise<CreativeFrameworkResult> {
  const { data } = await api.post<CreativeFrameworkResult>(`/api/novel/${id}/framework`, request, {
    timeout: 600000
  });
  return data;
}

export async function generateCharacters(id: string): Promise<NovelCharacterItem[]> {
  const { data } = await api.post<NovelCharacterItem[]>(`/api/novel/${id}/characters`);
  return data;
}

export async function getCharacters(id: string): Promise<NovelCharacterItem[]> {
  const { data } = await api.get<NovelCharacterItem[]>(`/api/novel/${id}/characters`);
  return data;
}

export interface SaveCharacterPayload {
  id?: string;
  name: string;
  alias?: string;
  role?: string;
  description?: string;
  personality?: string;
  backstory?: string;
  appearance?: string;
  goal?: string;
  speakingStyle?: string;
  habitualActions?: string;
  relationships?: string;
  plotState?: string;
  sortOrder: number;
}

export async function saveCharacters(id: string, characters: SaveCharacterPayload[]): Promise<NovelCharacterItem[]> {
  const { data } = await api.put<NovelCharacterItem[]>(`/api/novel/${id}/characters`, {
    characters: characters.map(c => ({
      id: c.id || null,
      name: c.name,
      alias: c.alias,
      role: c.role,
      description: c.description,
      personality: c.personality,
      backstory: c.backstory,
      appearance: c.appearance,
      goal: c.goal,
      speakingStyle: c.speakingStyle,
      habitualActions: c.habitualActions,
      relationships: c.relationships,
      plotState: c.plotState,
      sortOrder: c.sortOrder
    }))
  });
  return data;
}

export async function getCharacterGraph(id: string): Promise<CharacterGraphData> {
  const { data } = await api.get<CharacterGraphData>(`/api/novel/${id}/characters/graph`);
  return data;
}

export interface SyncCharactersFromChapterResult {
  chapterId: string;
  addedCount: number;
  updatedCount: number;
  characters: NovelCharacterItem[];
}

export async function syncCharactersFromChapter(
  novelId: string,
  chapterId: string
): Promise<SyncCharactersFromChapterResult> {
  const { data } = await api.post<SyncCharactersFromChapterResult>(
    `/api/novel/${novelId}/characters/sync-from-chapter/${chapterId}`
  );
  return data;
}

export interface ReconcileCharactersFromContentResult {
  removedCount: number;
  addedCount: number;
  updatedCount: number;
  removedNames: string[];
  addedNames: string[];
  analyzedChapterCount: number;
  characters: NovelCharacterItem[];
}

export async function reconcileCharactersFromContent(
  id: string,
  chapterIds?: string[]
): Promise<ReconcileCharactersFromContentResult> {
  const { data } = await api.post<ReconcileCharactersFromContentResult>(
    `/api/novel/${id}/characters/reconcile-from-content`,
    { chapterIds: chapterIds?.length ? chapterIds : null }
  );
  return data;
}

export async function generateChapters(id: string, chapterCount = 20, wordCountPerChapter = 3000): Promise<NovelChapterItem[]> {
  const { data } = await api.post<NovelChapterItem[]>(`/api/novel/${id}/chapters`, { chapterCount, wordCountPerChapter });
  return data;
}

export async function getChapters(id: string): Promise<NovelChapterItem[]> {
  const { data } = await api.get<NovelChapterItem[]>(`/api/novel/${id}/chapters`);
  return data;
}

export async function generateVolumes(
  id: string,
  totalChapterCount: number,
  chaptersPerVolume: number,
  wordCountPerChapter: number
): Promise<NovelVolumeItem[]> {
  const { data } = await api.post<NovelVolumeItem[]>(`/api/novel/${id}/volumes`, {
    totalChapterCount,
    chaptersPerVolume,
    wordCountPerChapter
  }, { timeout: 600000 });
  return data;
}

export async function getVolumes(id: string): Promise<NovelVolumeItem[]> {
  const { data } = await api.get<NovelVolumeItem[]>(`/api/novel/${id}/volumes`);
  return data;
}

export async function generateVolumeChapters(
  id: string,
  volumeId: string,
  wordCountPerChapter: number
): Promise<NovelChapterItem[]> {
  const { data } = await api.post<NovelChapterItem[]>(`/api/novel/${id}/volumes/${volumeId}/chapters`, {
    volumeId,
    wordCountPerChapter
  }, { timeout: 600000 });
  return data;
}

export async function deleteNovelChapter(novelId: string, chapterId: string): Promise<void> {
  await api.delete(`/api/novel/${novelId}/chapters/${chapterId}`);
}

export async function renormalizeVolumeChapters(
  novelId: string,
  volumeId: string
): Promise<NovelChapterItem[]> {
  const { data } = await api.post<NovelChapterItem[]>(
    `/api/novel/${novelId}/volumes/${volumeId}/renormalize-chapters`
  );
  return data;
}

export async function generateVolumeSkill(id: string, volumeId: string): Promise<string> {
  const { data } = await api.post<string>(`/api/novel/${id}/volumes/${volumeId}/skill`, undefined, { timeout: 600000 });
  return data;
}

export async function getChapterContent(novelId: string, chapterId: string): Promise<NovelContentItem> {
  const { data } = await api.get<NovelContentItem>(`/api/novel/${novelId}/content/${chapterId}`);
  return data;
}

export async function checkChapterConsistency(novelId: string, chapterId: string): Promise<ChapterConsistencyResult> {
  const { data } = await api.post<ChapterConsistencyResult>(`/api/novel/${novelId}/content/${chapterId}/consistency`, undefined, {
    timeout: 600000
  });
  return data;
}

export interface ChapterConsistencyChapterItem {
  chapterId: string;
  chapterNumber: number;
  title?: string;
  result: ChapterConsistencyResult;
}

export interface ConsistencyCheckHubCallbacks {
  onProgress?: (payload: {
    sessionId: string;
    currentIndex?: number;
    totalChapters?: number;
    chapterNumber?: number;
    chapterTitle?: string;
    phase: string;
  }) => void;
  onStreamChunk?: (text: string) => void;
  onChapterDone?: (payload: { chapterId: string; chapterNumber: number; result: ChapterConsistencyResult }) => void;
}

/** 通过 SignalR 批量逐章一致性检查，实时展示 AI 输出 */
export async function checkConsistencyChaptersViaHub(
  novelId: string,
  chapterIds: string[],
  callbacks?: ConsistencyCheckHubCallbacks
): Promise<ChapterConsistencyChapterItem[]> {
  const hub = await getSharedNovelHub();
  const sessionId = crypto.randomUUID();

  return new Promise<ChapterConsistencyChapterItem[]>((resolve, reject) => {
    const cleanup = () => {
      hub.off('ConsistencyCheckProgress', onProgress);
      hub.off('AiStreamChunk', onStream);
      hub.off('ConsistencyChapterCompleted', onChapterDone);
      hub.off('ConsistencyCheckCompleted', onCompleted);
      hub.off('ConsistencyCheckFailed', onFailed);
    };

    const matchSession = (id?: string) => id === sessionId;

    const onProgress = (p: {
      sessionId: string;
      currentIndex?: number;
      totalChapters?: number;
      chapterNumber?: number;
      chapterTitle?: string;
      phase: string;
    }) => {
      if (!matchSession(p.sessionId)) return;
      callbacks?.onProgress?.(p);
    };

    const onStream = (p: { jobId?: string; operation?: string; text?: string; done?: boolean }) => {
      if (!matchSession(p.jobId)) return;
      if (!p.done && p.text) callbacks?.onStreamChunk?.(p.text);
    };

    const onChapterDone = (p: {
      sessionId?: string;
      chapterId?: string;
      chapterNumber?: number;
      result?: ChapterConsistencyResult;
    }) => {
      if (!matchSession(p.sessionId) || !p.chapterId || !p.result) return;
      callbacks?.onChapterDone?.({
        chapterId: p.chapterId,
        chapterNumber: p.chapterNumber ?? 0,
        result: p.result
      });
    };

    const onCompleted = (p: {
      sessionId?: string;
      chapters?: ChapterConsistencyChapterItem[];
    }) => {
      if (!matchSession(p.sessionId)) return;
      cleanup();
      resolve(p.chapters ?? []);
    };

    const onFailed = (p: { sessionId?: string; message?: string }) => {
      if (!matchSession(p.sessionId)) return;
      cleanup();
      reject(new Error(p.message ?? '一致性检查失败'));
    };

    hub.on('ConsistencyCheckProgress', onProgress);
    hub.on('AiStreamChunk', onStream);
    hub.on('ConsistencyChapterCompleted', onChapterDone);
    hub.on('ConsistencyCheckCompleted', onCompleted);
    hub.on('ConsistencyCheckFailed', onFailed);

    hub.invoke('CheckConsistencyChapters', novelId, sessionId, chapterIds).catch(err => {
      cleanup();
      reject(err instanceof Error ? err : new Error('一致性检查连接失败'));
    });
  });
}

export async function polishChapter(
  novelId: string,
  chapterId: string,
  minWordCount?: number,
  polishInstruction?: string
): Promise<ChapterPolishResult> {
  const { data } = await api.post<ChapterPolishResult>(`/api/novel/${novelId}/content/${chapterId}/polish`, {
    minWordCount,
    polishInstruction
  }, { timeout: 600000 });
  return data;
}

export async function detectChapterTypos(
  novelId: string,
  chapterIds: string[]
): Promise<DetectTyposBatchResult> {
  const { data } = await api.post<DetectTyposBatchResult>(`/api/novel/${novelId}/typos/detect`, {
    chapterIds
  }, { timeout: 600000 });
  return data;
}

export async function applyTypoFixes(
  novelId: string,
  fixes: TypoFixDecision[]
): Promise<ApplyTypoFixesResult> {
  const { data } = await api.post<ApplyTypoFixesResult>(`/api/novel/${novelId}/typos/apply`, {
    fixes
  }, { timeout: 120000 });
  return data;
}

export async function checkChapterSensitiveWords(
  novelId: string,
  chapterIds: string[],
  useAiReplacement = true,
  useAiDetection = true
): Promise<CheckSensitiveWordsBatchResult> {
  const { data } = await api.post<CheckSensitiveWordsBatchResult>(`/api/novel/${novelId}/sensitive-words/check`, {
    chapterIds,
    useAiReplacement,
    useAiDetection
  }, { timeout: 600000 });
  return data;
}

export interface SensitiveCheckProgressPayload {
  sessionId: string;
  currentIndex?: number;
  totalChapters?: number;
  chapterNumber?: number;
  chapterTitle?: string;
  phase: string;
}

export interface SensitiveCheckHubCallbacks {
  onProgress?: (payload: SensitiveCheckProgressPayload) => void;
  onStreamChunk?: (operation: string, text: string) => void;
  onChapterDone?: (chapter: ChapterSensitiveWordResult) => void;
}

/** 通过 SignalR 逐章校验敏感词，避免批量 REST 超时并实时展示 AI 输出 */
export async function checkSensitiveWordsChaptersViaHub(
  novelId: string,
  chapterIds: string[],
  useAiReplacement = true,
  useAiDetection = true,
  callbacks?: SensitiveCheckHubCallbacks
): Promise<CheckSensitiveWordsBatchResult> {
  const hub = await getSharedNovelHub();
  const sessionId = crypto.randomUUID();

  return new Promise<CheckSensitiveWordsBatchResult>((resolve, reject) => {
    const cleanup = () => {
      hub.off('SensitiveCheckProgress', onProgress);
      hub.off('AiStreamChunk', onStream);
      hub.off('SensitiveChapterCompleted', onChapterDone);
      hub.off('SensitiveCheckCompleted', onCompleted);
      hub.off('SensitiveCheckFailed', onFailed);
    };

    const matchSession = (id?: string) => id === sessionId;

    const onProgress = (p: SensitiveCheckProgressPayload) => {
      if (!matchSession(p.sessionId)) return;
      callbacks?.onProgress?.(p);
    };

    const onStream = (p: { jobId?: string; operation?: string; text?: string; done?: boolean }) => {
      if (!matchSession(p.jobId)) return;
      if (!p.done && p.text) callbacks?.onStreamChunk?.(p.operation ?? '', p.text);
    };

    const onChapterDone = (p: { sessionId?: string; chapter?: ChapterSensitiveWordResult }) => {
      if (!matchSession(p.sessionId) || !p.chapter) return;
      callbacks?.onChapterDone?.(p.chapter);
    };

    const onCompleted = (p: { sessionId?: string; result?: CheckSensitiveWordsBatchResult }) => {
      if (!matchSession(p.sessionId)) return;
      cleanup();
      if (p.result) resolve(p.result);
      else reject(new Error('敏感词校验未返回结果'));
    };

    const onFailed = (p: { sessionId?: string; message?: string }) => {
      if (!matchSession(p.sessionId)) return;
      cleanup();
      reject(new Error(p.message ?? '敏感词校验失败'));
    };

    hub.on('SensitiveCheckProgress', onProgress);
    hub.on('AiStreamChunk', onStream);
    hub.on('SensitiveChapterCompleted', onChapterDone);
    hub.on('SensitiveCheckCompleted', onCompleted);
    hub.on('SensitiveCheckFailed', onFailed);

    hub.invoke(
      'CheckSensitiveWordsChapters',
      novelId,
      sessionId,
      chapterIds,
      useAiReplacement,
      useAiDetection
    ).catch(err => {
      cleanup();
      reject(err instanceof Error ? err : new Error('敏感词校验连接失败'));
    });
  });
}

export async function applySensitiveWordFixes(
  novelId: string,
  fixes: SensitiveWordFixDecision[]
): Promise<ApplySensitiveWordFixesResult> {
  const { data } = await api.post<ApplySensitiveWordFixesResult>(`/api/novel/${novelId}/sensitive-words/apply`, {
    fixes
  }, { timeout: 120000 });
  return data;
}

// ─── 章节 SKILL ─────────────────────────────────────────

export async function getChapterSkill(novelId: string, chapterId: string): Promise<string> {
  const { data } = await api.get<string>(`/api/novel/${novelId}/chapter-skill/${chapterId}`);
  return data;
}

export async function generateChapterSkill(novelId: string, chapterId: string): Promise<string> {
  const { data } = await api.post<string>(`/api/novel/${novelId}/chapter-skill/${chapterId}`);
  return data;
}

export async function updateChapterSkill(novelId: string, chapterId: string, content: string): Promise<string> {
  const { data } = await api.put<string>(`/api/novel/${novelId}/chapter-skill/${chapterId}`, content, {
    headers: { 'Content-Type': 'application/json' }
  });
  return data;
}

export async function publishNovel(id: string): Promise<PublishResult> {
  const { data } = await api.post<PublishResult>(`/api/novel/${id}/publish`);
  return data;
}

export async function exportNovel(id: string, format: 'markdown' | 'txt'): Promise<NovelExportResult> {
  const { data } = await api.post<NovelExportResult>(`/api/novel/${id}/exports`, { format });
  return data;
}

export async function getNovelExports(id: string): Promise<NovelExportResult[]> {
  const { data } = await api.get<NovelExportResult[]>(`/api/novel/${id}/exports`);
  return data;
}

export async function downloadNovelExport(novelId: string, exportId: string): Promise<Blob> {
  const { data } = await api.get(`/api/novel/${novelId}/exports/${exportId}/download`, { responseType: 'blob' });
  return data;
}

// ─── SKILL 管理 ─────────────────────────────────────────

export interface SkillDetail {
  novelId: string;
  content: string;
}

export async function getSkill(id: string): Promise<SkillDetail> {
  const { data } = await api.get<SkillDetail>(`/api/novel/${id}/skill`);
  return data;
}

export async function updateSkill(id: string, content: string): Promise<SkillDetail> {
  const { data } = await api.put<SkillDetail>(`/api/novel/${id}/skill`, { content });
  return data;
}

export async function generateSkillFromKeywords(id: string, keywords: string): Promise<SkillDetail> {
  const { data } = await api.post<SkillDetail>(`/api/novel/${id}/skill/generate`, keywords, {
    headers: { 'Content-Type': 'application/json' }
  });
  return data;
}

export async function combineSkills(id: string, skillContents: string[]): Promise<SkillDetail> {
  const { data } = await api.post<SkillDetail>(`/api/novel/${id}/skill/combine`, { skillContents });
  return data;
}

// ─── 生成任务 ─────────────────────────────────────────────

export interface NovelJobItem {
  id: string;
  novelId: string;
  chapterId?: string;
  volumeId?: string;
  jobType: string;
  status: number;
  progress: number;
  currentStep?: string;
  logText?: string;
  checkpointJson?: string;
  streamText?: string;
  lastError?: string;
  createdAt: string;
  updatedAt?: string;
  completedAt?: string;
}

export async function listNovelJobs(novelId?: string, page = 1, pageSize = 20): Promise<NovelJobItem[]> {
  const { data } = await api.get<NovelJobItem[]>('/api/novel/jobs', {
    params: { novelId, page, pageSize }
  });
  return data;
}

export async function getNovelJob(jobId: string): Promise<NovelJobItem> {
  const { data } = await api.get<NovelJobItem>(`/api/novel/jobs/${jobId}`);
  return data;
}

export async function getActiveNovelJob(novelId: string, jobType: string): Promise<NovelJobItem | null> {
  const { data } = await api.get<NovelJobItem | null>(`/api/novel/${novelId}/jobs/active`, {
    params: { jobType }
  });
  return data;
}

export async function deleteNovelJob(jobId: string): Promise<void> {
  await api.delete(`/api/novel/jobs/${jobId}`);
}

export interface ReferenceParseCheckpoint {
  step?: string;
  analyzedCount?: number;
  mergedProfilesJson?: string;
  progressSteps?: Array<{ step: string; text: string }>;
}

export function parseReferenceStepsFromCheckpoint(checkpointJson?: string | null): Array<{ step: string; text: string }> {
  if (!checkpointJson) return [];
  try {
    const cp = JSON.parse(checkpointJson) as ReferenceParseCheckpoint;
    if (cp.progressSteps?.length) {
      return cp.progressSteps.map(s => ({ step: s.step, text: s.text }));
    }
    return inferReferenceStepsFromCheckpoint(cp);
  } catch {
    return [];
  }
}

function inferReferenceStepsFromCheckpoint(cp: ReferenceParseCheckpoint): Array<{ step: string; text: string }> {
  const steps: Array<{ step: string; text: string }> = [];
  const order = ['splitting', 'cleaning', 'sampling', 'chapter_analysis', 'character_merge', 'synthesizing'];
  const labels: Record<string, string> = {
    splitting: '📑 正在按章节切割文本...',
    cleaning: '🧹 正在清洗章节内容...',
    sampling: '🎯 正在标记采样章节...',
    chapter_analysis: '🔍 章节采样分析',
    character_merge: '👥 正在生成人物库 MD 文件...',
    synthesizing: '🌍 正在推理世界观与全书大纲...'
  };
  const idx = order.indexOf(cp.step ?? '');
  if (idx < 0) return steps;
  for (let i = 0; i <= idx; i++) {
    const key = order[i];
    if (key === 'chapter_analysis' && cp.analyzedCount) {
      steps.push({ step: key, text: `✅ 已完成 ${cp.analyzedCount} 章采样分析` });
    } else {
      steps.push({ step: key, text: labels[key] ?? key });
    }
  }
  return steps;
}

// ─── 写作配置 ─────────────────────────────────────────────

export interface NovelWritingSettings {
  chapterAnalysisConcurrency: number;
  chapterAnalysisConcurrencyMin: number;
  chapterAnalysisConcurrencyMax: number;
  sampleFirstChapterCount: number;
  sampleInterval: number;
  maxChaptersToAnalyze: number;
  exportDirectory: string | null;
  defaultExportDirectoryHint: string;
  qimaoBrowserPublishPayloadDirectory: string | null;
  defaultQimaoBrowserPublishPayloadDirectoryHint: string;
  qimaoBrowserPublishToolDirectory: string | null;
  defaultQimaoBrowserPublishToolDirectoryHint: string;
}

export interface UpdateNovelWritingSettingsRequest {
  chapterAnalysisConcurrency: number;
  exportDirectory?: string | null;
  qimaoBrowserPublishPayloadDirectory?: string | null;
  qimaoBrowserPublishToolDirectory?: string | null;
}

export async function getNovelWritingSettings(): Promise<NovelWritingSettings> {
  const { data } = await api.get<NovelWritingSettings>('/api/novel/settings/writing');
  return data;
}

export async function updateNovelWritingSettings(
  req: UpdateNovelWritingSettingsRequest
): Promise<NovelWritingSettings> {
  const { data } = await api.put<NovelWritingSettings>('/api/novel/settings/writing', req);
  return data;
}
