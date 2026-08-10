<template>
  <CreativeWorkspaceShell
    ref="shellRef"
    eyebrow="AI 音乐 · 创作工作台"
    :title="store.currentProject?.title || '选择或创建项目'"
    :subtitle="trackSubtitle"
    :error="store.error || undefined"
    :empty="!store.currentProject"
    empty-text="请从「音乐项目」选择或创建项目"
    rail-label="曲目"
    editor-label="曲目编辑"
    :ai-visible="aiPanel.visible"
    :ai-status="aiPanel.status"
    :phase="workspacePhase"
    :accent-hue="268"
  >
    <template #header-actions>
      <CyberButton plain @click="goProjects">返回项目列表</CyberButton>
      <CyberButton plain :disabled="!store.currentProject" @click="addTrack">新增曲目</CyberButton>
    </template>

    <template #rail>
      <el-menu :default-active="store.currentTrack?.id" @select="onSelectTrack">
        <el-menu-item v-for="track in store.currentProject?.tracks ?? []" :key="track.id" :index="track.id">
          <span>{{ track.title }}</span>
          <el-tag size="small" class="ml-8">{{ trackStatusLabel(track.status) }}</el-tag>
        </el-menu-item>
      </el-menu>
      <div class="cw-rail-extra">
        <p class="cw-rail-extra__label">小说 BGM 联动</p>
        <el-input v-model="novelIdInput" placeholder="小说 ID (GUID)" size="small" class="mb-8" />
        <el-input v-model="chapterIdInput" placeholder="章节 ID (GUID)" size="small" class="mb-8" />
        <CyberButton plain size="small" :loading="novelBgmLoading" @click="createNovelBgm">
          从章节生成 BGM
        </CyberButton>
      </div>
    </template>

    <template #stage>
      <div v-if="!store.currentTrack" class="cw-stage-lyrics cw-stage-lyrics--empty">
        选择或新增曲目后开始创作
      </div>
      <MusicLyricsStage
        v-else
        :lyrics="draftLyrics"
        :track-title="store.currentTrack.title"
        :style-hint="draftPrompt ? draftPrompt.slice(0, 80) : ''"
        :duration="lyricsDuration"
        :playing="playbackPlaying"
        :get-frequency-data="readPlayerFrequency"
      />
      <div v-if="store.activeJob && store.activeJob.status <= 1" class="cw-job-progress">
        <el-progress
          :percentage="Math.round((store.activeJob.progress || 0) * 100)"
          :status="store.activeJob.status === 1 ? undefined : 'warning'"
        />
        <p v-if="store.activeJob.currentStep" class="step">{{ store.activeJob.currentStep }}</p>
      </div>
      <el-alert
        v-if="store.currentTrack?.lastError"
        :title="store.currentTrack.lastError"
        type="error"
        show-icon
        :closable="false"
        class="mt-12"
      />
    </template>

    <template v-if="store.currentTrack?.audioUrl" #stage-overlay>
      <CyberButton plain size="small" @click="downloadAudio">下载 v{{ store.currentTrack?.version }}</CyberButton>
    </template>

    <template v-if="store.currentTrack && audioSrc" #bottom-transport>
      <MusicPlayer
        ref="playerRef"
        :src="audioSrc"
        variant="bar"
        :show-waveform="false"
        @update:current-time="playbackTime = $event"
        @update:duration="playbackDuration = $event"
        @update:playing="playbackPlaying = $event"
      />
    </template>

    <template #editor>
      <el-empty v-if="!store.currentTrack" description="请先新增或选择曲目" />
      <MusicTrackEditor
        v-else
        v-model:lyrics="draftLyrics"
        v-model:style-prompt="draftPrompt"
        :track="store.currentTrack"
        :skill-name="store.currentProject?.skillName"
        :generating="generating"
        :generating-lyrics="generatingLyrics"
        :generating-prompt="generatingPrompt"
        compact
        @save="onSave"
        @generate="openGenerateDialog"
        @generate-lyrics="onGenerateLyrics"
        @generate-prompt="onGeneratePrompt"
        @trim="showTrim = true"
      />
    </template>

    <template v-if="aiPanel.visible" #ai-badge>
      <el-tag size="small" :type="aiPanel.mode === 'lyrics' ? 'primary' : 'success'">
        {{ aiPanel.mode === 'lyrics' ? '写歌词' : '生成 Prompt' }}
      </el-tag>
    </template>

    <template v-if="aiPanel.visible" #ai>
      {{ aiPanel.text || '等待 AI 输出…' }}
    </template>

    <template v-if="store.currentTrack" #bottom-bar>
      <div class="cw-bottom-col">
        <div class="cw-bottom-meta">
          <p class="cw-bottom-meta__title">{{ store.currentTrack.title }}</p>
          <p class="cw-bottom-meta__sub">{{ trackStatusLabel(store.currentTrack.status) }}</p>
        </div>
      </div>
      <div class="cw-bottom-col cw-bottom-col--center">
        <label class="cw-duration-field">
          <span>目标时长</span>
          <el-input-number
            v-model="targetDurationSeconds"
            :min="30"
            :max="360"
            :step="30"
            size="small"
            controls-position="right"
          />
          <span class="cw-duration-field__unit">秒</span>
        </label>
        <CyberButton plain size="small" :loading="generatingLyrics" @click="onGenerateLyrics">AI 写歌词</CyberButton>
        <CyberButton plain size="small" :loading="generatingPrompt" @click="onGeneratePrompt">AI Prompt</CyberButton>
        <CyberButton plain size="small" @click="onSaveQuick">保存</CyberButton>
        <CyberButton size="small" :loading="generating" @click="openGenerateDialog">生成音乐</CyberButton>
      </div>
      <div class="cw-bottom-col cw-bottom-col--end">
        <CyberButton
          plain
          size="small"
          :disabled="!store.currentTrack?.audioUrl"
          :loading="generatingLrc"
          @click="onGenerateLrc"
        >
          生成 LRC
        </CyberButton>
        <CyberButton plain size="small" :disabled="!store.currentTrack?.audioUrl" @click="showTrim = true">
          裁剪
        </CyberButton>
      </div>
    </template>
  </CreativeWorkspaceShell>

  <MusicGenerateDialog
    v-model="showGenerateDialog"
    :project-id="store.currentProject?.id"
    :track-id="store.currentTrack?.id"
    :initial-duration-seconds="targetDurationSeconds"
    :confirming="generating"
    @confirm="onConfirmGenerate"
  />

  <el-dialog v-model="showTrim" title="裁剪音频" width="420px" append-to-body>
    <el-form label-width="90px">
      <el-form-item label="起始（秒）">
        <el-input-number v-model="trimStart" :min="0" :step="0.5" />
      </el-form-item>
      <el-form-item label="结束（秒）">
        <el-input-number v-model="trimEnd" :min="trimStart + 1" :step="0.5" />
      </el-form-item>
      <el-form-item label="淡入淡出">
        <el-checkbox v-model="trimFadeIn">淡入</el-checkbox>
        <el-checkbox v-model="trimFadeOut">淡出</el-checkbox>
      </el-form-item>
    </el-form>
    <template #footer>
      <CyberButton plain @click="showTrim = false">取消</CyberButton>
      <CyberButton :loading="trimming" @click="applyTrim">应用裁剪</CyberButton>
    </template>
  </el-dialog>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import type { HubConnection } from '@microsoft/signalr';
