import { api } from './http';

export interface DramaSkillItem {
  id: string;
  name: string;
  content: string;
  tags?: string;
  isSystemDefault: boolean;
  createdAt: string;
  updatedAt?: string;
}

export interface GeneratedDramaSkillDraft {
  name: string;
  content: string;
  tags?: string;
}

export async function listDramaSkills(tag?: string): Promise<DramaSkillItem[]> {
  const { data } = await api.get<DramaSkillItem[]>('/api/drama-skills', { params: { tag } });
  return data;
}

export async function createDramaSkill(payload: {
  name: string;
  content: string;
  tags?: string;
}): Promise<DramaSkillItem> {
  const { data } = await api.post<DramaSkillItem>('/api/drama-skills', payload);
  return data;
}

export async function updateDramaSkill(
  id: string,
  payload: { name: string; content: string; tags?: string }
): Promise<DramaSkillItem> {
  const { data } = await api.put<DramaSkillItem>(`/api/drama-skills/${id}`, payload);
  return data;
}

export async function deleteDramaSkill(id: string): Promise<void> {
  await api.delete(`/api/drama-skills/${id}`);
}

export async function generateDramaSkillFromHint(hint: string): Promise<GeneratedDramaSkillDraft> {
  const { data } = await api.post<GeneratedDramaSkillDraft>('/api/drama-skills/generate', { hint });
  return data;
}
