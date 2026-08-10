<template>
  <div class="kw-shell">
    <aside class="kw-sessions">
      <div class="kw-sessions__head">
        <span>历史会话</span>
        <el-button
          size="small"
          type="primary"
          text
          :disabled="!activeSpaceId || asking"
          @click="createNewSession"
        >
          新会话
        </el-button>
      </div>
      <el-scrollbar class="kw-sessions__list">
        <button
          v-for="s in chatSessions"
          :key="s.id"
          type="button"
          class="kw-session"
          :class="{ active: s.id === activeSessionId }"
          :disabled="asking"
          @click="selectSession(s.id)"
        >
          <span class="kw-session__title">{{ s.title }}</span>
          <span
            class="kw-session__del"
            title="删除"
            @click.stop="removeSession(s.id)"
          >
            ×
          </span>
        </button>
        <div v-if="!chatSessions.length" class="kw-sessions__empty">暂无会话，点「新会话」开始</div>
      </el-scrollbar>
    </aside>

    <div class="kw" :class="{ 'kw--evidence-open': evidenceOpen }">
    <section class="kw-center">
      <header class="kw-center__head">
        <div class="kw-center__title">
          <el-select
            v-model="activeSpaceId"
            placeholder="知识空间"
            filterable
            size="small"
            class="kw-space-inline"
            @change="onSpaceChange"
          >
            <el-option
              v-for="s in spaces"
              :key="s.id"
              :label="`${s.name} (${s.readyCount}/${s.sourceCount})`"
              :value="s.id"
            />
          </el-select>
          <span class="kw-head-hint">
            {{ activeSessionTitle }} · 可切换左侧历史会话继续追问
          </span>
        </div>
        <div class="kw-center__actions">
          <el-button
            size="small"
            text
            :type="evidenceOpen ? 'primary' : 'default'"
            @click="evidenceOpen = !evidenceOpen"
          >
            {{ evidenceOpen ? '收起引用' : '引用证据' }}
          </el-button>
          <el-button size="small" text :disabled="!activeSpaceId || asking" @click="createNewSession">
            新会话
          </el-button>
        </div>
      </header>

      <div ref="chatScrollRef" class="kw-thread">
        <div v-if="!messages.length" class="kw-welcome">
          <p class="kw-welcome__title">把问题发给知识库</p>
          <p class="kw-welcome__desc">
            左侧可切换历史会话或新建会话；同一会话内可连续追问。回答流式输出，思考过程实时展开。
          </p>
          <div class="kw-welcome__tips">
            <button type="button" class="kw-tip" @click="fillQuestion('这份资料的核心结论是什么？')">核心结论？</button>
            <button type="button" class="kw-tip" @click="fillQuestion('请梳理关键技术要点并列出证据')">梳理要点</button>
            <button type="button" class="kw-tip" @click="fillQuestion('有哪些关键风险或限制？')">风险限制？</button>
          </div>
        </div>

        <div
          v-for="msg in messages"
          :key="msg.id"
          class="kw-row"
          :class="msg.role === 'user' ? 'kw-row--user' : 'kw-row--assistant'"
        >
          <div class="kw-avatar">{{ msg.role === 'user' ? '我' : '库' }}</div>
          <div
            class="kw-bubble"
            :class="{
              'kw-bubble--user': msg.role === 'user',
              'kw-bubble--assistant': msg.role === 'assistant',
              'kw-bubble--active': msg.id === activeMessageId
            }"
            @click="msg.role === 'assistant' && selectMessage(msg.id)"
          >
            <div v-if="msg.role === 'assistant'" class="kw-bubble__meta">
              <span class="kw-mode-tag">{{ modeLabel(msg.mode) }}</span>
              <span v-if="msg.answerModel" class="kw-mode-tag">{{ msg.answerModel }}</span>
              <span v-if="msg.pending" class="kw-pending">生成中…</span>
            </div>
            <details
              v-if="msg.role === 'assistant' && (msg.steps?.length || msg.thinking || isStreamingMsg(msg))"
              class="kw-think"
              :open="msg.pending || msg.thinkOpen !== false"
              @toggle="onThinkToggle(msg, $event)"
            >
              <summary>
                  思考过程
                <span v-if="isStreamingMsg(msg) && msg.pending && !thinkingDisplay(msg)" class="kw-pending">流式生成中…</span>
              </summary>
              <ol v-if="msg.steps?.length" class="kw-think__steps">
                <li v-for="(s, i) in msg.steps" :key="`${s.phase}-${i}`">
                  <strong>{{ s.title }}</strong>
                  <span v-if="s.detail"> — {{ s.detail }}</span>
                  <span v-if="s.ms" class="kw-think__ms">{{ s.ms }}ms</span>
                </li>
              </ol>
              <pre
                v-if="thinkingDisplay(msg)"
                class="kw-think__body"
              >{{ thinkingDisplay(msg) }}<span v-if="msg.pending && thinkingDisplay(msg)" class="kw-cursor">|</span></pre>
              <p v-else-if="isStreamingMsg(msg)" class="kw-think__wait">正在输出思考内容…</p>
            </details>
            <div class="kw-bubble__text">
              <template v-if="msg.role === 'assistant' && (msg.pending || isStreamingMsg(msg))">
                {{ answerDisplay(msg) || '正在检索资料并生成…' }}<span
                  v-if="msg.pending"
                  class="kw-cursor"
                >|</span>
              </template>
              <template v-else>{{ msg.content || (msg.pending ? '正在检索资料并生成…' : '') }}</template>
            </div>
            <div
              v-if="msg.role === 'assistant' && (msg.citations.length || msg.graphEntities?.length || !msg.pending)"
              class="kw-bubble__footer"
            >
              <el-button
                v-if="msg.citations.length"
                size="small"
                text
                type="primary"
                @click.stop="openEvidenceForMessage(msg.id, 'citations')"
              >
                引用 {{ msg.citations.length }}
                <template v-if="exampleImagesOf(msg).length">
                  · 图 {{ exampleImagesOf(msg).length }}
                </template>
              </el-button>
              <el-button
                v-if="msg.graphEntities?.length"
                size="small"
                text
                @click.stop="openEvidenceForMessage(msg.id, 'entities')"
              >
                实体 {{ msg.graphEntities.length }}
              </el-button>
              <el-button
                v-if="!msg.pending"
                size="small"
                text
                type="primary"
                :disabled="!msg.citations.length && !msg.content"
                :loading="exporting && activeMessageId === msg.id"
                @click.stop="exportMessage(msg)"
              >
                导出引用包
              </el-button>
            </div>
          </div>
        </div>
      </div>

      <footer class="kw-composer">
        <div class="kw-composer__modes">
          <button
            v-for="m in modeOptions"
            :key="m.value"
            type="button"
            class="kw-chip"
            :class="{ active: mode === m.value }"
            @click="mode = m.value"
          >
            {{ m.label }}
          </button>
          <label class="kw-stream">
            <el-switch v-model="useGraph" size="small" />
            <span>图谱</span>
          </label>
          <el-select
            v-model="askCategory"
            size="small"
            filterable
            clearable
            placeholder="类别：自动归类"
            class="kw-cat-select"
          >
            <el-option label="自动（提炼归类）" value="" />
            <el-option v-for="c in askCategories" :key="c.id" :label="c.name" :value="c.name" />
          </el-select>
          <el-select
            v-if="mode === 'answer'"
            v-model="answerModel"
            size="small"
            filterable
            clearable
            placeholder="回答模型"
            class="kw-model-select"
            :loading="modelsLoading"
          >
            <el-option
              :label="systemModelOptionLabel"
              value=""
            />
            <el-option-group v-if="ollamaModels.length" label="本地 Ollama">
              <el-option v-for="m in ollamaModels" :key="m" :label="m" :value="m" />
            </el-option-group>
          </el-select>
        </div>
        <div class="kw-composer__box">
          <el-input
            v-model="question"
            type="textarea"
            :rows="3"
            resize="none"
            placeholder="输入问题，Enter 发送 · Shift+Enter 换行（流式输出含思考过程）"
            @keydown="onComposerKeydown"
          />
          <el-button
            type="primary"
            class="kw-send"
            :disabled="!activeSpaceId || !question.trim() || asking"
            :loading="asking"
            @click="ask"
          >
            发送
          </el-button>
        </div>
      </footer>
    </section>

    <aside v-show="evidenceOpen" class="kw-right">
      <div class="kw-right__head">
        <h3>{{ evidenceTab === 'entities' ? '实体关系' : '引用证据' }}</h3>
        <div class="kw-right__head-actions">
          <el-text v-if="evidenceTab === 'citations' && activeCitations.length" size="small" type="info">
            {{ activeCitations.length }} 条
          </el-text>
          <el-button size="small" text @click="evidenceOpen = false">关闭</el-button>
        </div>
      </div>

      <div class="kw-evidence-tabs">
        <button
          type="button"
          class="kw-chip"
          :class="{ active: evidenceTab === 'citations' }"
          @click="evidenceTab = 'citations'"
        >
          引用
        </button>
        <button
          type="button"
          class="kw-chip"
          :class="{ active: evidenceTab === 'entities' }"
          @click="switchToEntities"
        >
          实体
        </button>
      </div>

      <el-scrollbar v-if="evidenceTab === 'citations'" class="kw-cites">
        <template v-if="activeCitations.length">
          <div
            v-for="c in activeCitations"
            :id="`cite-${c.index}`"
            :key="c.chunkId"
            class="kw-cite"
            :class="{ highlight: highlightCiteIndex === c.index }"
          >
            <div class="kw-cite__head">
              <strong>[{{ c.index }}]</strong>
              <span class="kw-cite__title">{{ c.title }}</span>
              <span class="score">{{ c.score.toFixed(2) }}</span>
            </div>
            <div v-if="c.provenanceLabel" class="kw-cite__prov">{{ c.provenanceLabel }}</div>
            <div class="kw-cite__meta">
              <el-tag v-if="isExampleImageCite(c)" type="success" size="small" effect="plain">示例图片</el-tag>
              <el-tag v-else-if="c.modality" size="small">{{ c.modality }}</el-tag>
              <span v-if="c.page != null">第{{ c.page }}页</span>
              <span v-if="c.startMs != null">{{ formatCiteMs(c.startMs) }}–{{ formatCiteMs(c.endMs) }}</span>
              <span v-else-if="c.anchor">锚点 {{ c.anchor }}</span>
            </div>
            <figure v-if="citeThumbUrls[c.chunkId]" class="kw-cite__figure">
              <img
                :src="citeThumbUrls[c.chunkId]"
                class="kw-cite__thumb"
                alt="示例图片"
                title="点击查看大图"
                @click.stop="openImagePreview(citeThumbUrls[c.chunkId], c)"
              />
              <figcaption class="kw-cite__figure-label">示例图片 · 点击查看大图</figcaption>
            </figure>
            <p>{{ c.excerpt }}</p>
            <details v-if="c.parentContent" class="kw-cite__parent">
              <summary>展开父块上下文</summary>
              <p>{{ c.parentContent }}</p>
            </details>
          </div>
        </template>

        <template v-else-if="selectedChunks.length">
          <div class="kw-chunk-block__label">资料预览（前 {{ selectedChunks.length }} 块）</div>
          <div v-for="c in selectedChunks" :key="c.id" class="kw-cite">
            <div class="kw-cite__head">
              #{{ c.chunkIndex }}
              <el-tag v-if="c.chunkRole" size="small">{{ c.chunkRole }}</el-tag>
              {{ c.provenanceLabel || c.anchor || '' }}
            </div>
            <p>{{ c.content }}</p>
          </div>
        </template>

        <div v-else class="kw-empty">选中一条 AI 回答后，这里展示对应引用原文。</div>
      </el-scrollbar>

      <el-scrollbar v-else class="kw-cites">
        <div class="kw-entity-search">
          <el-input
            v-model="entityQuery"
            size="small"
            clearable
            placeholder="搜索实体"
            @change="refreshEntities"
          />
        </div>
        <template v-if="spaceEntities.length">
          <div
            v-for="e in spaceEntities"
            :key="e.id"
            class="kw-cite kw-entity-card"
            :class="{ highlight: activeEntityId === e.id }"
            @click="onEntityCardClick(e)"
          >
            <div class="kw-cite__head">
              <el-tag size="small">{{ e.type }}</el-tag>
              <strong>{{ e.name }}</strong>
              <span class="score">{{ e.relationCount }} 边</span>
            </div>
            <p v-if="e.evidenceChunkId && activeMessageCiteIndex(e.evidenceChunkId)" class="kw-cite__prov">
              证据 [{{ activeMessageCiteIndex(e.evidenceChunkId) }}]
            </p>
            <p v-if="Object.keys(e.props || {}).length">
              {{
                Object.entries(e.props)
                  .slice(0, 4)
                  .map(([k, v]) => `${k}:${v}`)
                  .join(' · ')
              }}
            </p>
          </div>
        </template>
        <div v-else class="kw-empty">尚无实体。请到「知识资料」页对 Ready 资料点击「深度抽取」。</div>

        <template v-if="neighbors.length">
          <div class="kw-chunk-block__label">邻居关系</div>
          <div v-for="n in neighbors" :key="n.relationId" class="kw-cite">
            <div class="kw-cite__head">
              <span>{{ n.direction === 'out' ? '→' : '←' }} {{ n.relationType }}</span>
            </div>
            <p>{{ n.entity.type }} · {{ n.entity.name }}</p>
          </div>
        </template>
      </el-scrollbar>
    </aside>
    </div>

    <el-dialog v-model="showCreateSpace" title="新建知识空间" width="420px">
      <el-input v-model="newSpaceName" placeholder="空间名称" />
      <el-input v-model="newSpaceDesc" type="textarea" :rows="2" placeholder="描述（可选）" class="mt" />
      <el-select v-model="newSpaceOntology" placeholder="本体模板" class="mt" style="width: 100%">
        <el-option
          v-for="t in ontologyTemplates"
          :key="t.code"
          :label="t.name"
          :value="t.code"
        />
      </el-select>
      <template #footer>
        <el-button @click="showCreateSpace = false">取消</el-button>
        <el-button type="primary" :loading="creatingSpace" @click="createSpace">创建</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="showUrl" title="抓取单页 URL" width="480px">
      <el-form label-width="80px">
        <el-form-item label="类别" required>
          <el-select v-model="ingestCategoryId" filterable placeholder="选择类别" style="width: 100%">
            <el-option v-for="c in askCategories" :key="c.id" :label="c.name" :value="c.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="URL">
          <el-input v-model="urlInput" placeholder="https://..." />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="showUrl = false">取消</el-button>
        <el-button
          type="primary"
          :loading="ingestingUrl"
          :disabled="!ingestCategoryId"
          @click="ingestUrl"
        >
          入库
        </el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="showCrawl" title="白名单站点爬虫" width="520px">
      <el-form label-width="90px">
        <el-form-item label="类别" required>
          <el-select v-model="ingestCategoryId" filterable placeholder="选择类别" style="width: 100%">
            <el-option v-for="c in askCategories" :key="c.id" :label="c.name" :value="c.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="Seed URL">
          <el-input v-model="crawlSeed" placeholder="https://example.com/docs/" />
        </el-form-item>
        <el-form-item label="深度">
          <el-input-number v-model="crawlDepth" :min="0" :max="3" />
        </el-form-item>
        <el-form-item label="页数上限">
          <el-input-number v-model="crawlPages" :min="1" :max="100" />
        </el-form-item>
      </el-form>
      <div v-if="crawlSites.length" class="kw-crawl-list">
        <div v-for="site in crawlSites" :key="site.id" class="kw-crawl-item">
          <span>{{ site.seedUrl }}</span>
          <el-tag v-if="site.categoryName" size="small">{{ site.categoryName }}</el-tag>
          <el-button size="small" @click="runCrawl(site.id)">立即同步</el-button>
        </div>
      </div>
      <template #footer>
        <el-button @click="showCrawl = false">关闭</el-button>
        <el-button
          type="primary"
          :loading="creatingCrawl"
          :disabled="!ingestCategoryId"
          @click="createCrawl"
        >
          添加并排队
        </el-button>
      </template>
    </el-dialog>

    <el-dialog
      v-model="imagePreviewOpen"
      class="kw-image-preview-dialog"
      width="min(920px, 94vw)"
      top="4vh"
      append-to-body
      destroy-on-close
      :title="imagePreviewTitle"
    >
      <div class="kw-image-preview">
        <img v-if="imagePreviewUrl" :src="imagePreviewUrl" alt="示例图片详情" />
        <p v-if="imagePreviewMeta" class="kw-image-preview__meta">{{ imagePreviewMeta }}</p>
      </div>
      <template #footer>
        <el-button
          v-if="imagePreviewCiteIndex != null && imagePreviewMessageId"
          @click="focusCitation(imagePreviewMessageId, imagePreviewCiteIndex)"
        >
          定位引用 [{{ imagePreviewCiteIndex }}]
        </el-button>
        <el-button type="primary" @click="imagePreviewOpen = false">关闭</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import type { UploadRequestOptions } from 'element-plus';