import CyberButton from '../CyberButton.vue';
import CreativeWorkspaceShell from '../workspace/CreativeWorkspaceShell.vue';
import MusicTrackEditor from './MusicTrackEditor.vue';
import MusicLyricsStage from './MusicLyricsStage.vue';
import MusicPlayer from './MusicPlayer.vue';
import MusicGenerateDialog from './MusicGenerateDialog.vue';
import { useMusicStore } from '../../stores/music';
import { useTranslationStore } from '../../stores/translation';
import {
  generateMusicStylePrompt,
  generateMusicTrackLyrics,
  trackStatusLabel,
  generateMusicFromNovelChapter,
  generateMusicTrackLrc,
  lrcSourceLabel,
  type MusicGenerationJobSummary,
  type SunoGenerationOptions
} from '../../api/music';
import { getSharedMusicHub, type GenerateLyricsRequest } from '../../api/musicHub';
import { api, getErrorMessage } from '../../api/http';

const props = defineProps<{ initialProjectId?: string | null }>();

const store = useMusicStore();
const navStore = useTranslationStore();
const shellRef = ref<InstanceType<typeof CreativeWorkspaceShell> | null>(null);
const playerRef = ref<InstanceType<typeof MusicPlayer> | null>(null);
const TARGET_DURATION_STORAGE_KEY = 'music-target-duration-seconds';

