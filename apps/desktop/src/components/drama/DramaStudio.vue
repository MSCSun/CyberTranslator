<template>
  <CreativeWorkspaceShell
    ref="shellRef"
    appearance="theme"
    eyebrow="AI 漫剧 · 创作工作台"
    :title="store.currentProject?.title || '选择或创建项目'"
    :subtitle="episodeSubtitle"
    :error="store.error || undefined"
    :empty="!store.currentProject"
    empty-text="请从「漫剧项目」选择或创建项目"
    rail-label="剧集"
    editor-label="剧本与分镜"
    :ai-visible="aiPanel.visible"
    :ai-status="aiPanel.status"
    :phase="workspacePhase"
  >
    <template #title-aside>
      <nav class="drama-flow-hint" aria-label="创作流程">
        <span
          v-for="(step, idx) in flowSteps"
          :key="step.key"
          class="drama-flow-hint__item"
          :class="{ 'is-active': flowActiveKey === step.key }"
        >
          <span v-if="idx > 0" class="drama-flow-hint__sep" aria-hidden="true">→</span>
          <span class="drama-flow-hint__label">{{ step.label }}</span>
        </span>
      </nav>
    </template>

    <template #header-actions>
      <CyberButton plain @click="goProjects">返回项目列表</CyberButton>
      <CyberButton plain :disabled="!store.currentProject" @click="addEpisode">新增剧集</CyberButton>
    </template>

    <template #rail>
      <el-menu :default-active="store.currentEpisode?.id" @select="onSelectEpisode">
        <el-menu-item v-for="ep in store.currentProject?.episodes ?? []" :key="ep.id" :index="ep.id">
          <span>{{ ep.title }}</span>
          <el-tag size="small" class="ml-8">{{ episodeStatusLabel(ep.status) }}</el-tag>
        </el-menu-item>
      </el-menu>
    </template>

    <template #stage>
      <el-empty v-if="!store.currentEpisode" description="请先新增或选择剧集" />
      <video v-else-if="videoSrc" ref="videoRef" :src="videoSrc" controls class="cw-stage-video" />
      <div v-else class="cw-stage-lyrics">
        <p v-if="draftSynopsis" class="cw-stage-synopsis">{{ draftSynopsis }}</p>
        <p v-else class="cw-stage-lyrics--empty">选择剧集后，可按标题旁流程依次操作</p>
        <p v-if="draftShots.length" class="cw-stage-shots">
          {{ draftShots.length }} 个分镜 · {{ draftCharacters.length }} 人 ·
          {{ draftShots[0]?.visualPrompt?.slice(0, 48) }}…
        </p>
      </div>
      <div v-if="store.activeJob && store.activeJob.status <= 1" class="cw-job-progress">
        <el-progress
          :percentage="Math.round((store.activeJob.progress || 0) * 100)"
          :status="store.activeJob.status === 1 ? undefined : 'warning'"
        />
        <p v-if="store.activeJob.currentStep" class="step">{{ store.activeJob.currentStep }}</p>
      </div>
      <el-alert
        v-if="store.currentEpisode?.lastError"
        :title="store.currentEpisode.lastError"
        type="error"
        show-icon
        :closable="false"
        class="mt-12"
      />
    </template>

    <template v-if="videoSrc" #stage-overlay>
      <CyberButton plain size="small" @click="downloadVideo">下载 MP4</CyberButton>
      <CyberButton plain size="small" :loading="clearingVideo" @click="clearVideo">删除成片</CyberButton>
    </template>

    <template #editor>
      <el-empty v-if="!store.currentEpisode" description="请先新增或选择剧集" />
      <template v-else>
        <el-form label-position="top" class="script-form">
          <el-form-item label="梗概">
            <el-input v-model="draftSynopsis" type="textarea" :rows="2" />
          </el-form-item>
        </el-form>
        <el-tabs v-model="editorTab">
          <el-tab-pane label="分镜" name="shots">
            <DramaShotTable
              v-model:shots="draftShots"
              :project-id="store.currentProject?.id"
              :episode-id="store.currentEpisode?.id"
              @regen-shot="regenShot"
              @download-shot="downloadShotMaterials"
              @delete-asset="onDeleteAsset"
            />
          </el-tab-pane>
          <el-tab-pane label="人物" name="characters">
            <DramaCharacterPanel
              v-model:characters="draftCharacters"
              :project-id="store.currentProject?.id"
              :episode-id="store.currentEpisode?.id"
              @regen-portrait="regenPortrait"
              @delete-asset="onDeleteAsset"
            />
          </el-tab-pane>
        </el-tabs>
      </template>
    </template>

    <template v-if="aiPanel.visible" #ai-badge>
      <el-tag size="small" type="primary">{{ aiPanel.mode === 'stream' ? '剧本 Markdown' : 'AI 交互' }}</el-tag>
    </template>

    <template v-if="aiPanel.visible" #ai>
      <div class="drama-ai-log">
        <div
          v-for="(line, i) in aiPanel.lines"
          :key="i"
          class="drama-ai-log__line"
          :class="`is-${line.kind}`"
        >
          <span class="drama-ai-log__time">{{ line.time }}</span>
          <span class="drama-ai-log__msg">{{ line.message }}</span>
          <img
            v-if="line.thumbUrl"
            class="drama-ai-log__thumb"
            :src="line.thumbUrl"
            alt=""
          />
        </div>
        <pre v-if="aiPanel.text" class="drama-ai-log__stream">{{ aiPanel.text }}</pre>
        <p v-if="!aiPanel.lines.length && !aiPanel.text" class="drama-ai-log__empty">等待 AI 输出…</p>
      </div>
    </template>

    <template v-if="store.currentEpisode" #bottom-bar>
      <div class="cw-bottom-col">
        <div class="cw-bottom-meta">
          <p class="cw-bottom-meta__title">{{ store.currentEpisode.title }}</p>
          <p class="cw-bottom-meta__sub">{{ episodeStatusLabel(store.currentEpisode.status) }}</p>
        </div>
      </div>
      <div class="cw-bottom-col cw-bottom-col--center cw-bottom-actions">
        <CyberButton plain size="small" :loading="scriptStreaming" @click="openGenerate(DramaJobType.Script, true)">流式剧本</CyberButton>
        <CyberButton plain size="small" :loading="generatingScript" @click="openGenerate(DramaJobType.Script)">生成剧本</CyberButton>
        <CyberButton plain size="small" :loading="generatingStoryboard" @click="openGenerate(DramaJobType.Storyboard)">补充分镜</CyberButton>
        <CyberButton plain size="small" :loading="generatingCharacters" @click="openGenerate(DramaJobType.CharacterSheet)">生成人物表</CyberButton>
        <CyberButton plain size="small" :loading="generatingPortraits" @click="openGenerate(DramaJobType.CharacterPortrait)">生成情绪版</CyberButton>
        <CyberButton plain size="small" :loading="generatingKeyframes" @click="openGenerate(DramaJobType.Keyframe)">生成分镜图</CyberButton>
        <CyberButton plain size="small" :loading="generatingMotion" @click="openGenerate(DramaJobType.Motion)">生成动态</CyberButton>
        <CyberButton plain size="small" @click="saveScript">保存</CyberButton>
        <CyberButton size="small" :loading="rendering" @click="showRenderDialog = true">出素材/成片</CyberButton>
      </div>
      <div class="cw-bottom-col cw-bottom-col--end">
        <CyberButton plain size="small" :loading="exportingMaterials" @click="downloadAllMaterials">下载素材库</CyberButton>
        <CyberButton plain size="small" @click="exportMd">导出 MD</CyberButton>
      </div>
    </template>

    <DramaGenerateDialog
      v-model="showGenerateDialog"
      :job-type="pendingJobType"
      :confirming="generateConfirming"
      @confirm="onConfirmGenerate"
    />
    <DramaRenderDialog v-model="showRenderDialog" @confirm="onConfirmRender" />
  </CreativeWorkspaceShell>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import type { HubConnection } from '@microsoft/signalr';
