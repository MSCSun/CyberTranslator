<template>
  <div class="music-player" :class="{ 'music-player--bar': variant === 'bar' }">
    <audio
      v-if="src"
      ref="audioRef"
      :src="src"
      preload="metadata"
      @timeupdate="onTimeUpdate"
      @loadedmetadata="onLoaded"
      @ended="onEnded"
    />
    <canvas
      v-if="showWaveform && variant !== 'bar'"
      ref="canvasRef"
      class="waveform-canvas"
      height="48"
    />
    <div class="controls">
      <el-button circle :disabled="!src" class="play-btn" @click="togglePlay">
        <el-icon><component :is="playing ? VideoPause : VideoPlay" /></el-icon>
      </el-button>
      <el-slider
        v-model="currentTime"
        :max="duration || 1"
        :step="0.1"
        :disabled="!src"
        class="progress"
        @change="seek"
      />
      <span class="time">{{ formatTime(currentTime) }} / {{ formatTime(duration) }}</span>
    </div>
  </div>
</template>

<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue';
import { VideoPause, VideoPlay } from '@element-plus/icons-vue';

const emit = defineEmits<{
  'update:currentTime': [value: number];
  'update:duration': [value: number];
  'update:playing': [value: boolean];
}>();

const props = withDefaults(
  defineProps<{
    src?: string;
    showWaveform?: boolean;
    /** bar = 底部控制栏紧凑模式 */
    variant?: 'default' | 'bar';
  }>(),
  { showWaveform: true, variant: 'default' }
);

const audioRef = ref<HTMLAudioElement | null>(null);
const canvasRef = ref<HTMLCanvasElement | null>(null);
const playing = ref(false);
const currentTime = ref(0);
const duration = ref(0);
let audioContext: AudioContext | null = null;
let mediaSource: MediaElementAudioSourceNode | null = null;
let analyser: AnalyserNode | null = null;
let animationId = 0;
let progressFrameId = 0;

function resetAnalyserGraph() {
  mediaSource = null;
  analyser = null;
}

/** 为歌词舞台等提供频谱数据；可重复调用 */
function ensureAnalyser(): AnalyserNode | null {
  const audio = audioRef.value;
  if (!audio) return null;
  try {
    audioContext ??= new AudioContext();
    if (audioContext.state === 'suspended') {
      void audioContext.resume();
    }
    if (!mediaSource || !analyser) {
      mediaSource = audioContext.createMediaElementSource(audio);
      analyser = audioContext.createAnalyser();
      analyser.fftSize = 256;
      analyser.smoothingTimeConstant = 0.78;
      mediaSource.connect(analyser);
      analyser.connect(audioContext.destination);
    }
    return analyser;
  } catch {
    return analyser;
  }
}

function getFrequencyData(out: Uint8Array): boolean {
  const node = ensureAnalyser();
  if (!node) return false;
  node.getByteFrequencyData(out);
  return true;
}

defineExpose({
  ensureAnalyser,
  getFrequencyData,
  playing
});

function formatTime(sec: number) {
  const m = Math.floor(sec / 60);
  const s = Math.floor(sec % 60);
  return `${m}:${s.toString().padStart(2, '0')}`;
}

function togglePlay() {
  const audio = audioRef.value;
  if (!audio) return;
  if (playing.value) {
    audio.pause();
    playing.value = false;
    stopProgressLoop();
  } else {
    ensureAnalyser();
    void audio.play();
    playing.value = true;
    drawWaveform();
    startProgressLoop();
  }
  emit('update:playing', playing.value);
}

function startProgressLoop() {
  stopProgressLoop();
  const tick = () => {
    const audio = audioRef.value;
    if (!audio || !playing.value) return;
    const time = audio.currentTime;
    if (Math.abs(time - currentTime.value) > 0.01) {
      currentTime.value = time;
      emit('update:currentTime', time);
    }
    progressFrameId = requestAnimationFrame(tick);
  };
  progressFrameId = requestAnimationFrame(tick);
}

function stopProgressLoop() {
  if (progressFrameId) {
    cancelAnimationFrame(progressFrameId);
    progressFrameId = 0;
  }
}

function seek(val: number) {
  const audio = audioRef.value;
  if (!audio) return;
  audio.currentTime = val;
  currentTime.value = val;
  emit('update:currentTime', val);
}

