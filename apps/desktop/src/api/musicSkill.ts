import { api } from './http';

export interface MusicSkillItem {
  id: string;
  name: string;
  content: string;
  tags?: string;
  isSystemDefault: boolean;
  createdAt: string;
  updatedAt?: string;
}

export interface GeneratedMusicSkillDraft {
  name: string;
  content: string;
  tags?: string;
}

export async function listMusicSkills(tag?: string): Promise<MusicSkillItem[]> {
  const { data } = await api.get<MusicSkillItem[]>('/api/music-skills', { params: { tag } });
  return data;
}

export async function createMusicSkill(payload: {
  name: string;
  content: string;
  tags?: string;
}): Promise<MusicSkillItem> {
  const { data } = await api.post<MusicSkillItem>('/api/music-skills', payload);
  return data;
}

export async function updateMusicSkill(
  id: string,
  payload: { name: string; content: string; tags?: string }
): Promise<MusicSkillItem> {
  const { data } = await api.put<MusicSkillItem>(`/api/music-skills/${id}`, payload);
  return data;
}

export async function deleteMusicSkill(id: string): Promise<void> {
  await api.delete(`/api/music-skills/${id}`);
}

export async function generateMusicSkillFromHint(hint: string): Promise<GeneratedMusicSkillDraft> {
  const { data } = await api.post<GeneratedMusicSkillDraft>('/api/music-skills/generate', { hint });
  return data;
}
