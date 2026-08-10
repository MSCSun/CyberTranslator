import { api } from './http';

export interface KnowledgeSpaceItem {
  id: string;
  name: string;
  description?: string;
  ontologyCode?: string;
  sourceCount: number;
  readyCount: number;
  createdAt: string;
  updatedAt?: string;
}

export interface KnowledgeSourceItem {
  id: string;
  spaceId: string;
  sourceType: string;
  title: string;
  originalFileName?: string;
  sourceUrl?: string;
  mimeType?: string;
  status: number;
  statusLabel: string;
  wordCount: number;
  category?: string;
  tags: string[];
  summary?: string;
  lastError?: string;
  documentId?: string;
  chunkCount: number;
  graphExtractStatus: number;
  graphExtractStatusLabel: string;
  graphEntityCount: number;
  graphRelationCount: number;
  createdAt: string;
  updatedAt?: string;
  parseEngine?: string;
  primaryModality?: string;
  parentChunkCount?: number;
  childChunkCount?: number;
  categoryId?: string;
}

export interface KnowledgeEntityItem {
  id: string;
  sourceId: string;
  type: string;
  name: string;
  props: Record<string, string>;
  evidenceChunkId?: string;
  relationCount: number;
}

export interface KnowledgeNeighborItem {
  relationId: string;
  relationType: string;
  direction: string;
  entity: KnowledgeEntityItem;
}

export interface KnowledgeOntologyItem {
  code: string;
  name: string;
  entityTypes: string[];
  relationTypes: string[];
  fieldHints: string[];
}

export interface KnowledgeExtractJobSummary {
  id: string;
  sourceId: string;
  status: number;
  statusLabel: string;
  progress: number;
  currentStep?: string;
  entityCount: number;
  relationCount: number;
  errorMessage?: string;
  createdAt: string;
  completedAt?: string;
}

export interface KnowledgeChunkItem {
  id: string;
  documentId: string;
  chunkIndex: number;
  content: string;
  summary?: string;
  anchor?: string;
  score?: number;
  parentChunkId?: string;
  chunkRole?: string;
  modality?: string;
  lane?: string;
  headingPath?: string;
  page?: number;
  slide?: number;
  startMs?: number;
  endMs?: number;
  assetPath?: string;
  provenanceLabel?: string;
  parentContent?: string;
}

export interface KnowledgeJobSummary {
  id: string;
  spaceId: string;
  sourceId?: string;
  jobType: number;
  status: number;
  progress: number;
  currentStep?: string;
  errorMessage?: string;
  createdAt: string;
  completedAt?: string;
}

export interface KnowledgeAskCitation {
  index: number;
  chunkId: string;
  documentId: string;
  sourceId: string;
  title: string;
  excerpt: string;
  score: number;
  anchor?: string;
  provenanceLabel?: string;
  modality?: string;
  headingPath?: string;
  page?: number;
  startMs?: number;
  endMs?: number;
  assetPath?: string;
  parentChunkId?: string;
  parentContent?: string;
}

export interface KnowledgeAskStep {
  phase: string;
  title: string;
  detail?: string;
  ms: number;
}

export interface KnowledgeAskResult {
  answer: string;
  mode: string;
  citations: KnowledgeAskCitation[];
  searchHits?: KnowledgeChunkItem[];
  graphEntities?: KnowledgeEntityItem[];
  graphContext?: string;
  steps?: KnowledgeAskStep[];
  thinking?: string;
  answerModel?: string;
}

export interface KnowledgeQdrantStatusItem {
  enabled: boolean;
  reachable: boolean;
  baseUrl: string;
  collection: string;
  collectionExists: boolean;
  pointsCount?: number;
  error?: string;
}

export interface KnowledgeQdrantSourceSummary {
  sourceId: string;
  title: string;
  chunkCount: number;
  vectorizedCount: number;
  status: number;
  statusLabel: string;
}

export interface KnowledgeQdrantSpaceSummary {
  spaceId: string;
  sourceCount: number;
  chunkCount: number;
  vectorizedCount: number;
  sources: KnowledgeQdrantSourceSummary[];
  qdrant: KnowledgeQdrantStatusItem;
}

export interface KnowledgeQdrantPointItem {
  chunkId: string;
  documentId: string;
  sourceId: string;
  title: string;
  category?: string;
  tags: string[];
}

export interface KnowledgeQdrantSearchHit {
  chunkId: string;
  documentId: string;
  sourceId: string;
  title: string;
  category?: string;
  tags: string[];
  score: number;
}