import { ElMessage, ElMessageBox } from 'element-plus';
import type { HubConnection } from '@microsoft/signalr';
import { getErrorMessage } from '../../api/http';
import {
  askKnowledge,
  createKnowledgeChatSession,
  createKnowledgeCrawlSite,
  createKnowledgeSpace,
  deleteKnowledgeChatSession,
  deleteKnowledgeSource,
  downloadBlob,
  exportKnowledgeBrief,
  extractKnowledgeGraph,
  fetchKnowledgeChunkAssetObjectUrl,
  ingestKnowledgeUrl,
  listKnowledgeCategories,
  listKnowledgeChatMessages,
  listKnowledgeChatSessions,
  listKnowledgeChunks,
  listKnowledgeCrawlSites,
  listKnowledgeEntities,
  listKnowledgeJobs,
  listKnowledgeNeighbors,
  listKnowledgeSources,
  listKnowledgeSpaces,
  listOllamaModels,
  listOntologyTemplates,
  reindexKnowledgeSource,
  runKnowledgeCrawl,
  uploadKnowledgeFile,
  type KnowledgeAskCitation,
  type KnowledgeAskStep,
  type KnowledgeCategoryItem,
  type KnowledgeChatSessionItem,
  type KnowledgeChunkItem,
  type KnowledgeCrawlSiteItem,
  type KnowledgeEntityItem,
  type KnowledgeJobSummary,
  type KnowledgeNeighborItem,
  type KnowledgeOntologyItem,
  type KnowledgeSourceItem,
  type KnowledgeSpaceItem
} from '../../api/knowledge';
import {
  formatActiveModelLabel,
  getActiveModelProvider,
  ModelPurpose,
  type ActiveProviderItem
} from '../../api/modelProvider';
import { createKnowledgeHub } from '../../api/knowledgeHub';

