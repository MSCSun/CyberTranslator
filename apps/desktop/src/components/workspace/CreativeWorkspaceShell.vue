<template>
  <section
    class="creative-workspace"
    :class="rootClasses"
    :style="accentStyle"
  >
    <div class="creative-workspace__backdrop" aria-hidden="true" />
    <div class="creative-workspace__grain" aria-hidden="true" />

    <header class="creative-workspace__header">
      <div class="creative-workspace__header-main">
        <p class="creative-workspace__eyebrow">{{ eyebrow }}</p>
        <div class="creative-workspace__title-row">
          <h2 class="creative-workspace__title">{{ title }}</h2>
          <div v-if="$slots['title-aside']" class="creative-workspace__title-aside">
            <slot name="title-aside" />
          </div>
        </div>
        <p v-if="subtitle" class="creative-workspace__subtitle">{{ subtitle }}</p>
      </div>
      <div class="creative-workspace__header-actions">
        <slot name="header-actions" />
      </div>
    </header>

    <el-alert
      v-if="error"
      :title="error"
      type="error"
      show-icon
      :closable="false"
      class="creative-workspace__alert"
    />

    <div v-if="empty" class="creative-workspace__empty">
      <slot name="empty">
        <el-empty :description="emptyText" />
      </slot>
    </div>

    <div v-else class="creative-workspace__body">
      <aside
        class="creative-workspace__rail"
        :class="{ 'creative-workspace__rail--collapsed': railCollapsed }"
      >
        <div class="creative-workspace__rail-head">
          <span v-if="!railCollapsed" class="creative-workspace__rail-label">{{ railLabel }}</span>
          <button
            type="button"
            class="creative-workspace__rail-toggle"
            :title="railCollapsed ? '展开列表' : '收起列表'"
            @click="railCollapsed = !railCollapsed"
          >
            <el-icon><component :is="railCollapsed ? Expand : Fold" /></el-icon>
          </button>
        </div>
        <div v-show="!railCollapsed" class="creative-workspace__rail-body">
          <slot name="rail" />
        </div>
      </aside>

      <main class="creative-workspace__main">
        <div class="creative-workspace__stage-wrap">
          <div class="creative-workspace__stage">
            <slot name="stage" />
          </div>
          <div v-if="$slots['stage-overlay']" class="creative-workspace__stage-overlay">
            <slot name="stage-overlay" />
          </div>
        </div>

        <div
          v-if="$slots.editor"
          class="creative-workspace__editor"
          :class="{ 'creative-workspace__editor--open': editorOpen }"
        >
          <button
            type="button"
            class="creative-workspace__editor-handle"
            @click="editorOpen = !editorOpen"
          >
            <span>{{ editorLabel }}</span>
            <el-icon><component :is="editorOpen ? ArrowDown : ArrowUp" /></el-icon>
          </button>
          <div v-show="editorOpen" class="creative-workspace__editor-body">
            <slot name="editor" />
          </div>
        </div>
      </main>

      <aside
        v-if="aiVisible && $slots.ai"
        class="creative-workspace__ai"
        :class="{ 'creative-workspace__ai--open': aiOpen }"
      >
        <div class="creative-workspace__ai-head">
          <div class="creative-workspace__ai-meta">
            <slot name="ai-badge" />
            <span class="creative-workspace__ai-status">{{ aiStatus }}</span>
          </div>
          <button type="button" class="creative-workspace__ai-close" @click="aiOpen = false">
            <el-icon><Close /></el-icon>
          </button>
        </div>
        <div ref="aiBodyRef" class="creative-workspace__ai-body">
          <slot name="ai" />
        </div>
      </aside>
    </div>

    <button
      v-if="!empty && ($slots['bottom-bar'] || $slots['bottom-transport'])"
      type="button"
      class="creative-workspace__bottom-handle"
      :class="{ 'creative-workspace__bottom-handle--open': bottomOpen }"
      :title="bottomOpen ? '收起控制栏' : '展开控制栏'"
      @click="bottomOpen = !bottomOpen"
    >
      <span class="creative-workspace__bottom-handle-bar" />
    </button>

    <footer
      v-if="!empty && ($slots['bottom-bar'] || $slots['bottom-transport'])"
      class="creative-workspace__bottom-bar"
      :class="{
        'creative-workspace__bottom-bar--open': bottomOpen,
        'creative-workspace__bottom-bar--transport': !!$slots['bottom-transport'],
        'creative-workspace__bottom-bar--peek': !bottomOpen
      }"
      @click="onBottomBarPeek"
    >
      <div v-if="$slots['bottom-transport']" class="creative-workspace__bottom-transport">
        <slot name="bottom-transport" />
      </div>
      <div v-if="$slots['bottom-bar']" class="creative-workspace__bottom-actions">
        <slot name="bottom-bar" />
      </div>
    </footer>
  </section>
</template>

<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue';
import { ArrowDown, ArrowUp, Close, Expand, Fold } from '@element-plus/icons-vue';

const props = withDefaults(
  defineProps<{
    eyebrow: string;
    title: string;
    subtitle?: string;
    error?: string;
    empty?: boolean;
    emptyText?: string;
    railLabel?: string;
    editorLabel?: string;
    aiVisible?: boolean;
    aiStatus?: string;
    /** idle | focus | generating | preview */
    phase?: 'idle' | 'focus' | 'generating' | 'preview';
    accentHue?: number;
    /**
     * immersive：暗色沉浸（音乐等）
     * theme：前端浅色主题变量（漫剧等）
     */
    appearance?: 'immersive' | 'theme';
  }>(),
  {
    subtitle: '',
    error: '',
    empty: false,
    emptyText: '请选择或创建项目',
    railLabel: '列表',
    editorLabel: '编辑区',
    aiVisible: false,
    aiStatus: '',
    phase: 'idle',
    accentHue: 220,
    appearance: 'immersive'
  }
);

const railCollapsed = ref(false);
const editorOpen = ref(false);
const aiOpen = ref(true);
const bottomOpen = ref(true);
const aiBodyRef = ref<HTMLElement | null>(null);

const rootClasses = computed(() => [
  `creative-workspace--${props.phase}`,
  `creative-workspace--${props.appearance}`,
  {
    'creative-workspace--ai': props.aiVisible,
    'creative-workspace--bar-open': bottomOpen.value
  }
]);

const accentStyle = computed(() =>
  props.appearance === 'theme'
    ? undefined
    : { '--cw-accent-h': String(props.accentHue) }
);

watch(
  () => props.aiVisible,
  visible => {
    if (visible) aiOpen.value = true;
  }
);

watch(
  () => props.phase,
  phase => {
    if (phase === 'generating' || phase === 'preview' || phase === 'focus') bottomOpen.value = true;
    if (phase === 'preview') editorOpen.value = false;
  },
  { immediate: true }
);

async function scrollAiToBottom() {
  await nextTick();
  const el = aiBodyRef.value;
  if (el) el.scrollTop = el.scrollHeight;
}

function openAiDrawer() {
  aiOpen.value = true;
}

function onBottomBarPeek(event: MouseEvent) {
  if (bottomOpen.value) return;
  const target = event.target as HTMLElement | null;
  if (target?.closest('button, a, input, textarea, select, .el-button, .music-player')) return;
  bottomOpen.value = true;
}

function expandBottomBar() {
  bottomOpen.value = true;
}

defineExpose({ scrollAiToBottom, openAiDrawer, bottomOpen, editorOpen, aiOpen, expandBottomBar });
</script>