import CyberButton from '../CyberButton.vue';
import CreativeWorkspaceShell from '../workspace/CreativeWorkspaceShell.vue';
import DramaShotTable from './DramaShotTable.vue';
import DramaCharacterPanel from './DramaCharacterPanel.vue';
import DramaRenderDialog from './DramaRenderDialog.vue';
import DramaGenerateDialog from './DramaGenerateDialog.vue';
import { useDramaStore } from '../../stores/drama';
import { useTranslationStore } from '../../stores/translation';
import {
  dramaAssetPath,
  dramaMaterialsExportPath,
  dramaVideoPath,
  DramaJobType,
  episodeStatusLabel,
  exportDramaMarkdown,
  jobTypeLabel,
  type DramaJobProgressPayload,
  type DramaLlmOptions,
  type DramaMediaOptions,
  type DramaScriptCharacter,
  type DramaScriptShot
} from '../../api/drama';
import { getSharedDramaHub, stopSharedDramaHub } from '../../api/dramaHub';
import { api, getErrorMessage } from '../../api/http';

interface AiLogLine {
  time: string;
  message: string;
  kind: 'info' | 'asset' | 'done' | 'error';
  thumbUrl?: string;
}

const props = defineProps<{ initialProjectId?: string | null }>();

const store = useDramaStore();
const navStore = useTranslationStore();
const shellRef = ref<InstanceType<typeof CreativeWorkspaceShell> | null>(null);
const scriptStreaming = ref(false);
const generatingScript = ref(false);
const generatingStoryboard = ref(false);
const generatingCharacters = ref(false);
const generatingPortraits = ref(false);
const generatingKeyframes = ref(false);
const generatingMotion = ref(false);
const rendering = ref(false);
const clearingVideo = ref(false);
const exportingMaterials = ref(false);
const showRenderDialog = ref(false);
const showGenerateDialog = ref(false);
const pendingJobType = ref(DramaJobType.Script);
const pendingStream = ref(false);
const generateConfirming = ref(false);
const editorTab = ref('shots');
const draftSynopsis = ref('');
const draftShots = ref<DramaScriptShot[]>([]);
const draftCharacters = ref<DramaScriptCharacter[]>([]);
const videoSrc = ref('');
const videoRef = ref<HTMLVideoElement | null>(null);
const aiPanel = ref<{
  visible: boolean;
  mode: 'stream' | 'job';
  text: string;
  status: string;
  lines: AiLogLine[];
}>({ visible: false, mode: 'job', text: '', status: '准备中…', lines: [] });
let hub: HubConnection | null = null;
let hubEventsBound = false;
let videoObjectUrl: string | null = null;
let activeEpisodeId: string | null = null;
const aiThumbBlobUrls: string[] = [];