type ChatMode = 'answer' | 'search' | 'brief';

interface ChatMessage {
  id: string;
  role: 'user' | 'assistant';
  content: string;
  mode: ChatMode;
  citations: KnowledgeAskCitation[];
  graphEntities?: KnowledgeEntityItem[];
  steps?: KnowledgeAskStep[];
  thinking?: string;
  answerModel?: string;
  thinkOpen?: boolean;
  pending?: boolean;
  createdAt: number;
}

const MODEL_STORAGE_KEY = 'knowledge.answerModel';

const spaces = ref<KnowledgeSpaceItem[]>([]);
const activeSpaceId = ref('');
const sources = ref<KnowledgeSourceItem[]>([]);
const jobs = ref<KnowledgeJobSummary[]>([]);
const selectedSourceId = ref('');
const selectedChunks = ref<KnowledgeChunkItem[]>([]);
const filterCategory = ref('');
const filterTag = ref('');
const evidenceOpen = ref(false);
const askCategory = ref('');
const askCategories = ref<KnowledgeCategoryItem[]>([]);
const ingestCategoryId = ref('');
const chatSessions = ref<KnowledgeChatSessionItem[]>([]);
const activeSessionId = ref('');

const activeSessionTitle = computed(
  () => chatSessions.value.find(s => s.id === activeSessionId.value)?.title || '未选择会话'
);

const mode = ref<ChatMode>('answer');
/** 问答/梳理一律走 SignalR 流式（含思考）；仅检索模式用一次性请求 */
const useStream = true;
const useGraph = ref(true);
const answerModel = ref(localStorage.getItem(MODEL_STORAGE_KEY) || '');
const ollamaModels = ref<string[]>([]);
const modelsLoading = ref(false);
const knowledgeActiveProvider = ref<ActiveProviderItem | null>(null);

const systemModelOptionLabel = computed(() => {
  if (!knowledgeActiveProvider.value) return '系统默认（知识库用途）';
  const label = formatActiveModelLabel(knowledgeActiveProvider.value);
  return knowledgeActiveProvider.value.isRemote
    ? `系统默认 · 远程 ${label}`
    : `系统默认 · 本地 ${label}`;
});
const evidenceTab = ref<'citations' | 'entities'>('citations');
const question = ref('');
const messages = ref<ChatMessage[]>([]);
const activeMessageId = ref<string | null>(null);
const highlightCiteIndex = ref<number | null>(null);
const activeEntityId = ref<string | null>(null);
const spaceEntities = ref<KnowledgeEntityItem[]>([]);
const neighbors = ref<KnowledgeNeighborItem[]>([]);
const entityQuery = ref('');
const ontologyTemplates = ref<KnowledgeOntologyItem[]>([]);
const asking = ref(false);
const exporting = ref(false);
const uploading = ref(false);
const chatScrollRef = ref<HTMLElement | null>(null);

/** 当前流式消息 id（用于步骤/思考区状态） */
const streamingMsgId = ref<string | null>(null);
const streamAnswer = ref('');
const streamThinking = ref('');

function isStreamingMsg(msg: ChatMessage) {
  return msg.id === streamingMsgId.value && !!msg.pending;
}

function thinkingDisplay(msg: ChatMessage) {
  // 思考过程直接跟流，避免打字机拖慢真实流式
  return msg.thinking || '';
}

function answerDisplay(msg: ChatMessage) {
  // 回答正文直接跟流（SignalR token → content），不再用打字机滞后
  return msg.content;
}

function resetStreamDisplay() {
  streamAnswer.value = '';
  streamThinking.value = '';
}

function openEvidenceForMessage(messageId: string, tab: 'citations' | 'entities' = 'citations') {
  activeMessageId.value = messageId;
  evidenceTab.value = tab;
  evidenceOpen.value = true;
  highlightCiteIndex.value = null;
}

function waitForTypewriterIdle(): Promise<void> {
  return Promise.resolve();
}

const modeOptions: { value: ChatMode; label: string }[] = [
  { value: 'answer', label: '专业回答' },
  { value: 'search', label: '纯检索' },
  { value: 'brief', label: '资料梳理' }
];

const showCreateSpace = ref(false);
const newSpaceName = ref('');
const newSpaceDesc = ref('');
const newSpaceOntology = ref('general');
const creatingSpace = ref(false);

const showUrl = ref(false);
const urlInput = ref('');
const ingestingUrl = ref(false);

const showCrawl = ref(false);
const imagePreviewOpen = ref(false);
const imagePreviewUrl = ref('');
const imagePreviewTitle = ref('示例图片');
const imagePreviewMeta = ref('');
const imagePreviewMessageId = ref<string | null>(null);
const imagePreviewCiteIndex = ref<number | null>(null);
const crawlSeed = ref('');
const crawlDepth = ref(1);
const crawlPages = ref(20);
const crawlSites = ref<KnowledgeCrawlSiteItem[]>([]);
const creatingCrawl = ref(false);

let hub: HubConnection | null = null;
let pollTimer: number | undefined;
/** 后台任务结束后再多刷几次，避免卡在「运行中」旧状态 */
let pollGraceTicks = 0;

const activeSpaceName = computed(
  () => spaces.value.find(s => s.id === activeSpaceId.value)?.name ?? ''
);

const activeCitations = computed(() => {
  const msg = messages.value.find(m => m.id === activeMessageId.value);
  return msg?.citations ?? [];
});

const citeThumbUrls = ref<Record<string, string>>({});
let citeThumbToken = 0;

/** 所有助手消息里带配图的 chunk，供气泡内与侧栏共用缩略图。 */
const imageChunkIdsNeeded = computed(() => {
  const ids = new Set<string>();
  for (const msg of messages.value) {
    if (msg.role !== 'assistant') continue;
    for (const c of msg.citations) {
      if (c.assetPath) ids.add(c.chunkId);
    }
  }
  return [...ids];
});

