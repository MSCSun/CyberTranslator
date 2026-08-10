import { defineStore } from 'pinia';
import { ref } from 'vue';
import {
  clearDramaVideo,
  createDramaEpisode,
  createDramaProject,
  deleteDramaAsset,
  deleteDramaEpisode,
  deleteDramaProject,
  generateDramaCharacterPortraits,
  generateDramaCharacters,
  generateDramaKeyframes,
  generateDramaMotion,
  generateDramaScript,
  generateDramaStoryboard,
  getDramaEpisode,
  getDramaProject,
  listDramaProjects,
  renderDramaEpisode,
  updateDramaEpisode,
  type DramaEpisodeDetail,
  type DramaGenerationJobSummary,
  type DramaProjectDetail,
  type DramaProjectSummary,
  type DramaScriptDocument
} from '../api/drama';
import { getErrorMessage } from '../api/http';

export const useDramaStore = defineStore('drama', () => {
  const projects = ref<DramaProjectSummary[]>([]);
  const projectsLoading = ref(false);
  const currentProject = ref<DramaProjectDetail | null>(null);
  const currentEpisode = ref<DramaEpisodeDetail | null>(null);
  const activeJob = ref<DramaGenerationJobSummary | null>(null);
  const error = ref('');
  const studioProjectId = ref<string | null>(null);

  async function loadProjects() {
    projectsLoading.value = true;
    error.value = '';
    try {
      projects.value = await listDramaProjects(1, 50);
    } catch (e) {
      error.value = getErrorMessage(e, '加载漫剧项目失败');
    } finally {
      projectsLoading.value = false;
    }
  }

  async function openProject(projectId: string) {
    error.value = '';
    try {
      currentProject.value = await getDramaProject(projectId);
      studioProjectId.value = projectId;
      if (currentProject.value.episodes.length) {
        await selectEpisode(projectId, currentProject.value.episodes[0].id);
      } else {
        currentEpisode.value = null;
        activeJob.value = null;
      }
    } catch (e) {
      error.value = getErrorMessage(e, '加载项目详情失败');
    }
  }

  async function selectEpisode(projectId: string, episodeId: string) {
    try {
      currentEpisode.value = await getDramaEpisode(projectId, episodeId);
      activeJob.value = currentEpisode.value.activeJob ?? null;
    } catch (e) {
      error.value = getErrorMessage(e, '加载剧集失败');
    }
  }

  async function createProject(payload: {
    title: string;
    novelId: string;
    chapterFromId?: string;
    chapterToId?: string;
    skillId?: string;
    description?: string;
    contextSummary?: string;
  }) {
    const project = await createDramaProject(payload);
    await loadProjects();
    await openProject(project.id);
    if (!currentProject.value?.episodes.length) {
      await addEpisode('第 1 集', 60, payload.chapterFromId);
    }
    return project;
  }

  async function removeProject(projectId: string) {
    await deleteDramaProject(projectId);
    if (studioProjectId.value === projectId) {
      studioProjectId.value = null;
      currentProject.value = null;
      currentEpisode.value = null;
      activeJob.value = null;
    }
    await loadProjects();
  }

  async function addEpisode(title: string, targetDurationSeconds = 60, sourceChapterId?: string) {
    if (!currentProject.value) return;
    const episode = await createDramaEpisode(currentProject.value.id, {
      title,
      targetDurationSeconds,
      sourceChapterId
    });
    await openProject(currentProject.value.id);
    await selectEpisode(currentProject.value.id, episode.id);
    return episode;
  }

  async function saveEpisodeScript(script: DramaScriptDocument, title?: string) {
    if (!currentProject.value || !currentEpisode.value) return;
    currentEpisode.value = await updateDramaEpisode(currentProject.value.id, currentEpisode.value.id, {
      script,
      title
    });
  }

  async function removeEpisode(episodeId: string) {
    if (!currentProject.value) return;
    await deleteDramaEpisode(currentProject.value.id, episodeId);
    await openProject(currentProject.value.id);
  }

  async function startScriptJob(options: {
    sourceChapterId?: string;
    extraHint?: string;
    temperature?: number;
    maxShots?: number;
  } = {}) {
    if (!currentProject.value || !currentEpisode.value) return;
    activeJob.value = await generateDramaScript(currentProject.value.id, currentEpisode.value.id, options);
    await refreshCurrentEpisode();
    return activeJob.value;
  }

  async function startStoryboardJob(options: {
    extraHint?: string;
    temperature?: number;
    maxShots?: number;
  } = {}) {
    if (!currentProject.value || !currentEpisode.value) return;
    activeJob.value = await generateDramaStoryboard(currentProject.value.id, currentEpisode.value.id, options);
    await refreshCurrentEpisode();
    return activeJob.value;
  }

  async function startCharacterSheetJob(options: { extraHint?: string; temperature?: number } = {}) {
    if (!currentProject.value || !currentEpisode.value) return;
    activeJob.value = await generateDramaCharacters(currentProject.value.id, currentEpisode.value.id, options);
    await refreshCurrentEpisode();
    return activeJob.value;
  }

  async function startCharacterPortraitJob(payload: {
    providerName?: string;
    characterName?: string;
    aspectRatio?: string;
    imageSize?: string;
  } = {}) {
    if (!currentProject.value || !currentEpisode.value) return;
    activeJob.value = await generateDramaCharacterPortraits(
      currentProject.value.id,
      currentEpisode.value.id,
      payload
    );
    await refreshCurrentEpisode();
    return activeJob.value;
  }

  async function startKeyframeJob(payload: {
    providerName?: string;
    shotIndexes?: number[];
    aspectRatio?: string;
    imageSize?: string;
    clipDurationSec?: number;
  } = {}) {
    if (!currentProject.value || !currentEpisode.value) return;
    activeJob.value = await generateDramaKeyframes(currentProject.value.id, currentEpisode.value.id, payload);
    await refreshCurrentEpisode();
    return activeJob.value;
  }

  async function startMotionJob(payload: {
    providerName?: string;
    shotIndexes?: number[];
    aspectRatio?: string;
    clipDurationSec?: number;
    generateAudio?: boolean;
  } = {}) {
    if (!currentProject.value || !currentEpisode.value) return;
    activeJob.value = await generateDramaMotion(currentProject.value.id, currentEpisode.value.id, payload);
    await refreshCurrentEpisode();
    return activeJob.value;
  }

  async function startRenderJob(payload: {
    providerName?: string;
    enableTts?: boolean;
    enableBgm?: boolean;
    bgmMusicProjectId?: string;
    enableSfx?: boolean;
    autoMatchBgm?: boolean;
    materialsOnly?: boolean;
  }) {
    if (!currentProject.value || !currentEpisode.value) return;
    activeJob.value = await renderDramaEpisode(currentProject.value.id, currentEpisode.value.id, payload);
    await refreshCurrentEpisode();
    return activeJob.value;
  }

  async function refreshCurrentEpisode() {
    if (!currentProject.value || !currentEpisode.value) return;
    await selectEpisode(currentProject.value.id, currentEpisode.value.id);
  }

  async function refreshProject() {
    if (!currentProject.value) return;
    const episodeId = currentEpisode.value?.id;
    await openProject(currentProject.value.id);
    if (episodeId && currentProject.value?.episodes.some(e => e.id === episodeId)) {
      await selectEpisode(currentProject.value.id, episodeId);
    }
  }

  async function removeEpisodeAsset(relativePath: string) {
    if (!currentProject.value || !currentEpisode.value) return;
    currentEpisode.value = await deleteDramaAsset(
      currentProject.value.id,
      currentEpisode.value.id,
      relativePath
    );
    return currentEpisode.value;
  }

  async function removeEpisodeVideo() {
    if (!currentProject.value || !currentEpisode.value) return;
    const projectId = currentProject.value.id;
    const episodeId = currentEpisode.value.id;
    await clearDramaVideo(projectId, episodeId);
    await openProject(projectId);
    await selectEpisode(projectId, episodeId);
    return currentEpisode.value;
  }

  function setActiveJob(job: DramaGenerationJobSummary | null) {
    activeJob.value = job;
  }

  return {
    projects,
    projectsLoading,
    currentProject,
    currentEpisode,
    activeJob,
    error,
    studioProjectId,
    loadProjects,
    openProject,
    selectEpisode,
    createProject,
    removeProject,
    addEpisode,
    saveEpisodeScript,
    removeEpisode,
    startScriptJob,
    startStoryboardJob,
    startCharacterSheetJob,
    startCharacterPortraitJob,
    startKeyframeJob,
    startMotionJob,
    startRenderJob,
    refreshCurrentEpisode,
    refreshProject,
    removeEpisodeAsset,
    removeEpisodeVideo,
    setActiveJob
  };
});
