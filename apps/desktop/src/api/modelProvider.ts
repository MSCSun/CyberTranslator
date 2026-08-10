import { api } from './http';

export const ModelPurpose = {
  Translation: 'Translation',
  Writing: 'Writing',
  Assistant: 'Assistant',
  Music: 'Music',
  Drama: 'Drama',
  DramaScript: 'DramaScript',
  DramaStoryboard: 'DramaStoryboard',
  DramaCharacter: 'DramaCharacter',
  UiPrototype: 'UiPrototype',
  Knowledge: 'Knowledge',
  KnowledgeVision: 'KnowledgeVision'
} as const;

export type ModelPurposeCode = (typeof ModelPurpose)[keyof typeof ModelPurpose];

export interface PurposeItem {
  code: string;
  label: string;
  description: string;
}

export interface ActiveProviderItem {
  purpose: string;
  providerName: string;
  modelName: string;
  isRemote: boolean;
  purposeLabel: string;
}

export interface ModelProviderItem {
  id: string;
  userId: string;
  purpose: string;
  providerName: string;
  apiBaseUrl: string;
  apiKeyMasked?: string;
  modelName: string;
  isEnabled: boolean;
  priority: number;
  maxConcurrency: number;
  timeoutSeconds: number;
  enableThinking: boolean;
  reasoningEffort?: string;
  createdAt: string;
  updatedAt?: string;
}

export interface CreateProviderRequest {
  providerName: string;
  apiBaseUrl: string;
  apiKey?: string;
  modelName: string;
  purpose: string;
  isEnabled?: boolean;
  priority?: number;
  timeoutSeconds?: number;
  enableThinking?: boolean;
  reasoningEffort?: string;
}

export interface UpdateProviderRequest {
  providerName?: string;
  apiBaseUrl?: string;
  apiKey?: string;
  modelName?: string;
  purpose?: string;
  isEnabled?: boolean;
  priority?: number;
  timeoutSeconds?: number;
  enableThinking?: boolean;
  reasoningEffort?: string;
}

export interface TestConnectionRequest {
  apiBaseUrl: string;
  apiKey: string;
  modelName: string;
  enableThinking?: boolean;
  reasoningEffort?: string;
}

export interface TestConnectionResult {
  success: boolean;
  message: string;
  durationMs: number;
}

export async function listModelPurposes(): Promise<PurposeItem[]> {
  const { data } = await api.get<PurposeItem[]>('/api/model-providers/purposes');
  return data;
}

export async function getActiveModelProvider(purpose: string): Promise<ActiveProviderItem> {
  const { data } = await api.get<ActiveProviderItem>('/api/model-providers/active', {
    params: { purpose }
  });
  return data;
}

export async function listModelProviders(purpose?: string): Promise<ModelProviderItem[]> {
  const { data } = await api.get<ModelProviderItem[]>('/api/model-providers', {
    params: purpose ? { purpose } : undefined
  });
  return data;
}

export async function createModelProvider(req: CreateProviderRequest): Promise<ModelProviderItem> {
  const { data } = await api.post<ModelProviderItem>('/api/model-providers', req);
  return data;
}

export async function updateModelProvider(id: string, req: UpdateProviderRequest): Promise<ModelProviderItem> {
  const { data } = await api.put<ModelProviderItem>(`/api/model-providers/${id}`, req);
  return data;
}

export async function deleteModelProvider(id: string): Promise<void> {
  await api.delete(`/api/model-providers/${id}`);
}

export async function testModelConnection(req: TestConnectionRequest): Promise<TestConnectionResult> {
  const { data } = await api.post<TestConnectionResult>('/api/model-providers/test', req);
  return data;
}

export interface AiDailyUsageStatItem {
  date: string;
  requestCount: number;
  tokensIn: number;
  tokensOut: number;
  successCount: number;
  failCount: number;
}

export interface AiPurposeUsageItem {
  purpose: string;
  purposeLabel: string;
  requestCount: number;
  tokensIn: number;
  tokensOut: number;
}

export interface AiDailyUsageStatsResult {
  days: AiDailyUsageStatItem[];
  totalRequests: number;
  totalTokensIn: number;
  totalTokensOut: number;
  activeDays: number;
  maxDailyRequests: number;
  todayRequests: number;
  todayTokens: number;
  byPurpose: AiPurposeUsageItem[];
}

export async function getAiDailyUsageStats(
  days = 365,
  purpose?: string
): Promise<AiDailyUsageStatsResult> {
  const { data } = await api.get<AiDailyUsageStatsResult>('/api/model-providers/stats/daily-usage', {
    params: { days, purpose: purpose || undefined }
  });
  return data;
}

export function formatActiveModelLabel(item: ActiveProviderItem): string {
  if (item.isRemote) {
    return `${item.providerName} / ${item.modelName}`;
  }
  return `Ollama / ${item.modelName}`;
}

export function purposeLabel(code: string, purposes: PurposeItem[]): string {
  return purposes.find(p => p.code === code)?.label ?? code;
}
