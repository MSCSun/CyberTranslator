<template>
  <Teleport to="body">
    <div
      v-if="auth.isAuthenticated"
      class="assistant-widget"
      :class="{ 'assistant-widget--open': assistant.isOpen }"
      :style="widgetStyle"
    >
      <button
        v-if="!assistant.isOpen"
        class="assistant-fab"
        type="button"
        title="AI 助手"
        @mousedown="onFabDragStart"
      >
        <el-icon :size="22"><ChatDotRound /></el-icon>
      </button>

      <div v-else class="assistant-panel">
        <header class="assistant-panel__header" @mousedown="onPanelDragStart">
          <div class="assistant-panel__title">
            <el-icon><ChatDotRound /></el-icon>
            <span>AI 助手</span>
          </div>
          <div class="assistant-panel__actions">
            <el-button link type="primary" @click.stop="assistant.createNewSession()">新会话</el-button>
            <el-button link @click.stop="assistant.close()">
              <el-icon><Close /></el-icon>
            </el-button>
          </div>
        </header>

        <div class="assistant-panel__body">
          <aside class="assistant-sessions">
            <div
              v-for="session in assistant.sessions"
              :key="session.id"
              class="assistant-session-item"
              :class="{ active: session.id === assistant.activeSessionId }"
              @click="assistant.selectSession(session.id)"
            >
              <span class="session-title">{{ session.title }}</span>
              <el-button
                link
                type="danger"
                class="session-delete"
                @click.stop="assistant.removeSession(session.id)"
              >
                <el-icon><Delete /></el-icon>
              </el-button>
            </div>
          </aside>

          <section class="assistant-chat">
            <el-scrollbar ref="scrollRef" class="assistant-messages-scroll">
              <div class="assistant-messages">
                <div
                  v-for="msg in assistant.messages"
                  :key="msg.id"
                  class="assistant-message"
                  :class="`assistant-message--${msg.role}`"
                >
                  <div class="assistant-message__bubble">
                    <template v-if="msg.role === 'assistant' && msg.streaming">
                      <span>{{ displayedStream }}</span><span v-if="isTyping" class="cursor">|</span>
                    </template>
                    <template v-else>{{ msg.content }}</template>
                  </div>
                </div>
                <el-empty
                  v-if="!assistant.messages.length && !assistant.isStreaming"
                  description="开始新对话吧"
                  :image-size="64"
                />
              </div>
            </el-scrollbar>

            <el-alert
              v-if="assistant.error"
              :title="assistant.error"
              type="error"
              show-icon
              :closable="true"
              class="assistant-error"
              @close="assistant.error = ''"
            />

            <div class="assistant-composer">
              <el-input
                v-model="assistant.inputText"
                type="textarea"
                :rows="2"
                placeholder="输入问题，Enter 发送，Shift+Enter 换行"
                :disabled="assistant.isStreaming"
                @keydown.enter="onEnterKey"
              />
              <CyberButton
                :disabled="assistant.isStreaming || !assistant.inputText.trim()"
                @click="assistant.sendMessage()"
              >
                {{ assistant.isStreaming ? '生成中...' : '发送' }}
              </CyberButton>
            </div>
          </section>
        </div>
      </div>
    </div>
  </Teleport>
</template>

<script setup lang="ts">
import { computed, ref, toRef, watch, nextTick } from 'vue';
import { ChatDotRound, Close, Delete } from '@element-plus/icons-vue';
import CyberButton from '../CyberButton.vue';
import { useAuthStore } from '../../stores/auth';
import { useAssistantStore } from '../../stores/assistant';
import { useTypewriter } from '../../composables/useTypewriter';

const auth = useAuthStore();
const assistant = useAssistantStore();
const scrollRef = ref<{ wrapRef?: HTMLElement } | null>(null);

const streamingRef = toRef(assistant, 'streamingText');
const { displayed: displayedStream, isTyping } = useTypewriter(streamingRef, {
  charsPerTick: 2,
  intervalMs: 16
});

const widgetStyle = computed(() => ({
  left: `${assistant.posX}px`,
  top: `${assistant.posY}px`
}));

let dragging = false;
let dragOffsetX = 0;
let dragOffsetY = 0;
let dragStartX = 0;
let dragStartY = 0;
let fabMoved = false;

function onFabDragStart(e: MouseEvent) {
  startDrag(e, true);
}

function onPanelDragStart(e: MouseEvent) {
  if ((e.target as HTMLElement).closest('button')) return;
  startDrag(e, false);
}

