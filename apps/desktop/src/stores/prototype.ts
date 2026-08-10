import { defineStore } from 'pinia';
import { computed, ref } from 'vue';
import {
  confirmPrototypePlan,
  createPrototypeProject,
  deletePrototypeProject,
  generatePrototype,
  getPrototypeGeneration,
  getPrototypeProject,
  listPrototypeProjects,
  parsePlan,
  parseScreens,
  PrototypeGenerationMode,
  PrototypeGenerationStatus,
  resumePrototypeScreens,
  updatePrototypePlan,
  updatePrototypeProject,
  type PrototypeEventItem,
  type PrototypeGenerationDetail,
  type PrototypeGenerationSummary,
  type PrototypePlanDocument,
  type PrototypeProjectDetail,
  type PrototypeProjectSummary,
  type PrototypeScreenItem
} from '../api/prototype';
import { getErrorMessage } from '../api/http';

export const usePrototypeStore = defineStore('prototype', () => {
  const projects = ref<PrototypeProjectSummary[]>([]);
  const projectsLoading = ref(false);
  const currentProject = ref<PrototypeProjectDetail | null>(null);
  const currentGeneration = ref<PrototypeGenerationDetail | null>(null);
  const activeGeneration = ref<PrototypeGenerationSummary | null>(null);
  const liveEvents = ref<PrototypeEventItem[]>([]);
  const streamBuffer = ref('');
  const error = ref('');
  const generating = ref(false);
  const activeScreenKey = ref<string | null>(null);

  const plan = computed<PrototypePlanDocument | null>(() =>
    parsePlan(currentGeneration.value?.planJson)
  );

  const screens = computed<PrototypeScreenItem[]>(() =>
    parseScreens(currentGeneration.value?.screensJson)
  );

  function composeScreenDocument(screen: PrototypeScreenItem): string {
    if (screen.fullDocument?.trim()) return screen.fullDocument.trim();
    const html = screen.html?.trim();
    if (!html) return '';
    const css = screen.css?.trim();
    if (css) {
      return `<!DOCTYPE html><html lang="zh-CN"><head><meta charset="utf-8"><style>${css}</style></head><body>${html}</body></html>`;
    }
    if (html.includes('<html') || html.includes('<!DOCTYPE')) return html;
    return `<!DOCTYPE html><html lang="zh-CN"><head><meta charset="utf-8"></head><body>${html}</body></html>`;
  }

  const previewDocument = computed(() => {
    const list = screens.value;
    if (list.length) {
      const key = activeScreenKey.value;
      const hit =
        (key ? list.find(s => s.key === key) : null) ||
        list.find(s => s.status === 'completed' && (s.fullDocument || s.html)) ||
        list.find(s => s.fullDocument || s.html);
      const doc = hit ? composeScreenDocument(hit) : '';
      if (doc) return doc;
    }
    const gen = currentGeneration.value;
    if (gen?.fullDocument?.trim()) return gen.fullDocument.trim();
    if (gen?.html?.trim()) {
      return composeScreenDocument({
        key: 'main',
        title: '主界面',
        status: 'completed',
        html: gen.html,
        css: gen.css
      });
    }
    return '';
  });

  const analysisText = computed(() => currentGeneration.value?.analysisText?.trim() || '');

  const awaitingConfirm = computed(
    () => currentGeneration.value?.status === PrototypeGenerationStatus.AwaitingConfirm
  );

  async function loadProjects() {
    projectsLoading.value = true;
    error.value = '';
    try {
      projects.value = await listPrototypeProjects();
    } catch (e) {
      error.value = getErrorMessage(e, '加载 UI 原型项目失败');
    } finally {
      projectsLoading.value = false;
    }
  }

  async function openProject(projectId: string) {
    error.value = '';
    try {
      currentProject.value = await getPrototypeProject(projectId);
      const latest = currentProject.value.generations[0];
      if (latest) {
        await selectGeneration(latest.id);
      } else {
        currentGeneration.value = null;
        liveEvents.value = [];
        streamBuffer.value = '';
        activeGeneration.value = null;
        activeScreenKey.value = null;
      }
    } catch (e) {
      error.value = getErrorMessage(e, '加载项目失败');
    }
  }

  function syncActiveScreen(detail: PrototypeGenerationDetail) {
    const list = parseScreens(detail.screensJson);
    if (!list.length) {
      activeScreenKey.value = null;
      return;
    }
    if (activeScreenKey.value && list.some(s => s.key === activeScreenKey.value)) return;
    const completed = list.find(s => s.status === 'completed' && (s.fullDocument || s.html));
    activeScreenKey.value = completed?.key ?? list[0].key;
  }

  async function selectGeneration(generationId: string) {
    error.value = '';
    try {
      currentGeneration.value = await getPrototypeGeneration(generationId);
      syncActiveScreen(currentGeneration.value);
      liveEvents.value = [...(currentGeneration.value.events ?? [])];
      streamBuffer.value = liveEvents.value
        .filter(e => e.kind === 'chunk')
        .map(e => e.message)
        .join('');
      const status = currentGeneration.value.status;
      if (
        status === PrototypeGenerationStatus.Pending ||
        status === PrototypeGenerationStatus.Running
      ) {
        activeGeneration.value = {
          id: currentGeneration.value.id,
          projectId: currentGeneration.value.projectId,
          status: currentGeneration.value.status,
          progress: currentGeneration.value.progress,
          currentStep: currentGeneration.value.currentStep,
          modelName: currentGeneration.value.modelName,
          errorMessage: currentGeneration.value.errorMessage,
          mode: currentGeneration.value.mode,
          createdAt: currentGeneration.value.createdAt,
          completedAt: currentGeneration.value.completedAt
        };
        generating.value = true;
      } else if (status === PrototypeGenerationStatus.AwaitingConfirm) {
        activeGeneration.value = null;
        generating.value = false;
      } else {
        activeGeneration.value = null;
        generating.value = false;
      }
    } catch (e) {
      error.value = getErrorMessage(e, '加载生成记录失败');
    }
  }

  async function createProject(idea: string, title?: string) {
    error.value = '';
    const project = await createPrototypeProject({ idea, title });
    await loadProjects();
    await openProject(project.id);
    return project;
  }

  async function saveIdea(idea: string, title?: string) {
    if (!currentProject.value) return;
    currentProject.value = await updatePrototypeProject(currentProject.value.id, {
      idea,
      title
    });
    await loadProjects();
  }

  async function removeProject(projectId: string) {
    await deletePrototypeProject(projectId);
    if (currentProject.value?.id === projectId) {
      resetWorkspace();
    }
    await loadProjects();
  }

  async function startGenerate(
    idea?: string,
    mode: string = PrototypeGenerationMode.Suite,
    skillId?: string | null
  ) {
    if (!currentProject.value) throw new Error('请先创建或选择项目');
    error.value = '';
    generating.value = true;
    liveEvents.value = [];
    streamBuffer.value = '';
    activeScreenKey.value = null;
    try {
      const summary = await generatePrototype(currentProject.value.id, { idea, mode, skillId });
      activeGeneration.value = summary;
      if (idea?.trim() && currentProject.value) {
        currentProject.value = {
          ...currentProject.value,
          idea: idea.trim()
        };
      }
      return summary;
    } catch (e) {
      generating.value = false;
      activeGeneration.value = null;
      error.value = getErrorMessage(e, '启动生成失败');
      throw e;
    }
  }

  async function confirmPlan(payload: {
    approved: boolean;
    answers?: { questionId: string; answer: string }[];
    extraNote?: string;
  }) {
    if (!currentGeneration.value) throw new Error('没有待确认的规划');
    error.value = '';
    const detail = await confirmPrototypePlan(currentGeneration.value.id, payload);
    currentGeneration.value = detail;
    syncActiveScreen(detail);
    if (payload.approved) {
      generating.value = true;
      activeGeneration.value = {
        id: detail.id,
        projectId: detail.projectId,
        status: detail.status,
        progress: detail.progress,
        currentStep: detail.currentStep,
        modelName: detail.modelName,
        errorMessage: detail.errorMessage,
        mode: detail.mode,
        createdAt: detail.createdAt,
        completedAt: detail.completedAt
      };
    } else {
      generating.value = false;
      activeGeneration.value = null;
    }
    return detail;
  }

  function isScreenReady(screen: PrototypeScreenItem): boolean {
    return screen.status === 'completed' && !!(screen.fullDocument?.trim() || screen.html?.trim());
  }

  const hasIncompleteScreens = computed(
    () => screens.value.length > 0 && screens.value.some(s => !isScreenReady(s))
  );

  async function resumeFromScreen(fromKey?: string | null) {
    if (!currentGeneration.value) throw new Error('没有可续跑的生成记录');
    error.value = '';
    generating.value = true;
    streamBuffer.value = '';
    try {
      const detail = await resumePrototypeScreens(currentGeneration.value.id, fromKey);
      currentGeneration.value = detail;
      if (fromKey) activeScreenKey.value = fromKey;
      else syncActiveScreen(detail);
      activeGeneration.value = {
        id: detail.id,
        projectId: detail.projectId,
        status: detail.status,
        progress: detail.progress,
        currentStep: detail.currentStep,
        modelName: detail.modelName,
        errorMessage: detail.errorMessage,
        mode: detail.mode,
        createdAt: detail.createdAt,
        completedAt: detail.completedAt
      };
      liveEvents.value = [
        ...liveEvents.value,
        {
          id: crypto.randomUUID(),
          kind: 'step',
          message: fromKey ? `从页面「${fromKey}」继续生成…` : '继续生成未完成页面…',
          createdAt: new Date().toISOString()
        }
      ];
      return detail;
    } catch (e) {
      generating.value = false;
      activeGeneration.value = null;
      error.value = getErrorMessage(e, '继续生成失败');
      throw e;
    }
  }

  async function savePlan(plan: PrototypePlanDocument) {
    if (!currentGeneration.value) throw new Error('没有可保存的规划');
    error.value = '';
    const detail = await updatePrototypePlan(currentGeneration.value.id, {
      appName: plan.appName,
      summary: plan.summary,
      pages: plan.pages.map(p => ({
        key: p.key,
        title: p.title,
        description: p.description,
        flowsTo: p.flowsTo
      })),
      extraNote: plan.extraNote
    });
    currentGeneration.value = detail;
    syncActiveScreen(detail);
    liveEvents.value = [
      ...liveEvents.value,
      {
        id: crypto.randomUUID(),
        kind: 'plan',
        message: `已保存页面规划（${plan.pages.length} 页）`,
        createdAt: new Date().toISOString()
      }
    ];
    return detail;
  }

  function onGenerationStarted(summary: PrototypeGenerationSummary) {
    if (currentProject.value && summary.projectId !== currentProject.value.id) return;
    activeGeneration.value = summary;
    generating.value = true;
    liveEvents.value = [];
    streamBuffer.value = '';
  }

  function onGenerationEvent(generationId: string, evt: PrototypeEventItem) {
    if (activeGeneration.value && activeGeneration.value.id !== generationId) {
      if (currentGeneration.value?.id !== generationId) return;
    }
    if (evt.kind === 'chunk') {
      streamBuffer.value += evt.message;
      return;
    }
    liveEvents.value = [...liveEvents.value, evt];
  }

  async function onPlanReady(detail: PrototypeGenerationDetail) {
    if (currentProject.value && detail.projectId !== currentProject.value.id) return;
    currentGeneration.value = detail;
    syncActiveScreen(detail);
    liveEvents.value = [...(detail.events ?? [])];
    generating.value = false;
    activeGeneration.value = null;
  }

  async function onScreenProgress(generationId: string, payload: {
    key?: string;
    title?: string;
    index?: number;
    total?: number;
    status?: string;
  }) {
    if (currentGeneration.value?.id !== generationId && activeGeneration.value?.id !== generationId) {
      return;
    }
    if (payload.key && payload.status === 'completed') {
      activeScreenKey.value = payload.key;
    }
    // refresh screens from server periodically
    try {
      const detail = await getPrototypeGeneration(generationId);
      if (currentProject.value && detail.projectId !== currentProject.value.id) return;
      currentGeneration.value = detail;
      syncActiveScreen(detail);
      if (activeGeneration.value?.id === generationId) {
        activeGeneration.value = {
          ...activeGeneration.value,
          progress: detail.progress,
          currentStep: detail.currentStep ?? undefined,
          status: detail.status
        };
      }
    } catch {
      /* ignore transient */
    }
  }

  async function onGenerationCompleted(detail: PrototypeGenerationDetail) {
    if (currentProject.value && detail.projectId !== currentProject.value.id) return;
    currentGeneration.value = detail;
    syncActiveScreen(detail);
    liveEvents.value = [...(detail.events ?? [])];
    activeGeneration.value = null;
    generating.value = false;
    await openProject(detail.projectId);
    currentGeneration.value = detail;
    syncActiveScreen(detail);
  }

  async function onGenerationFailed(generationId: string, message: string) {
    if (activeGeneration.value && activeGeneration.value.id !== generationId) {
      if (currentGeneration.value?.id !== generationId) return;
    }
    generating.value = false;
    activeGeneration.value = null;
    error.value = message;
    liveEvents.value = [
      ...liveEvents.value,
      {
        id: crypto.randomUUID(),
        kind: 'error',
        message,
        createdAt: new Date().toISOString()
      }
    ];
    try {
      const detail = await getPrototypeGeneration(generationId);
      if (currentProject.value && detail.projectId !== currentProject.value.id) return;
      currentGeneration.value = detail;
      syncActiveScreen(detail);
    } catch {
      /* ignore */
    }
  }

  function setActiveScreen(key: string) {
    activeScreenKey.value = key;
  }

  function resetWorkspace() {
    currentProject.value = null;
    currentGeneration.value = null;
    activeGeneration.value = null;
    liveEvents.value = [];
    streamBuffer.value = '';
    generating.value = false;
    activeScreenKey.value = null;
    error.value = '';
  }

  function clearError() {
    error.value = '';
  }

  return {
    projects,
    projectsLoading,
    currentProject,
    currentGeneration,
    activeGeneration,
    liveEvents,
    streamBuffer,
    error,
    generating,
    activeScreenKey,
    plan,
    screens,
    previewDocument,
    analysisText,
    awaitingConfirm,
    hasIncompleteScreens,
    isScreenReady,
    loadProjects,
    openProject,
    selectGeneration,
    createProject,
    saveIdea,
    removeProject,
    startGenerate,
    confirmPlan,
    resumeFromScreen,
    savePlan,
    onGenerationStarted,
    onGenerationEvent,
    onPlanReady,
    onScreenProgress,
    onGenerationCompleted,
    onGenerationFailed,
    setActiveScreen,
    resetWorkspace,
    clearError
  };
});