watch(
  imageChunkIdsNeeded,
  async neededList => {
    const token = ++citeThumbToken;
    const needed = neededList;
    const keep = new Set(needed);
    const next: Record<string, string> = {};

    for (const [id, url] of Object.entries(citeThumbUrls.value)) {
      if (keep.has(id)) next[id] = url;
      else URL.revokeObjectURL(url);
    }

    for (const id of needed) {
      if (next[id]) continue;
      const url = await fetchKnowledgeChunkAssetObjectUrl(id);
      if (token !== citeThumbToken) {
        if (url) URL.revokeObjectURL(url);
        return;
      }
      if (url) next[id] = url;
    }

    if (token !== citeThumbToken) {
      for (const [id, url] of Object.entries(next)) {
        if (!citeThumbUrls.value[id]) URL.revokeObjectURL(url);
      }
      return;
    }
    citeThumbUrls.value = next;
  },
  { immediate: true }
);

function statusType(status: number) {
  if (status === 4) return 'success';
  if (status === 5) return 'danger';
  if (status >= 1 && status <= 3) return 'warning';
  return 'info';
}

function formatCiteMs(ms?: number | null) {
  if (ms == null || ms < 0) return '—';
  const s = Math.floor(ms / 1000);
  const m = Math.floor(s / 60);
  const rem = s % 60;
  const h = Math.floor(m / 60);
  if (h > 0) return `${h}:${String(m % 60).padStart(2, '0')}:${String(rem).padStart(2, '0')}`;
  return `${m}:${String(rem).padStart(2, '0')}`;
}

function isExampleImageCite(c: KnowledgeAskCitation) {
  if (c.assetPath) return true;
  const m = (c.modality || '').toLowerCase();
  return m === 'image' || m === 'ocr';
}

/** 回答气泡内展示的示例图片：优先正文已引用的 [n]，否则展示本轮全部配图引用。 */
function exampleImagesOf(msg: ChatMessage) {
  const images = msg.citations.filter(isExampleImageCite);
  if (!images.length) return [];
  const body = msg.content || '';
  const cited = images.filter(c => body.includes(`[${c.index}]`));
  return (cited.length ? cited : images).slice(0, 6);
}

function openImagePreview(
  url: string | undefined,
  cite: KnowledgeAskCitation,
  messageId?: string
) {
  if (!url) return;
  imagePreviewUrl.value = url;
  imagePreviewTitle.value = `示例图片 [${cite.index}]`;
  const parts = [
    cite.provenanceLabel || cite.title,
    cite.page != null ? `第${cite.page}页` : '',
    cite.excerpt ? truncate(cite.excerpt, 120) : ''
  ].filter(Boolean);
  imagePreviewMeta.value = parts.join(' · ');
  imagePreviewMessageId.value = messageId || activeMessageId.value;
  imagePreviewCiteIndex.value = cite.index;
  imagePreviewOpen.value = true;
  if (messageId) selectMessage(messageId);
}

function graphStatusType(status: number) {
  if (status === 3) return 'success';
  if (status === 4) return 'danger';
  if (status === 1 || status === 2) return 'warning';
  return 'info';
}

function graphStatusLabel(src: KnowledgeSourceItem) {
  if (src.graphExtractStatus === 3)
    return `${src.graphEntityCount}/${src.graphRelationCount}`;
  return src.graphExtractStatusLabel || 'None';
}

function jobStatus(status: number) {
  return ['排队', '运行中', '完成', '失败', '取消'][status] ?? '未知';
}

function modeLabel(m: ChatMode) {
  return modeOptions.find(x => x.value === m)?.label ?? m;
}

function truncate(text: string, max: number) {
  return text.length > max ? `${text.slice(0, max)}…` : text;
}

