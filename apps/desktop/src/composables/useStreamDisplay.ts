import { computed, type Ref } from 'vue';

/** 仅保留尾部文本，避免 DOM 无限增长导致卡顿 */
export function truncateStreamTail(text: string, maxChars = 10000): string {
  if (text.length <= maxChars) return text;
  const omitted = text.length - maxChars;
  return `[…已省略 ${omitted.toLocaleString()} 字…]\n${text.slice(-maxChars)}`;
}

export function useStreamDisplay(source: Ref<string>, maxChars = 10000) {
  return computed(() => truncateStreamTail(source.value, maxChars));
}
