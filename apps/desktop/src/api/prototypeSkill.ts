import { api } from './http';

export interface PrototypeSkillItem {
  id: string;
  name: string;
  content: string;
  tags?: string;
  isSystemDefault: boolean;
  createdAt: string;
  updatedAt?: string;
}

export interface GeneratedPrototypeSkillDraft {
  name: string;
  content: string;
  tags?: string;
}

export async function listPrototypeSkills(tag?: string): Promise<PrototypeSkillItem[]> {
  const { data } = await api.get<PrototypeSkillItem[]>('/api/prototype-skills', { params: { tag } });
  return data;
}

export async function createPrototypeSkill(payload: {
  name: string;
  content: string;
  tags?: string;
}): Promise<PrototypeSkillItem> {
  const { data } = await api.post<PrototypeSkillItem>('/api/prototype-skills', payload);
  return data;
}

export async function updatePrototypeSkill(
  id: string,
  payload: { name: string; content: string; tags?: string }
): Promise<PrototypeSkillItem> {
  const { data } = await api.put<PrototypeSkillItem>(`/api/prototype-skills/${id}`, payload);
  return data;
}

export async function deletePrototypeSkill(id: string): Promise<void> {
  await api.delete(`/api/prototype-skills/${id}`);
}

export async function generatePrototypeSkillFromHint(hint: string): Promise<GeneratedPrototypeSkillDraft> {
  const { data } = await api.post<GeneratedPrototypeSkillDraft>('/api/prototype-skills/generate', {
    hint
  });
  return data;
}
