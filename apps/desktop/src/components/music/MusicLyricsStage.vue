<template>
  <div
    class="music-lyrics-stage"
    :class="{ 'music-lyrics-stage--empty': !hasLyrics, 'music-lyrics-stage--playing': playing }"
  >
    <canvas ref="waveCanvasRef" class="music-lyrics-stage__wave" aria-hidden="true" />

    <div class="music-lyrics-stage__content">
      <p v-if="trackTitle" class="music-lyrics-stage__track">{{ trackTitle }}</p>
      <p v-if="styleHint" class="music-lyrics-stage__hint">{{ styleHint }}</p>

      <div v-if="!hasLyrics" class="music-lyrics-stage__placeholder">
        {{ emptyText }}
      </div>

      <div v-else class="music-lyrics-stage__scroll">
        <template v-for="(line, index) in displayLines" :key="index">
          <p
            v-if="showSectionLabel(index)"
            class="music-lyrics-stage__section"
          >
            {{ line.section }}
          </p>
          <p class="music-lyrics-stage__line">
            {{ line.text }}
          </p>
        </template>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { parseLyricsForSync, type SyncedLyricLine } from '../../lib/lyricsSync';

const props = withDefaults(
  defineProps<{
    lyrics?: string;
    trackTitle?: string;
    styleHint?: string;
    emptyText?: string;
    /** 保留兼容，不再用于高亮/滚动 */
    currentTime?: number;
    duration?: number;
    syncEnabled?: boolean;
    playing?: boolean;
    /** 从播放器读取频谱；返回 false 表示暂无数据 */
    getFrequencyData?: (out: Uint8Array) => boolean;
  }>(),
  {
    lyrics: '',
    trackTitle: '',
    styleHint: '',
    emptyText: '歌词将显示在此，可在编辑区撰写或使用 AI 写歌词',
    currentTime: 0,
    duration: 0,
    syncEnabled: false,
    playing: false
  }
);

const waveCanvasRef = ref<HTMLCanvasElement | null>(null);
let rafId = 0;
let freqBuf = new Uint8Array(128);
let phase = 0;

const hasLyrics = computed(() => !!props.lyrics?.trim());

const displayLines = computed<SyncedLyricLine[]>(() =>
  parseLyricsForSync(props.lyrics ?? '', props.duration || 0)
);

function showSectionLabel(index: number): boolean {
  const line = displayLines.value[index];
  if (!line?.section) return false;
  if (index === 0) return true;
  return displayLines.value[index - 1]?.section !== line.section;
}

function resizeCanvas() {
  const canvas = waveCanvasRef.value;
  if (!canvas) return;
  const parent = canvas.parentElement;
  if (!parent) return;
  const dpr = Math.min(window.devicePixelRatio || 1, 2);
  const w = parent.clientWidth;
  const h = parent.clientHeight;
  canvas.width = Math.max(1, Math.floor(w * dpr));
  canvas.height = Math.max(1, Math.floor(h * dpr));
  canvas.style.width = `${w}px`;
  canvas.style.height = `${h}px`;
}

function readLevels(): Float32Array {
  const bars = 48;
  const levels = new Float32Array(bars);
  const ok = props.playing && props.getFrequencyData?.(freqBuf);

  if (ok && freqBuf.length) {
    const usable = Math.floor(freqBuf.length * 0.72);
    const bucket = Math.max(1, Math.floor(usable / bars));
    for (let i = 0; i < bars; i++) {
      let sum = 0;
      const start = i * bucket;
      for (let j = 0; j < bucket; j++) sum += freqBuf[start + j] ?? 0;
      levels[i] = Math.min(1, (sum / bucket / 255) * 1.35);
    }
  } else {
    // 未播放时轻柔呼吸波
    phase += 0.018;
    for (let i = 0; i < bars; i++) {
      const t = i / bars;
      levels[i] =
        0.12 +
        0.1 * Math.sin(phase + t * Math.PI * 2) +
        0.06 * Math.sin(phase * 1.7 + t * Math.PI * 4);
    }
  }
  return levels;
}

function drawWave() {
  const canvas = waveCanvasRef.value;
  if (!canvas) return;
  const ctx = canvas.getContext('2d');
  if (!ctx) return;

  const { width: w, height: h } = canvas;
  ctx.clearRect(0, 0, w, h);

  // 底色渐变
  const bg = ctx.createLinearGradient(0, 0, w, h);
  bg.addColorStop(0, 'hsla(268, 42%, 10%, 0.92)');
  bg.addColorStop(0.5, 'hsla(275, 38%, 8%, 0.88)');
  bg.addColorStop(1, 'hsla(250, 40%, 7%, 0.95)');
  ctx.fillStyle = bg;
  ctx.fillRect(0, 0, w, h);

  const levels = readLevels();
  const bars = levels.length;
  const midY = h * 0.52;
  const gap = w * 0.012;
  const barW = Math.max(2, (w - gap * (bars + 1)) / bars);
  const maxH = h * 0.42;

  for (let i = 0; i < bars; i++) {
    const amp = levels[i] ?? 0;
    const x = gap + i * (barW + gap);
    const barH = Math.max(h * 0.02, amp * maxH);
    const hue = 268 + (i / bars) * 28;
    const alpha = props.playing ? 0.55 + amp * 0.4 : 0.22 + amp * 0.25;

    const grad = ctx.createLinearGradient(x, midY - barH, x, midY + barH);
    grad.addColorStop(0, `hsla(${hue}, 78%, 72%, ${alpha})`);
    grad.addColorStop(0.5, `hsla(${hue}, 70%, 58%, ${alpha * 0.9})`);
    grad.addColorStop(1, `hsla(${hue}, 78%, 72%, ${alpha * 0.35})`);

    ctx.fillStyle = grad;
    const radius = Math.min(barW / 2, 6);
    roundRect(ctx, x, midY - barH, barW, barH * 2, radius);
    ctx.fill();
  }

  // 中线柔光
  const glow = ctx.createRadialGradient(w / 2, midY, 0, w / 2, midY, w * 0.45);
  glow.addColorStop(0, `hsla(268, 80%, 65%, ${props.playing ? 0.14 : 0.06})`);
  glow.addColorStop(1, 'hsla(268, 60%, 40%, 0)');
  ctx.fillStyle = glow;
  ctx.fillRect(0, 0, w, h);
}