export interface KnowledgeCrawlSiteItem {
  id: string;
  spaceId: string;
  seedUrl: string;
  allowedHost: string;
  maxDepth: number;
  maxPages: number;
  isEnabled: boolean;
  lastCrawledAt?: string;
  createdAt: string;
  categoryId?: string;
  categoryName?: string;
}

export interface KnowledgeCategoryItem {
  id: string;
  spaceId: string;
  name: string;
  code?: string;
  sort: number;
  isActive: boolean;
  documentCount: number;
  createdAt: string;
  updatedAt?: string;
}

export async function listKnowledgeSpaces(): Promise<KnowledgeSpaceItem[]> {
  const { data } = await api.get<KnowledgeSpaceItem[]>('/api/knowledge/spaces');
  return data;
}

export async function createKnowledgeSpace(payload: {
  name: string;
  description?: string;
  ontologyCode?: string;
}): Promise<KnowledgeSpaceItem> {
  const { data } = await api.post<KnowledgeSpaceItem>('/api/knowledge/spaces', payload);
  return data;
}

export async function updateKnowledgeSpace(
  spaceId: string,
  payload: { name?: string; description?: string; ontologyCode?: string }
): Promise<KnowledgeSpaceItem> {
  const { data } = await api.patch<KnowledgeSpaceItem>(`/api/knowledge/spaces/${spaceId}`, payload);
  return data;
}

export async function listOntologyTemplates(): Promise<KnowledgeOntologyItem[]> {
  const { data } = await api.get<KnowledgeOntologyItem[]>('/api/knowledge/ontology-templates');
  return data;
}

export async function getKnowledgeOntology(spaceId: string): Promise<KnowledgeOntologyItem> {
  const { data } = await api.get<KnowledgeOntologyItem>(`/api/knowledge/spaces/${spaceId}/ontology`);
  return data;
}

export async function extractKnowledgeGraph(sourceId: string): Promise<KnowledgeExtractJobSummary> {
  const { data } = await api.post<KnowledgeExtractJobSummary>(`/api/knowledge/sources/${sourceId}/extract`);
  return data;
}

export async function listKnowledgeEntities(
  spaceId: string,
  params?: { q?: string; type?: string }
): Promise<KnowledgeEntityItem[]> {
  const { data } = await api.get<KnowledgeEntityItem[]>(`/api/knowledge/spaces/${spaceId}/entities`, {
    params
  });
  return data;
}

export async function listKnowledgeNeighbors(entityId: string): Promise<KnowledgeNeighborItem[]> {
  const { data } = await api.get<KnowledgeNeighborItem[]>(`/api/knowledge/entities/${entityId}/neighbors`);
  return data;
}

export interface KnowledgeGraphNodeItem {
  id: string;
  type: string;
  name: string;
  sourceId: string;
  degree: number;
  props: Record<string, string>;
}

export interface KnowledgeGraphEdgeItem {
  id: string;
  type: string;
  fromId: string;
  toId: string;
  sourceId: string;
}

export interface KnowledgeGraphView {
  spaceId: string;
  nodeCount: number;
  edgeCount: number;
  truncated: boolean;
  source: string;
  nodes: KnowledgeGraphNodeItem[];
  edges: KnowledgeGraphEdgeItem[];
}

export interface KnowledgeGraphStatusItem {
  enabled: boolean;
  provider: string;
  neo4jReachable: boolean;
  httpUri: string;
  error?: string | null;
}

export interface KnowledgeGraphSyncResult {
  spaceId: string;
  entityCount: number;
  relationCount: number;
  neo4jSynced: boolean;
  message: string;
}

export async function getKnowledgeGraph(
  spaceId: string,
  params?: { q?: string; type?: string; limit?: number }
): Promise<KnowledgeGraphView> {
  const { data } = await api.get<KnowledgeGraphView>(`/api/knowledge/spaces/${spaceId}/graph`, {
    params
  });
  return data;
}

export async function getKnowledgeGraphStatus(): Promise<KnowledgeGraphStatusItem> {
  const { data } = await api.get<KnowledgeGraphStatusItem>('/api/knowledge/graph/status');
  return data;
}

export async function syncKnowledgeGraphToNeo4j(spaceId: string): Promise<KnowledgeGraphSyncResult> {
  const { data } = await api.post<KnowledgeGraphSyncResult>(
    `/api/knowledge/spaces/${spaceId}/graph/sync-neo4j`
  );
  return data;
}

export async function deleteKnowledgeSpace(spaceId: string): Promise<void> {
  await api.delete(`/api/knowledge/spaces/${spaceId}`);
}

