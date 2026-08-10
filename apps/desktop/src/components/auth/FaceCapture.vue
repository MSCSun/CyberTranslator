<template>
  <div class="face-capture" :class="{ 'face-capture--fill': fillHeight }">
    <div class="face-capture__viewport">
      <video
        ref="videoRef"
        class="face-capture__video"
        autoplay
        playsinline
        muted
      />
      <canvas ref="canvasRef" class="face-capture__canvas" hidden />
      <div
        class="face-capture__frame"
        :class="{ 'face-capture__frame--scanning': auto && cameraReady && !busy }"
        aria-hidden="true"
      />
      <p v-if="statusText" class="face-capture__status">{{ statusText }}</p>
    </div>

    <div v-if="cameras.length > 1" class="face-capture__device">
      <span>摄像头</span>
      <el-select
        v-model="selectedDeviceId"
        placeholder="选择摄像头"
        :disabled="busy"
        @change="onDeviceChange"
      >
        <el-option
          v-for="cam in cameras"
          :key="cam.deviceId"
          :label="cam.label"
          :value="cam.deviceId"
        />
      </el-select>
    </div>

    <div class="face-capture__actions">
      <el-button :disabled="busy" @click="restartCamera">重新开启摄像头</el-button>
      <el-button
        v-if="!auto"
        type="primary"
        :loading="busy"
        :disabled="!cameraReady"
        @click="captureAndSubmit"
      >
        {{ actionLabel }}
      </el-button>
      <el-button
        v-else
        type="primary"
        plain
        :loading="busy"
        :disabled="!cameraReady"
        @click="captureAndSubmit"
      >
        立即识别
      </el-button>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';

const props = withDefaults(
  defineProps<{
    busy?: boolean;
    actionLabel?: string;
    /** 摄像头就绪后自动周期性抓帧识别（登录场景） */
    auto?: boolean;
    /** 自动识别间隔（毫秒） */
    autoIntervalMs?: number;
    /** 开摄像头后等待摆正姿势的时间（毫秒） */
    autoWarmupMs?: number;
    /** 在大模态中占满剩余高度 */
    fillHeight?: boolean;
  }>(),
  {
    busy: false,
    actionLabel: '拍照识别',
    auto: false,
    autoIntervalMs: 1800,
    autoWarmupMs: 1200,
    fillHeight: false
  }
);

const emit = defineEmits<{
  capture: [imageBase64: string];
  error: [message: string];
}>();

interface CameraOption {
  deviceId: string;
  label: string;
}

const videoRef = ref<HTMLVideoElement | null>(null);
const canvasRef = ref<HTMLCanvasElement | null>(null);
const cameraReady = ref(false);
const statusText = ref('正在请求摄像头权限…');
const cameras = ref<CameraOption[]>([]);
const selectedDeviceId = ref('');
let stream: MediaStream | null = null;
let autoWarmupTimer: ReturnType<typeof setTimeout> | null = null;
let autoTimer: ReturnType<typeof setInterval> | null = null;
let awaitingResult = false;
let unlockTimer: ReturnType<typeof setTimeout> | null = null;

const busy = computed(() => props.busy);

function formatCameraError(e: unknown): string {
  if (!(e instanceof DOMException) && !(e instanceof Error)) {
    return '无法打开摄像头';
  }

  const name = e instanceof DOMException ? e.name : '';
  const raw = e.message || '';

  if (name === 'NotAllowedError' || name === 'PermissionDeniedError') {
    return '已拒绝摄像头权限，请在浏览器地址栏允许摄像头后重试';
  }
  if (name === 'NotFoundError' || name === 'DevicesNotFoundError' || /Requested device not found/i.test(raw)) {
    return '未找到可用摄像头。请确认设备已连接、未被其他程序占用，并在系统隐私设置中允许应用访问摄像头';
  }
  if (name === 'NotReadableError' || name === 'TrackStartError') {
    return '摄像头被占用或无法启动，请关闭其他正在使用摄像头的应用后重试';
  }
  if (name === 'OverconstrainedError' || name === 'ConstraintNotSatisfiedError') {
    return '当前摄像头不支持请求的参数，已尝试降级，请点「重新开启摄像头」';
  }
  if (name === 'SecurityError' || !window.isSecureContext) {
    return '非安全上下文无法使用摄像头，请通过 localhost 或 HTTPS 访问';
  }
  if (raw && raw !== 'Requested device not found') {
    return raw;
  }
  return '无法打开摄像头，请检查设备连接与权限';
}

async function refreshCameraList() {
  if (!navigator.mediaDevices?.enumerateDevices) {
    cameras.value = [];
    return;
  }

  const devices = await navigator.mediaDevices.enumerateDevices();
  const videoInputs = devices.filter((d) => d.kind === 'videoinput');
  cameras.value = videoInputs.map((d, index) => ({
    deviceId: d.deviceId,
    label: d.label || `摄像头 ${index + 1}`
  }));

  if (
    selectedDeviceId.value
    && !cameras.value.some((c) => c.deviceId === selectedDeviceId.value)
  ) {
    selectedDeviceId.value = '';
  }

  if (!selectedDeviceId.value && cameras.value.length > 0) {
    selectedDeviceId.value = cameras.value[0].deviceId;
  }
}