function startDrag(e: MouseEvent, isFab: boolean) {
  fabMoved = false;
  dragStartX = e.clientX;
  dragStartY = e.clientY;
  dragOffsetX = e.clientX - assistant.posX;
  dragOffsetY = e.clientY - assistant.posY;

  const onMove = (ev: MouseEvent) => {
    const dx = Math.abs(ev.clientX - dragStartX);
    const dy = Math.abs(ev.clientY - dragStartY);
    if (dx > 4 || dy > 4) fabMoved = true;
    assistant.setPosition(ev.clientX - dragOffsetX, ev.clientY - dragOffsetY);
  };

  const onUp = () => {
    window.removeEventListener('mousemove', onMove);
    window.removeEventListener('mouseup', onUp);
    if (isFab && !fabMoved) {
      assistant.open();
    }
  };

  window.addEventListener('mousemove', onMove);
  window.addEventListener('mouseup', onUp);
}

function onEnterKey(e: KeyboardEvent) {
  if (e.shiftKey) return;
  e.preventDefault();
  void assistant.sendMessage();
}

watch(
  () => [assistant.messages.length, assistant.streamingText, displayedStream.value] as const,
  async () => {
    await nextTick();
    const wrap = scrollRef.value?.wrapRef;
    if (wrap) wrap.scrollTop = wrap.scrollHeight;
  }
);
</script>

<style scoped>
.assistant-widget {
  position: fixed;
  z-index: 3000;
  pointer-events: none;
}

.assistant-widget--open,
.assistant-fab {
  pointer-events: auto;
}

.assistant-fab {
  display: grid;
  place-items: center;
  width: 52px;
  height: 52px;
  border: none;
  border-radius: 50%;
  color: #fff;
  background: linear-gradient(135deg, var(--el-color-primary), #6366f1);
  box-shadow: 0 8px 24px rgba(99, 102, 241, 0.45);
  cursor: grab;
}

.assistant-fab:active {
  cursor: grabbing;
}

.assistant-panel {
  width: min(720px, calc(100vw - 32px));
  height: min(520px, calc(100vh - 32px));
  display: flex;
  flex-direction: column;
  background: var(--color-surface, #fff);
  border: 1px solid var(--color-border, rgba(0, 0, 0, 0.08));
  border-radius: var(--radius-md, 12px);
  box-shadow: 0 16px 48px rgba(15, 23, 42, 0.18);
  overflow: hidden;
}

.assistant-panel__header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 10px 14px;
  border-bottom: 1px solid var(--color-border, rgba(0, 0, 0, 0.08));
  cursor: grab;
  user-select: none;
  background: var(--color-bg-subtle, #f8fafc);
}

.assistant-panel__header:active {
  cursor: grabbing;
}

.assistant-panel__title {
  display: flex;
  align-items: center;
  gap: 8px;
  font-weight: 600;
}

.assistant-panel__actions {
  display: flex;
  align-items: center;
  gap: 4px;
}

.assistant-panel__body {
  flex: 1;
  min-height: 0;
  display: grid;
  grid-template-columns: 160px minmax(0, 1fr);
}

.assistant-sessions {
  border-right: 1px solid var(--color-border, rgba(0, 0, 0, 0.08));
  overflow-y: auto;
  padding: 8px;
  background: var(--color-bg-subtle, #f8fafc);
}

.assistant-session-item {
  display: flex;
  align-items: center;
  gap: 4px;
  padding: 8px 10px;
  border-radius: 8px;
  cursor: pointer;
  font-size: 13px;
}

.assistant-session-item:hover,
.assistant-session-item.active {
  background: rgba(99, 102, 241, 0.1);
}

.session-title {
  flex: 1;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.session-delete {
  opacity: 0;
}

.assistant-session-item:hover .session-delete {
  opacity: 1;
}

.assistant-chat {
  display: flex;
  flex-direction: column;
  min-height: 0;
}

.assistant-messages-scroll {
  flex: 1;
  min-height: 0;
}

.assistant-messages {
  padding: 16px;
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.assistant-message {
  display: flex;
}

.assistant-message--user {
  justify-content: flex-end;
}

.assistant-message--assistant {
  justify-content: flex-start;
}

.assistant-message__bubble {
  max-width: 85%;
  padding: 10px 14px;
  border-radius: 12px;
  line-height: 1.6;
  font-size: 14px;
  white-space: pre-wrap;
  word-break: break-word;
}

.assistant-message--user .assistant-message__bubble {
  background: var(--el-color-primary);
  color: #fff;
  border-bottom-right-radius: 4px;
}

.assistant-message--assistant .assistant-message__bubble {
  background: var(--color-bg-subtle, #f1f5f9);
  color: var(--color-text-primary, #0f172a);
  border-bottom-left-radius: 4px;
}

.cursor {
  animation: blink 1s step-end infinite;
}

@keyframes blink {
  50% { opacity: 0; }
}

.assistant-error {
  margin: 0 12px 8px;
}

.assistant-composer {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto;
  gap: 8px;
  padding: 12px;
  border-top: 1px solid var(--color-border, rgba(0, 0, 0, 0.08));
  align-items: end;
}

@media (max-width: 640px) {
  .assistant-panel__body {
    grid-template-columns: 1fr;
  }

  .assistant-sessions {
    display: none;
  }
}
</style>
