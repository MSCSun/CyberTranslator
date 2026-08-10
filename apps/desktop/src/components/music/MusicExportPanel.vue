<template>
  <CyberCard title="导出" class="export-panel">
    <p v-if="!track?.audioUrl" class="hint">生成完成后可在此播放与下载。</p>
    <template v-else>
      <MusicPlayer :src="audioSrc" />
      <div class="actions">
        <CyberButton plain @click="downloadAudio">下载音频</CyberButton>
        <el-text size="small" type="info">版本 v{{ track.version }}</el-text>
      </div>
    </template>
    <el-alert v-if="track?.lastError" :title="track.lastError" type="error" show-icon :closable="false" class="mt-12" />
    <el-progress
      v-if="job && job.status <= 1"
      :percentage="Math.round((job.progress || 0) * 100)"
      :status="job.status === 1 ? undefined : 'warning'"
      class="mt-12"
    />
    <p v-if="job?.currentStep" class="step">{{ job.currentStep }}</p>
  </CyberCard>
</template>

<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import CyberCard from '../CyberCard.vue';
import CyberButton from '../CyberButton.vue';
import MusicPlayer from './MusicPlayer.vue';
import { type MusicGenerationJobSummary, type MusicTrackDetail } from '../../api/music';
import { api } from '../../api/http';

const props = defineProps<{
  track: MusicTrackDetail | null;
  job?: MusicGenerationJobSummary | null;
}>();

const audioSrc = ref('');
let objectUrl: string | null = null;

async function loadAudio() {
  if (objectUrl) {
    URL.revokeObjectURL(objectUrl);
    objectUrl = null;
  }
  audioSrc.value = '';
  if (!props.track?.audioUrl || !props.track.projectId) return;

  try {
    const path = `/api/music/projects/${props.track.projectId}/tracks/${props.track.id}/audio`;
    const { data } = await api.get<Blob>(path, { responseType: 'blob' });
    objectUrl = URL.createObjectURL(data);
    audioSrc.value = objectUrl;
  } catch {
    audioSrc.value = '';
  }
}

async function downloadAudio() {
  if (!props.track?.projectId) return;
  try {
    const path = `/api/music/projects/${props.track.projectId}/tracks/${props.track.id}/audio`;
    const { data } = await api.get<Blob>(path, { responseType: 'blob' });
    const url = URL.createObjectURL(data);
    const a = document.createElement('a');
    a.href = url;
    a.download = `${props.track.title || 'track'}.wav`;
    a.click();
    URL.revokeObjectURL(url);
  } catch {
    ElMessage.error('下载失败');
  }
}

watch(() => props.track?.audioUrl, () => void loadAudio(), { immediate: true });

onBeforeUnmount(() => {
  if (objectUrl) URL.revokeObjectURL(objectUrl);
});
</script>

<style scoped>
.hint {
  color: var(--el-text-color-secondary);
  font-size: 13px;
}
.actions {
  display: flex;
  align-items: center;
  gap: 16px;
  margin-top: 12px;
}
.mt-12 {
  margin-top: 12px;
}
.step {
  font-size: 12px;
  color: var(--el-text-color-secondary);
  margin-top: 4px;
}
</style>
