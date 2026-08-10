import { defineStore } from 'pinia';
import { ref } from 'vue';
import {
  createMusicProject,
  createMusicTrack,
  deleteMusicProject,
  deleteMusicTrack,
  generateMusicTrack,
  getMusicProject,
  getMusicTrack,
  listMusicProjects,
  trimMusicTrack,
  updateMusicTrack,
  type MusicGenerationJobSummary,
  type MusicProjectDetail,
  type MusicProjectSummary,
  type MusicTrackDetail
} from '../api/music';
import { getErrorMessage } from '../api/http';

export const useMusicStore = defineStore('music', () => {
  const projects = ref<MusicProjectSummary[]>([]);
  const projectsLoading = ref(false);
  const currentProject = ref<MusicProjectDetail | null>(null);
  const currentTrack = ref<MusicTrackDetail | null>(null);
  const activeJob = ref<MusicGenerationJobSummary | null>(null);
  const error = ref('');
  const studioProjectId = ref<string | null>(null);

  async function loadProjects() {
    projectsLoading.value = true;
    error.value = '';
    try {
      const result = await listMusicProjects(1, 50);
      projects.value = result;
    } catch (e) {
      error.value = getErrorMessage(e, '加载音乐项目失败');
    } finally {
      projectsLoading.value = false;
    }
  }

  async function openProject(projectId: string) {
    error.value = '';
    try {
      currentProject.value = await getMusicProject(projectId);
      studioProjectId.value = projectId;
      if (currentProject.value.tracks.length) {
        await selectTrack(projectId, currentProject.value.tracks[0].id);
      } else {
        currentTrack.value = null;
      }
    } catch (e) {
      error.value = getErrorMessage(e, '加载项目详情失败');
    }
  }

  async function selectTrack(projectId: string, trackId: string) {
    try {
      currentTrack.value = await getMusicTrack(projectId, trackId);
      activeJob.value = currentTrack.value.activeJob ?? null;
    } catch (e) {
      error.value = getErrorMessage(e, '加载曲目失败');
    }
  }

  async function createProject(payload: {
    title: string;
    genre?: string;
    moodTags?: string;
    description?: string;
    skillId?: string;
  }) {
    const project = await createMusicProject(payload);
    await loadProjects();
    await openProject(project.id);
    return project;
  }

  async function removeProject(projectId: string) {
    await deleteMusicProject(projectId);
    if (studioProjectId.value === projectId) {
      studioProjectId.value = null;
      currentProject.value = null;
      currentTrack.value = null;
    }
    await loadProjects();
  }

  async function addTrack(title: string, sectionType?: string) {
    if (!currentProject.value) return;
    const track = await createMusicTrack(currentProject.value.id, { title, sectionType });
    await openProject(currentProject.value.id);
    await selectTrack(currentProject.value.id, track.id);
    return track;
  }

  async function saveTrack(payload: Partial<{ title: string; sectionType: string; lyrics: string; stylePrompt: string }>) {
    if (!currentProject.value || !currentTrack.value) return;
    currentTrack.value = await updateMusicTrack(currentProject.value.id, currentTrack.value.id, payload);
  }

  async function removeTrack(trackId: string) {
    if (!currentProject.value) return;
    await deleteMusicTrack(currentProject.value.id, trackId);
    await openProject(currentProject.value.id);
  }

  async function startGenerate(
    durationSeconds = 30,
    providerName?: string,
    suno?: import('../api/music').SunoGenerationOptions
  ) {
    if (!currentProject.value || !currentTrack.value) {
      throw new Error('请先选择曲目');
    }
    const projectId = currentProject.value.id;
    const trackId = currentTrack.value.id;
    const job = await generateMusicTrack(projectId, trackId, {
      durationSeconds,
      providerName,
      suno
    });
    activeJob.value = job;
    await selectTrack(projectId, trackId);
    if (!activeJob.value) {
      activeJob.value = job;
    }
    return job;
  }

  async function trimCurrentTrack(startSeconds: number, endSeconds: number, fadeIn = false, fadeOut = false) {
    if (!currentProject.value || !currentTrack.value) return;
    currentTrack.value = await trimMusicTrack(currentProject.value.id, currentTrack.value.id, {
      startSeconds,
      endSeconds,
      fadeIn,
      fadeOut
    });
  }

  async function refreshCurrentTrack() {
    if (!currentProject.value || !currentTrack.value) return;
    await selectTrack(currentProject.value.id, currentTrack.value.id);
  }

  function setActiveJob(job: MusicGenerationJobSummary | null) {
    activeJob.value = job;
  }

  return {
    projects,
    projectsLoading,
    currentProject,
    currentTrack,
    activeJob,
    error,
    studioProjectId,
    loadProjects,
    openProject,
    selectTrack,
    createProject,
    removeProject,
    addTrack,
    saveTrack,
    removeTrack,
    startGenerate,
    trimCurrentTrack,
    refreshCurrentTrack,
    setActiveJob
  };
});