function readStoredTargetDuration(): number {
  const raw = sessionStorage.getItem(TARGET_DURATION_STORAGE_KEY);
  const parsed = raw ? Number.parseInt(raw, 10) : Number.NaN;
  return Number.isFinite(parsed) ? Math.min(360, Math.max(30, parsed)) : 180;
}

const generating = ref(false);
const generatingLyrics = ref(false);
const generatingPrompt = ref(false);
const generatingLrc = ref(false);
const targetDurationSeconds = ref(readStoredTargetDuration());
const showGenerateDialog = ref(false);
const showTrim = ref(false);
const trimming = ref(false);
const trimStart = ref(0);
const trimEnd = ref(30);
const trimFadeIn = ref(false);
const trimFadeOut = ref(false);
const novelIdInput = ref('');
const chapterIdInput = ref('');
const novelBgmLoading = ref(false);
const draftLyrics = ref('');
const draftPrompt = ref('');
const audioSrc = ref('');
const playbackTime = ref(0);
const playbackDuration = ref(0);
const playbackPlaying = ref(false);
const aiPanel = ref({
  visible: false,
  mode: 'lyrics' as 'lyrics' | 'prompt',
  text: '',
  status: '准备中…'
});
let hub: HubConnection | null = null;
let hubEventsBound = false;
let activeLyricsTrackId: string | null = null;
let audioObjectUrl: string | null = null;

function readPlayerFrequency(out: Uint8Array): boolean {
  return playerRef.value?.getFrequencyData?.(out) ?? false;
}

const trackSubtitle = computed(() => {
  if (!store.currentTrack) return store.currentProject?.skillName ? `SKILL · ${store.currentProject.skillName}` : '';
  return store.currentProject?.genre ? `${store.currentProject.genre} · ${store.currentProject.moodTags || '未设情绪'}` : '';
});

const workspacePhase = computed(() => {
  if (store.activeJob && store.activeJob.status <= 1) return 'generating';
  if (store.currentTrack?.audioUrl) return 'preview';
  if (store.currentTrack) return 'focus';
  return 'idle';
});

const lyricsDuration = computed(() => {
  if (playbackDuration.value > 0) return playbackDuration.value;
  const ms = store.currentTrack?.durationMs ?? 0;
  return ms > 0 ? ms / 1000 : 0;
});

function syncDraftFromTrack() {
  const track = store.currentTrack;
  if (!track) {
    draftLyrics.value = '';
    draftPrompt.value = '';
    return;
  }
  draftLyrics.value = track.lyrics ?? '';
  draftPrompt.value = track.stylePrompt ?? '';
}

async function loadAudio() {
  if (audioObjectUrl) {
    URL.revokeObjectURL(audioObjectUrl);
    audioObjectUrl = null;
  }
  audioSrc.value = '';
  playbackTime.value = 0;
  playbackDuration.value = 0;
  playbackPlaying.value = false;
  const track = store.currentTrack;
  if (!track?.audioUrl || !track.projectId) return;
  try {
    const path = `/api/music/projects/${track.projectId}/tracks/${track.id}/audio`;
    const { data } = await api.get<Blob>(path, { responseType: 'blob' });
    audioObjectUrl = URL.createObjectURL(data);
    audioSrc.value = audioObjectUrl;
  } catch {
    audioSrc.value = '';
  }
}