async function openStream(): Promise<MediaStream> {
  const deviceId = selectedDeviceId.value;

  const attempts: MediaStreamConstraints[] = [];
  if (deviceId) {
    attempts.push({ audio: false, video: { deviceId: { exact: deviceId } } });
    attempts.push({ audio: false, video: { deviceId: { ideal: deviceId } } });
  }
  attempts.push({ audio: false, video: { facingMode: 'user' } });
  attempts.push({ audio: false, video: true });

  let lastError: unknown;
  for (const constraints of attempts) {
    try {
      return await navigator.mediaDevices.getUserMedia(constraints);
    } catch (e) {
      lastError = e;
    }
  }

  throw lastError instanceof Error ? lastError : new Error('无法打开摄像头');
}

function clearAutoTimers() {
  if (autoWarmupTimer) {
    clearTimeout(autoWarmupTimer);
    autoWarmupTimer = null;
  }
  if (autoTimer) {
    clearInterval(autoTimer);
    autoTimer = null;
  }
  if (unlockTimer) {
    clearTimeout(unlockTimer);
    unlockTimer = null;
  }
}

function stopAutoLoop() {
  clearAutoTimers();
  awaitingResult = false;
}

function updateReadyStatus(extra?: string) {
  const label = cameras.value.find((c) => c.deviceId === selectedDeviceId.value)?.label;
  if (props.auto) {
    statusText.value = extra
      ?? (label ? `自动识别中（${label}），请正对摄像头` : '自动识别中，请正对摄像头');
    return;
  }
  statusText.value = extra
    ?? (label ? `已连接：${label}。请正对摄像头，保持单人清晰入镜` : '请正对摄像头，保持单人清晰入镜');
}

function startAutoLoop() {
  stopAutoLoop();
  if (!props.auto || !cameraReady.value) {
    return;
  }

  statusText.value = '请正对摄像头，即将自动识别…';
  autoWarmupTimer = setTimeout(() => {
    updateReadyStatus();
    void tickAuto();
    autoTimer = setInterval(() => {
      void tickAuto();
    }, Math.max(800, props.autoIntervalMs));
  }, Math.max(0, props.autoWarmupMs));
}

function frameLooksUsable(ctx: CanvasRenderingContext2D, width: number, height: number): boolean {
  const sample = Math.min(48, width, height);
  const sx = Math.floor((width - sample) / 2);
  const sy = Math.floor((height - sample) / 2);
  const data = ctx.getImageData(sx, sy, sample, sample).data;
  let sum = 0;
  let sumSq = 0;
  const pixels = sample * sample;
  for (let i = 0; i < data.length; i += 4) {
    const y = 0.299 * data[i] + 0.587 * data[i + 1] + 0.114 * data[i + 2];
    sum += y;
    sumSq += y * y;
  }
  const mean = sum / pixels;
  const variance = sumSq / pixels - mean * mean;
  // 过暗 / 几乎无质（黑屏或盖住镜头）则跳过，避免无意义请求
  return mean > 28 && mean < 245 && variance > 80;
}

function grabFrame(): string | null {
  const video = videoRef.value;
  const canvas = canvasRef.value;
  if (!video || !canvas || !cameraReady.value) {
    return null;
  }

  const width = video.videoWidth || 0;
  const height = video.videoHeight || 0;
  if (!width || !height) {
    return null;
  }

  canvas.width = width;
  canvas.height = height;
  const ctx = canvas.getContext('2d', { willReadFrequently: true });
  if (!ctx) {
    return null;
  }

  ctx.drawImage(video, 0, 0, width, height);
  if (!frameLooksUsable(ctx, width, height)) {
    return null;
  }

  return canvas.toDataURL('image/jpeg', 0.9);
}

async function tickAuto() {
  if (!props.auto || !cameraReady.value || props.busy || awaitingResult) {
    return;
  }

  const dataUrl = grabFrame();
  if (!dataUrl) {
    statusText.value = '请正对摄像头并保证光线充足…';
    return;
  }

  awaitingResult = true;
  statusText.value = '正在识别…';
  emit('capture', dataUrl);

  // 防止父组件未及时置 busy 时连发；请求结束后由 busy watch 解锁
  if (unlockTimer) clearTimeout(unlockTimer);
  unlockTimer = setTimeout(() => {
    if (!props.busy) {
      awaitingResult = false;
    }
  }, 8000);
}

async function attachStream(next: MediaStream) {
  stream = next;
  const video = videoRef.value;
  if (!video) {
    return;
  }

  video.srcObject = next;
  if (video.readyState < 2) {
    await new Promise<void>((resolve) => {
      const onReady = () => {
        video.removeEventListener('loadedmetadata', onReady);
        resolve();
      };
      video.addEventListener('loadedmetadata', onReady);
    });
  }

  try {
    await video.play();
  } catch {
    /* autoplay 可能被拦 */
  }

  cameraReady.value = true;
  if (props.auto) {
    startAutoLoop();
  } else {
    updateReadyStatus();
  }
}