const flowSteps = [
  { key: 'script', label: '生成剧本', jobType: DramaJobType.Script },
  { key: 'storyboard', label: '补充分镜', jobType: DramaJobType.Storyboard },
  { key: 'characters', label: '生成人物表', jobType: DramaJobType.CharacterSheet },
  { key: 'portraits', label: '情绪版', jobType: DramaJobType.CharacterPortrait },
  { key: 'keyframes', label: '分镜图', jobType: DramaJobType.Keyframe },
  { key: 'motion', label: '动态镜头', jobType: DramaJobType.Motion },
  { key: 'compose', label: '合成成片', jobType: DramaJobType.Render }
] as const;

const flowActiveKey = computed(() => {
  const job = store.activeJob;
  if (job && job.status <= 1) {
    const match = flowSteps.find(s => s.jobType === job.jobType);
    if (match) return match.key;
  }
  if (videoSrc.value) return 'compose';
  if (draftShots.value.some(s => s.clipPath)) return 'motion';
  if (draftShots.value.some(s => s.keyframePath)) return 'keyframes';
  if (draftCharacters.value.some(c => (c.referenceImagePaths?.length ?? 0) > 0)) return 'portraits';
  if (draftCharacters.value.some(c => c.imagePrompt || c.appearance)) return 'characters';
  if (draftShots.value.some(s => s.visualPrompt || s.shotSize)) return 'storyboard';
  if (draftShots.value.length || draftSynopsis.value) return 'script';
  return 'script';
});

const episodeSubtitle = computed(() => {
  const p = store.currentProject;
  if (!p) return '';
  const parts = [p.novelTitle, p.skillName || '默认 SKILL'].filter(Boolean);
  return parts.join(' · ');
});