async function downloadAudio() {
  const track = store.currentTrack;
  if (!track?.projectId) return;
  try {
    const path = `/api/music/projects/${track.projectId}/tracks/${track.id}/audio`;
    const { data } = await api.get<Blob>(path, { responseType: 'blob' });
    const url = URL.createObjectURL(data);
    const a = document.createElement('a');
    a.href = url;
    a.download = `${track.title || 'track'}.wav`;
    a.click();
    URL.revokeObjectURL(url);
  } catch {
    ElMessage.error('下载失败');
  }
}

function showAiPanel(mode: 'lyrics' | 'prompt', status: string) {
  aiPanel.value = { visible: true, mode, text: '', status };
}

async function scrollAiStreamToBottom() {
  await shellRef.value?.scrollAiToBottom();
}

function lyricsRequest(): GenerateLyricsRequest {
  return {
    theme: store.currentProject?.title,
    mood: store.currentProject?.moodTags,
    genre: store.currentProject?.genre,
    language: '中文',
    targetDurationSeconds: targetDurationSeconds.value
  };
}

function persistTargetDuration() {
  sessionStorage.setItem(TARGET_DURATION_STORAGE_KEY, String(targetDurationSeconds.value));
}

function goProjects() {
  navStore.activeModule = 'music-projects';
}

async function onSelectTrack(trackId: string) {
  if (!store.currentProject) return;
  await store.selectTrack(store.currentProject.id, trackId);
  syncDraftFromTrack();
  await loadAudio();
}

async function addTrack() {
  if (!store.currentProject) return;
  const n = store.currentProject.tracks.length + 1;
  await store.addTrack(`曲目 ${n}`, 'full');
  syncDraftFromTrack();
}

async function onSave(payload: { title: string; sectionType: string; lyrics: string; stylePrompt: string }) {
  try {
    draftLyrics.value = payload.lyrics;
    draftPrompt.value = payload.stylePrompt;
    await store.saveTrack(payload);
    ElMessage.success('已保存');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存失败'));
  }
}

async function onSaveQuick() {
  if (!store.currentTrack) return;
  await onSave({
    title: store.currentTrack.title,
    sectionType: store.currentTrack.sectionType || 'full',
    lyrics: draftLyrics.value,
    stylePrompt: draftPrompt.value
  });
}

async function onConfirmGenerate(payload: { durationSeconds: number; suno: SunoGenerationOptions }) {
  if (!store.currentProject || !store.currentTrack) {
    ElMessage.warning('请先选择曲目');
    return;
  }
  targetDurationSeconds.value = payload.durationSeconds;
  persistTargetDuration();
  generating.value = true;
  try {
    if (payload.suno.styleTags) draftPrompt.value = payload.suno.styleTags;
    await store.saveTrack({
      lyrics: draftLyrics.value,
      stylePrompt: draftPrompt.value,
      title: store.currentTrack.title
    });
    await store.startGenerate(payload.durationSeconds, undefined, payload.suno);
    showGenerateDialog.value = false;
    shellRef.value?.expandBottomBar();
    ElMessage.success('已提交 Suno 生成任务');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '提交失败'));
  } finally {
    generating.value = false;
  }
}

function openGenerateDialog() {
  if (!store.currentProject || !store.currentTrack) {
    ElMessage.warning('请先选择或新增曲目');
    return;
  }
  shellRef.value?.expandBottomBar();
  showGenerateDialog.value = true;
}

async function ensureHub() {
  if (!hub || hub.state !== 'Connected') {
    hub = await getSharedMusicHub();
    bindHubEvents(hub);
  }
  return hub;
}

async function generateLyricsViaRest() {
  if (!store.currentProject || !store.currentTrack) return;
  const result = await generateMusicTrackLyrics(
    store.currentProject.id,
    store.currentTrack.id,
    lyricsRequest()
  );
  draftLyrics.value = result.lyrics ?? '';
  aiPanel.value.text = draftLyrics.value;
  aiPanel.value.status = '生成完成，已填入歌词框';
  await store.refreshCurrentTrack();
}

