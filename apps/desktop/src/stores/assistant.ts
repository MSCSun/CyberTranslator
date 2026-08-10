import { defineStore } from 'pinia';
import type { HubConnection } from '@microsoft/signalr';
import {
  createAssistantSession,
  deleteAssistantSession,
  listAssistantMessages,
  listAssistantSessions,
  type AssistantMessageItem,
  type AssistantSessionItem
} from '../api/assistant';
import { createAssistantHub } from '../api/assistantHub';

export interface UiMessage {
  id: string;
  role: 'user' | 'assistant';
  content: string;
  streaming?: boolean;
}

export const useAssistantStore = defineStore('assistant', {
  state: () => ({
    isOpen: false,
    sessions: [] as AssistantSessionItem[],
    activeSessionId: null as string | null,
    messages: [] as UiMessage[],
    inputText: '',
    isStreaming: false,
    streamingText: '',
    error: '',
    posX: Math.max(window.innerWidth - 420, 16),
    posY: Math.max(window.innerHeight - 560, 16)
  }),
  getters: {
    activeSession(state) {
      return state.sessions.find(s => s.id === state.activeSessionId) ?? null;
    }
  },
  actions: {
    toggleOpen() {
      this.isOpen = !this.isOpen;
      if (this.isOpen) {
        void this.bootstrap();
      }
    },
    open() {
      this.isOpen = true;
      void this.bootstrap();
    },
    close() {
      this.isOpen = false;
    },
    setPosition(x: number, y: number) {
      this.posX = Math.max(8, Math.min(x, window.innerWidth - 80));
      this.posY = Math.max(8, Math.min(y, window.innerHeight - 80));
    },
    async bootstrap() {
      await this.loadSessions();
      if (!this.activeSessionId && this.sessions.length > 0) {
        await this.selectSession(this.sessions[0].id);
      } else if (!this.activeSessionId) {
        await this.createNewSession();
      }
    },
    async loadSessions() {
      this.sessions = await listAssistantSessions();
    },
    async createNewSession() {
      const session = await createAssistantSession();
      this.sessions.unshift(session);
      this.activeSessionId = session.id;
      this.messages = [];
      this.streamingText = '';
      this.error = '';
    },
    async selectSession(sessionId: string) {
      this.activeSessionId = sessionId;
      this.streamingText = '';
      this.error = '';
      const items = await listAssistantMessages(sessionId);
      this.messages = items.map(mapMessage);
    },
    async removeSession(sessionId: string) {
      await deleteAssistantSession(sessionId);
      this.sessions = this.sessions.filter(s => s.id !== sessionId);
      if (this.activeSessionId === sessionId) {
        if (this.sessions.length > 0) {
          await this.selectSession(this.sessions[0].id);
        } else {
          await this.createNewSession();
        }
      }
    },
    async sendMessage() {
      const text = this.inputText.trim();
      if (!text || this.isStreaming) return;

      if (!this.activeSessionId) {
        await this.createNewSession();
      }

      const sessionId = this.activeSessionId!;
      this.inputText = '';
      this.error = '';

      const userMsg: UiMessage = {
        id: `local-user-${Date.now()}`,
        role: 'user',
        content: text
      };
      this.messages.push(userMsg);

      const assistantMsg: UiMessage = {
        id: `local-assistant-${Date.now()}`,
        role: 'assistant',
        content: '',
        streaming: true
      };
      this.messages.push(assistantMsg);
      this.isStreaming = true;
      this.streamingText = '';

      const hub = await getAssistantHub();
      await hub.invoke('SendMessage', { sessionId, content: text });
    },
    appendStreamChunk(text: string) {
      this.streamingText += text;
      const last = this.messages[this.messages.length - 1];
      if (last?.streaming) {
        last.content = this.streamingText;
      }
    },
    finishStream() {
      const last = this.messages[this.messages.length - 1];
      if (last?.streaming) {
        last.streaming = false;
        last.content = this.streamingText;
      }
      this.isStreaming = false;
      this.streamingText = '';
      void this.loadSessions();
      if (this.activeSessionId) {
        void listAssistantMessages(this.activeSessionId).then(items => {
          this.messages = items.map(mapMessage);
        });
      }
    },
    failStream(message: string) {
      this.error = message;
      const last = this.messages[this.messages.length - 1];
      if (last?.streaming) {
        last.streaming = false;
        last.content = this.streamingText || `[错误] ${message}`;
      }
      this.isStreaming = false;
      this.streamingText = '';
    }
  }
});

let hubPromise: Promise<HubConnection> | null = null;
let handlersBound = false;

async function getAssistantHub() {
  if (!hubPromise) {
    hubPromise = (async () => {
      const hub = createAssistantHub();
      const store = useAssistantStore();

      if (!handlersBound) {
        hub.on('AssistantChunk', (payload: { text: string }) => {
          store.appendStreamChunk(payload.text);
        });
        hub.on('AssistantCompleted', () => {
          store.finishStream();
        });
        hub.on('AssistantFailed', (payload: { message: string }) => {
          store.failStream(payload.message);
        });
        handlersBound = true;
      }

      if (hub.state === 'Disconnected') {
        await hub.start();
      }
      return hub;
    })();
  }

  const hub = await hubPromise;
  if (hub.state === 'Disconnected') {
    await hub.start();
  }
  return hub;
}

function mapMessage(item: AssistantMessageItem): UiMessage {
  return {
    id: item.id,
    role: item.role === 'assistant' ? 'assistant' : 'user',
    content: item.content
  };
}

export function resetAssistantHub() {
  hubPromise = null;
  handlersBound = false;
}