const workspacePhase = computed(() => {
  if (store.activeJob && store.activeJob.status <= 1) return 'generating';
  if (store.currentEpisode?.videoUrl) return 'preview';
  if (store.currentEpisode) return 'focus';
  return 'idle';
});

function syncDraftFromEpisode() {
  const ep = store.currentEpisode;
  if (!ep?.script) {
    draftSynopsis.value = '';
    draftShots.value = [];
    draftCharacters.value = [];
    return;
  }
  draftSynopsis.value = ep.script.synopsis ?? '';
  draftShots.value = (ep.script.shots ?? []).map(s => ({ ...s }));
  draftCharacters.value = (ep.script.characters ?? []).map(c => ({ ...c }));
}

async function scrollAiStreamToBottom() {
  await shellRef.value?.scrollAiToBottom();
}

function nowTime() {
  return new Date().toLocaleTimeString('zh-CN', { hour12: false });
}

function openAiPanel(mode: 'stream' | 'job', status: string) {
  for (const url of aiThumbBlobUrls) URL.revokeObjectURL(url);
  aiThumbBlobUrls.length = 0;
  aiPanel.value = { visible: true, mode, text: '', status, lines: [] };
  shellRef.value?.openAiDrawer();
}

function appendAiLog(message: string, kind: AiLogLine['kind'] = 'info', thumbUrl?: string) {
  aiPanel.value.lines.push({ time: nowTime(), message, kind, thumbUrl });
  if (aiPanel.value.lines.length > 200) aiPanel.value.lines.splice(0, aiPanel.value.lines.length - 200);
  void scrollAiStreamToBottom();
}

async function loadAiThumb(relativePath: string): Promise<string | undefined> {
  if (!store.currentProject || !store.currentEpisode) return undefined;
  try {
    const { data } = await api.get<Blob>(
      dramaAssetPath(store.currentProject.id, store.currentEpisode.id, relativePath),
      { responseType: 'blob' }
    );
    const url = URL.createObjectURL(data);
    aiThumbBlobUrls.push(url);
    return url;
  } catch {
    return undefined;
  }
}

function goProjects() {
  navStore.activeModule = 'drama-projects';
}

async function onSelectEpisode(episodeId: string) {
  if (!store.currentProject) return;
  await store.selectEpisode(store.currentProject.id, episodeId);
  syncDraftFromEpisode();
  await loadVideo();
}

async function addEpisode() {
  if (!store.currentProject) return;
  const n = store.currentProject.episodes.length + 1;
  await store.addEpisode(`第 ${n} 集`, 60);
  syncDraftFromEpisode();
}

async function saveScript() {
  if (!store.currentEpisode) return;
  try {
    await store.saveEpisodeScript({
      synopsis: draftSynopsis.value,
      characters: draftCharacters.value,
      shots: draftShots.value
    });
    ElMessage.success('已保存剧本');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存失败'));
  }
}

async function exportMd() {
  if (!store.currentProject || !store.currentEpisode) return;
  try {
    const { markdown } = await exportDramaMarkdown(store.currentProject.id, store.currentEpisode.id);
    const blob = new Blob([markdown], { type: 'text/markdown;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `${store.currentEpisode.title || 'script'}.md`;
    a.click();
    URL.revokeObjectURL(url);
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '导出失败'));
  }
}

async function ensureHub() {
  if (!hub || hub.state !== 'Connected') {
    hub = await getSharedDramaHub();
    bindHubEvents(hub);
  }
  return hub;
}

async function beginJobUi(label: string) {
  await ensureHub();
  openAiPanel('job', `${label}进行中…`);
  appendAiLog(`已提交「${label}」任务，等待服务端执行…`);
}

function openGenerate(jobType: number, stream = false) {
  if (!store.currentEpisode) {
    ElMessage.warning('请先选择剧集');
    return;
  }
  if (jobType === DramaJobType.Motion && !draftShots.value.some(s => s.keyframePath)) {
    ElMessage.warning('请先生成分镜图');
    return;
  }
  pendingJobType.value = jobType;
  pendingStream.value = stream;
  showGenerateDialog.value = true;
}

