import { defineStore } from 'pinia';
import { getErrorMessage } from '../api/http';
import {
  createNovel,
  createFromBrief,
  createFromReference,
  createReference,
  listReferences,
  getReference,
  getReferenceChapters,
  getReferenceCharacters,
  listNovels,
  getNovel,
  getNovelBookProfile,
  updateNovelBook,
  deleteNovel,
  parseNovel,
  generateCharacters,
  getCharacters,
  saveCharacters,
  getCharacterGraph,
  reconcileCharactersFromContent,
  generateChapters,
  getChapters,
  getChapterContent,
  publishNovel,
  generateVolumes,
  getVolumes,
  generateVolumeSkill,
  deleteNovelChapter,
  renormalizeVolumeChapters,
  exportNovel,
  downloadNovelExport,
  generateCreativeFramework,
  checkChapterConsistency,
  checkConsistencyChaptersViaHub,
  polishChapter,
  type NovelSummary,
  type NovelDetail,
  type NovelBookProfile,
  type ParseResult,
  type NovelCharacterItem,
  type CharacterGraphData,
  type NovelChapterItem,
  type NovelVolumeItem,
  type NovelContentItem,
  type PublishResult,
  type NovelExportResult,
  type CreativeFrameworkResult,
  type ChapterConsistencyResult,
  type ReferenceSummary,
  type ReferenceDetail,
  type ReferenceChapterItem,
  type ReferenceCharacterItem,
  type CreateFromReferenceRequest,
  listNovelJobs,
  getActiveNovelJob,
  getNovelJob,
  deleteNovelJob,
  parseReferenceStepsFromCheckpoint,
  type NovelJobItem
} from '../api/novel';
import { createNovelHub, getSharedNovelHub } from '../api/novelHub';

export interface NovelWorkflowStep {
  label: string;
  key: string;
  done: boolean;
}