function uid() {
  return `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
}

function fillQuestion(text: string) {
  question.value = text;
}

function clearChat() {
  messages.value = [];
  activeMessageId.value = null;
  highlightCiteIndex.value = null;
  activeEntityId.value = null;
  streamingMsgId.value = null;
  resetStreamDisplay();
}

function mapStoredMessage(m: {
  id: string;
  role: string;
  content: string;
  mode?: string;
  citations?: KnowledgeAskCitation[];
  steps?: KnowledgeAskStep[];
  thinking?: string;
  answerModel?: string;
  graphEntities?: KnowledgeEntityItem[];
  createdAt: string;
}): ChatMessage {
  return {
    id: m.id,
    role: m.role === 'assistant' ? 'assistant' : 'user',
    content: m.content || '',
    mode: (m.mode as ChatMode) || 'answer',
    citations: m.citations || [],
    graphEntities: m.graphEntities || [],
    steps: m.steps || [],
    thinking: m.thinking,
    answerModel: m.answerModel,
    thinkOpen: false,
    pending: false,
    createdAt: Date.parse(m.createdAt) || Date.now()
  };
}

async function refreshChatSessions() {
  if (!activeSpaceId.value) {
    chatSessions.value = [];
    activeSessionId.value = '';
    return;
  }
  chatSessions.value = await listKnowledgeChatSessions(activeSpaceId.value);
}

async function createNewSession() {
  if (!activeSpaceId.value) {
    ElMessage.warning('请先选择知识空间');
    return;
  }
  if (asking.value) return;
  try {
    const session = await createKnowledgeChatSession({ spaceId: activeSpaceId.value });
    chatSessions.value = [session, ...chatSessions.value.filter(s => s.id !== session.id)];
    activeSessionId.value = session.id;
    clearChat();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '创建会话失败'));
  }
}

async function selectSession(sessionId: string) {
  if (!sessionId || asking.value) return;
  try {
    activeSessionId.value = sessionId;
    clearChat();
    const items = await listKnowledgeChatMessages(sessionId);
    messages.value = items.map(mapStoredMessage);
    const lastAssistant = [...messages.value].reverse().find(m => m.role === 'assistant');
    if (lastAssistant) activeMessageId.value = lastAssistant.id;
    await scrollToBottom();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载会话失败'));
  }
}

async function removeSession(sessionId: string) {
  if (asking.value) return;
  try {
    await ElMessageBox.confirm('确认删除该会话及其全部消息？', '删除会话', { type: 'warning' });
    await deleteKnowledgeChatSession(sessionId);
    chatSessions.value = chatSessions.value.filter(s => s.id !== sessionId);
    if (activeSessionId.value === sessionId) {
      if (chatSessions.value.length) {
        await selectSession(chatSessions.value[0].id);
      } else {
        await createNewSession();
      }
    }
  } catch (e) {
    if (e !== 'cancel') ElMessage.error(getErrorMessage(e, '删除失败'));
  }
}

async function ensureActiveSession() {
  if (!activeSpaceId.value) return;
  await refreshChatSessions();
  if (activeSessionId.value && chatSessions.value.some(s => s.id === activeSessionId.value)) {
    await selectSession(activeSessionId.value);
    return;
  }
  if (chatSessions.value.length) {
    await selectSession(chatSessions.value[0].id);
  } else {
    await createNewSession();
  }
}

function selectMessage(id: string) {
  activeMessageId.value = id;
  highlightCiteIndex.value = null;
}

function focusCitation(messageId: string, index: number) {
  evidenceOpen.value = true;
  evidenceTab.value = 'citations';
  activeMessageId.value = messageId;
  highlightCiteIndex.value = index;
  nextTick(() => {
    document.getElementById(`cite-${index}`)?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
  });
}

function focusEntity(messageId: string, entityId: string) {
  evidenceOpen.value = true;
  activeMessageId.value = messageId;
  activeEntityId.value = entityId;

  const msg = messages.value.find(m => m.id === messageId);
  const entity =
    msg?.graphEntities?.find(e => e.id === entityId) ||
    spaceEntities.value.find(e => e.id === entityId);
  const evidenceId = entity?.evidenceChunkId;
  const cite = evidenceId
    ? msg?.citations?.find(c => c.chunkId === evidenceId)
    : undefined;

  if (cite) {
    evidenceTab.value = 'citations';
    highlightCiteIndex.value = cite.index;
    nextTick(() => {
      document.getElementById(`cite-${cite.index}`)?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
    });
  } else {
    evidenceTab.value = 'entities';
  }

  void loadNeighbors(entityId);
}

function onThinkToggle(msg: ChatMessage, ev: Event) {
  const el = ev.target as HTMLDetailsElement;
  msg.thinkOpen = el.open;
}

async function loadAnswerModels() {
  modelsLoading.value = true;
  try {
    const [models, active] = await Promise.all([
      listOllamaModels().catch(() => [] as string[]),
      getActiveModelProvider(ModelPurpose.Knowledge).catch(() => null)
    ]);
    ollamaModels.value = models;
    knowledgeActiveProvider.value = active;
    if (answerModel.value && !ollamaModels.value.includes(answerModel.value)) {
      // 旧本地选型已不在列表：回退系统默认
      answerModel.value = '';
    }
  } catch {
    ollamaModels.value = [];
    knowledgeActiveProvider.value = null;
  } finally {
    modelsLoading.value = false;
  }
}

watch(answerModel, v => {
  if (v) localStorage.setItem(MODEL_STORAGE_KEY, v);
  else localStorage.removeItem(MODEL_STORAGE_KEY);
});

async function switchToEntities() {
  evidenceTab.value = 'entities';
  await refreshEntities();
}

async function refreshEntities() {
  if (!activeSpaceId.value) {
    spaceEntities.value = [];
    return;
  }
  try {
    spaceEntities.value = await listKnowledgeEntities(activeSpaceId.value, {
      q: entityQuery.value || undefined
    });
  } catch {
    spaceEntities.value = [];
  }
}

async function loadNeighbors(entityId: string) {
  activeEntityId.value = entityId;
  try {
    neighbors.value = await listKnowledgeNeighbors(entityId);
  } catch {
    neighbors.value = [];
  }
}

function activeMessageCiteIndex(chunkId?: string | null): number | null {
  if (!chunkId) return null;
  const msg = messages.value.find(m => m.id === activeMessageId.value);
  const cite = msg?.citations?.find(c => c.chunkId === chunkId);
  return cite?.index ?? null;
}

function onEntityCardClick(entity: KnowledgeEntityItem) {
  const msgId = activeMessageId.value;
  if (msgId) {
    focusEntity(msgId, entity.id);
    return;
  }
  void loadNeighbors(entity.id);
}

async function scrollToBottom() {
  await nextTick();
  const el = chatScrollRef.value;
  if (el) el.scrollTop = el.scrollHeight;
}

function onComposerKeydown(e: KeyboardEvent | Event) {
  const ev = e as KeyboardEvent;
  if (ev.key === 'Enter' && !ev.shiftKey) {
    ev.preventDefault();
    void ask();
  }
}

async function refreshSpaces() {
  spaces.value = await listKnowledgeSpaces();
  if (!activeSpaceId.value && spaces.value.length) {
    activeSpaceId.value = spaces.value[0].id;
  }
}

function sourcesFingerprint(list: KnowledgeSourceItem[]) {
  return list
    .map(
      s =>
        `${s.id}:${s.status}:${s.chunkCount}:${s.graphExtractStatus}:${s.graphEntityCount}:${s.updatedAt ?? ''}`
    )
    .join('|');
}

function jobsFingerprint(list: KnowledgeJobSummary[]) {
  return list.map(j => `${j.id}:${j.status}:${j.progress}:${j.currentStep ?? ''}`).join('|');
}

function hasBusyWork(srcList: KnowledgeSourceItem[], jobList: KnowledgeJobSummary[]) {
  const busySource = srcList.some(
    s =>
      (s.status >= 0 && s.status <= 3) ||
      s.graphExtractStatus === 1 ||
      s.graphExtractStatus === 2
  );
  const busyJob = jobList.some(j => j.status === 0 || j.status === 1);
  return busySource || busyJob;
}

async function refreshSources(opts?: { force?: boolean }) {
  if (!activeSpaceId.value) {
    sources.value = [];
    jobs.value = [];
    return;
  }
  // 问答流式输出时不要抢主线程刷左侧列表
  if (!opts?.force && asking.value) return;

  const nextSources = await listKnowledgeSources(activeSpaceId.value, {
    category: filterCategory.value || undefined,
    tag: filterTag.value || undefined
  });
  const nextJobs = await listKnowledgeJobs(activeSpaceId.value);

  if (
    opts?.force ||
    sourcesFingerprint(sources.value) !== sourcesFingerprint(nextSources)
  ) {
    sources.value = nextSources;
  }
  if (opts?.force || jobsFingerprint(jobs.value) !== jobsFingerprint(nextJobs)) {
    jobs.value = nextJobs;
  }
}

function scheduleSmartPoll() {
  if (pollTimer) window.clearInterval(pollTimer);
  pollTimer = undefined;

  const tick = () => {
    if (document.hidden || !activeSpaceId.value || asking.value) return;
    if (hasBusyWork(sources.value, jobs.value)) {
      pollGraceTicks = 3;
    } else if (pollGraceTicks <= 0) {
      return;
    } else {
      pollGraceTicks -= 1;
    }
    void refreshSources();
  };

  pollTimer = window.setInterval(tick, 8000);
}

function bumpPollGrace() {
  pollGraceTicks = 6;
}

async function refreshCrawlSites() {
  if (!activeSpaceId.value) {
    crawlSites.value = [];
    return;
  }
  crawlSites.value = await listKnowledgeCrawlSites(activeSpaceId.value);
}

async function onSpaceChange() {
  selectedSourceId.value = '';
  selectedChunks.value = [];
  spaceEntities.value = [];
  neighbors.value = [];
  activeEntityId.value = null;
  askCategory.value = '';
  ingestCategoryId.value = '';
  activeSessionId.value = '';
  clearChat();
  if (activeSpaceId.value) {
    askCategories.value = await listKnowledgeCategories(activeSpaceId.value);
    await ensureActiveSession();
  } else {
    askCategories.value = [];
    chatSessions.value = [];
  }
  await refreshSources();
  await refreshCrawlSites();
  if (evidenceTab.value === 'entities') await refreshEntities();
}

async function createSpace() {
  if (!newSpaceName.value.trim()) {
    ElMessage.warning('请输入空间名称');
    return;
  }
  creatingSpace.value = true;
  try {
    const space = await createKnowledgeSpace({
      name: newSpaceName.value.trim(),
      description: newSpaceDesc.value.trim() || undefined,
      ontologyCode: newSpaceOntology.value || undefined
    });
    showCreateSpace.value = false;
    newSpaceName.value = '';
    newSpaceDesc.value = '';
    await refreshSpaces();
    activeSpaceId.value = space.id;
    await onSpaceChange();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '创建失败'));
  } finally {
    creatingSpace.value = false;
  }
}

async function onUpload(opt: UploadRequestOptions) {
  if (!activeSpaceId.value) return;
  if (!ingestCategoryId.value) {
    ElMessage.warning('请先选择入库类别');
    return;
  }
  uploading.value = true;
  try {
    await uploadKnowledgeFile(activeSpaceId.value, opt.file as File, ingestCategoryId.value);
    ElMessage.success('已上传，正在后台解析入库');
    bumpPollGrace();
    await refreshSources({ force: true });
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '上传失败'));
  } finally {
    uploading.value = false;
  }
}

async function ingestUrl() {
  if (!activeSpaceId.value || !urlInput.value.trim()) return;
  if (!ingestCategoryId.value) {
    ElMessage.warning('请先选择入库类别');
    return;
  }
  ingestingUrl.value = true;
  try {
    await ingestKnowledgeUrl({
      spaceId: activeSpaceId.value,
      url: urlInput.value.trim(),
      categoryId: ingestCategoryId.value
    });
    showUrl.value = false;
    urlInput.value = '';
    ElMessage.success('URL 已提交入库');
    bumpPollGrace();
    await refreshSources({ force: true });
  } catch (e) {
    ElMessage.error(getErrorMessage(e, 'URL 入库失败'));
  } finally {
    ingestingUrl.value = false;
  }
}

async function createCrawl() {
  if (!activeSpaceId.value || !crawlSeed.value.trim()) return;
  if (!ingestCategoryId.value) {
    ElMessage.warning('请先选择入库类别');
    return;
  }
  creatingCrawl.value = true;
  try {
    const site = await createKnowledgeCrawlSite({
      spaceId: activeSpaceId.value,
      seedUrl: crawlSeed.value.trim(),
      categoryId: ingestCategoryId.value,
      maxDepth: crawlDepth.value,
      maxPages: crawlPages.value
    });
    await runKnowledgeCrawl(site.id);
    crawlSeed.value = '';
    ElMessage.success('爬虫任务已排队');
    await refreshCrawlSites();
    bumpPollGrace();
    await refreshSources({ force: true });
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '创建爬虫失败'));
  } finally {
    creatingCrawl.value = false;
  }
}

async function runCrawl(id: string) {
  try {
    await runKnowledgeCrawl(id);
    ElMessage.success('已触发同步');
    bumpPollGrace();
    await refreshSources({ force: true });
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '触发失败'));
  }
}

async function selectSource(src: KnowledgeSourceItem) {
  selectedSourceId.value = src.id;
  try {
    // 预览只取前 12 块，避免大文档一次渲染成百上千 DOM 导致卡死
    const all = await listKnowledgeChunks(src.id);
    selectedChunks.value = all.slice(0, 12);
  } catch (e) {
    selectedChunks.value = [];
    ElMessage.error(getErrorMessage(e, '加载片段失败'));
  }
}

async function reindex(sourceId: string) {
  try {
    await reindexKnowledgeSource(sourceId);
    ElMessage.success('已排队重索引');
    bumpPollGrace();
    await refreshSources({ force: true });
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '重索引失败'));
  }
}

async function extractGraph(sourceId: string) {
  try {
    await extractKnowledgeGraph(sourceId);
    ElMessage.success('已排队深度抽取');
    bumpPollGrace();
    await refreshSources({ force: true });
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '抽取入队失败'));
  }
}

async function removeSource(sourceId: string) {
  try {
    await ElMessageBox.confirm('确认删除该资料及其向量？', '删除确认');
    await deleteKnowledgeSource(sourceId);
    if (selectedSourceId.value === sourceId) {
      selectedSourceId.value = '';
      selectedChunks.value = [];
    }
    await refreshSources();
  } catch (e) {
    if (e !== 'cancel') ElMessage.error(getErrorMessage(e, '删除失败'));
  }
}

async function ensureHub() {
  if (!hub) {
    hub = createKnowledgeHub();
    await hub.start();
  } else if (hub.state === 'Disconnected') {
    await hub.start();
  }
  return hub;
}

async function ask() {
  if (!activeSpaceId.value || !question.value.trim() || asking.value) return;
  if (!activeSessionId.value) {
    await ensureActiveSession();
  }
  if (!activeSessionId.value) {
    ElMessage.warning('请先创建会话');
    return;
  }

  const q = question.value.trim();
  const currentMode = mode.value;
  question.value = '';

  const userMsg: ChatMessage = {
    id: uid(),
    role: 'user',
    content: q,
    mode: currentMode,
    citations: [],
    createdAt: Date.now()
  };
  const assistantMsg: ChatMessage = {
    id: uid(),
    role: 'assistant',
    content: '',
    mode: currentMode,
    citations: [],
    steps: [],
    thinkOpen: true,
    pending: true,
    createdAt: Date.now()
  };
  messages.value.push(userMsg, assistantMsg);
  activeMessageId.value = assistantMsg.id;
  highlightCiteIndex.value = null;
  asking.value = true;
  streamingMsgId.value = assistantMsg.id;
  resetStreamDisplay();
  await scrollToBottom();

  // 当前轮之前的对话（不含刚 push 的 user/assistant）；服务端也会从会话库加载
  const history = messages.value
    .slice(0, -2)
    .filter(m => (m.role === 'user' || m.role === 'assistant') && !!m.content?.trim())
    .slice(-6)
    .map(m => ({
      role: m.role as 'user' | 'assistant',
      content:
        m.role === 'assistant' && m.content.length > 800
          ? `${m.content.slice(0, 800)}…`
          : m.content
    }));

  const sessionId = activeSessionId.value;

  const findAssistant = () => messages.value.find(m => m.id === assistantMsg.id);

  const patchAssistant = (patch: Partial<ChatMessage>) => {
    const cur = findAssistant();
    if (!cur) return;
    Object.assign(cur, patch);
  };

  const pushStep = (step: KnowledgeAskStep) => {
    const cur = findAssistant();
    if (!cur) return;
    cur.steps = [...(cur.steps || []), step];
  };

  // 流式 token 合并刷新，避免浏览器「页面无响应」；打字机再平滑展示
  let tokenBuffer = '';
  let thinkingBuffer = '';
  let flushTimer: number | undefined;
  let scrollTimer: number | undefined;

  const flushTokens = () => {
    flushTimer = undefined;
    const cur = findAssistant();
    if (!cur) {
      tokenBuffer = '';
      thinkingBuffer = '';
      return;
    }
    if (thinkingBuffer) {
      cur.thinking = (cur.thinking || '') + thinkingBuffer;
      streamThinking.value += thinkingBuffer;
      cur.thinkOpen = true;
      thinkingBuffer = '';
    }
    if (tokenBuffer) {
      cur.content += tokenBuffer;
      streamAnswer.value += tokenBuffer;
      tokenBuffer = '';
    }
    if (scrollTimer) return;
    scrollTimer = window.setTimeout(() => {
      scrollTimer = undefined;
      void scrollToBottom();
    }, 120);
  };

  const enqueueToken = (text: string) => {
    tokenBuffer += text;
    if (flushTimer) return;
    flushTimer = window.setTimeout(flushTokens, 16);
  };

  const enqueueThinking = (text: string) => {
    thinkingBuffer += text;
    if (flushTimer) return;
    flushTimer = window.setTimeout(flushTokens, 16);
  };

  const selectedModel =
    currentMode === 'answer' && answerModel.value.trim() ? answerModel.value.trim() : undefined;

  try {
    if (useStream && currentMode !== 'search') {
      const connection = await ensureHub();
      const onChunk = (payload: string) => {
        try {
          const msg = JSON.parse(payload) as {
            type: string;
            text?: string;
            citations?: KnowledgeAskCitation[];
            graphEntities?: KnowledgeEntityItem[];
            phase?: string;
            title?: string;
            detail?: string;
            ms?: number;
            answerModel?: string;
          };
          if (msg.type === 'step' && msg.phase && msg.title) {
            pushStep({
              phase: msg.phase,
              title: msg.title,
              detail: msg.detail,
              ms: msg.ms ?? 0
            });
          } else if (msg.type === 'thinking' && msg.text) {
            enqueueThinking(msg.text);
          } else if (msg.type === 'citations') {
            patchAssistant({
              citations: msg.citations || [],
              graphEntities: msg.graphEntities || []
            });
            // 引用到达后立刻打开右侧证据栏，气泡内只保留文本
            evidenceOpen.value = true;
            evidenceTab.value = 'citations';
            activeMessageId.value = assistantMsg.id;
            void scrollToBottom();
          } else if (msg.type === 'token' && msg.text) {
            enqueueToken(msg.text);
          } else if (msg.type === 'replace' && typeof msg.text === 'string') {
            flushTokens();
            patchAssistant({ content: msg.text });
            streamAnswer.value = msg.text;
          } else if (msg.type === 'done') {
            flushTokens();
            patchAssistant({
              answerModel: msg.answerModel || selectedModel
            });
          }
        } catch {
          enqueueToken(payload);
        }
      };
      connection.off('AskChunk');
      connection.on('AskChunk', onChunk);
      try {
        await connection.invoke('AskStream', {
          spaceId: activeSpaceId.value,
          question: q,
          mode: currentMode,
          useGraph: useGraph.value,
          answerModel: selectedModel,
          category: askCategory.value || undefined,
          history: history.length ? history : undefined,
          sessionId
        });
      } finally {
        connection.off('AskChunk', onChunk);
      }
      flushTokens();
      await waitForTypewriterIdle();
      const done = findAssistant();
      patchAssistant({ pending: false, thinkOpen: !!done?.thinking || !!(done?.steps?.length) });
    } else {
      const result = await askKnowledge({
        spaceId: activeSpaceId.value,
        question: q,
        mode: currentMode,
        useGraph: useGraph.value,
        answerModel: selectedModel,
        category: askCategory.value || undefined,
        history: history.length ? history : undefined,
        sessionId
      });
      const content =
        result.answer ||
        (result.searchHits || [])
          .map((h, i) => `[${i + 1}] ${h.content}`)
          .join('\n\n') ||
        '未找到相关片段。';
      patchAssistant({
        content,
        citations: result.citations || [],
        graphEntities: result.graphEntities || [],
        steps: result.steps || [],
        thinking: result.thinking,
        answerModel: result.answerModel || selectedModel,
        thinkOpen: !!(result.thinking || result.steps?.length),
        pending: false
      });
      if (result.citations?.length) {
        evidenceOpen.value = true;
        evidenceTab.value = 'citations';
      }
      streamAnswer.value = content;
    }
  } catch (e) {
    flushTokens();
    patchAssistant({
      content: `出错了：${getErrorMessage(e, '问答失败')}`,
      pending: false
    });
    ElMessage.error(getErrorMessage(e, '问答失败'));
  } finally {
    if (flushTimer) window.clearTimeout(flushTimer);
    if (scrollTimer) window.clearTimeout(scrollTimer);
    asking.value = false;
    streamingMsgId.value = null;
    await scrollToBottom();
    void refreshChatSessions();
    // 答完后若仍有后台任务，恢复轻量轮询
    scheduleSmartPoll();
  }
}

async function exportMessage(msg: ChatMessage) {
  if (!activeSpaceId.value) return;
  exporting.value = true;
  activeMessageId.value = msg.id;
  try {
    const userQuestion =
      [...messages.value].reverse().find(m => m.role === 'user' && m.createdAt <= msg.createdAt)?.content ??
      undefined;
    const blob = await exportKnowledgeBrief({
      spaceId: activeSpaceId.value,
      question: userQuestion,
      briefMarkdown: msg.content || undefined,
      chunkIds: msg.citations.length ? msg.citations.map(c => c.chunkId) : undefined
    });
    downloadBlob(blob, `knowledge-brief-${Date.now()}.zip`);
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '导出失败'));
  } finally {
    exporting.value = false;
  }
}

watch(showCrawl, async open => {
  if (open) await refreshCrawlSites();
});

onMounted(async () => {
  try {
    ontologyTemplates.value = await listOntologyTemplates();
    if (ontologyTemplates.value.length && !newSpaceOntology.value) {
      newSpaceOntology.value = ontologyTemplates.value[0].code;
    }
    await loadAnswerModels();
    await refreshSpaces();
    await onSpaceChange();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载知识库失败'));
  }
  scheduleSmartPoll();
});

onBeforeUnmount(() => {
  if (pollTimer) window.clearInterval(pollTimer);
  if (hub) {
    hub.off('AskChunk');
    void hub.stop();
  }
  for (const url of Object.values(citeThumbUrls.value)) URL.revokeObjectURL(url);
  citeThumbUrls.value = {};
});
</script>

<style scoped>
.kw-shell {
  display: grid;
  grid-template-columns: 220px minmax(0, 1fr);
  height: calc(100vh - 88px);
  min-height: 520px;
  padding: 0;
}

.kw-sessions {
  display: flex;
  flex-direction: column;
  min-height: 0;
  border-right: 1px solid var(--color-border);
  background: color-mix(in srgb, var(--color-surface-muted) 70%, var(--color-surface));
}

.kw-sessions__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 12px 12px 8px;
  font-size: 13px;
  font-weight: 600;
}

.kw-sessions__list {
  flex: 1;
  min-height: 0;
  padding: 0 8px 12px;
}

.kw-session {
  width: 100%;
  display: flex;
  align-items: center;
  gap: 6px;
  border: 1px solid transparent;
  background: transparent;
  border-radius: 8px;
  padding: 8px 10px;
  margin-bottom: 4px;
  cursor: pointer;
  text-align: left;
  color: var(--color-text);
}

.kw-session:hover,
.kw-session.active {
  background: var(--color-surface);
  border-color: color-mix(in srgb, var(--color-primary) 25%, transparent);
}

.kw-session.active {
  border-color: var(--color-primary);
}

.kw-session__title {
  flex: 1;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-size: 12px;
}

.kw-session__del {
  opacity: 0;
  font-size: 14px;
  line-height: 1;
  color: var(--color-text-secondary);
  padding: 0 2px;
}

.kw-session:hover .kw-session__del {
  opacity: 1;
}

.kw-sessions__empty {
  padding: 16px 8px;
  font-size: 12px;
  color: var(--color-text-secondary);
  line-height: 1.5;
}

.kw {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: 0;
  min-width: 0;
  min-height: 0;
  color: var(--color-text);
  position: relative;
}

.kw--evidence-open {
  grid-template-columns: minmax(0, 1fr) min(360px, 34vw);
  gap: 12px;
}

.kw-right,
.kw-center {
  background: var(--color-surface);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  padding: 14px 16px;
  display: flex;
  flex-direction: column;
  min-height: 0;
  box-shadow: var(--shadow-sm);
}

.kw-center { min-width: 0; }

.kw-right__head,
.kw-center__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  margin-bottom: 10px;
  flex-shrink: 0;
}

.kw-center__title {
  display: flex;
  align-items: center;
  gap: 12px;
  min-width: 0;
  flex: 1;
}

.kw-space-inline {
  width: 220px;
  flex-shrink: 0;
}

.kw-head-hint {
  font-size: 12px;
  color: var(--color-text-muted);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.kw-right h3 {
  margin: 0;
  font-size: 16px;
  font-weight: 650;
}

.kw-right__head-actions,
.kw-center__actions {
  display: flex;
  align-items: center;
  gap: 4px;
  flex-shrink: 0;
}

.kw-thread {
  flex: 1;
  min-height: 0;
  overflow: auto;
  padding: 8px 8px 20px;
  scroll-behavior: smooth;
}

.kw-welcome {
  max-width: 520px;
  margin: 12vh auto 0;
  text-align: center;
}

.kw-welcome__title {
  margin: 0 0 8px;
  font-size: 20px;
  font-weight: 650;
}

.kw-welcome__desc {
  margin: 0 0 16px;
  font-size: 13px;
  color: var(--color-text-secondary);
  line-height: 1.6;
}

.kw-welcome__tips {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  justify-content: center;
}

.kw-tip {
  border: 1px solid var(--color-border);
  background: var(--color-surface-muted);
  color: var(--color-text);
  border-radius: 999px;
  padding: 6px 12px;
  font-size: 12px;
  cursor: pointer;
}

.kw-tip:hover {
  border-color: var(--color-border-strong);
  background: var(--color-primary-soft);
}

.kw-row {
  display: flex;
  gap: 10px;
  margin-bottom: 14px;
  max-width: 960px;
  margin-left: auto;
  margin-right: auto;
  width: 100%;
  align-items: flex-start;
}

.kw-row--user { flex-direction: row-reverse; }

.kw-avatar {
  width: 32px;
  height: 32px;
  border-radius: 50%;
  display: grid;
  place-items: center;
  font-size: 12px;
  font-weight: 650;
  flex-shrink: 0;
  background: var(--color-surface-muted);
  border: 1px solid var(--color-border);
  color: var(--color-text-secondary);
}

.kw-row--user .kw-avatar {
  background: var(--color-primary);
  border-color: var(--color-primary);
  color: #fff;
}

.kw-bubble {
  flex: 1;
  min-width: 0;
  padding: 12px 14px;
  border-radius: 14px;
  border: 1px solid var(--color-border);
  background: var(--color-surface-muted);
}

.kw-bubble--user {
  background: color-mix(in srgb, var(--color-primary) 10%, var(--color-surface));
  border-color: color-mix(in srgb, var(--color-primary) 22%, var(--color-border));
  flex: 0 1 auto;
  max-width: 78%;
}

.kw-bubble--assistant {
  background: var(--color-surface);
  cursor: pointer;
  width: 100%;
}

.kw-bubble--active {
  border-color: var(--color-primary);
  box-shadow: 0 0 0 2px color-mix(in srgb, var(--color-primary) 12%, transparent);
}

.kw-bubble__meta {
  display: flex;
  gap: 8px;
  align-items: center;
  margin-bottom: 6px;
}

.kw-mode-tag {
  font-size: 11px;
  color: var(--color-text-muted);
  background: var(--color-surface-muted);
  border-radius: 999px;
  padding: 2px 8px;
}

.kw-pending {
  font-size: 11px;
  color: var(--color-warning);
}

.kw-bubble__text {
  white-space: pre-wrap;
  word-break: break-word;
  font-size: 14px;
  line-height: 1.65;
}

.kw-bubble__images {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(160px, 1fr));
  gap: 10px;
  margin-top: 12px;
}

.kw-bubble__figure {
  margin: 0;
  padding: 0;
  cursor: pointer;
  border-radius: 8px;
  overflow: hidden;
  border: 1px solid color-mix(in srgb, #2e7d62 22%, var(--color-border));
  background: rgba(20, 40, 35, 0.03);
}

.kw-bubble__figure:hover {
  border-color: color-mix(in srgb, #2e7d62 55%, var(--color-border));
}

.kw-bubble__img {
  display: block;
  width: 100%;
  max-height: 200px;
  object-fit: contain;
  background: rgba(255, 255, 255, 0.6);
  cursor: zoom-in;
}

.kw-bubble__img-placeholder {
  display: flex;
  align-items: center;
  justify-content: center;
  min-height: 96px;
  font-size: 12px;
  color: var(--color-text-muted);
}

.kw-bubble__figcap {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 6px;
  padding: 6px 8px;
  font-size: 11px;
  color: #44554f;
}

.kw-bubble__fig-badge {
  padding: 1px 6px;
  border-radius: 4px;
  font-weight: 600;
  color: #1f6b52;
  background: color-mix(in srgb, #2e7d62 14%, transparent);
}

.kw-bubble__fig-title {
  flex: 1;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.kw-bubble__cites {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  margin-top: 10px;
}

.kw-cite-chip {
  border: 1px solid var(--color-border);
  background: var(--color-surface-muted);
  color: var(--color-text-secondary);
  border-radius: 999px;
  padding: 3px 9px;
  font-size: 11px;
  cursor: pointer;
  display: inline-flex;
  align-items: center;
  gap: 4px;
}

.kw-cite-chip.is-image {
  border-color: color-mix(in srgb, #2e7d62 45%, var(--color-border));
}

.kw-cite-chip__badge {
  display: inline-block;
  padding: 0 5px;
  border-radius: 4px;
  font-size: 10px;
  font-weight: 600;
  color: #1f6b52;
  background: color-mix(in srgb, #2e7d62 14%, transparent);
}

.kw-cite-chip:hover,
.kw-cite-chip.active {
  border-color: var(--color-primary);
  color: var(--color-primary);
  background: color-mix(in srgb, var(--color-primary) 8%, var(--color-surface));
}

.kw-bubble__footer {
  margin-top: 8px;
  display: flex;
  flex-wrap: wrap;
  gap: 2px 4px;
  align-items: center;
}

.kw-think {
  margin: 0 0 10px;
  padding: 8px 10px;
  border-radius: 8px;
  background: rgba(20, 40, 35, 0.04);
  border: 1px dashed var(--color-border);
  font-size: 12px;
  color: var(--color-text-secondary);
}

.kw-think summary {
  cursor: pointer;
  font-weight: 600;
  color: var(--color-text);
  user-select: none;
}

.kw-think__steps {
  margin: 6px 0 0;
  padding-left: 18px;
}

.kw-think__ms {
  margin-left: 6px;
  opacity: 0.7;
}

.kw-think__body {
  margin: 8px 0 0;
  white-space: pre-wrap;
  word-break: break-word;
  font-family: ui-monospace, Consolas, monospace;
  font-size: 12px;
  line-height: 1.55;
  max-height: min(40vh, 360px);
  overflow: auto;
}

.kw-think__wait {
  margin: 8px 0 0;
  font-size: 12px;
  color: var(--color-text-muted);
}

.kw-cursor {
  display: inline-block;
  margin-left: 1px;
  font-weight: 600;
  color: var(--color-primary);
  animation: kw-blink 1s step-end infinite;
}

@keyframes kw-blink {
  50% { opacity: 0; }
}

.kw-composer {
  flex-shrink: 0;
  border-top: 1px solid var(--color-border);
  padding-top: 12px;
  margin-top: 4px;
  max-width: 960px;
  width: 100%;
  margin-left: auto;
  margin-right: auto;
}

.kw-composer__modes {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  align-items: center;
  margin-bottom: 8px;
}

.kw-chip {
  border: 1px solid var(--color-border);
  background: transparent;
  color: var(--color-text-secondary);
  border-radius: 999px;
  padding: 4px 12px;
  font-size: 12px;
  cursor: pointer;
}

.kw-chip.active {
  background: var(--color-primary);
  border-color: var(--color-primary);
  color: #fff;
}

.kw-stream {
  margin-left: auto;
  display: inline-flex;
  align-items: center;
  gap: 6px;
  font-size: 12px;
  color: var(--color-text-secondary);
}

.kw-composer__box {
  display: grid;
  grid-template-columns: 1fr auto;
  gap: 10px;
  align-items: end;
}

.kw-send {
  height: 40px;
  min-width: 72px;
}

.kw-model-select { width: 240px; }
.kw-cat-select { width: 160px; }

.kw-cites { flex: 1; min-height: 0; }

.kw-cite {
  padding: 10px;
  border-radius: var(--radius-sm);
  background: var(--color-surface-muted);
  border: 1px solid transparent;
  margin-bottom: 8px;
}

.kw-cite.highlight {
  border-color: var(--color-primary);
  background: color-mix(in srgb, var(--color-primary) 8%, var(--color-surface));
}

.kw-cite__head {
  display: flex;
  gap: 6px;
  align-items: baseline;
  font-size: 13px;
}

.kw-cite__title {
  flex: 1;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.kw-cite__head .score {
  color: var(--color-text-muted);
  font-size: 12px;
}

.kw-cite__anchor,
.kw-cite__prov {
  font-size: 12px;
  color: #2e7d62;
  margin: 4px 0;
  font-weight: 600;
}

.kw-cite__meta {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  align-items: center;
  font-size: 11px;
  color: #60706b;
  margin-bottom: 4px;
}

.kw-cite__figure {
  margin: 8px 0 4px;
  padding: 0;
}

.kw-cite__thumb {
  display: block;
  max-width: 100%;
  max-height: 180px;
  border-radius: 6px;
  object-fit: contain;
  background: rgba(20, 40, 35, 0.04);
  border: 1px solid color-mix(in srgb, #2e7d62 20%, var(--color-border));
  cursor: zoom-in;
}

.kw-cite__figure-label {
  margin-top: 4px;
  font-size: 11px;
  font-weight: 600;
  color: #1f6b52;
  letter-spacing: 0.02em;
}

.kw-image-preview {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 12px;
  max-height: 78vh;
}

.kw-image-preview img {
  max-width: 100%;
  max-height: 70vh;
  object-fit: contain;
  border-radius: 8px;
  background: rgba(20, 40, 35, 0.04);
}

.kw-image-preview__meta {
  margin: 0;
  width: 100%;
  font-size: 13px;
  line-height: 1.5;
  color: var(--color-text-secondary);
  white-space: pre-wrap;
  word-break: break-word;
}

.kw-cite__parent {
  margin-top: 6px;
  font-size: 12px;
  color: #44554f;
}

.kw-cite__parent summary {
  cursor: pointer;
  color: #2e7d62;
}

.kw-cite p {
  margin: 6px 0 0;
  font-size: 12px;
  color: var(--color-text-secondary);
  line-height: 1.5;
}

.kw-chunk-block__label {
  font-size: 12px;
  color: var(--color-text-secondary);
  margin-bottom: 6px;
}

.kw-evidence-tabs {
  display: flex;
  gap: 6px;
  margin-bottom: 10px;
}

.kw-entity-search { margin-bottom: 8px; }
.kw-entity-card { cursor: pointer; }
.kw-entity-chip { border-style: dashed; }

.kw-empty {
  color: var(--color-text-secondary);
  font-size: 13px;
  padding: 24px 8px;
  line-height: 1.5;
}

.mt { margin-top: 10px; }

.kw-crawl-list {
  margin-top: 12px;
  max-height: 160px;
  overflow: auto;
}

.kw-crawl-item {
  display: flex;
  justify-content: space-between;
  gap: 8px;
  align-items: center;
  font-size: 12px;
  margin-bottom: 6px;
}

@media (max-width: 960px) {
  .kw--evidence-open { grid-template-columns: 1fr; }
  .kw-right {
    position: absolute;
    inset: 8px;
    z-index: 20;
  }
  .kw-head-hint { display: none; }
}
</style>