async function onConfirmGenerate(payload: DramaLlmOptions & DramaMediaOptions) {
  if (!store.currentProject || !store.currentEpisode) return;
  showGenerateDialog.value = false;
  generateConfirming.value = true;
  const jobType = pendingJobType.value;
  const asStream = pendingStream.value;
  try {
    if (jobType === DramaJobType.Script && asStream) {
      await runStreamScript(payload);
      return;
    }
    switch (jobType) {
      case DramaJobType.Script:
        generatingScript.value = true;
        await beginJobUi('生成剧本');
        await store.startScriptJob(payload);
        ElMessage.success('已提交剧本生成任务');
        break;
      case DramaJobType.Storyboard:
        generatingStoryboard.value = true;
        await beginJobUi('补充分镜');
        await store.startStoryboardJob(payload);
        ElMessage.success('已提交分镜生成任务');
        break;
      case DramaJobType.CharacterSheet:
        generatingCharacters.value = true;
        editorTab.value = 'characters';
        await beginJobUi('生成人物表');
        await store.startCharacterSheetJob(payload);
        ElMessage.success('已提交人物表任务');
        break;
      case DramaJobType.CharacterPortrait:
        generatingPortraits.value = true;
        editorTab.value = 'characters';
        await beginJobUi('生成情绪版');
        await store.startCharacterPortraitJob(payload);
        ElMessage.success('已提交情绪版出图任务');
        break;
      case DramaJobType.Keyframe:
        generatingKeyframes.value = true;
        editorTab.value = 'shots';
        await beginJobUi('生成分镜图');
        await store.startKeyframeJob(payload);
        ElMessage.success('已提交分镜出图任务');
        break;
      case DramaJobType.Motion:
        generatingMotion.value = true;
        editorTab.value = 'shots';
        await beginJobUi('生成动态镜头');
        await store.startMotionJob(payload);
        ElMessage.success('已提交动态镜头任务（使用 Video 用途模型）');
        break;
      default:
        break;
    }
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '提交失败'));
    appendAiLog(getErrorMessage(e, '提交失败'), 'error');
  } finally {
    generateConfirming.value = false;
    generatingScript.value = false;
    generatingStoryboard.value = false;
    generatingCharacters.value = false;
    generatingPortraits.value = false;
    generatingKeyframes.value = false;
    generatingMotion.value = false;
  }
}

async function runStreamScript(payload: DramaLlmOptions) {
  if (!store.currentProject || !store.currentEpisode) {
    ElMessage.warning('请先选择剧集');
    return;
  }
  scriptStreaming.value = true;
  activeEpisodeId = store.currentEpisode.id;
  openAiPanel('stream', '正在连接 AI…');
  appendAiLog('开始流式生成剧本 Markdown…');
  try {
    const connection = await ensureHub();
    aiPanel.value.status = 'AI 正在生成剧本…';
    await connection.invoke('StreamScriptMarkdown', store.currentProject.id, store.currentEpisode.id, {
      extraHint: payload.extraHint ?? '',
      temperature: payload.temperature,
      maxShots: payload.maxShots,
      sourceChapterId: payload.sourceChapterId
    });
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '流式生成失败，请确认已在「AI 模型配置」中设置漫剧用途模型'));
    appendAiLog(getErrorMessage(e, '流式生成失败'), 'error');
    scriptStreaming.value = false;
    activeEpisodeId = null;
  }
}

async function regenShot(index: number) {
  generatingKeyframes.value = true;
  try {
    await beginJobUi(`重生成第 ${index} 镜`);
    await store.startKeyframeJob({ shotIndexes: [index] });
    ElMessage.success(`已提交第 ${index} 镜重生成`);
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '提交失败'));
    appendAiLog(getErrorMessage(e, '提交失败'), 'error');
  } finally {
    generatingKeyframes.value = false;
  }
}

async function regenPortrait(name: string) {
  generatingPortraits.value = true;
  try {
    await beginJobUi(`重跑 ${name} 情绪版`);
    await store.startCharacterPortraitJob({ characterName: name });
    ElMessage.success(`已提交 ${name} 情绪版重跑`);
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '提交失败'));
    appendAiLog(getErrorMessage(e, '提交失败'), 'error');
  } finally {
    generatingPortraits.value = false;
  }
}