export async function uploadKnowledgeFile(
  spaceId: string,
  file: File,
  categoryId: string
): Promise<KnowledgeSourceItem> {
  const form = new FormData();
  form.append('file', file);
  form.append('categoryId', categoryId);
  const { data } = await api.post<KnowledgeSourceItem>(`/api/knowledge/spaces/${spaceId}/upload`, form, {
    headers: { 'Content-Type': 'multipart/form-data' }
  });
  return data;
}

export async function ingestKnowledgeUrl(payload: {
  spaceId: string;
  url: string;
  categoryId: string;
  title?: string;
}): Promise<KnowledgeSourceItem> {
  const { data } = await api.post<KnowledgeSourceItem>('/api/knowledge/sources/url', payload);
  return data;
}

export async function listKnowledgeCategories(spaceId: string): Promise<KnowledgeCategoryItem[]> {
  const { data } = await api.get<KnowledgeCategoryItem[]>(`/api/knowledge/spaces/${spaceId}/categories`);
  return data;
}

export async function createKnowledgeCategory(
  spaceId: string,
  payload: { name: string; code?: string; sort?: number }
): Promise<KnowledgeCategoryItem> {
  const { data } = await api.post<KnowledgeCategoryItem>(
    `/api/knowledge/spaces/${spaceId}/categories`,
    payload
  );
  return data;
}

export async function updateKnowledgeCategory(
  spaceId: string,
  categoryId: string,
  payload: { name?: string; code?: string; sort?: number; isActive?: boolean }
): Promise<KnowledgeCategoryItem> {
  const { data } = await api.patch<KnowledgeCategoryItem>(
    `/api/knowledge/spaces/${spaceId}/categories/${categoryId}`,
    payload
  );
  return data;
}

export async function deleteKnowledgeCategory(spaceId: string, categoryId: string): Promise<void> {
  await api.delete(`/api/knowledge/spaces/${spaceId}/categories/${categoryId}`);
}

export async function updateKnowledgeSourceCategory(
  sourceId: string,
  categoryId: string
): Promise<KnowledgeSourceItem> {
  const { data } = await api.patch<KnowledgeSourceItem>(`/api/knowledge/sources/${sourceId}/category`, {
    categoryId
  });
  return data;
}

export async function listKnowledgeSources(
  spaceId: string,
  params?: { category?: string; tag?: string }
): Promise<KnowledgeSourceItem[]> {
  const { data } = await api.get<KnowledgeSourceItem[]>(`/api/knowledge/spaces/${spaceId}/sources`, {
    params
  });
  return data;
}

export async function listKnowledgeChunks(sourceId: string): Promise<KnowledgeChunkItem[]> {
  const { data } = await api.get<KnowledgeChunkItem[]>(`/api/knowledge/sources/${sourceId}/chunks`);
  return data;
}

/** 带鉴权拉取 chunk 附属图片，返回可给 <img> 使用的 object URL（调用方负责 revoke）。 */
export async function fetchKnowledgeChunkAssetObjectUrl(chunkId: string): Promise<string | null> {
  try {
    const { data } = await api.get(`/api/knowledge/chunks/${chunkId}/asset`, {
      responseType: 'blob'
    });
    if (!(data instanceof Blob) || data.size === 0) return null;
    if (data.type && !data.type.startsWith('image/')) return null;
    return URL.createObjectURL(data);
  } catch {
    return null;
  }
}

export async function deleteKnowledgeSource(sourceId: string): Promise<void> {
  await api.delete(`/api/knowledge/sources/${sourceId}`);
}

export async function reindexKnowledgeSource(sourceId: string): Promise<KnowledgeJobSummary> {
  const { data } = await api.post<KnowledgeJobSummary>(`/api/knowledge/sources/${sourceId}/reindex`);
  return data;
}

export async function listKnowledgeJobs(spaceId?: string): Promise<KnowledgeJobSummary[]> {
  const { data } = await api.get<KnowledgeJobSummary[]>('/api/knowledge/jobs', {
    params: spaceId ? { spaceId } : undefined
  });
  return data;
}

export async function askKnowledge(payload: {
  spaceId: string;
  question: string;
  mode?: 'answer' | 'search' | 'brief';
  category?: string;
  tags?: string[];
  topK?: number;
  useGraph?: boolean;
  answerModel?: string;
  history?: { role: 'user' | 'assistant'; content: string }[];
  sessionId?: string;
}): Promise<KnowledgeAskResult> {
  const { data } = await api.post<KnowledgeAskResult>('/api/knowledge/ask', payload);
  return data;
}

export interface KnowledgeChatSessionItem {
  id: string;
  spaceId: string;
  title: string;
  createdAt: string;
  updatedAt?: string;
}