async function onGenerateLyrics() {
  if (!store.currentProject || !store.currentTrack) {
    ElMessage.warning('请先选择曲目');
    return;
  }
  persistTargetDuration();
  generatingLyrics.value = true;
  activeLyricsTrackId = store.currentTrack.id;
  showAiPanel('lyrics', `正在连接 AI…（目标 ${targetDurationSeconds.value} 秒）`);
  draftLyrics.value = '';
  aiPanel.value.text = '';
  try {
    const connection = await ensureHub();
    aiPanel.value.status = 'AI 正在写歌词…';
    await connection.invoke(
      'GenerateLyrics',
      store.currentProject.id,
      store.currentTrack.id,
      lyricsRequest()
    );
  } catch (e) {
    try {
      aiPanel.value.status = 'Hub 不可用，改用 API 生成…';
      await generateLyricsViaRest();
      ElMessage.success('歌词已生成并填入');
    } catch (restError) {
      ElMessage.error(getErrorMessage(restError, getErrorMessage(e, '歌词生成失败')));
    } finally {
      generatingLyrics.value = false;
      activeLyricsTrackId = null;
    }
  }
}

async function onGenerateLrc() {
  if (!store.currentProject || !store.currentTrack) {
    ElMessage.warning('请先选择曲目');
    return;
  }
  if (!store.currentTrack.audioUrl) {
    ElMessage.warning('请先生成音频');
    return;
  }

  generatingLrc.value = true;
  try {
    const result = await generateMusicTrackLrc(store.currentProject.id, store.currentTrack.id);
    draftLyrics.value = result.lrc;
    playbackTime.value = 0;
    await store.refreshCurrentTrack();
    syncDraftFromTrack();
    ElMessage.success(
      `LRC 已生成（${lrcSourceLabel(result.source)}，${result.lineCount} 行）` +
        (result.source === 'estimated' ? '。精确对齐建议在 appsettings 配置 Whisper' : '')
    );
  } catch (e) {
    ElMessage.error(getErrorMessage(e, 'LRC 生成失败'));
  } finally {
    generatingLrc.value = false;
  }
}

async function onGeneratePrompt() {
  if (!store.currentProject || !store.currentTrack) {
    ElMessage.warning('请先选择曲目');
    return;
  }
  generatingPrompt.value = true;
  showAiPanel('prompt', 'AI 正在生成风格 Prompt…');
  aiPanel.value.text = '';
  try {
    const result = await generateMusicStylePrompt(store.currentProject.id, store.currentTrack.id);
    draftPrompt.value = result.stylePrompt ?? '';
    aiPanel.value.text = draftPrompt.value;
    aiPanel.value.status = '生成完成，已填入 Prompt 框';
    await store.refreshCurrentTrack();
    ElMessage.success('风格 Prompt 已生成');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, 'Prompt 生成失败，请确认已在「AI 模型配置」中设置音乐用途模型'));
  } finally {
    generatingPrompt.value = false;
  }
}

async function createNovelBgm() {
  if (!store.currentProject || !novelIdInput.value.trim() || !chapterIdInput.value.trim()) {
    ElMessage.warning('请填写小说 ID 与章节 ID');
    return;
  }
  novelBgmLoading.value = true;
  try {
    const track = await generateMusicFromNovelChapter(
      store.currentProject.id,
      novelIdInput.value.trim(),
      chapterIdInput.value.trim()
    );
    await store.openProject(store.currentProject.id);
    await store.selectTrack(store.currentProject.id, track.id);
    syncDraftFromTrack();
    await loadAudio();
    ElMessage.success('已创建 BGM 曲目');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '创建 BGM 失败'));
  } finally {
    novelBgmLoading.value = false;
  }
}

async function applyTrim() {
  trimming.value = true;
  try {
    await store.trimCurrentTrack(trimStart.value, trimEnd.value, trimFadeIn.value, trimFadeOut.value);
    showTrim.value = false;
    await loadAudio();
    ElMessage.success('裁剪完成');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '裁剪失败'));
  } finally {
    trimming.value = false;
  }
}

function isCurrentLyricsTrack(trackId?: string) {
  return !!trackId && trackId === activeLyricsTrackId && trackId === store.currentTrack?.id;
}