async function onConfirmRender(payload: {
  providerName?: string;
  enableTts: boolean;
  enableBgm: boolean;
  bgmMusicProjectId?: string;
  enableSfx?: boolean;
  autoMatchBgm?: boolean;
  materialsOnly?: boolean;
}) {
  if (!store.currentEpisode) return;
  rendering.value = true;
  showRenderDialog.value = false;
  try {
    const materialsOnly = !!payload.materialsOnly;
    await beginJobUi(materialsOnly ? '生成素材音轨' : '精致成片');
    await store.startRenderJob(payload);
    ElMessage.success(
      materialsOnly
        ? '已提交素材生成（TTS/音效，不拼接）。完成后可「下载素材库」'
        : '已提交精致成片（TTS + 音效 + 智能 BGM）'
    );
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '提交失败'));
    appendAiLog(getErrorMessage(e, '提交失败'), 'error');
  } finally {
    rendering.value = false;
  }
}

async function downloadMaterialsZip(shotIndex?: number) {
  const ep = store.currentEpisode;
  const project = store.currentProject;
  if (!ep || !project) return;
  exportingMaterials.value = true;
  try {
    const path = dramaMaterialsExportPath(project.id, ep.id, shotIndex);
    const { data } = await api.get<Blob>(path, { responseType: 'blob' });
    const url = URL.createObjectURL(data);
    const a = document.createElement('a');
    a.href = url;
    a.download =
      shotIndex != null
        ? `${ep.title || 'episode'}-shot-${String(shotIndex).padStart(3, '0')}.zip`
        : `${ep.title || 'episode'}-materials.zip`;
    a.click();
    URL.revokeObjectURL(url);
    ElMessage.success(shotIndex != null ? `第 ${shotIndex} 镜素材已下载` : '素材库已下载');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '素材下载失败'));
  } finally {
    exportingMaterials.value = false;
  }
}

function downloadAllMaterials() {
  void downloadMaterialsZip();
}

function downloadShotMaterials(index: number) {
  void downloadMaterialsZip(index);
}

async function onDeleteAsset(relativePath: string) {
  try {
    await store.removeEpisodeAsset(relativePath);
    syncDraftFromEpisode();
    ElMessage.success('已删除资源并更新剧集');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '删除资源失败'));
    await store.refreshCurrentEpisode();
    syncDraftFromEpisode();
  }
}

async function clearVideo() {
  if (!store.currentEpisode) return;
  clearingVideo.value = true;
  try {
    await store.removeEpisodeVideo();
    syncDraftFromEpisode();
    await loadVideo();
    ElMessage.success('已删除成片');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '删除成片失败'));
  } finally {
    clearingVideo.value = false;
  }
}

async function loadVideo() {
  if (videoObjectUrl) {
    URL.revokeObjectURL(videoObjectUrl);
    videoObjectUrl = null;
  }
  videoSrc.value = '';
  const ep = store.currentEpisode;
  if (!ep?.videoUrl || !store.currentProject) return;
  try {
    const path = dramaVideoPath(store.currentProject.id, ep.id);
    const { data } = await api.get<Blob>(path, { responseType: 'blob' });
    videoObjectUrl = URL.createObjectURL(data);
    videoSrc.value = videoObjectUrl;
  } catch {
    videoSrc.value = '';
  }
}

async function downloadVideo() {
  const ep = store.currentEpisode;
  if (!ep?.videoUrl || !store.currentProject) return;
  try {
    const path = dramaVideoPath(store.currentProject.id, ep.id);
    const { data } = await api.get<Blob>(path, { responseType: 'blob' });
    const url = URL.createObjectURL(data);
    const a = document.createElement('a');
    a.href = url;
    a.download = `${ep.title || 'episode'}.mp4`;
    a.click();
    URL.revokeObjectURL(url);
  } catch {
    ElMessage.error('下载失败');
  }
}

function isCurrentEpisode(episodeId?: string) {
  return !!episodeId && episodeId === activeEpisodeId && episodeId === store.currentEpisode?.id;
}

