import { defineStore } from 'pinia';
import type { AppModuleKey } from '../config/navConfig';
import {
  createCommonPhrase,
  deleteCommonPhrase,
  getCommonPhrases,
  getFavoriteTranslations,
  getTranslationHistory,
  searchSimilarTranslations,
  setTranslationFavorite,
  type CommonPhrase,
  type SimilarTranslationResult,
  type TranslationRecord
} from '../api/translation';

export const useTranslationStore = defineStore('translation', {
  state: () => ({
    sourceText: '',
    translatedText: '',
    sourceLang: 'en',
    targetLang: 'zh',
    modelName: 'qwen2:7b',
    activeModelLabel: '',
    isStreaming: false,
    qualityScore: 0.88,
    connectionStatus: 'OFFLINE',
    isVoiceListening: false,
    speechInterimText: '',
    speechFinalText: '',
    activeModule: 'home' as AppModuleKey,
    bookManagementOpenId: null as string | null,
    bookManagementBatchId: null as string | null,
    memoryItems: [] as SimilarTranslationResult[],
    isMemoryLoading: false,
    memoryError: '',
    historyItems: [] as TranslationRecord[],
    historyTotal: 0,
    historyPage: 1,
    historyPageSize: 6,
    historyKeyword: '',
    historySourceLang: '',
    historyTargetLang: '',
    isHistoryLoading: false,
    historyError: '',
    favoriteItems: [] as TranslationRecord[],
    favoriteTotal: 0,
    favoritePage: 1,
    favoritePageSize: 6,
    isFavoritesLoading: false,
    favoritesError: '',
    phraseItems: [] as CommonPhrase[],
    phraseTotal: 0,
    phrasePage: 1,
    phrasePageSize: 8,
    phraseKeyword: '',
    phraseSourceText: '',
    phraseTranslatedText: '',
    phraseTags: '',
    isPhrasesLoading: false,
    phrasesError: ''
  }),
  getters: {
    historyTotalPages: (state) => Math.max(1, Math.ceil(state.historyTotal / state.historyPageSize)),
    favoriteTotalPages: (state) => Math.max(1, Math.ceil(state.favoriteTotal / state.favoritePageSize)),
    phraseTotalPages: (state) => Math.max(1, Math.ceil(state.phraseTotal / state.phrasePageSize))
  },
  actions: {
    async loadActiveTranslationModel() {
      try {
        const { getActiveModelProvider, formatActiveModelLabel, ModelPurpose } = await import('../api/modelProvider');
        const active = await getActiveModelProvider(ModelPurpose.Translation);
        this.activeModelLabel = formatActiveModelLabel(active);
        if (active.isRemote) {
          // 远程翻译时不要继续把本地 Ollama 模型名传给 Hub
          this.modelName = '';
        } else {
          this.modelName = active.modelName;
        }
      } catch {
        this.activeModelLabel = 'Ollama / qwen2:7b';
      }
    },
    resetOutput() {
      this.translatedText = '';
      this.qualityScore = 0;
    },
    setVoiceListening(value: boolean) {
      this.isVoiceListening = value;
    },
    updateSpeechText(finalText: string, interimText: string) {
      this.speechFinalText = finalText;
      this.speechInterimText = interimText;
      this.sourceText = [finalText, interimText].filter(Boolean).join('');
    },
    async loadSimilarTranslations() {
      if (!this.sourceText.trim()) {
        this.memoryItems = [];
        return;
      }

      this.isMemoryLoading = true;
      this.memoryError = '';
      try {
        this.memoryItems = await searchSimilarTranslations({
          sourceText: this.sourceText,
          sourceLang: this.sourceLang,
          targetLang: this.targetLang,
          topK: 5
        });
      } catch (error) {
        this.memoryItems = [];
        this.memoryError = error instanceof Error ? error.message : '翻译记忆检索失败';
      } finally {
        this.isMemoryLoading = false;
      }
    },
    applyMemoryItem(item: SimilarTranslationResult) {
      this.sourceText = item.sourceText;
      this.translatedText = item.translatedText;
      this.qualityScore = item.score;
    },
    async loadHistory(page?: number) {
      this.historyPage = Math.max(1, page ?? this.historyPage);
      this.isHistoryLoading = true;
      this.historyError = '';
      try {
        const result = await getTranslationHistory({
          page: this.historyPage,
          pageSize: this.historyPageSize,
          sourceLang: this.historySourceLang,
          targetLang: this.historyTargetLang,
          keyword: this.historyKeyword
        });
        this.historyItems = result.items;
        this.historyTotal = result.total;
        this.historyPage = result.page;
        this.historyPageSize = result.pageSize;
      } catch (error) {
        this.historyItems = [];
        this.historyTotal = 0;
        this.historyError = error instanceof Error ? error.message : '翻译历史加载失败';
      } finally {
        this.isHistoryLoading = false;
      }
    },
    async searchHistory() {
      await this.loadHistory(1);
    },
    applyHistoryItem(item: TranslationRecord) {
      this.sourceText = item.sourceText;
      this.translatedText = item.translatedText;
      this.sourceLang = item.sourceLang;
      this.targetLang = item.targetLang;
      this.modelName = item.modelName;
      this.qualityScore = item.qualityScore ?? 0;
      this.activeModule = 'translate';
    },
    async toggleFavorite(item: TranslationRecord) {
      await setTranslationFavorite(item.id, !item.isFavorite);
      item.isFavorite = !item.isFavorite;
      await this.loadFavorites(this.favoritePage);
    },
    async loadFavorites(page?: number) {
      this.favoritePage = Math.max(1, page ?? this.favoritePage);
      this.isFavoritesLoading = true;
      this.favoritesError = '';
      try {
        const result = await getFavoriteTranslations({ page: this.favoritePage, pageSize: this.favoritePageSize });
        this.favoriteItems = result.items;
        this.favoriteTotal = result.total;
        this.favoritePage = result.page;
        this.favoritePageSize = result.pageSize;
      } catch (error) {
        this.favoriteItems = [];
        this.favoriteTotal = 0;
        this.favoritesError = error instanceof Error ? error.message : '收藏夹加载失败';
      } finally {
        this.isFavoritesLoading = false;
      }
    },
    async loadPhrases(page?: number) {
      this.phrasePage = Math.max(1, page ?? this.phrasePage);
      this.isPhrasesLoading = true;
      this.phrasesError = '';
      try {
        const result = await getCommonPhrases({
          page: this.phrasePage,
          pageSize: this.phrasePageSize,
          keyword: this.phraseKeyword
        });
        this.phraseItems = result.items;
        this.phraseTotal = result.total;
        this.phrasePage = result.page;
        this.phrasePageSize = result.pageSize;
      } catch (error) {
        this.phraseItems = [];
        this.phraseTotal = 0;
        this.phrasesError = error instanceof Error ? error.message : '常用语加载失败';
      } finally {
        this.isPhrasesLoading = false;
      }
    },
    async createPhraseFromCurrent() {
      if (!this.sourceText.trim()) return;
      await createCommonPhrase({
        sourceText: this.sourceText,
        translatedText: this.translatedText,
        sourceLang: this.sourceLang,
        targetLang: this.targetLang,
        tags: this.phraseTags
      });
      this.phraseSourceText = '';
      this.phraseTranslatedText = '';
      this.phraseTags = '';
      await this.loadPhrases(1);
    },
    applyPhrase(item: CommonPhrase) {
      this.sourceText = item.sourceText;
      this.translatedText = item.translatedText ?? '';
      this.sourceLang = item.sourceLang;
      this.targetLang = item.targetLang;
      this.activeModule = 'translate';
    },
    async removePhrase(id: string) {
      await deleteCommonPhrase(id);
      await this.loadPhrases(this.phrasePage);
    },
    async nextHistoryPage() {
      if (this.historyPage < this.historyTotalPages) await this.loadHistory(this.historyPage + 1);
    },
    async previousHistoryPage() {
      if (this.historyPage > 1) await this.loadHistory(this.historyPage - 1);
    },
    async nextFavoritePage() {
      if (this.favoritePage < this.favoriteTotalPages) await this.loadFavorites(this.favoritePage + 1);
    },
    async previousFavoritePage() {
      if (this.favoritePage > 1) await this.loadFavorites(this.favoritePage - 1);
    },
    async nextPhrasePage() {
      if (this.phrasePage < this.phraseTotalPages) await this.loadPhrases(this.phrasePage + 1);
    },
    async previousPhrasePage() {
      if (this.phrasePage > 1) await this.loadPhrases(this.phrasePage - 1);
    }
  }
});