function roundRect(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  width: number,
  height: number,
  r: number
) {
  const radius = Math.min(r, width / 2, height / 2);
  ctx.beginPath();
  ctx.moveTo(x + radius, y);
  ctx.arcTo(x + width, y, x + width, y + height, radius);
  ctx.arcTo(x + width, y + height, x, y + height, radius);
  ctx.arcTo(x, y + height, x, y, radius);
  ctx.arcTo(x, y, x + width, y, radius);
  ctx.closePath();
}

function loop() {
  drawWave();
  rafId = requestAnimationFrame(loop);
}

function startLoop() {
  if (rafId) return;
  resizeCanvas();
  rafId = requestAnimationFrame(loop);
}

function stopLoop() {
  if (rafId) {
    cancelAnimationFrame(rafId);
    rafId = 0;
  }
}

let resizeObserver: ResizeObserver | null = null;

onMounted(() => {
  startLoop();
  const canvas = waveCanvasRef.value;
  if (canvas?.parentElement) {
    resizeObserver = new ResizeObserver(() => resizeCanvas());
    resizeObserver.observe(canvas.parentElement);
  }
});

onBeforeUnmount(() => {
  stopLoop();
  resizeObserver?.disconnect();
  resizeObserver = null;
});

watch(
  () => props.playing,
  playing => {
    if (playing) {
      // 触发播放器建立 analyser
      props.getFrequencyData?.(freqBuf);
    }
  }
);
</script>

<style scoped>
.music-lyrics-stage {
  position: relative;
  display: flex;
  flex-direction: column;
  align-items: center;
  width: 100%;
  height: 100%;
  min-height: 0;
  text-align: center;
  overflow: hidden;
  border-radius: inherit;
}

.music-lyrics-stage__wave {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  pointer-events: none;
  z-index: 0;
}

.music-lyrics-stage__content {
  position: relative;
  z-index: 1;
  display: flex;
  flex-direction: column;
  align-items: center;
  width: 100%;
  height: 100%;
  min-height: 0;
  padding: 8px 4px;
}

.music-lyrics-stage__track {
  margin: 0 0 6px;
  font-size: 13px;
  font-weight: 600;
  letter-spacing: 0.06em;
  text-transform: uppercase;
  color: hsl(0 0% 100% / 0.55);
  flex-shrink: 0;
}

.music-lyrics-stage__hint {
  margin: 0 0 12px;
  font-size: 12px;
  color: hsl(var(--cw-accent-h, 268) 70% 78%);
  max-width: 480px;
  flex-shrink: 0;
  text-shadow: 0 1px 12px hsl(268 60% 20% / 0.5);
}

.music-lyrics-stage__placeholder {
  flex: 1;
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 15px;
  line-height: 1.7;
  color: hsl(0 0% 100% / 0.55);
  max-width: 420px;
}

.music-lyrics-stage__scroll {
  flex: 1;
  min-height: 0;
  width: 100%;
  max-width: 560px;
  overflow-y: auto;
  overflow-x: hidden;
  padding: 12px 16px 28px;
  scrollbar-width: thin;
  scrollbar-color: hsl(268 50% 50% / 0.35) transparent;
}

.music-lyrics-stage__scroll::-webkit-scrollbar {
  width: 4px;
}

.music-lyrics-stage__scroll::-webkit-scrollbar-thumb {
  background: hsl(268 50% 50% / 0.35);
  border-radius: 4px;
}

.music-lyrics-stage__section {
  margin: 20px 0 10px;
  font-size: 11px;
  font-weight: 700;
  letter-spacing: 0.14em;
  text-transform: uppercase;
  color: hsl(var(--cw-accent-h, 268) 75% 78%);
  text-shadow: 0 0 16px hsl(268 80% 50% / 0.35);
}

.music-lyrics-stage__section:first-child {
  margin-top: 0;
}

.music-lyrics-stage__line {
  margin: 0 0 14px;
  font-size: clamp(16px, 2.2vw, 22px);
  line-height: 1.7;
  font-weight: 600;
  color: #fff;
  opacity: 1;
  text-shadow:
    0 1px 2px hsl(270 40% 6% / 0.85),
    0 0 28px hsl(var(--cw-accent-h, 268) 70% 55% / 0.28);
}

.music-lyrics-stage--empty .music-lyrics-stage__scroll {
  display: none;
}
</style>