function bindHubEvents(connection: HubConnection) {
  if (hubEventsBound) return;
  hubEventsBound = true;

  connection.on('ScriptStarted', (payload: { episodeId?: string }) => {
    if (!isCurrentEpisode(payload.episodeId)) return;
    aiPanel.value.status = 'AI 正在生成剧本…';
    appendAiLog('流式输出已开始');
  });

  connection.on('ScriptChunk', (payload: { episodeId?: string; text?: string }) => {
    if (!isCurrentEpisode(payload.episodeId)) return;
    aiPanel.value.text += payload.text ?? '';
    void scrollAiStreamToBottom();
  });

  connection.on('ScriptCompleted', async (payload: { episodeId?: string; markdown?: string }) => {
    if (!isCurrentEpisode(payload.episodeId)) return;
    aiPanel.value.text = payload.markdown ?? aiPanel.value.text;
    aiPanel.value.status = '流式生成完成';
    appendAiLog('流式 Markdown 预览完成（未结构化入库，请用「生成剧本」落库）', 'done');
    scriptStreaming.value = false;
    activeEpisodeId = null;
    ElMessage.success('剧本 Markdown 预览完成（结构化任务请使用「生成剧本」）');
  });

  connection.on('ScriptFailed', (payload: { episodeId?: string; message?: string }) => {
    if (!isCurrentEpisode(payload.episodeId)) return;
    aiPanel.value.status = payload.message ?? '生成失败';
    appendAiLog(payload.message ?? '流式生成失败', 'error');
    scriptStreaming.value = false;
    activeEpisodeId = null;
    ElMessage.error(payload.message ?? '流式生成失败');
  });

  connection.on('JobStarted', (job: import('../../api/drama').DramaGenerationJobSummary) => {
    if (job.episodeId !== store.currentEpisode?.id) return;
    store.setActiveJob(job);
    if (!aiPanel.value.visible || aiPanel.value.mode !== 'job') {
      openAiPanel('job', `${jobTypeLabel(job.jobType)}进行中…`);
    }
    aiPanel.value.status = `${jobTypeLabel(job.jobType)}进行中…`;
    appendAiLog(`任务已开始：${jobTypeLabel(job.jobType)}`);
  });

  connection.on('JobProgress', async (payload: DramaJobProgressPayload) => {
    if (payload.episodeId !== store.currentEpisode?.id) return;
    if (!store.activeJob || store.activeJob.id !== payload.jobId) {
      if (payload.jobId) {
        store.setActiveJob({
          id: payload.jobId,
          episodeId: payload.episodeId,
          jobType: store.activeJob?.jobType ?? DramaJobType.Script,
          providerName: store.activeJob?.providerName ?? '',
          status: 1,
          progress: payload.progress ?? 0,
          currentStep: payload.step,
          createdAt: store.activeJob?.createdAt ?? new Date().toISOString()
        });
      }
    } else {
      store.setActiveJob({
        ...store.activeJob,
        progress: payload.progress ?? store.activeJob.progress,
        currentStep: payload.step ?? store.activeJob.currentStep,
        status: 1
      });
    }

    if (!aiPanel.value.visible) {
      openAiPanel('job', payload.message || payload.step || '处理中…');
    }
    if (payload.message || payload.step) {
      aiPanel.value.status = payload.message || payload.step || aiPanel.value.status;
    }

    let thumbUrl: string | undefined;
    const imageKinds = new Set(['keyframe', 'portrait', 'emotion', 'image']);
    if (payload.relativePath && payload.assetKind && imageKinds.has(payload.assetKind)) {
      thumbUrl = await loadAiThumb(payload.relativePath);
    }
    if (payload.message) {
      appendAiLog(
        payload.message,
        payload.assetKind ? 'asset' : 'info',
        thumbUrl
      );
    }

    if (payload.scriptUpdated) {
      await store.refreshCurrentEpisode();
      syncDraftFromEpisode();
    }
  });

  connection.on('JobCompleted', async (payload: { jobId?: string; episodeId?: string }) => {
    if (payload.episodeId !== store.currentEpisode?.id) return;
    const label = store.activeJob ? jobTypeLabel(store.activeJob.jobType) : '任务';
    appendAiLog(`${label}完成，结果已刷新`, 'done');
    aiPanel.value.status = `${label}完成`;
    await store.refreshProject();
    syncDraftFromEpisode();
    await loadVideo();
    ElMessage.success(`${label}完成`);
  });

  connection.on('JobFailed', (payload: { jobId?: string; message?: string }) => {
    if (!store.activeJob || store.activeJob.id !== payload.jobId) return;
    appendAiLog(payload.message ?? '任务失败', 'error');
    aiPanel.value.status = payload.message ?? '任务失败';
    ElMessage.error(payload.message ?? '任务失败');
    void store.refreshCurrentEpisode();
  });
}

