<template>
  <el-card v-if="visible" shadow="never" class="stream-console" :class="className">
    <template v-if="title || badge || $slots.header" #header>
      <slot name="header">
        <div class="stream-console__header">
          <span>{{ title }}</span>
          <el-tag v-if="badge" size="small" type="info">{{ badge }}</el-tag>
        </div>
      </slot>
    </template>
    <div
      v-show="maxHeight > 0"
      ref="containerRef"
      class="stream-console__body"
      :style="{ maxHeight: `${maxHeight}px` }"
    >
      <pre class="stream-console__text">{{ renderedText }}<span v-if="showCursor" class="cursor">|</span></pre>
    </div>
  </el-card>
</template>

<script setup lang="ts">
import { computed, toRef } from 'vue';
import { useTypewriter } from '../../composables/useTypewriter';
import { useAutoScroll } from '../../composables/useAutoScroll';
import { truncateStreamTail } from '../../composables/useStreamDisplay';

const props = withDefaults(defineProps<{
  text: string;
  visible?: boolean;
  title?: string;
  badge?: string;
  typewriter?: boolean;
  maxHeight?: number;
  maxChars?: number;
  className?: string;
}>(), {
  visible: true,
  typewriter: true,
  maxHeight: 320,
  maxChars: 10000
});

const textRef = toRef(props, 'text');

const { displayed, isTyping } = useTypewriter(textRef, {
  maxSourceChars: props.maxChars
});

const renderedText = computed(() => {
  if (props.typewriter) return displayed.value;
  return truncateStreamTail(props.text, props.maxChars);
});

const showCursor = computed(() => props.typewriter && isTyping.value);

const scrollTrigger = computed(() =>
  props.typewriter ? displayed.value.length : props.text.length
);

const { containerRef } = useAutoScroll(scrollTrigger);
</script>

<style scoped>
.stream-console {
  border: 1px solid var(--novel-border, rgba(216, 180, 254, 0.35));
  overflow: visible;
}

.stream-console :deep(.el-card__body) {
  padding: 12px 16px;
  overflow: visible;
}

.stream-console__header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.stream-console__body {
  min-height: 0;
  overflow-y: auto;
  overflow-x: hidden;
  overscroll-behavior: contain;
  scrollbar-gutter: stable;
  -webkit-overflow-scrolling: touch;
}

.stream-console__text {
  margin: 0;
  white-space: pre-wrap;
  word-break: break-word;
  font-size: 13px;
  line-height: 1.6;
  font-family: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace;
  color: var(--color-text-secondary, #4b5563);
}

.cursor {
  animation: stream-cursor-blink 1s step-end infinite;
}

@keyframes stream-cursor-blink {
  50% { opacity: 0; }
}
</style>