export interface KnowledgeChatMessageItem {
  id: string;
  sessionId: string;
  role: 'user' | 'assistant' | string;
  content: string;
  mode?: string;
  citations?: KnowledgeAskCitation[];
  steps?: KnowledgeAskStep[];
  thinking?: string;
  answerModel?: string;
  graphEntities?: KnowledgeEntityItem[];
  createdAt: string;
}

export async function listKnowledgeChatSessions(spaceId: string): Promise<KnowledgeChatSessionItem[]> {
  const { data } = await api.get<KnowledgeChatSessionItem[]>(
    `/api/knowledge/spaces/${spaceId}/chat-sessions`
  );
  return data;
}

export async function createKnowledgeChatSession(payload: {
  spaceId: string;
  title?: string;
}): Promise<KnowledgeChatSessionItem> {
  const { data } = await api.post<KnowledgeChatSessionItem>('/api/knowledge/chat-sessions', payload);
  return data;
}

export async function updateKnowledgeChatSession(
  sessionId: string,
  payload: { title: string }
): Promise<KnowledgeChatSessionItem> {
  const { data } = await api.patch<KnowledgeChatSessionItem>(
    `/api/knowledge/chat-sessions/${sessionId}`,
    payload
  );
  return data;
}

export async function deleteKnowledgeChatSession(sessionId: string): Promise<void> {
  await api.delete(`/api/knowledge/chat-sessions/${sessionId}`);
}

export async function listKnowledgeChatMessages(sessionId: string): Promise<KnowledgeChatMessageItem[]> {
  const { data } = await api.get<KnowledgeChatMessageItem[]>(
    `/api/knowledge/chat-sessions/${sessionId}/messages`
  );
  return data;
}

export async function getKnowledgeQdrantStatus(): Promise<KnowledgeQdrantStatusItem> {
  const { data } = await api.get<KnowledgeQdrantStatusItem>('/api/knowledge/qdrant/status');
  return data;
}

export async function getKnowledgeQdrantSummary(spaceId: string): Promise<KnowledgeQdrantSpaceSummary> {
  const { data } = await api.get<KnowledgeQdrantSpaceSummary>(
    `/api/knowledge/spaces/${spaceId}/qdrant/summary`
  );
  return data;
}

export async function listKnowledgeQdrantPoints(
  spaceId: string,
  params?: { sourceId?: string; limit?: number }
): Promise<KnowledgeQdrantPointItem[]> {
  const { data } = await api.get<KnowledgeQdrantPointItem[]>(
    `/api/knowledge/spaces/${spaceId}/qdrant/points`,
    { params }
  );
  return data;
}

export async function searchKnowledgeQdrant(
  spaceId: string,
  payload: { query: string; topK?: number }
): Promise<KnowledgeQdrantSearchHit[]> {
  const { data } = await api.post<KnowledgeQdrantSearchHit[]>(
    `/api/knowledge/spaces/${spaceId}/qdrant/search`,
    payload
  );
  return data;
}

export async function listOllamaModels(): Promise<string[]> {
  const { data } = await api.get<string[]>('/api/models/ollama');
  return data;
}

export async function searchKnowledge(payload: {
  spaceId: string;
  query: string;
  category?: string;
  tags?: string[];
  topK?: number;
}): Promise<KnowledgeAskResult> {
  const { data } = await api.post<KnowledgeAskResult>('/api/knowledge/search', payload);
  return data;
}

export async function exportKnowledgeBrief(payload: {
  spaceId: string;
  question?: string;
  briefMarkdown?: string;
  chunkIds?: string[];
}): Promise<Blob> {
  const { data } = await api.post('/api/knowledge/export-brief', payload, {
    responseType: 'blob'
  });
  return data as Blob;
}

export async function listKnowledgeCrawlSites(spaceId: string): Promise<KnowledgeCrawlSiteItem[]> {
  const { data } = await api.get<KnowledgeCrawlSiteItem[]>(`/api/knowledge/spaces/${spaceId}/crawl-sites`);
  return data;
}

export async function createKnowledgeCrawlSite(payload: {
  spaceId: string;
  seedUrl: string;
  categoryId: string;
  maxDepth?: number;
  maxPages?: number;
}): Promise<KnowledgeCrawlSiteItem> {
  const { data } = await api.post<KnowledgeCrawlSiteItem>('/api/knowledge/crawl-sites', payload);
  return data;
}

export async function runKnowledgeCrawl(crawlSiteId: string): Promise<KnowledgeJobSummary> {
  const { data } = await api.post<KnowledgeJobSummary>('/api/knowledge/crawl-sites/run', { crawlSiteId });
  return data;
}

export function downloadBlob(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  a.click();
  URL.revokeObjectURL(url);
}
