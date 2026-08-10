import { api } from './http';

export interface ShortStorySkillItem {
  id: string;
  name: string;
  content: string;
  tags?: string;
  isSystemDefault: boolean;
  createdAt: string;
  updatedAt?: string;
}

export interface CreateShortStorySkillRequest {
  name: string;
  content: string;
  tags?: string;
}

export interface UpdateShortStorySkillRequest {
  name: string;
  content: string;
  tags?: string;
}

export interface GeneratedShortStorySkillDraft {
  name: string;
  content: string;
  tags?: string;
}

export async function listShortStorySkills(tag?: string): Promise<ShortStorySkillItem[]> {
  const { data } = await api.get<ShortStorySkillItem[]>('/api/short-story-skills', {
    params: tag ? { tag } : undefined
  });
  return data;
}

export async function getShortStorySkill(id: string): Promise<ShortStorySkillItem> {
  const { data } = await api.get<ShortStorySkillItem>(`/api/short-story-skills/${id}`);
  return data;
}

export async function createShortStorySkill(request: CreateShortStorySkillRequest): Promise<ShortStorySkillItem> {
  const { data } = await api.post<ShortStorySkillItem>('/api/short-story-skills', request);
  return data;
}

export async function updateShortStorySkill(id: string, request: UpdateShortStorySkillRequest): Promise<ShortStorySkillItem> {
  const { data } = await api.put<ShortStorySkillItem>(`/api/short-story-skills/${id}`, request);
  return data;
}

export async function deleteShortStorySkill(id: string): Promise<void> {
  await api.delete(`/api/short-story-skills/${id}`);
}

export async function generateShortStorySkillFromHint(hint: string): Promise<GeneratedShortStorySkillDraft> {
  const { data } = await api.post<GeneratedShortStorySkillDraft>('/api/short-story-skills/generate', {
    hint
  });
  return data;
}

export async function previewCombinedShortStorySkills(skillIds: string[]): Promise<string> {
  const { data } = await api.post<{ combinedContent: string }>('/api/short-story-skills/combine-preview', {
    skillIds
  });
  return data.combinedContent;
}