export const useNovelStore = defineStore('novel', {
  state: () => ({
    // 项目列表
    projects: [] as NovelSummary[],
    projectsLoading: false,

    // 当前项目
    currentProject: null as NovelDetail | null,
    currentLoading: false,

    // 工作流步骤
    workflowSteps: [
      { label: '选择创建方式', key: 'upload', done: false },
      { label: '创作框架 & 大纲', key: 'parse', done: false },
      { label: '生成角色 & 关系图', key: 'characters', done: false },
      { label: '目录规划 & 正文创作', key: 'chapters', done: false }
    ] as NovelWorkflowStep[],

    // 参考库
    referenceProjects: [] as ReferenceSummary[],
    referencesLoading: false,
    currentReference: null as ReferenceDetail | null,
    referenceChapters: [] as ReferenceChapterItem[],
    referenceCharacters: [] as ReferenceCharacterItem[],
    isParsingReference: false,
    parseReferenceSteps: [] as Array<{ step: string; text: string }>,

    // 解析结果
    parseResult: null as ParseResult | null,
    frameworkResult: null as CreativeFrameworkResult | null,
    workflowLogs: [] as Array<{ step: string; text: string; level?: string; at: string }>,
    consistencyReports: {} as Record<string, ChapterConsistencyResult>,
    isParsing: false,
    isAnalyzing: false,

    // 角色
    characters: [] as NovelCharacterItem[],
    characterGraph: null as CharacterGraphData | null,
    isGeneratingCharacters: false,
    isReconcilingCharacters: false,

    // 章节
    chapters: [] as NovelChapterItem[],
    volumes: [] as NovelVolumeItem[],
    isGeneratingVolumes: false,
    isGeneratingChapters: false,
    generatingVolumeId: null as string | null,
    volumeChapterStreamOpen: false,

    // 内容
    chapterContents: {} as Record<string, NovelContentItem>,
    streamingChapterId: null as string | null,
    streamingText: '',
    aiStreamText: '',
    referenceAiOperation: '',
    /** 续跑时递增，用于重置模型交互框打字机状态 */
    referenceStreamKey: 0,
    currentJobId: null as string | null,
    jobs: [] as NovelJobItem[],
    isPublishing: false,
    publishResult: null as PublishResult | null,
    exports: [] as NovelExportResult[],

    // 书本管理
    bookProfile: null as NovelBookProfile | null,
    bookProfileLoading: false,

    // 错误
    error: ''
  }),

  getters: {
    currentStatusLabel: (state) => {
      const labels = ['初始', '已解析', '已生成角色', '已生成目录', '已完成'];
      return labels[state.currentProject?.status ?? 0] ?? '未知';
    },
    contentChapters: (state) => {
      return state.chapters
        .filter(c => c.status >= 1)
        .map(c => ({
          ...c,
          content: state.chapterContents[c.id]?.content
        }));
    },
    allContentGenerated: (state) => {
      return state.chapters.length > 0 && state.chapters.every(c => c.status >= 1);
    },
    activeJobs: (state) => state.jobs.filter(j => j.status === 0 || j.status === 1),
    pausedJobs: (state) => state.jobs.filter(j => j.status === 2 || j.status === 4 || j.status === 5),
    referenceParseJobs: (state) =>
      state.jobs.filter(j => j.jobType === 'reference_parse' && j.status !== 3 && j.status !== 5)
  },

  actions: {
    // ─── 项目列表 ──────────────────────────────────────

    async loadProjects() {
      this.projectsLoading = true;
      this.error = '';
      try {
        const result = await listNovels(1, 50);
        this.projects = result.items;
      } catch (e) {
        this.error = e instanceof Error ? e.message : '加载项目列表失败';
      } finally {
        this.projectsLoading = false;
      }
    },

    // ─── 创建项目 ──────────────────────────────────────

    async createProject(
      title: string,
      userDescription?: string,
      genre?: string,
      referenceFile?: File
    ) {
      this.currentLoading = true;
      this.error = '';
      try {
        const project = await createNovel(title, userDescription, genre, referenceFile);
        this.currentProject = project;
        this.resetWorkflow();
        this.workflowSteps[0].done = true;
        await this.loadProjects();
        return project;
      } catch (e) {
        this.error = e instanceof Error ? e.message : '创建项目失败';
        throw e;
      } finally {
        this.currentLoading = false;
      }
    },

    async createProjectFromBrief(
      title: string,
      overview: string,
      style: string,
      genre?: string,
      audienceGender = 3
    ) {
      this.currentLoading = true;
      this.error = '';
      try {
        const project = await createFromBrief({
          title,
          overview,
          style,
          genre,
          audienceGender
        });
        this.currentProject = project;
        this.resetWorkflow();
        this.workflowSteps[0].done = true;
        await this.loadProjects();
        return project;
      } catch (e) {
        this.error = getErrorMessage(e, '详情创建失败');
        throw e;
      } finally {
        this.currentLoading = false;
      }
    },

    async updateProjectAudience(id: string, audienceGender: number) {
      this.error = '';
      try {
        const novel = await updateNovelBook(id, { audienceGender });
        if (this.currentProject?.id === id) {
          this.currentProject = { ...this.currentProject, audienceGender: novel.audienceGender };
        }
        const idx = this.projects.findIndex(p => p.id === id);
        if (idx >= 0) {
          this.projects[idx] = { ...this.projects[idx], audienceGender: novel.audienceGender };
        }
        return novel;
      } catch (e) {
        this.error = getErrorMessage(e, '更新受众设置失败');
        throw e;
      }
    },

    async loadReferences() {
      this.referencesLoading = true;
      try {
        this.referenceProjects = await listReferences(1, 50);
      } catch (e) {
        this.error = getErrorMessage(e, '加载参考库失败');
      } finally {
        this.referencesLoading = false;
      }
    },

    async uploadReference(title: string, file: File) {
      this.currentLoading = true;
      this.error = '';
      try {
        const ref = await createReference(title, file);
        await this.loadReferences();
        return ref;
      } catch (e) {
        this.error = getErrorMessage(e, '上传参考库失败');
        throw e;
      } finally {
        this.currentLoading = false;
      }
    },

    async loadReferenceDetail(id: string) {
      this.error = '';
      try {
        this.currentReference = await getReference(id);
        if (this.currentReference.parseStatus >= 3) {
          this.referenceChapters = await getReferenceChapters(id);
          this.referenceCharacters = await getReferenceCharacters(id);
        }
      } catch (e) {
        this.error = getErrorMessage(e, '加载参考库详情失败');
      }
    },

    async runParseReference(referenceId: string, resumeJobId?: string) {
      this.isParsingReference = true;
      if (!resumeJobId) {
        this.parseReferenceSteps = [];
        this.aiStreamText = '';
      }
      this.error = '';
      this.currentJobId = resumeJobId ?? null;

      const hub = createNovelHub();
      this.bindJobStreamHandlers(hub);

      hub.on('AnalysisStep', (payload: { step: string; text: string; jobId?: string }) => {
        if (payload.step === 'ai_stream') return;
        if (payload.step) this.referenceAiOperation = payload.step;
        const last = this.parseReferenceSteps[this.parseReferenceSteps.length - 1];
        if (last?.step === payload.step && last.text === payload.text) return;
        this.parseReferenceSteps.push({ step: payload.step, text: payload.text });
        if (payload.jobId) this.currentJobId = payload.jobId;
      });

      const completed = new Promise<void>((resolve, reject) => {
        hub.on('AnalysisCompleted', () => resolve());
        hub.on('AnalysisFailed', (payload: { message: string }) => reject(new Error(payload.message)));
        hub.on('JobPaused', () => resolve());
      });

      try {
        await hub.start();
        await hub.invoke('ParseReferenceNovel', referenceId, resumeJobId ?? null);
        await completed;
        await this.loadReferences();
        await this.loadReferenceDetail(referenceId);
        await this.loadReferenceJobs();
      } catch (e) {
        this.error = getErrorMessage(e, '参考库解析失败');
      } finally {
        await hub.stop();
        this.isParsingReference = false;
      }
    },

    async resumeReferenceParse(jobId: string) {
      let job: NovelJobItem;
      try {
        job = await getNovelJob(jobId);
        this.upsertJob(job);
      } catch {
        return;
      }

      this.parseReferenceSteps = parseReferenceStepsFromCheckpoint(job.checkpointJson);
      this.aiStreamText = job.streamText ?? '';
      this.referenceAiOperation = job.currentStep ?? 'reference_parse';
      this.referenceStreamKey += 1;
      await this.runParseReference(job.novelId, jobId);
    },

    async deleteReferenceParseJob(jobId: string) {
      this.error = '';
      try {
        const job = this.jobs.find(j => j.id === jobId);
        if (job?.status === 1) {
          await this.pauseJobViaHub(jobId);
        }
        await deleteNovelJob(jobId);
        this.jobs = this.jobs.filter(j => j.id !== jobId);
        if (this.currentJobId === jobId) {
          this.currentJobId = null;
          this.isParsingReference = false;
        }
        if (this.parseReferenceSteps.length && job?.novelId === this.currentJobId) {
          this.parseReferenceSteps = [];
          this.aiStreamText = '';
        }
        await this.loadReferences();
        await this.loadReferenceJobs();
      } catch (e) {
        this.error = getErrorMessage(e, '删除解析任务失败');
      }
    },

    async runCreateFromReference(request: CreateFromReferenceRequest) {
      this.currentLoading = true;
      this.error = '';
      try {
        const result = await createFromReference(request);
        if (result.novelId) {
          await this.selectProject(result.novelId);
          this.frameworkResult = result;
          this.parseResult = {
            styleAnalysis: '',
            structureAnalysis: '',
            outlineMarkdown: result.outlineMarkdown,
            skillMarkdown: result.frameworkMarkdown,
            analysisMarkdown: ''
          };
          this.chapters = result.chapters;
          this.workflowSteps[0].done = true;
          this.workflowSteps[1].done = true;
          this.workflowSteps[2].done = true;
          this.workflowSteps[3].done = true;
        }
        return result;
      } catch (e) {
        this.error = getErrorMessage(e, '二创创建失败');
        throw e;
      } finally {
        this.currentLoading = false;
      }
    },

    async selectProject(id: string) {
      this.currentLoading = true;
      this.error = '';
      try {
        this.currentProject = await getNovel(id);
        this.syncWorkflowFromStatus();
        // 加载已有的关联数据
        if (this.currentProject.status >= 1) {
          // 大纲已生成
        }
        if (this.currentProject.status >= 2) {
          this.characters = await getCharacters(id);
          this.characterGraph = await getCharacterGraph(id);
        }
        if (this.currentProject.status >= 3) {
          try {
            this.volumes = await getVolumes(id);
          } catch { /* ignore */ }
          this.chapters = await getChapters(id);
          for (const ch of this.chapters) {
            if (ch.status >= 1) {
              try {
                const content = await getChapterContent(id, ch.id);
                this.chapterContents[ch.id] = content;
              } catch { /* ignore */ }
            }
          }
        }
        if (this.currentProject.status >= 4) {
          for (const ch of this.chapters) {
            if (ch.status >= 1 && !this.chapterContents[ch.id]) {
              try {
                const content = await getChapterContent(id, ch.id);
                this.chapterContents[ch.id] = content;
              } catch { /* ignore */ }
            }
          }
        }
        await this.loadJobs(id);
      } catch (e) {
        this.error = e instanceof Error ? e.message : '加载项目失败';
      } finally {
        this.currentLoading = false;
      }
    },

    async loadBookProfile(id: string) {
      this.bookProfileLoading = true;
      this.error = '';
      try {
        this.bookProfile = await getNovelBookProfile(id);
        return this.bookProfile;
      } catch (e) {
        this.error = e instanceof Error ? e.message : '加载书本资料失败';
        this.bookProfile = null;
      } finally {
        this.bookProfileLoading = false;
      }
    },

    async updateBookSerialStatus(id: string, serialStatus: number) {
      this.error = '';
      try {
        await updateNovelBook(id, { serialStatus });
        await this.loadProjects();
        if (this.bookProfile?.id === id) {
          this.bookProfile = { ...this.bookProfile, serialStatus };
        }
        if (this.currentProject?.id === id) {
          this.currentProject = { ...this.currentProject, serialStatus };
        }
      } catch (e) {
        this.error = e instanceof Error ? e.message : '更新连载状态失败';
        throw e;
      }
    },

    async updateBookPublishMark(id: string, publishMark: number) {
      this.error = '';
      try {
        await updateNovelBook(id, { publishMark });
        await this.loadProjects();
        if (this.bookProfile?.id === id) {
          this.bookProfile = { ...this.bookProfile, publishMark };
        }
        if (this.currentProject?.id === id) {
          this.currentProject = { ...this.currentProject, publishMark };
        }
      } catch (e) {
        this.error = e instanceof Error ? e.message : '更新发布标记失败';
        throw e;
      }
    },

    async deleteProject(id: string) {
      this.error = '';
      try {
        await deleteNovel(id);
        if (this.currentProject?.id === id) {
          this.currentProject = null;
          this.resetWorkflow();
        }
        await this.loadProjects();
      } catch (e) {
        this.error = e instanceof Error ? e.message : '删除项目失败';
        throw e;
      }
    },

    async deleteProjects(ids: string[]): Promise<{ success: number; failed: number }> {
      if (!ids.length) return { success: 0, failed: 0 };
      this.error = '';
      let success = 0;
      let failed = 0;
      const deletedCurrent = this.currentProject && ids.includes(this.currentProject.id);
      for (const id of ids) {
        try {
          await deleteNovel(id);
          success += 1;
        } catch (e) {
          failed += 1;
          this.error = e instanceof Error ? e.message : '删除项目失败';
        }
      }
      if (deletedCurrent) {
        this.currentProject = null;
        this.resetWorkflow();
      }
      await this.loadProjects();
      return { success, failed };
    },

    addWorkflowLog(step: string, text: string, level = 'info') {
      this.workflowLogs.push({ step, text, level, at: new Date().toLocaleTimeString() });
      if (this.workflowLogs.length > 300) this.workflowLogs.shift();
    },

    async loadJobs(novelId?: string) {
      try {
        this.jobs = await listNovelJobs(novelId ?? this.currentProject?.id);
      } catch {
        /* ignore */
      }
    },

    async loadReferenceJobs() {
      try {
        this.jobs = await listNovelJobs();
      } catch {
        /* ignore */
      }
    },

    referenceTitleForJob(job: NovelJobItem) {
      return this.referenceProjects.find(r => r.id === job.novelId)?.title ?? job.novelId.slice(0, 8);
    },

    buildReferenceParseProgressPreview() {
      const recent = this.parseReferenceSteps.slice(-10);
      if (recent.length === 0) {
        return '⏳ 解析任务已启动，等待模型响应...\n';
      }
      return recent.map(step => step.text).join('\n') + '\n';
    },

    upsertJob(job: Partial<NovelJobItem> & { id: string }) {
      const idx = this.jobs.findIndex(j => j.id === job.id);
      if (idx >= 0) {
        this.jobs[idx] = { ...this.jobs[idx], ...job };
      } else {
        this.jobs.unshift(job as NovelJobItem);
      }
    },

    bindJobStreamHandlers(hub: ReturnType<typeof createNovelHub>) {
      hub.off('AiStreamChunk');
      hub.off('JobStarted');
      hub.off('JobPaused');
      hub.off('JobCancelled');

      hub.on('JobStarted', (p: { jobId: string; jobType: string; novelId: string; streamText?: string }) => {
        this.currentJobId = p.jobId;
        const restored = p.streamText ?? '';
        // 续跑时保留已恢复的流文本，避免 JobStarted 用空值覆盖
        if (restored.length >= this.aiStreamText.length) {
          this.aiStreamText = restored;
        }
        this.upsertJob({ id: p.jobId, jobType: p.jobType, novelId: p.novelId, status: 1, progress: 0 });
      });

      hub.on('AiStreamChunk', (p: { jobId: string; operation?: string; text?: string; done?: boolean; Operation?: string; Text?: string; Done?: boolean }) => {
        const operation = p.operation ?? p.Operation ?? '';
        const text = p.text ?? p.Text ?? '';
        const done = p.done ?? p.Done ?? false;
        if (operation) this.referenceAiOperation = operation;
        if (!done && text) {
          this.aiStreamText += text;
          this.streamingText += text;
          const job = this.jobs.find(j => j.id === p.jobId);
          if (job) {
            job.streamText = (job.streamText ?? '') + text;
            job.status = 1;
          }
        }
      });

      hub.on('JobPaused', (p: { jobId: string }) => {
        this.upsertJob({ id: p.jobId, status: 2 });
        this.addWorkflowLog('job', '任务已暂停，可稍后继续', 'warn');
      });

      hub.on('JobCancelled', (p: { jobId: string }) => {
        this.upsertJob({ id: p.jobId, status: 5 });
      });
    },

    async pauseJobViaHub(jobId: string) {
      const hub = await getSharedNovelHub();
      await hub.invoke('PauseJob', jobId);
      await this.loadJobs();
    },

    async resumeJobViaHub(jobId: string) {
      const hub = await getSharedNovelHub();
      this.bindJobStreamHandlers(hub);
      await hub.invoke('ResumeJob', jobId);
      await this.loadJobs();
    },

    async cancelJobViaHub(jobId: string) {
      const hub = await getSharedNovelHub();
      await hub.invoke('CancelJob', jobId);
      await this.loadJobs();
    },

    async deleteJobViaHub(jobId: string) {
      this.error = '';
      try {
        const job = this.jobs.find(j => j.id === jobId);
        if (job?.status === 1) {
          await this.pauseJobViaHub(jobId);
        }
        await deleteNovelJob(jobId);
        this.jobs = this.jobs.filter(j => j.id !== jobId);
        if (this.currentJobId === jobId) {
          this.currentJobId = null;
        }
        await this.loadJobs(this.currentProject?.id);
      } catch (e) {
        this.error = getErrorMessage(e, '删除任务失败');
        throw e;
      }
    },

    async refreshCharacters() {
      if (!this.currentProject) return;
      const [characters, graph] = await Promise.all([
        getCharacters(this.currentProject.id),
        getCharacterGraph(this.currentProject.id)
      ]);
      this.characters = characters;
      this.characterGraph = graph;
    },

    async runReconcileCharactersFromContent(chapterIds?: string[]) {
      if (!this.currentProject) return null;
      this.isReconcilingCharacters = true;
      this.error = '';
      this.addWorkflowLog('characters', '$ character.reconcile-from-content', 'info');
      try {
        const result = await reconcileCharactersFromContent(this.currentProject.id, chapterIds);
        this.characters = result.characters;
        this.characterGraph = await getCharacterGraph(this.currentProject.id);
        const summary = `分析 ${result.analyzedChapterCount} 章：新增 ${result.addedCount}，更新 ${result.updatedCount}，移除 ${result.removedCount}`;
        this.addWorkflowLog('characters', summary, 'success');
        if (result.removedNames.length > 0) {
          this.addWorkflowLog('characters', `移除：${result.removedNames.join('、')}`, 'info');
        }
        if (result.addedNames.length > 0) {
          this.addWorkflowLog('characters', `新增：${result.addedNames.join('、')}`, 'info');
        }
        return result;
      } catch (e) {
        this.error = getErrorMessage(e, '从正文更新人物库失败');
        this.addWorkflowLog('characters', this.error, 'error');
        throw e;
      } finally {
        this.isReconcilingCharacters = false;
      }
    },

    async refreshChapters() {
      if (!this.currentProject || this.currentProject.status < 3) return;
      this.chapters = await getChapters(this.currentProject.id);
    },

    async runGenerateFramework(creativeBrief: string, chapterCount = 20, wordCountPerChapter = 3000) {
      if (!this.currentProject) return;
      this.isGeneratingChapters = true;
      this.error = '';
      this.aiStreamText = '';
      this.streamingText = '';
      this.addWorkflowLog('framework', '$ framework.start (streaming)', 'info');

      const hub = await getSharedNovelHub();
      this.bindJobStreamHandlers(hub);

      let rejectCompleted: (reason?: unknown) => void;
      let cleanupHandlers = () => {};

      const completed = new Promise<void>((resolve, reject) => {
        rejectCompleted = reject;
        const cleanup = () => {
          hub.off('FrameworkCompleted', onCompleted);
          hub.off('WorkflowFailed', onFailed);
          hub.off('JobPaused', onPaused);
        };
        cleanupHandlers = cleanup;

        const onCompleted = async () => {
          cleanup();
          await this.selectProject(this.currentProject!.id);
          this.workflowSteps[1].done = true;
          this.workflowSteps[2].done = true;
          this.workflowSteps[3].done = true;
          this.addWorkflowLog('framework', '$ framework.completed', 'success');
          resolve();
        };
        const onFailed = (p: { message: string }) => {
          cleanup();
          reject(new Error(p.message));
        };
        const onPaused = () => {
          cleanup();
          resolve();
        };
        hub.on('FrameworkCompleted', onCompleted);
        hub.on('WorkflowFailed', onFailed);
        hub.on('JobPaused', onPaused);
      });

      try {
        hub.invoke(
          'GenerateCreativeFramework',
          this.currentProject.id,
          creativeBrief,
          chapterCount,
          wordCountPerChapter,
          null
        ).catch((e) => {
          cleanupHandlers();
          rejectCompleted(e instanceof Error ? e : new Error(String(e)));
        });
        await completed;
        await this.loadJobs(this.currentProject.id);
      } catch (e) {
        this.error = getErrorMessage(e, '生成创作框架失败');
        this.addWorkflowLog('framework', this.error, 'error');
      } finally {
        this.isGeneratingChapters = false;
        this.aiStreamText = '';
      }
    },

    // ─── 解析 ──────────────────────────────────────────

    async runParse() {
      if (!this.currentProject) return;
      this.isParsing = true;
      this.error = '';
      try {
        this.parseResult = await parseNovel(this.currentProject.id);
        this.workflowSteps[1].done = true;
        await this.selectProject(this.currentProject.id);
      } catch (e) {
        this.error = e instanceof Error ? e.message : '解析失败';
      } finally {
        this.isParsing = false;
      }
    },

    // ─── 角色 ──────────────────────────────────────────

    async runGenerateCharacters() {
      if (!this.currentProject) return;
      this.isGeneratingCharacters = true;
      this.error = '';
      this.aiStreamText = '';
      this.streamingText = '';
      this.characters = [];
      this.characterGraph = null;
      this.addWorkflowLog('characters', '$ character.start (streaming)', 'info');

      const hub = await getSharedNovelHub();
      this.bindJobStreamHandlers(hub);

      let rejectCompleted: (reason?: unknown) => void;
      let cleanupHandlers = () => {};

      const completed = new Promise<void>((resolve, reject) => {
        rejectCompleted = reject;
        const cleanup = () => {
          hub.off('CharactersCompleted', onCompleted);
          hub.off('WorkflowFailed', onFailed);
          hub.off('JobPaused', onPaused);
        };
        cleanupHandlers = cleanup;

        const onCompleted = async () => {
          cleanup();
          await this.refreshCharacters();
          this.workflowSteps[2].done = true;
          this.currentProject = await getNovel(this.currentProject!.id);
          this.addWorkflowLog('characters', '$ character.completed', 'success');
          resolve();
        };
        const onFailed = (p: { message: string }) => {
          cleanup();
          reject(new Error(p.message));
        };
        const onPaused = () => {
          cleanup();
          resolve();
        };
        hub.on('CharactersCompleted', onCompleted);
        hub.on('WorkflowFailed', (p: { message: string }) => onFailed(p));
        hub.on('JobPaused', onPaused);
      });

      try {
        hub.invoke('GenerateCharacters', this.currentProject.id, null).catch((e) => {
          cleanupHandlers();
          rejectCompleted(e instanceof Error ? e : new Error(String(e)));
        });
        await completed;
        await this.loadJobs(this.currentProject.id);
      } catch (e) {
        this.error = getErrorMessage(e, '生成角色失败');
        this.addWorkflowLog('characters', this.error, 'error');
      } finally {
        this.isGeneratingCharacters = false;
      }
    },

    async saveCharacterEdits(
      characters: Array<{
        id?: string;
        name: string;
        alias: string;
        role: string;
        description: string;
        personality: string;
        backstory: string;
        appearance: string;
        goal: string;
        sortOrder: number;
      }>
    ) {
      if (!this.currentProject) return;
      this.error = '';
      try {
        this.characters = await saveCharacters(this.currentProject.id, characters);
        this.characterGraph = await getCharacterGraph(this.currentProject.id);
      } catch (e) {
        this.error = getErrorMessage(e, '保存角色失败');
        throw e;
      }
    },

    // ─── 章节 ──────────────────────────────────────────

    async runGenerateChapters(chapterCount = 20, wordCountPerChapter = 3000) {
      if (!this.currentProject) return;
      this.isGeneratingChapters = true;
      this.error = '';
      try {
        this.chapters = await generateChapters(this.currentProject.id, chapterCount, wordCountPerChapter);
        this.workflowSteps[3].done = true;
        await this.selectProject(this.currentProject.id);
      } catch (e) {
        this.error = getErrorMessage(e, '生成章节失败');
      } finally {
        this.isGeneratingChapters = false;
      }
    },

    async runGenerateVolumes(totalChapterCount = 1200, chaptersPerVolume = 100, wordCountPerChapter = 10000) {
      if (!this.currentProject) return;
      this.isGeneratingVolumes = true;
      this.error = '';
      this.addWorkflowLog('volume-plan', `生成分卷规划：${totalChapterCount}章，每卷${chaptersPerVolume}章，每章不少于${wordCountPerChapter}字`, 'info');
      try {
        this.volumes = await generateVolumes(this.currentProject.id, totalChapterCount, chaptersPerVolume, wordCountPerChapter);
        this.workflowSteps[3].done = true;
        this.addWorkflowLog('volume-plan', `分卷规划完成：${this.volumes.length}卷`, 'success');
        await this.selectProject(this.currentProject.id);
      } catch (e) {
        this.error = getErrorMessage(e, '生成分卷规划失败');
        this.addWorkflowLog('volume-plan', this.error, 'error');
      } finally {
        this.isGeneratingVolumes = false;
      }
    },

    async runGenerateVolumeChapters(volumeId: string, wordCountPerChapter = 10000) {
      if (!this.currentProject) return { added: 0, total: 0, expected: 0 };
      this.isGeneratingChapters = true;
      this.generatingVolumeId = volumeId;
      this.volumeChapterStreamOpen = true;
      this.error = '';
      this.aiStreamText = '';
      this.streamingText = '';

      const volume = this.volumes.find(v => v.id === volumeId);
      const beforeCount = this.chapters.filter(
        ch => volume && ch.chapterNumber >= volume.chapterStart && ch.chapterNumber <= volume.chapterEnd
      ).length;
      const expected = volume ? volume.chapterEnd - volume.chapterStart + 1 : 0;
      this.addWorkflowLog(
        'volume-chapters',
        `细化${volume?.name ?? '当前卷'}章节目录（已有 ${beforeCount}/${expected} 章）`,
        'info'
      );

      const hub = await getSharedNovelHub();
      this.bindJobStreamHandlers(hub);
      hub.onclose(async () => {
        if (!this.currentProject || !this.volumeChapterStreamOpen) return;
        try {
          this.chapters = await getChapters(this.currentProject.id);
          this.aiStreamText += '\n\n[连接中断] 已尝试同步最新章节目录。若仍有缺章，请再次点击「补全章节目录」。\n';
        } catch {
          /* ignore */
        }
      });

      let addedTotal = 0;
      let rejectCompleted: (reason?: unknown) => void;
      let cleanupHandlers = () => {};

      const completed = new Promise<{ added: number; total: number; expected: number }>((resolve, reject) => {
        rejectCompleted = reject;
        const cleanup = () => {
          hub.off('VolumeChaptersBatchCompleted', onBatch);
          hub.off('VolumeChaptersCompleted', onCompleted);
          hub.off('WorkflowFailed', onFailed);
          hub.off('JobPaused', onPaused);
        };
        cleanupHandlers = cleanup;

        const mergeChapters = (items: NovelChapterItem[]) => {
          if (!items.length) return;
          const byId = new Map(this.chapters.map(c => [c.id, c]));
          let added = 0;
          for (const item of items) {
            if (byId.has(item.id)) {
              byId.set(item.id, { ...byId.get(item.id)!, ...item });
            } else {
              byId.set(item.id, item);
              added++;
            }
          }
          if (added) addedTotal += added;
          this.chapters = [...byId.values()].sort((a, b) => a.chapterNumber - b.chapterNumber);
        };

        const onBatch = (p: { chapters: NovelChapterItem[] }) => {
          mergeChapters(p.chapters ?? []);
        };

        const onCompleted = async () => {
          cleanup();
          if (volume) {
            await this.loadVolumes(this.currentProject!.id);
            this.chapters = await getChapters(this.currentProject!.id);
          }
          const afterCount = this.chapters.filter(
            ch => volume && ch.chapterNumber >= volume.chapterStart && ch.chapterNumber <= volume.chapterEnd
          ).length;
          this.aiStreamText += `\n\n[完成] 本卷目录补全结束，本次新增 ${addedTotal} 章，本卷共 ${afterCount}/${expected} 章。\n`;
          this.addWorkflowLog(
            'volume-chapters',
            `${volume?.name ?? '当前卷'}目录更新：新增 ${addedTotal} 章，本卷共 ${afterCount}/${expected} 章`,
            'success'
          );
          resolve({ added: addedTotal, total: afterCount, expected });
        };

        const onFailed = (p: { message: string }) => {
          cleanup();
          reject(new Error(p.message));
        };
        const onPaused = () => {
          cleanup();
          resolve({ added: addedTotal, total: beforeCount + addedTotal, expected });
        };

        hub.on('VolumeChaptersBatchCompleted', onBatch);
        hub.on('VolumeChaptersCompleted', onCompleted);
        hub.on('WorkflowFailed', (p: { step?: string; message: string }) => {
          if (!p.step || p.step === 'volume_chapters') onFailed(p);
        });
        hub.on('JobPaused', onPaused);
      });

      try {
        hub.invoke('GenerateVolumeChapters', this.currentProject.id, volumeId, wordCountPerChapter, null).catch((e) => {
          cleanupHandlers();
          rejectCompleted(e instanceof Error ? e : new Error(String(e)));
        });
        return await completed;
      } catch (e) {
        this.error = getErrorMessage(e, '生成本卷章节失败');
        this.addWorkflowLog('volume-chapters', this.error, 'error');
        if (this.aiStreamText) {
          this.aiStreamText += `\n\n[错误] ${this.error}\n`;
        }
        throw e;
      } finally {
        this.isGeneratingChapters = false;
        this.generatingVolumeId = null;
        if (this.currentProject) {
          await this.loadJobs(this.currentProject.id);
        }
      }
    },

    async deleteChapter(chapterId: string) {
      if (!this.currentProject) return;
      this.error = '';
      try {
        await deleteNovelChapter(this.currentProject.id, chapterId);
        this.chapters = this.chapters.filter(c => c.id !== chapterId);
        delete this.chapterContents[chapterId];
        this.volumes = await getVolumes(this.currentProject.id);
        this.addWorkflowLog('volume-chapters', '已删除章节目录', 'warn');
      } catch (e) {
        this.error = getErrorMessage(e, '删除章节失败');
        throw e;
      }
    },

    async renormalizeVolumeChapters(volumeId: string) {
      if (!this.currentProject) return [];
      this.error = '';
      try {
        const updated = await renormalizeVolumeChapters(this.currentProject.id, volumeId);
        const updatedById = new Map(updated.map(c => [c.id, c]));
        this.chapters = this.chapters.map(c => updatedById.get(c.id) ?? c);
        this.addWorkflowLog('volume-chapters', '已修复本卷章标题', 'success');
        return updated;
      } catch (e) {
        this.error = getErrorMessage(e, '修复章标题失败');
        throw e;
      }
    },

    async loadVolumes(novelId: string) {
      try {
        this.volumes = await getVolumes(novelId);
      } catch {
        /* ignore */
      }
    },

    // ─── 正文 ──────────────────────────────────────────

    setStreamingChapter(chapterId: string, text: string) {
      this.streamingChapterId = chapterId;
      this.streamingText = text;
    },

    appendStreamingChunk(chunk: string) {
      this.streamingText += chunk;
    },

    finishStreaming(chapterId: string, contentText?: string) {
      const finalText = contentText ?? this.streamingText;
      if (this.currentProject) {
        const chapter = this.chapters.find(c => c.id === chapterId);
        const content: NovelContentItem = {
          chapterId,
          chapterNumber: chapter?.chapterNumber ?? 0,
          title: chapter?.title,
          content: finalText
        };
        this.chapterContents[chapterId] = content;
        if (chapter) chapter.status = 1;
      }
      this.streamingChapterId = null;
      this.streamingText = '';
    },

    async loadChapterContent(chapterId: string) {
      if (!this.currentProject) return;
      try {
        const content = await getChapterContent(this.currentProject.id, chapterId);
        this.chapterContents[chapterId] = content;
      } catch { /* ignore */ }
    },

    logConsistencyReport(chapterId: string, result: ChapterConsistencyResult, context: 'check' | 'polish') {
      const chapter = this.chapters.find(c => c.id === chapterId);
      const label = chapter ? `第${chapter.chapterNumber}章` : chapterId.slice(0, 8);
      const status = result.passed ? '通过' : '需修正';
      this.addWorkflowLog(
        context,
        `${label} 一致性检查报告（${status}）：\n${result.reportMarkdown}`,
        result.passed ? 'success' : 'warn'
      );
    },

    async runConsistencyCheck(chapterId: string) {
      if (!this.currentProject) return;
      this.error = '';
      const chapter = this.chapters.find(c => c.id === chapterId);
      const label = chapter ? `第${chapter.chapterNumber}章` : chapterId.slice(0, 8);
      this.addWorkflowLog('check', `检查 ${label} 的世界观/角色一致性...`, 'think');
      try {
        const result = await checkChapterConsistency(this.currentProject.id, chapterId);
        this.consistencyReports[chapterId] = result;
        this.logConsistencyReport(chapterId, result, 'check');
        return result;
      } catch (e) {
        this.error = e instanceof Error ? e.message : '一致性检查失败';
        this.addWorkflowLog('check', this.error, 'error');
      }
    },

    async runConsistencyCheckChapters(chapterIds: string[]) {
      if (!this.currentProject || !chapterIds.length) return { success: 0, failed: 0 };

      const targets = chapterIds
        .map(id => this.chapters.find(c => c.id === id))
        .filter((c): c is NovelChapterItem => !!c && c.status >= 1)
        .sort((a, b) => a.chapterNumber - b.chapterNumber);

      if (!targets.length) return { success: 0, failed: 0 };

      this.error = '';
      this.addWorkflowLog('check', `开始批量一致性检查 ${targets.length} 章...`, 'info');

      let success = 0;
      let failed = 0;

      try {
        const results = await checkConsistencyChaptersViaHub(this.currentProject.id, targets.map(c => c.id), {
          onProgress: p => {
            if (p.currentIndex != null && p.totalChapters != null) {
              this.addWorkflowLog(
                'check',
                `第 ${p.currentIndex}/${p.totalChapters} 章${p.chapterNumber != null ? `（第${p.chapterNumber}章）` : ''}：${p.phase}`,
                'think'
              );
            }
          },
          onChapterDone: p => {
            this.consistencyReports[p.chapterId] = p.result;
            this.logConsistencyReport(p.chapterId, p.result, 'check');
            success += 1;
          }
        });
        failed = Math.max(0, targets.length - results.length);
        this.addWorkflowLog(
          'check',
          `批量一致性检查完成：${results.length} 章${failed ? `，未完成 ${failed} 章` : ''}`,
          failed ? 'warn' : 'success'
        );
      } catch (e) {
        failed = targets.length - success;
        this.error = e instanceof Error ? e.message : '批量一致性检查失败';
        this.addWorkflowLog('check', this.error, 'error');
      }

      return { success, failed };
    },

    async runPolishChapter(chapterId: string, minWordCount?: number, polishInstruction?: string) {
      if (!this.currentProject) return;
      this.error = '';
      const chapter = this.chapters.find(c => c.id === chapterId);
      const label = chapter ? `第${chapter.chapterNumber}章` : chapterId.slice(0, 8);
      this.addWorkflowLog('polish', `润色 ${label}，去除 AI 味...`, 'info');
      try {
        const result = await polishChapter(this.currentProject.id, chapterId, minWordCount, polishInstruction);
        this.chapterContents[chapterId] = {
          chapterId,
          chapterNumber: chapter?.chapterNumber ?? 0,
          title: chapter?.title,
          content: result.content,
          tokenCount: Math.round(result.wordCount / 2),
          aiModel: 'deepseek-r1:8b'
        };
        const passed = !result.reportMarkdown.includes('需修正') && !result.reportMarkdown.includes('不通过');
        const consistencyResult: ChapterConsistencyResult = { passed, reportMarkdown: result.reportMarkdown };
        this.consistencyReports[chapterId] = consistencyResult;
        if (chapter) chapter.status = 2;
        this.addWorkflowLog('polish', `${label} 润色完成，当前约 ${result.wordCount} 字`, 'success');
        this.logConsistencyReport(chapterId, consistencyResult, 'polish');
        return result;
      } catch (e) {
        this.error = e instanceof Error ? e.message : '章节润色失败';
        this.addWorkflowLog('polish', `${label} 润色失败：${this.error}`, 'error');
      }
    },

    async runPolishChapters(chapterIds: string[], minWordCount?: number, polishInstruction?: string) {
      if (!this.currentProject || !chapterIds.length) return { success: 0, failed: 0 };

      const targets = chapterIds
        .map(id => this.chapters.find(c => c.id === id))
        .filter((c): c is NovelChapterItem => !!c && c.status >= 1)
        .sort((a, b) => a.chapterNumber - b.chapterNumber);

      if (!targets.length) return { success: 0, failed: 0 };

      this.error = '';
      this.addWorkflowLog('polish', `开始批量润色 ${targets.length} 章...`, 'info');

      let success = 0;
      let failed = 0;
      for (const chapter of targets) {
        const result = await this.runPolishChapter(chapter.id, minWordCount, polishInstruction);
        if (result) success += 1;
        else failed += 1;
      }

      this.addWorkflowLog(
        'polish',
        `批量润色完成：成功 ${success} 章${failed ? `，失败 ${failed} 章` : ''}`,
        failed ? 'warn' : 'success'
      );
      return { success, failed };
    },

    // ─── 发布 ──────────────────────────────────────────

    async runPublish() {
      if (!this.currentProject) return;
      this.isPublishing = true;
      this.error = '';
      try {
        this.publishResult = await publishNovel(this.currentProject.id);
        await this.selectProject(this.currentProject.id);
      } catch (e) {
        this.error = e instanceof Error ? e.message : '发布失败';
      } finally {
        this.isPublishing = false;
      }
    },

    async runGenerateVolumeSkill(volumeId: string) {
      if (!this.currentProject) return;
      this.error = '';
      this.addWorkflowLog('volume-skill', '生成卷级 SKILL...', 'info');
      try {
        const skill = await generateVolumeSkill(this.currentProject.id, volumeId);
        const volume = this.volumes.find(v => v.id === volumeId);
        if (volume) {
          volume.volumeSkill = skill;
          volume.status = 2;
        }
        this.addWorkflowLog('volume-skill', '卷级 SKILL 生成完成', 'success');
        return skill;
      } catch (e) {
        this.error = getErrorMessage(e, '生成卷级 SKILL 失败');
        this.addWorkflowLog('volume-skill', this.error, 'error');
      }
    },

    async runExport(format: 'markdown' | 'txt') {
      if (!this.currentProject) return;
      this.error = '';
      try {
        const result = await exportNovel(this.currentProject.id, format);
        this.exports = [result, ...this.exports];
        const blob = await downloadNovelExport(this.currentProject.id, result.id);
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = result.fileName;
        a.click();
        URL.revokeObjectURL(url);
        this.addWorkflowLog('export', `已导出：${result.fileName} → ${result.filePath}`, 'success');
        return result;
      } catch (e) {
        this.error = getErrorMessage(e, '导出失败');
        this.addWorkflowLog('export', this.error, 'error');
      }
    },

    // ─── 辅助 ──────────────────────────────────────────

    resetWorkflow() {
      this.workflowSteps.forEach(s => (s.done = false));
      this.parseResult = null;
      this.frameworkResult = null;
      this.workflowLogs = [];
      this.consistencyReports = {};
      this.characters = [];
      this.characterGraph = null;
      this.chapters = [];
      this.volumes = [];
      this.chapterContents = {};
      this.streamingChapterId = null;
      this.streamingText = '';
      this.publishResult = null;
      this.exports = [];
      this.error = '';
    },

    syncWorkflowFromStatus() {
      const status = this.currentProject?.status ?? 0;
      const hasReference = !!this.currentProject?.sourceReferenceId;
      const isBriefCreate = !this.currentProject?.referenceFileName && !hasReference;
      this.workflowSteps[0].done = true;
      this.workflowSteps[1].done = status >= 1 || (hasReference && status >= 3);
      this.workflowSteps[2].done = status >= 2 || (hasReference && status >= 3);
      this.workflowSteps[3].done = status >= 3;
      if (isBriefCreate && status === 0) {
        this.workflowSteps[1].done = false;
      }
    }
  }
});