async function startCamera() {
  stopAutoLoop();
  stopCamera();
  cameraReady.value = false;
  statusText.value = '正在请求摄像头权限…';

  if (!window.isSecureContext) {
    const message = '非安全上下文无法使用摄像头，请通过 localhost 或 HTTPS 访问';
    statusText.value = message;
    emit('error', message);
    return;
  }

  if (!navigator.mediaDevices?.getUserMedia) {
    const message = '当前环境不支持摄像头';
    statusText.value = message;
    emit('error', message);
    return;
  }

  try {
    const bootstrap = await openStream();
    stopTracks(bootstrap);
    await refreshCameraList();

    stream = await openStream();
    await attachStream(stream);
    await refreshCameraList();
    if (props.auto && cameraReady.value && !autoTimer && !autoWarmupTimer) {
      startAutoLoop();
    } else if (!props.auto) {
      updateReadyStatus();
    }
  } catch (e) {
    const message = formatCameraError(e);
    statusText.value = message;
    emit('error', message);
  }
}

function stopTracks(media: MediaStream | null) {
  if (!media) return;
  for (const track of media.getTracks()) {
    track.stop();
  }
}

function stopCamera() {
  stopTracks(stream);
  stream = null;
  const video = videoRef.value;
  if (video) {
    video.srcObject = null;
  }
  cameraReady.value = false;
}

async function restartCamera() {
  await startCamera();
}

async function onDeviceChange() {
  await startCamera();
}

function captureAndSubmit() {
  const dataUrl = grabFrame();
  if (!dataUrl) {
    const message = cameraReady.value
      ? '画面不清晰或过暗，请调整姿势与光线后重试'
      : '摄像头尚未就绪';
    statusText.value = message;
    emit('error', message);
    return;
  }

  awaitingResult = true;
  statusText.value = '正在识别…';
  emit('capture', dataUrl);
}

watch(
  () => props.busy,
  (isBusy, wasBusy) => {
    if (wasBusy && !isBusy) {
      awaitingResult = false;
      if (props.auto && cameraReady.value) {
        updateReadyStatus();
      }
    }
    if (isBusy) {
      statusText.value = '正在识别…';
    }
  }
);

watch(
  () => props.auto,
  (enabled) => {
    if (enabled && cameraReady.value) {
      startAutoLoop();
    } else {
      stopAutoLoop();
      if (cameraReady.value) {
        updateReadyStatus();
      }
    }
  }
);

onMounted(() => {
  void startCamera();
});

onBeforeUnmount(() => {
  stopAutoLoop();
  stopCamera();
});

defineExpose({ restartCamera, stopCamera });
</script>

<style scoped>
.face-capture {
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.face-capture--fill {
  flex: 1;
  min-height: 0;
  height: 100%;
  align-items: center;
  justify-content: center;
  container-type: size;
}

.face-capture--fill .face-capture__viewport {
  flex: none;
  /* 回退：按视口高度取正方形边长 */
  width: min(100%, 68vh, 720px);
  max-width: 100%;
  max-height: 100%;
  aspect-ratio: 1 / 1;
  height: auto;
  border-radius: 28px;
}

@supports (width: 1cqi) {
  .face-capture--fill .face-capture__viewport {
    width: min(100cqi, 100cqb);
  }
}

.face-capture--fill .face-capture__actions,
.face-capture--fill .face-capture__device {
  width: min(100cqi, 100cqb, 100%);
  max-width: 100%;
}

.face-capture__viewport {
  position: relative;
  overflow: hidden;
  width: 100%;
  aspect-ratio: 1 / 1;
  border-radius: 24px;
  background: #0b1220;
}

.face-capture__video {
  width: 100%;
  height: 100%;
  object-fit: cover;
  transform: scaleX(-1);
}

.face-capture__frame {
  pointer-events: none;
  position: absolute;
  inset: 8%;
  border: 2px solid rgba(120, 200, 255, 0.75);
  border-radius: 20px;
  box-shadow: 0 0 0 999px rgba(0, 0, 0, 0.28);
}

.face-capture__frame--scanning {
  animation: face-scan-pulse 1.6s ease-in-out infinite;
}

@keyframes face-scan-pulse {
  0%,
  100% {
    border-color: rgba(120, 200, 255, 0.55);
  }
  50% {
    border-color: rgba(90, 255, 190, 0.95);
  }
}

.face-capture__status {
  position: absolute;
  left: 12px;
  right: 12px;
  bottom: 12px;
  margin: 0;
  padding: 8px 12px;
  border-radius: 10px;
  background: rgba(8, 14, 28, 0.72);
  color: #e8f2ff;
  font-size: 13px;
  text-align: center;
}

.face-capture__device {
  display: flex;
  align-items: center;
  gap: 10px;
}

.face-capture__device > span {
  flex-shrink: 0;
  font-size: 13px;
  color: var(--el-text-color-secondary);
}

.face-capture__device :deep(.el-select) {
  flex: 1;
}

.face-capture__actions {
  display: flex;
  justify-content: flex-end;
  gap: 10px;
  flex-wrap: wrap;
}
</style>
