import { api } from './http';

export const PrototypeProjectStatus = {
  Draft: 0,
  Generating: 1,
  Ready: 2,
  Failed: 3
} as const;

export const PrototypeGenerationStatus = {
  Pending: 0,
  Running: 1,
  Completed: 2,
  Failed: 3,
  AwaitingConfirm: 4
} as const;

export const PrototypeGenerationMode = {
  Suite: 'suite',
  Single: 'single'
} as const;

export interface PrototypeProjectSummary {
  id: string;
  title: string;
  ideaPreview: string;
  status: number;
  generationCount: number;
  createdAt: string;
  updatedAt?: string;
}

export interface PrototypeGenerationSummary {
  id: string;
  projectId: string;
  status: number;
  progress: number;
  currentStep?: string;
  modelName?: string;
  errorMessage?: string;
  mode?: string;
  createdAt: string;
  completedAt?: string;
}

export interface PrototypeEventItem {
  id: string;
  kind: string;
  message: string;
  payloadJson?: string;
  createdAt: string;
}

export interface PrototypePlanPage {
  key: string;
  title: string;
  description?: string;
  flowsTo?: string[];
}

export interface PrototypePlanQuestion {
  id: string;
  prompt: string;
  options?: string[];
  answer?: string;
}

export interface PrototypePlanDocument {
  appName?: string;
  summary?: string;
  pages: PrototypePlanPage[];
  questions?: PrototypePlanQuestion[];
  extraNote?: string;
}

export interface PrototypeScreenItem {
  key: string;
  title: string;
  description?: string;
  status: string;
  fullDocument?: string;
  html?: string;
  css?: string;
  errorMessage?: string;
}

export interface PrototypeProjectDetail {
  id: string;
  title: string;
  idea: string;
  status: number;
  generations: PrototypeGenerationSummary[];
  createdAt: string;
  updatedAt?: string;
}

export interface PrototypeGenerationDetail {
  id: string;
  projectId: string;
  ideaSnapshot: string;
  status: number;
  progress: number;
  currentStep?: string;
  analysisText?: string;
  html?: string;
  css?: string;
  fullDocument?: string;
  planJson?: string;
  screensJson?: string;
  mode?: string;
  errorMessage?: string;
  modelName?: string;
  events: PrototypeEventItem[];
  createdAt: string;
  completedAt?: string;
}

export async function listPrototypeProjects(): Promise<PrototypeProjectSummary[]> {
  const { data } = await api.get<PrototypeProjectSummary[]>('/api/prototype/projects');
  return data;
}

export async function getPrototypeProject(projectId: string): Promise<PrototypeProjectDetail> {
  const { data } = await api.get<PrototypeProjectDetail>(`/api/prototype/projects/${projectId}`);
  return data;
}

export async function createPrototypeProject(payload: {
  title?: string;
  idea: string;
}): Promise<PrototypeProjectDetail> {
  const { data } = await api.post<PrototypeProjectDetail>('/api/prototype/projects', payload);
  return data;
}

export async function updatePrototypeProject(
  projectId: string,
  payload: { title?: string; idea?: string }
): Promise<PrototypeProjectDetail> {
  const { data } = await api.patch<PrototypeProjectDetail>(
    `/api/prototype/projects/${projectId}`,
    payload
  );
  return data;
}

export async function deletePrototypeProject(projectId: string): Promise<void> {
  await api.delete(`/api/prototype/projects/${projectId}`);
}

export async function generatePrototype(
  projectId: string,
  payload?: { idea?: string; mode?: string; skillId?: string | null }
): Promise<PrototypeGenerationSummary> {
  const { data } = await api.post<PrototypeGenerationSummary>(
    `/api/prototype/projects/${projectId}/generate`,
    {
      idea: payload?.idea ?? null,
      mode: payload?.mode ?? PrototypeGenerationMode.Suite,
      skillId: payload?.skillId ?? null
    }
  );
  return data;
}

export async function confirmPrototypePlan(
  generationId: string,
  payload: {
    approved: boolean;
    answers?: { questionId: string; answer: string }[];
    extraNote?: string;
  }
): Promise<PrototypeGenerationDetail> {
  const { data } = await api.post<PrototypeGenerationDetail>(
    `/api/prototype/generations/${generationId}/confirm`,
    payload
  );
  return data;
}

export async function resumePrototypeScreens(
  generationId: string,
  fromKey?: string | null
): Promise<PrototypeGenerationDetail> {
  const { data } = await api.post<PrototypeGenerationDetail>(
    `/api/prototype/generations/${generationId}/resume`,
    { fromKey: fromKey ?? null }
  );
  return data;
}

export async function updatePrototypePlan(
  generationId: string,
  plan: {
    appName?: string;
    summary?: string;
    pages: { key?: string; title: string; description?: string; flowsTo?: string[] }[];
    extraNote?: string;
  }
): Promise<PrototypeGenerationDetail> {
  const { data } = await api.put<PrototypeGenerationDetail>(
    `/api/prototype/generations/${generationId}/plan`,
    {
      appName: plan.appName ?? null,
      summary: plan.summary ?? null,
      pages: plan.pages.map(p => ({
        key: p.key ?? null,
        title: p.title,
        description: p.description ?? null,
        flowsTo: p.flowsTo ?? null
      })),
      extraNote: plan.extraNote ?? null
    }
  );
  return data;
}

export async function getPrototypeGeneration(
  generationId: string
): Promise<PrototypeGenerationDetail> {
  const { data } = await api.get<PrototypeGenerationDetail>(
    `/api/prototype/generations/${generationId}`
  );
  return data;
}

export function parsePlan(json?: string | null): PrototypePlanDocument | null {
  if (!json?.trim()) return null;
  try {
    const data = JSON.parse(json) as PrototypePlanDocument;
    if (!data.pages) data.pages = [];
    return data;
  } catch {
    return null;
  }
}

export function parseScreens(json?: string | null): PrototypeScreenItem[] {
  if (!json?.trim()) return [];
  try {
    const data = JSON.parse(json) as PrototypeScreenItem[];
    return Array.isArray(data) ? data : [];
  } catch {
    return [];
  }
}

export function projectStatusLabel(status: number): string {
  switch (status) {
    case PrototypeProjectStatus.Generating:
      return '生成中';
    case PrototypeProjectStatus.Ready:
      return '已完成';
    case PrototypeProjectStatus.Failed:
      return '失败';
    default:
      return '草稿';
  }
}

export function generationStatusLabel(status: number): string {
  switch (status) {
    case PrototypeGenerationStatus.Pending:
      return '排队中';
    case PrototypeGenerationStatus.Running:
      return '生成中';
    case PrototypeGenerationStatus.Completed:
      return '已完成';
    case PrototypeGenerationStatus.Failed:
      return '失败';
    case PrototypeGenerationStatus.AwaitingConfirm:
      return '待确认';
    default:
      return '未知';
  }
}
