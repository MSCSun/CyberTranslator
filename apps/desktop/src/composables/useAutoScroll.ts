import { ref, watch, nextTick, onUnmounted, type Ref } from 'vue';

export interface AutoScrollOptions {
  /** 距底部多少 px 内视为「在底部」，才自动跟随 */
  threshold?: number;
  /** 是否启用跟随（可传入 ref 控制） */
  enabled?: Ref<boolean>;
}

/**
 * 容器内自动滚到最新内容（使用 rAF，避免频繁 layout）。
 */
export function useAutoScroll(
  trigger: Ref<string | number | unknown>,
  options: AutoScrollOptions = {}
) {
  const containerRef = ref<HTMLElement | null>(null);
  const threshold = options.threshold ?? 64;
  let rafId: number | null = null;

  function isNearBottom(el: HTMLElement) {
    return el.scrollHeight - el.scrollTop - el.clientHeight <= threshold;
  }

  function scrollToBottom(force = false) {
    const el = containerRef.value;
    if (!el) return;

    const enabled = options.enabled?.value ?? true;
    if (!enabled) return;
    if (!force && !isNearBottom(el)) return;

    if (rafId !== null) cancelAnimationFrame(rafId);
    rafId = requestAnimationFrame(() => {
      el.scrollTop = el.scrollHeight;
      rafId = null;
    });
  }

  watch(trigger, () => {
    void nextTick(() => scrollToBottom(true));
  });

  onUnmounted(() => {
    if (rafId !== null) cancelAnimationFrame(rafId);
  });

  return { containerRef, scrollToBottom };
}
