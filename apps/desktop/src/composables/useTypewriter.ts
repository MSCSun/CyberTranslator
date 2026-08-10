import { ref, watch, onUnmounted, computed, type Ref } from 'vue';
import { truncateStreamTail } from './useStreamDisplay';

export interface TypewriterOptions {
  charsPerTick?: number;
  intervalMs?: number;
  /** 源文本超过此长度时只打字机展示尾部 */
  maxSourceChars?: number;
}

/**
 * 流式文本打字机效果（rAF + 自适应追帧，长文本只渲染尾部）。
 */
export function useTypewriter(source: Ref<string>, options: TypewriterOptions = {}) {
  const charsPerTick = options.charsPerTick ?? 3;
  const intervalMs = options.intervalMs ?? 20;
  const maxSourceChars = options.maxSourceChars ?? 10000;

  const displayed = ref('');
  const isTyping = ref(false);

  const effectiveSource = computed(() => truncateStreamTail(source.value, maxSourceChars));

  let rafId: number | null = null;
  let lastTick = 0;

  function stopLoop() {
    if (rafId !== null) {
      cancelAnimationFrame(rafId);
      rafId = null;
    }
    isTyping.value = false;
  }

  function reset() {
    displayed.value = '';
    stopLoop();
  }

  function tick(now: number) {
    const target = effectiveSource.value;
    if (!target) {
      reset();
      return;
    }

    if (displayed.value.length >= target.length) {
      // 截断窗口滑动时长度不变但内容已变，需同步
      if (displayed.value !== target) {
        displayed.value = target;
      }
      stopLoop();
      return;
    }

    if (now - lastTick >= intervalMs) {
      const lag = target.length - displayed.value.length;
      // 积压越大步长越大，但保持可见的打字机节奏
      const step =
        lag > 1200 ? Math.min(48, Math.ceil(lag / 20))
        : lag > 400 ? Math.min(18, Math.ceil(lag / 25))
        : lag > 80 ? Math.min(8, charsPerTick + 2)
        : charsPerTick;
      const nextLen = Math.min(displayed.value.length + step, target.length);
      displayed.value = target.slice(0, nextLen);
      lastTick = now;
    }

    isTyping.value = true;
    rafId = requestAnimationFrame(tick);
  }

  function start() {
    if (rafId !== null) return;
    lastTick = 0;
    isTyping.value = true;
    rafId = requestAnimationFrame(tick);
  }

  watch(effectiveSource, (val) => {
    if (!val) {
      reset();
      return;
    }
    if (displayed.value.length > val.length) {
      displayed.value = val;
      stopLoop();
      return;
    }
    // 续跑/截断尾部：长度已对齐但内容不同（例如 maxChars 滑动窗口）
    if (displayed.value !== val && displayed.value.length >= val.length) {
      displayed.value = val;
      stopLoop();
      return;
    }
    // 始终走打字机追赶；积压大时加快步长，但不整段跳过
    start();
  });

  onUnmounted(stopLoop);

  return { displayed, isTyping, reset };
}