function bindHubEvents(connection: HubConnection) {
  if (hubEventsBound) return;
  hubEventsBound = true;

  connection.on('LyricsStarted', () => {
    aiPanel.value.status = 'AI 正在写歌词…';
  });

  connection.on('LyricsChunk', (payload: { trackId?: string; text?: string }) => {
    if (!isCurrentLyricsTrack(payload.trackId)) return;
    const chunk = payload.text ?? '';
    aiPanel.value.text += chunk;
    draftLyrics.value += chunk;
    void scrollAiStreamToBottom();
  });

  connection.on('LyricsCompleted', async (payload: { trackId?: string; lyrics?: string }) => {
    if (!isCurrentLyricsTrack(payload.trackId)) return;
    generatingLyrics.value = false;
    activeLyricsTrackId = null;
    if (payload.lyrics) {
      draftLyrics.value = payload.lyrics;
      aiPanel.value.text = payload.lyrics;
    }
    aiPanel.value.status = '生成完成，已填入歌词框';
    await store.refreshCurrentTrack();
    ElMessage.success('歌词已生成');
  });

  connection.on('LyricsFailed', (payload: { trackId?: string; message?: string }) => {
    if (payload.trackId && activeLyricsTrackId && payload.trackId !== activeLyricsTrackId) return;
    generatingLyrics.value = false;
    activeLyricsTrackId = null;
    aiPanel.value.status = payload.message ?? '歌词生成失败';
    ElMessage.error(payload.message ?? '歌词生成失败');
  });

  connection.on('JobStarted', (payload: MusicGenerationJobSummary) => {
    if (payload.trackId === store.currentTrack?.id) {
      store.setActiveJob(payload);
    }
  });

  connection.on('JobProgress', async (payload: { jobId: string; progress: number; step?: string }) => {
    if (store.activeJob?.id === payload.jobId) {
      store.setActiveJob({ ...store.activeJob, progress: payload.progress, currentStep: payload.step });
    }
  });

  connection.on('JobCompleted', async () => {
    await store.refreshCurrentTrack();
    if (store.currentProject) await store.openProject(store.currentProject.id);
    syncDraftFromTrack();
    await loadAudio();
    ElMessage.success('音乐生成完成');
  });

  connection.on('JobFailed', (payload: { message?: string }) => {
    const message = payload?.message ?? '生成失败';
    ElMessage.error(message);
    void store.refreshCurrentTrack().then(() => syncDraftFromTrack());
  });
}

onMounted(async () => {
  try {
    hub = await getSharedMusicHub();
    bindHubEvents(hub);
  } catch (e) {
    ElMessage.warning(getErrorMessage(e, '音乐实时通道连接失败，歌词将使用 API 模式'));
  }
  if (props.initialProjectId) {
    await store.openProject(props.initialProjectId);
  } else if (store.studioProjectId) {
    await store.openProject(store.studioProjectId);
  }
  syncDraftFromTrack();
  await loadAudio();
});

watch(
  () => props.initialProjectId,
  async id => {
    if (id) {
      await store.openProject(id);
      syncDraftFromTrack();
      await loadAudio();
    }
  }
);

watch(
  () => store.currentTrack?.id,
  () => {
    syncDraftFromTrack();
    void loadAudio();
  }
);

watch(
  () => store.currentTrack?.audioUrl,
  () => void loadAudio()
);

watch(targetDurationSeconds, () => {
  persistTargetDuration();
});

onBeforeUnmount(() => {
  if (audioObjectUrl) URL.revokeObjectURL(audioObjectUrl);
  if (!hub) return;
  hub.off('LyricsStarted');
  hub.off('LyricsChunk');
  hub.off('LyricsCompleted');
  hub.off('LyricsFailed');
  hub.off('JobStarted');
  hub.off('JobProgress');
  hub.off('JobCompleted');
  hub.off('JobFailed');
  hubEventsBound = false;
});
</script>

<style scoped>
.ml-8 {
  margin-left: 8px;
}
.mb-8 {
  margin-bottom: 8px;
}
.mt-12 {
  margin-top: 12px;
}
.step {
  margin: 8px 0 0;
  font-size: 12px;
  color: var(--cw-text-muted-on-dark);
}
</style>
