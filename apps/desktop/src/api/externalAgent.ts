import { api } from './http';

export interface ExternalAgentSettings {
  pythonPath: string;
  scriptPath: string;
  cursorHome: string;
  relayExe: string;
  outputRoot: string;
  cursorApiKeyMasked: string;
  hasCursorApiKey: boolean;
  model: string;
  timeoutSeconds: number;
  startCursor: boolean;
}

export interface UpdateExternalAgentSettingsRequest {
  pythonPath?: string;
  scriptPath?: string;
  cursorHome?: string;
  relayExe?: string;
  outputRoot?: string;
  cursorApiKey?: string;
  model?: string;
  timeoutSeconds?: number;
  startCursor?: boolean;
}

export interface ExternalAgentJob {
  id: string;
  title?: string | null;
  prompt: string;
  status: number;
  statusLabel: string;
  resultPath?: string | null;
  resultDir?: string | null;
  resultUrl?: string | null;
  error?: string | null;
  createdAt: string;
  startedAt?: string | null;
  finishedAt?: string | null;
}

export interface ExternalAgentResult {
  jobId: string;
  content?: string | null;
  resultPath?: string | null;
  resultUrl?: string | null;
}

export async function getExternalAgentSettings(): Promise<ExternalAgentSettings> {
  const { data } = await api.get<ExternalAgentSettings>('/api/external-agent/settings');
  return data;
}

export async function updateExternalAgentSettings(
  req: UpdateExternalAgentSettingsRequest
): Promise<ExternalAgentSettings> {
  const { data } = await api.put<ExternalAgentSettings>('/api/external-agent/settings', req);
  return data;
}

export async function createExternalAgentJob(payload: {
  prompt: string;
  title?: string;
}): Promise<ExternalAgentJob> {
  const { data } = await api.post<ExternalAgentJob>('/api/external-agent/jobs', payload);
  return data;
}

export async function listExternalAgentJobs(take = 30): Promise<ExternalAgentJob[]> {
  const { data } = await api.get<ExternalAgentJob[]>('/api/external-agent/jobs', {
    params: { take }
  });
  return data;
}

export async function getExternalAgentJob(id: string): Promise<ExternalAgentJob> {
  const { data } = await api.get<ExternalAgentJob>(`/api/external-agent/jobs/${id}`);
  return data;
}

export async function getExternalAgentResult(id: string): Promise<ExternalAgentResult> {
  const { data } = await api.get<ExternalAgentResult>(`/api/external-agent/jobs/${id}/result`);
  return data;
}
