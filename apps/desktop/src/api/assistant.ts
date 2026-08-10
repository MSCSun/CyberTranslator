import { api } from './http';

export interface AssistantSessionItem {
  id: string;
  title: string;
  createdAt: string;
  updatedAt?: string;
}

export interface AssistantMessageItem {
  id: string;
  sessionId: string;
  role: string;
  content: string;
  createdAt: string;
}

export async function listAssistantSessions(): Promise<AssistantSessionItem[]> {
  const { data } = await api.get<AssistantSessionItem[]>('/api/assistant/sessions');
  return data;
}

export async function createAssistantSession(title?: string): Promise<AssistantSessionItem> {
  const { data } = await api.post<AssistantSessionItem>('/api/assistant/sessions', { title });
  return data;
}

export async function deleteAssistantSession(id: string): Promise<void> {
  await api.delete(`/api/assistant/sessions/${id}`);
}

export async function listAssistantMessages(sessionId: string): Promise<AssistantMessageItem[]> {
  const { data } = await api.get<AssistantMessageItem[]>(`/api/assistant/sessions/${sessionId}/messages`);
  return data;
}
