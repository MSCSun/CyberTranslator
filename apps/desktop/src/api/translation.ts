import { api } from './http';

export interface SimilarTranslationResult {
  recordId: string;
  sourceText: string;
  translatedText: string;
  score: number;
}

export interface SimilarTranslationRequest {
  sourceText: string;
  sourceLang: string;
  targetLang: string;
  topK: number;
}

export interface TranslationRecord {
  id: string;
  userId: string;
  sourceText: string;
  translatedText: string;
  sourceLang: string;
  targetLang: string;
  modelName: string;
  vectorId?: string | null;
  qualityScore?: number | null;
  isFavorite: boolean;
  createdAt: string;
}

export interface TranslationHistoryQuery {
  page: number;
  pageSize: number;
  sourceLang?: string;
  targetLang?: string;
  keyword?: string;
}

export interface CommonPhrase {
  id: string;
  userId: string;
  sourceText: string;
  translatedText?: string | null;
  sourceLang: string;
  targetLang: string;
  tags?: string | null;
  createdAt: string;
  updatedAt?: string | null;
}

export interface CommonPhraseRequest {
  sourceText: string;
  translatedText?: string;
  sourceLang: string;
  targetLang: string;
  tags?: string;
}

export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export async function searchSimilarTranslations(request: SimilarTranslationRequest) {
  const { data } = await api.post<SimilarTranslationResult[]>('/api/translation/similar', request);
  return data;
}

export async function getTranslationHistory(query: TranslationHistoryQuery) {
  const { data } = await api.get<PagedResult<TranslationRecord>>('/api/translation/history', { params: cleanParams(query) });
  return data;
}

export async function getFavoriteTranslations(query: TranslationHistoryQuery) {
  const { data } = await api.get<PagedResult<TranslationRecord>>('/api/translation/favorites', { params: cleanParams(query) });
  return data;
}

export async function setTranslationFavorite(id: string, isFavorite: boolean) {
  if (isFavorite) {
    await api.post(`/api/translation/${id}/favorite`);
  } else {
    await api.delete(`/api/translation/${id}/favorite`);
  }
}

export async function getCommonPhrases(query: TranslationHistoryQuery) {
  const { data } = await api.get<PagedResult<CommonPhrase>>('/api/phrases', { params: cleanParams(query) });
  return data;
}

export async function createCommonPhrase(request: CommonPhraseRequest) {
  const { data } = await api.post<CommonPhrase>('/api/phrases', request);
  return data;
}

export async function updateCommonPhrase(id: string, request: CommonPhraseRequest) {
  const { data } = await api.put<CommonPhrase>(`/api/phrases/${id}`, request);
  return data;
}

export async function deleteCommonPhrase(id: string) {
  await api.delete(`/api/phrases/${id}`);
}

function cleanParams(query: TranslationHistoryQuery) {
  return {
    page: query.page,
    pageSize: query.pageSize,
    sourceLang: query.sourceLang || undefined,
    targetLang: query.targetLang || undefined,
    keyword: query.keyword || undefined
  };
}