watch(
  () => props.initialProjectId,
  id => {
    if (id) void store.openProject(id);
  },
  { immediate: true }
);

watch(
  () => store.currentEpisode?.id,
  () => {
    syncDraftFromEpisode();
    void loadVideo();
  }
);

onMounted(async () => {
  if (props.initialProjectId) {
    await store.openProject(props.initialProjectId);
    syncDraftFromEpisode();
    await loadVideo();
  }
  try {
    await ensureHub();
  } catch {
    /* hub optional on mount */
  }
});

onBeforeUnmount(() => {
  if (videoObjectUrl) URL.revokeObjectURL(videoObjectUrl);
  for (const url of aiThumbBlobUrls) URL.revokeObjectURL(url);
  void stopSharedDramaHub();
});
</script>

<style scoped>
.ml-8 {
  margin-left: 8px;
}
.mt-12 {
  margin-top: 12px;
}
.script-form {
  margin-bottom: 12px;
}
.step {
  margin: 8px 0 0;
  font-size: 12px;
  color: var(--color-text-secondary);
}
.cw-stage-synopsis {
  max-width: 640px;
  margin: 0 auto 12px;
  text-align: center;
  font-size: 16px;
  line-height: 1.7;
  color: var(--color-text);
}
.cw-stage-shots {
  margin: 0;
  text-align: center;
  font-size: 13px;
  color: var(--color-text-secondary);
}
.cw-bottom-actions {
  flex-wrap: wrap;
  gap: 4px;
  justify-content: center;
}
.cw-bottom-meta__title {
  margin: 0;
  font-size: 14px;
  font-weight: 600;
  color: var(--color-text);
}
.cw-bottom-meta__sub {
  margin: 4px 0 0;
  font-size: 12px;
  color: var(--color-text-secondary);
}

.drama-flow-hint {
  display: inline-flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 2px 0;
  max-width: 100%;
  padding: 4px 10px;
  border-radius: 999px;
  background: var(--color-surface-muted);
  border: 1px solid var(--color-border);
  font-size: 12px;
  line-height: 1.3;
  color: var(--color-text-secondary);
}

.drama-flow-hint__item {
  display: inline-flex;
  align-items: center;
}

.drama-flow-hint__sep {
  margin: 0 6px;
  color: var(--color-text-muted);
}

.drama-flow-hint__label {
  white-space: nowrap;
}

.drama-flow-hint__item.is-active .drama-flow-hint__label {
  color: var(--color-text);
  font-weight: 600;
}

.drama-ai-log {
  display: flex;
  flex-direction: column;
  gap: 8px;
  font-size: 13px;
  line-height: 1.5;
  color: var(--color-text);
}

.drama-ai-log__line {
  display: grid;
  grid-template-columns: auto 1fr;
  gap: 4px 8px;
  padding: 6px 0;
  border-bottom: 1px solid var(--color-border);
}

.drama-ai-log__time {
  font-size: 11px;
  color: var(--color-text-muted);
  font-variant-numeric: tabular-nums;
}

.drama-ai-log__msg {
  grid-column: 2;
}

.drama-ai-log__line.is-done .drama-ai-log__msg {
  color: var(--el-color-success);
}

.drama-ai-log__line.is-error .drama-ai-log__msg {
  color: var(--el-color-danger);
}

.drama-ai-log__line.is-asset .drama-ai-log__msg {
  color: var(--color-text);
  font-weight: 500;
}

.drama-ai-log__thumb {
  grid-column: 2;
  width: 72px;
  height: 96px;
  object-fit: cover;
  border-radius: var(--radius-sm, 8px);
  border: 1px solid var(--color-border);
  background: var(--color-surface-muted);
}

.drama-ai-log__stream {
  margin: 0;
  white-space: pre-wrap;
  word-break: break-word;
  font-family: inherit;
  font-size: 13px;
  line-height: 1.6;
}

.drama-ai-log__empty {
  margin: 0;
  color: var(--color-text-secondary);
}
</style>