function onTimeUpdate() {
  const time = audioRef.value?.currentTime ?? 0;
  currentTime.value = time;
  emit('update:currentTime', time);
}

function onLoaded() {
  const dur = audioRef.value?.duration ?? 0;
  duration.value = dur;
  emit('update:duration', dur);
  void initWaveform();
}

async function initWaveform() {
  if (props.variant === 'bar' || !props.showWaveform || !props.src || !canvasRef.value) return;
  try {
    audioContext ??= new AudioContext();
    const response = await fetch(props.src, { credentials: 'include' });
    const buffer = await audioContext.decodeAudioData(await response.arrayBuffer());
    drawStaticWaveform(buffer);
  } catch {
    drawPlaceholder();
  }
}

function drawStaticWaveform(buffer: AudioBuffer) {
  const canvas = canvasRef.value;
  if (!canvas) return;
  const ctx = canvas.getContext('2d');
  if (!ctx) return;
  canvas.width = canvas.offsetWidth * (window.devicePixelRatio || 1);
  const data = buffer.getChannelData(0);
  const step = Math.floor(data.length / canvas.width);
  const mid = canvas.height / 2;
  ctx.clearRect(0, 0, canvas.width, canvas.height);
  ctx.fillStyle = 'hsl(var(--cw-accent-h, 268) 62% 62%)';
  for (let i = 0; i < canvas.width; i++) {
    let min = 1;
    let max = -1;
    for (let j = 0; j < step; j++) {
      const v = data[i * step + j] ?? 0;
      if (v < min) min = v;
      if (v > max) max = v;
    }
    const h = Math.max(2, (max - min) * mid);
    ctx.fillRect(i, mid - h / 2, 1, h);
  }
}

function drawPlaceholder() {
  const canvas = canvasRef.value;
  if (!canvas) return;
  const ctx = canvas.getContext('2d');
  if (!ctx) return;
  canvas.width = canvas.offsetWidth * (window.devicePixelRatio || 1);
  ctx.clearRect(0, 0, canvas.width, canvas.height);
  ctx.fillStyle = 'hsl(var(--cw-accent-h, 268) 45% 45%)';
  for (let i = 0; i < canvas.width; i += 6) {
    const h = 8 + Math.sin(i * 0.08) * 12;
    ctx.fillRect(i, canvas.height / 2 - h / 2, 3, h);
  }
}

function drawWaveform() {
  if (!playing.value) return;
  animationId = requestAnimationFrame(drawWaveform);
}

function onEnded() {
  playing.value = false;
  stopProgressLoop();
  emit('update:playing', false);
}

watch(
  () => props.src,
  () => {
    playing.value = false;
    stopProgressLoop();
    currentTime.value = 0;
    duration.value = 0;
    resetAnalyserGraph();
    emit('update:playing', false);
    emit('update:currentTime', 0);
    emit('update:duration', 0);
    void initWaveform();
  }
);

onBeforeUnmount(() => {
  stopProgressLoop();
  cancelAnimationFrame(animationId);
  void audioContext?.close();
});
</script>

<style scoped>
.music-player {
  display: flex;
  flex-direction: column;
  gap: 8px;
  width: 100%;
}

.music-player--bar {
  gap: 0;
}

.waveform-canvas {
  width: 100%;
  height: 48px;
  border-radius: 6px;
  background: hsl(0 0% 100% / 0.04);
}

.controls {
  display: flex;
  align-items: center;
  gap: 12px;
  width: 100%;
}

.music-player--bar .controls {
  gap: 10px;
}

.music-player--bar .play-btn {
  --el-button-bg-color: hsl(0 0% 100% / 0.12);
  --el-button-border-color: transparent;
  --el-button-text-color: var(--cw-text-on-dark, #fff);
  flex-shrink: 0;
}

.music-player--bar :deep(.el-slider__runway) {
  background: hsl(0 0% 100% / 0.12);
}

.music-player--bar :deep(.el-slider__bar) {
  background: hsl(var(--cw-accent-h, 268) 62% 58%);
}

.music-player--bar :deep(.el-slider__button) {
  border-color: hsl(var(--cw-accent-h, 268) 62% 58%);
}

.progress {
  flex: 1;
  min-width: 0;
}

.time {
  font-size: 12px;
  color: var(--cw-text-muted-on-dark, var(--el-text-color-secondary));
  min-width: 86px;
  flex-shrink: 0;
  font-variant-numeric: tabular-nums;
}
</style>
