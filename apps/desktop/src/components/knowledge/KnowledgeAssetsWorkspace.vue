<template>
  <div class="ka-shell">
    <aside class="ka-left">
      <div class="ka-left__head">
        <h2>知识资料</h2>
        <el-button type="primary" size="small" @click="showCreateSpace = true">新建空间</el-button>
      </div>

      <el-select
        v-model="activeSpaceId"
        placeholder="选择知识空间"
        filterable
        class="ka-space-select"
        @change="onSpaceChange"
      >
        <el-option
          v-for="s in spaces"
          :key="s.id"
          :label="`${s.name} (${s.readyCount}/${s.sourceCount})`"
          :value="s.id"
        />
      </el-select>

      <el-select
        v-model="activeOntologyCode"
        placeholder="图谱本体"
        class="ka-space-select"
        :disabled="!activeSpaceId || savingOntology"
        @change="onOntologyChange"
      >
        <el-option
          v-for="t in ontologyTemplates"
          :key="t.code"
          :label="t.name"
          :value="t.code"
        />
      </el-select>
      <p v-if="activeOntologyCode === 'dam_safety'" class="ka-hint ka-hint--warn">
        当前为「大坝安全」本体：只抽大坝/构筑物/缺陷等类型。软件、医疗等资料请改用「通用知识」后再点「深度抽取」。
      </p>

      <div class="ka-view-tabs">
        <button
          type="button"
          class="ka-view-tab"
          :class="{ active: assetsView === 'assets' }"
          @click="assetsView = 'assets'"
        >
          资料
        </button>
        <button
          type="button"
          class="ka-view-tab"
          :class="{ active: assetsView === 'categories' }"
          @click="assetsView = 'categories'"
        >
          类别管理
        </button>
        <button
          type="button"
          class="ka-view-tab"
          :class="{ active: assetsView === 'graph' }"
          @click="assetsView = 'graph'"
        >
          图谱
        </button>
      </div>

      <template v-if="assetsView === 'assets'">
      <div class="ka-toolbar">
        <el-select
          v-model="ingestCategoryId"
          size="small"
          filterable
          clearable
          placeholder="入库类别（必选）"
          class="ka-ingest-cat"
          :disabled="!activeSpaceId"
        >
          <el-option
            v-for="c in activeCategories"
            :key="c.id"
            :label="c.name"
            :value="c.id"
            :disabled="!c.isActive"
          />
        </el-select>
        <el-upload
          :show-file-list="false"
          :http-request="onUpload"
          accept=".txt,.md,.markdown,.csv,.log,.pdf,.doc,.docx,.xls,.xlsx,.xlsm,.ppt,.pptx,.pptm,.html,.htm,.rtf,.png,.jpg,.jpeg,.webp,.gif,.bmp,.mp3,.wav,.m4a,.aac,.flac,.ogg,.mp4,.mkv,.webm,.mov,.avi"
        >
          <el-button
            size="small"
            :disabled="!activeSpaceId || !ingestCategoryId"
            :loading="uploading"
          >
            上传
          </el-button>
        </el-upload>
        <el-button size="small" :disabled="!activeSpaceId || !ingestCategoryId" @click="showUrl = true">URL</el-button>
        <el-button size="small" :disabled="!activeSpaceId || !ingestCategoryId" @click="showCrawl = true">爬虫</el-button>
        <el-button size="small" text :disabled="!activeSpaceId" @click="() => refreshSources({ force: true })">
          刷新
        </el-button>
      </div>

      <div class="ka-hint">
        上传 / URL / 爬虫须先选类别。扫描件/纯图片默认用本地 Ollama「qwen2.5vl」做 OCR；含插图的 PDF/Word/PPT 还会抽取配图并由「知识库·插图描述」视觉模型生成描述后入库。旧资料可改类并重索引。问答请前往「知识库问答」。
      </div>

      <div class="ka-filters">
        <el-select
          v-model="filterCategory"
          size="small"
          clearable
          filterable
          placeholder="类别筛选"
          @change="refreshSources"
        >
          <el-option v-for="c in categories" :key="c.id" :label="c.name" :value="c.name" />
        </el-select>
        <el-input v-model="filterTag" size="small" clearable placeholder="标签筛选" @change="refreshSources" />
      </div>

      <el-scrollbar class="ka-source-list">
        <div
          v-for="src in sources"
          :key="src.id"
          class="ka-source"
          :class="{ active: selectedSourceId === src.id }"
          @click="selectSource(src)"
        >
          <div class="ka-source__title">{{ src.title }}</div>
          <div class="ka-source__meta">
            <el-tag size="small" :type="statusTagType(src.status)">{{ src.statusLabel }}</el-tag>
            <el-tag v-if="src.category" size="small" type="warning">{{ src.category }}</el-tag>
            <el-tag
              v-if="src.graphExtractStatus > 0"
              size="small"
              :type="graphStatusType(src.graphExtractStatus)"
            >
              {{ graphStatusLabel(src) }}
            </el-tag>
            <span v-if="src.parseEngine" class="ka-pill">{{ src.parseEngine }}</span>
            <span v-if="src.primaryModality" class="ka-pill">{{ src.primaryModality }}</span>
            <span>{{ src.chunkCount }} 块</span>
          </div>
          <div v-if="src.parentChunkCount || src.childChunkCount" class="ka-source__tree">
            父 {{ src.parentChunkCount ?? 0 }} / 子 {{ src.childChunkCount ?? 0 }}
            <template v-if="src.graphEntityCount || src.graphRelationCount">
              · 图谱 {{ src.graphEntityCount }} 实体 / {{ src.graphRelationCount }} 关系
            </template>
          </div>
          <div v-if="src.lastError" class="ka-source__err">{{ src.lastError }}</div>
          <div class="ka-source__actions" @click.stop>
            <el-select
              size="small"
              :model-value="src.categoryId"
              placeholder="改类"
              style="width: 110px"
              @change="(id) => onChangeSourceCategory(src.id, id)"
            >
              <el-option
                v-for="c in activeCategories"
                :key="c.id"
                :label="c.name"
                :value="c.id"
              />
            </el-select>
            <el-button size="small" text @click="reindex(src.id)">重索引</el-button>
            <el-button
              size="small"
              text
              type="primary"
              :disabled="src.status !== 4 || src.graphExtractStatus === 1 || src.graphExtractStatus === 2"
              @click="extractGraph(src.id)"
            >
              深度抽取
            </el-button>
            <el-button size="small" text type="danger" @click="removeSource(src.id)">删除</el-button>
          </div>
        </div>
        <div v-if="!sources.length" class="ka-empty">尚无资料，请上传文件或添加 URL。</div>
      </el-scrollbar>

      <div v-if="jobs.length" class="ka-jobs">
        <div class="ka-jobs__title">最近任务</div>
        <div v-for="j in jobs.slice(0, 5)" :key="j.id" class="ka-job">
          <span>{{ j.currentStep || jobTypeLabel(j.jobType) }}</span>
          <el-progress :percentage="Math.round((j.progress || 0) * 100)" :stroke-width="6" />
        </div>
      </div>
      </template>

      <div v-else-if="assetsView === 'graph'" class="ka-cat-hint">
        力导向图谱可视化。数据来自 SQL 实体/关系；若已开启 Neo4j，可一键同步，便于浏览器访问
        <code>http://localhost:7474</code> 浏览。
      </div>

      <div v-else class="ka-cat-hint">
        在本空间维护行业/分区类别。新上传须选择真实类别；「未分类」仅用于历史资料。
      </div>
    </aside>

    <section class="ka-main">
      <template v-if="assetsView === 'graph'">
        <KnowledgeGraphPanel
          :space-id="activeSpaceId"
          :space-name="spaces.find((s) => s.id === activeSpaceId)?.name"
        />
      </template>
      <template v-else-if="assetsView === 'categories'">
        <header class="ka-main__head">
          <div>
            <h3>类别管理</h3>
            <p class="ka-sub">按知识空间维护行业分区；删除前请先迁移关联文档。</p>
          </div>
          <el-button type="primary" size="small" :disabled="!activeSpaceId" @click="openCreateCategory">
            新建类别
          </el-button>
        </header>
        <el-table :data="categories" size="small" stripe empty-text="请先选择知识空间">
          <el-table-column prop="name" label="名称" min-width="120" />
          <el-table-column prop="sort" label="排序" width="80" />
          <el-table-column label="启用" width="90">
            <template #default="{ row }">
              <el-switch
                :model-value="row.isActive"
                :disabled="isUncategorized(row)"
                @change="(v) => toggleCategoryActive(row, !!v)"
              />
            </template>
          </el-table-column>
          <el-table-column prop="documentCount" label="文档数" width="90" />
          <el-table-column label="操作" width="160" fixed="right">
            <template #default="{ row }">
              <el-button size="small" text :disabled="isUncategorized(row)" @click="renameCategory(row)">
                重命名
              </el-button>
              <el-button
                size="small"
                text
                type="danger"
                :disabled="isUncategorized(row)"
                @click="removeCategory(row)"
              >
                删除
              </el-button>
            </template>
          </el-table-column>
        </el-table>
        <p class="ka-legacy-tip">
          存量文档已挂到「未分类」。若向量检索类别仍不准，请在资料页对相关文件执行「重索引」以刷新 Qdrant category。
        </p>
      </template>

      <template v-else>
      <header class="ka-main__head">
        <div>
          <h3>{{ selectedSource?.title || '解析预览' }}</h3>
          <p v-if="selectedSource" class="ka-sub">
            类别 {{ selectedSource.category || '—' }} · 引擎 {{ selectedSource.parseEngine || '—' }} · 模态
            {{ selectedSource.primaryModality || '—' }} · {{ selectedChunks.length }} 块
            <template v-if="selectedSource.graphExtractStatus > 0">
              · 图谱 {{ graphStatusLabel(selectedSource) }}
              （{{ selectedSource.graphEntityCount }} 实体 /
              {{ selectedSource.graphRelationCount }} 关系）
            </template>
          </p>
        </div>
        <div v-if="selectedSourceId" class="ka-main__actions">
          <el-button
            size="small"
            type="primary"
            plain
            :disabled="
              !selectedSource ||
              selectedSource.status !== 4 ||
              selectedSource.graphExtractStatus === 1 ||
              selectedSource.graphExtractStatus === 2
            "
            @click="extractGraph(selectedSourceId)"
          >
            深度抽取
          </el-button>
          <el-button size="small" :loading="loadingChunks" @click="loadChunks(selectedSourceId)">
            刷新块树
          </el-button>
        </div>
      </header>

      <el-scrollbar v-if="chunkTree.length" class="ka-tree">
        <div v-for="node in chunkTree" :key="node.parent.id" class="ka-parent">
          <div class="ka-parent__head">
            <el-tag size="small" type="warning">parent</el-tag>
            <strong>{{ node.parent.provenanceLabel || node.parent.headingPath || `#${node.parent.chunkIndex}` }}</strong>
            <span v-if="node.parent.page != null" class="ka-pill">p{{ node.parent.page }}</span>
            <span v-if="node.parent.startMs != null" class="ka-pill">
              {{ formatMs(node.parent.startMs) }}–{{ formatMs(node.parent.endMs) }}
            </span>
          </div>
          <p class="ka-parent__body">{{ truncate(node.parent.content, 360) }}</p>
          <div v-for="child in node.children" :key="child.id" class="ka-child">
            <div class="ka-child__head">
              <el-tag size="small">{{ child.modality || 'text' }}</el-tag>
              <span>{{ child.provenanceLabel || child.headingPath || `child #${child.chunkIndex}` }}</span>
              <span v-if="child.startMs != null" class="ka-pill">
                {{ formatMs(child.startMs) }}–{{ formatMs(child.endMs) }}
              </span>
            </div>
            <img
              v-if="childThumbUrls[child.id]"
              :src="childThumbUrls[child.id]"
              class="ka-child__thumb"
              alt="配图"
              title="单击查看大图"
              @click.stop="openAssetImagePreview(childThumbUrls[child.id], child)"
            />
            <p>{{ truncate(child.content, 280) }}</p>
          </div>
        </div>
      </el-scrollbar>

      <div v-else class="ka-empty ka-empty--main">
        {{ selectedSourceId ? '暂无块数据，请等待入库完成或执行重索引。' : '从左侧选择一份资料，查看父子块与溯源。' }}
      </div>
      </template>
    </section>

    <el-dialog v-model="showCreateSpace" title="新建知识空间" width="420px">
      <el-input v-model="newSpaceName" placeholder="空间名称" />
      <el-input v-model="newSpaceDesc" type="textarea" :rows="2" placeholder="描述（可选）" class="mt" />
      <el-select v-model="newSpaceOntology" placeholder="本体模板" class="mt" style="width: 100%">
        <el-option v-for="t in ontologyTemplates" :key="t.code" :label="t.name" :value="t.code" />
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
            <el-option
              v-for="c in activeCategories"
              :key="c.id"
              :label="c.name"
              :value="c.id"
              :disabled="!c.isActive"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="URL" required>
          <el-input v-model="urlInput" placeholder="https://..." />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="showUrl = false">取消</el-button>
        <el-button
          type="primary"
          :loading="ingestingUrl"
          :disabled="!ingestCategoryId || !urlInput.trim()"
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
            <el-option
              v-for="c in activeCategories"
              :key="c.id"
              :label="c.name"
              :value="c.id"
              :disabled="!c.isActive"
            />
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
      <div v-if="crawlSites.length" class="ka-crawl-list">
        <div v-for="site in crawlSites" :key="site.id" class="ka-crawl-item">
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
          :disabled="!ingestCategoryId || !crawlSeed.trim()"
          @click="createCrawl"
        >
          添加并排队
        </el-button>
      </template>
    </el-dialog>

    <el-dialog
      v-model="assetImagePreviewOpen"
      width="min(920px, 94vw)"
      top="4vh"
      append-to-body
      destroy-on-close
      :title="assetImagePreviewTitle"
    >
      <div class="ka-image-preview">
        <img v-if="assetImagePreviewUrl" :src="assetImagePreviewUrl" alt="配图详情" />
        <p v-if="assetImagePreviewMeta" class="ka-image-preview__meta">{{ assetImagePreviewMeta }}</p>
      </div>
      <template #footer>
        <el-button type="primary" @click="assetImagePreviewOpen = false">关闭</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import type { UploadRequestOptions } from 'element-plus';
import { ElMessage, ElMessageBox } from 'element-plus';
import { getErrorMessage } from '../../api/http';
import KnowledgeGraphPanel from './KnowledgeGraphPanel.vue';
import {
  createKnowledgeCategory,
  createKnowledgeCrawlSite,
  createKnowledgeSpace,
  deleteKnowledgeCategory,
  deleteKnowledgeSource,
  extractKnowledgeGraph,
  fetchKnowledgeChunkAssetObjectUrl,
  ingestKnowledgeUrl,
  listKnowledgeCategories,
  listKnowledgeChunks,
  listKnowledgeCrawlSites,
  listKnowledgeJobs,
  listKnowledgeSources,
  listKnowledgeSpaces,
  listOntologyTemplates,
  reindexKnowledgeSource,
  runKnowledgeCrawl,
  updateKnowledgeCategory,
  updateKnowledgeSourceCategory,
  updateKnowledgeSpace,
  uploadKnowledgeFile,
  type KnowledgeCategoryItem,
  type KnowledgeChunkItem,
  type KnowledgeCrawlSiteItem,
  type KnowledgeJobSummary,
  type KnowledgeOntologyItem,
  type KnowledgeSourceItem,
  type KnowledgeSpaceItem
} from '../../api/knowledge';

const spaces = ref<KnowledgeSpaceItem[]>([]);
const activeSpaceId = ref('');
const sources = ref<KnowledgeSourceItem[]>([]);
const jobs = ref<KnowledgeJobSummary[]>([]);
const selectedSourceId = ref('');
const selectedChunks = ref<KnowledgeChunkItem[]>([]);
const filterCategory = ref('');
const filterTag = ref('');
const loadingChunks = ref(false);
const uploading = ref(false);
const assetsView = ref<'assets' | 'categories' | 'graph'>('assets');
const categories = ref<KnowledgeCategoryItem[]>([]);
const ingestCategoryId = ref('');

const activeCategories = computed(() => categories.value.filter(c => c.isActive));

const showCreateSpace = ref(false);
const newSpaceName = ref('');
const newSpaceDesc = ref('');
const newSpaceOntology = ref('general');
const creatingSpace = ref(false);
const ontologyTemplates = ref<KnowledgeOntologyItem[]>([]);
const activeOntologyCode = ref('');
const savingOntology = ref(false);

const showUrl = ref(false);
const urlInput = ref('');
const ingestingUrl = ref(false);

const showCrawl = ref(false);
const assetImagePreviewOpen = ref(false);
const assetImagePreviewUrl = ref('');
const assetImagePreviewTitle = ref('配图详情');
const assetImagePreviewMeta = ref('');
const crawlSeed = ref('');
const crawlDepth = ref(1);
const crawlPages = ref(20);
const crawlSites = ref<KnowledgeCrawlSiteItem[]>([]);
const creatingCrawl = ref(false);

let pollTimer: number | undefined;

const selectedSource = computed(() => sources.value.find(s => s.id === selectedSourceId.value) || null);

const chunkTree = computed(() => {
  const parents = selectedChunks.value.filter(c => c.chunkRole === 'parent');
  const children = selectedChunks.value.filter(c => c.chunkRole === 'child');
  if (parents.length) {
    return parents.map(parent => ({
      parent,
      children: children.filter(c => c.parentChunkId === parent.id)
    }));
  }
  // 旧扁平块：按伪父展示
  return selectedChunks.value.map(c => ({ parent: c, children: [] as KnowledgeChunkItem[] }));
});

const childThumbUrls = ref<Record<string, string>>({});
let thumbToken = 0;

watch(
  selectedChunks,
  async chunks => {
    const token = ++thumbToken;
    const needed = chunks.filter(c => c.chunkRole === 'child' && c.assetPath).map(c => c.id);
    const keep = new Set(needed);
    const next: Record<string, string> = {};
    for (const [id, url] of Object.entries(childThumbUrls.value)) {
      if (keep.has(id)) next[id] = url;
      else URL.revokeObjectURL(url);
    }
    for (const id of needed) {
      if (next[id]) continue;
      const url = await fetchKnowledgeChunkAssetObjectUrl(id);
      if (token !== thumbToken) {
        if (url) URL.revokeObjectURL(url);
        return;
      }
      if (url) next[id] = url;
    }
    if (token !== thumbToken) return;
    childThumbUrls.value = next;
  },
  { immediate: true }
);

function statusTagType(status: number) {
  if (status === 4) return 'success';
  if (status === 5) return 'danger';
  return 'info';
}

function graphStatusType(status: number) {
  if (status === 3) return 'success';
  if (status === 4) return 'danger';
  if (status === 1 || status === 2) return 'warning';
  return 'info';
}

function graphStatusLabel(src: KnowledgeSourceItem) {
  if (src.graphExtractStatus === 3) {
    return `图谱 ${src.graphEntityCount}/${src.graphRelationCount}`;
  }
  return src.graphExtractStatusLabel || '图谱';
}

function jobTypeLabel(t: number) {
  return t === 1 ? '重索引' : t === 3 ? '爬虫' : '入库';
}

function truncate(text: string, max: number) {
  const t = (text || '').trim();
  return t.length > max ? `${t.slice(0, max)}…` : t;
}

function formatMs(ms?: number | null) {
  if (ms == null || ms < 0) return '—';
  const s = Math.floor(ms / 1000);
  const m = Math.floor(s / 60);
  const rem = s % 60;
  const h = Math.floor(m / 60);
  if (h > 0) return `${h}:${String(m % 60).padStart(2, '0')}:${String(rem).padStart(2, '0')}`;
  return `${m}:${String(rem).padStart(2, '0')}`;
}

function openAssetImagePreview(url: string | undefined, child: KnowledgeChunkItem) {
  if (!url) return;
  assetImagePreviewUrl.value = url;
  assetImagePreviewTitle.value = child.provenanceLabel || child.headingPath || `配图 #${child.chunkIndex}`;
  assetImagePreviewMeta.value = truncate(child.content || '', 200);
  assetImagePreviewOpen.value = true;
}

async function refreshSpaces() {
  spaces.value = await listKnowledgeSpaces();
  if (!activeSpaceId.value && spaces.value.length) {
    activeSpaceId.value = spaces.value[0].id;
  }
}

async function refreshCategories() {
  if (!activeSpaceId.value) {
    categories.value = [];
    ingestCategoryId.value = '';
    return;
  }
  categories.value = await listKnowledgeCategories(activeSpaceId.value);
  if (
    ingestCategoryId.value &&
    !categories.value.some(c => c.id === ingestCategoryId.value && c.isActive)
  ) {
    ingestCategoryId.value = '';
  }
}

async function refreshSources(opts?: { force?: boolean }) {
  if (!activeSpaceId.value) {
    sources.value = [];
    return;
  }
  sources.value = await listKnowledgeSources(activeSpaceId.value, {
    category: filterCategory.value || undefined,
    tag: filterTag.value || undefined
  });
  jobs.value = await listKnowledgeJobs(activeSpaceId.value);
  if (opts?.force && selectedSourceId.value) {
    await loadChunks(selectedSourceId.value);
  }
}

async function onSpaceChange() {
  selectedSourceId.value = '';
  selectedChunks.value = [];
  filterCategory.value = '';
  const space = spaces.value.find(s => s.id === activeSpaceId.value);
  activeOntologyCode.value = space?.ontologyCode || ontologyTemplates.value[0]?.code || 'general';
  await refreshCategories();
  await refreshSources({ force: true });
  if (activeSpaceId.value) {
    crawlSites.value = await listKnowledgeCrawlSites(activeSpaceId.value);
  } else {
    crawlSites.value = [];
  }
}

async function onOntologyChange(code: string) {
  if (!activeSpaceId.value || !code) return;
  savingOntology.value = true;
  try {
    const updated = await updateKnowledgeSpace(activeSpaceId.value, { ontologyCode: code });
    const idx = spaces.value.findIndex(s => s.id === updated.id);
    if (idx >= 0) spaces.value[idx] = updated;
    activeOntologyCode.value = updated.ontologyCode || code;
    ElMessage.success(`已切换本体为「${ontologyTemplates.value.find(t => t.code === code)?.name || code}」，请对各资料重新「深度抽取」`);
  } catch (e) {
    const space = spaces.value.find(s => s.id === activeSpaceId.value);
    activeOntologyCode.value = space?.ontologyCode || 'general';
    ElMessage.error(getErrorMessage(e, '切换本体失败'));
  } finally {
    savingOntology.value = false;
  }
}

async function selectSource(src: KnowledgeSourceItem) {
  selectedSourceId.value = src.id;
  await loadChunks(src.id);
}

async function loadChunks(sourceId: string) {
  loadingChunks.value = true;
  try {
    selectedChunks.value = await listKnowledgeChunks(sourceId);
  } catch (e) {
    ElMessage.error(getErrorMessage(e));
  } finally {
    loadingChunks.value = false;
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
    await refreshSources({ force: true });
  } catch (e) {
    ElMessage.error(getErrorMessage(e));
  } finally {
    uploading.value = false;
  }
}

async function createSpace() {
  if (!newSpaceName.value.trim()) {
    ElMessage.warning('请填写空间名称');
    return;
  }
  creatingSpace.value = true;
  try {
    const space = await createKnowledgeSpace({
      name: newSpaceName.value.trim(),
      description: newSpaceDesc.value || undefined,
      ontologyCode: newSpaceOntology.value || undefined
    });
    showCreateSpace.value = false;
    newSpaceName.value = '';
    newSpaceDesc.value = '';
    await refreshSpaces();
    activeSpaceId.value = space.id;
    await onSpaceChange();
  } catch (e) {
    ElMessage.error(getErrorMessage(e));
  } finally {
    creatingSpace.value = false;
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
    ElMessage.success('已排队抓取');
    await refreshSources({ force: true });
  } catch (e) {
    ElMessage.error(getErrorMessage(e));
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
    await createKnowledgeCrawlSite({
      spaceId: activeSpaceId.value,
      seedUrl: crawlSeed.value.trim(),
      categoryId: ingestCategoryId.value,
      maxDepth: crawlDepth.value,
      maxPages: crawlPages.value
    });
    ElMessage.success('爬虫站点已添加');
    crawlSites.value = await listKnowledgeCrawlSites(activeSpaceId.value);
    await refreshSources({ force: true });
  } catch (e) {
    ElMessage.error(getErrorMessage(e));
  } finally {
    creatingCrawl.value = false;
  }
}

function isUncategorized(row: KnowledgeCategoryItem) {
  return row.code === 'uncategorized' || row.name === '未分类';
}

async function openCreateCategory() {
  if (!activeSpaceId.value) return;
  try {
    const { value } = await ElMessageBox.prompt('请输入类别名称（如中医、机电）', '新建类别', {
      confirmButtonText: '创建',
      cancelButtonText: '取消',
      inputPattern: /\S+/,
      inputErrorMessage: '名称不能为空'
    });
    await createKnowledgeCategory(activeSpaceId.value, { name: value.trim() });
    ElMessage.success('已创建');
    await refreshCategories();
  } catch (e) {
    if (e !== 'cancel') ElMessage.error(getErrorMessage(e));
  }
}

async function renameCategory(row: KnowledgeCategoryItem) {
  if (!activeSpaceId.value || isUncategorized(row)) return;
  try {
    const { value } = await ElMessageBox.prompt('新名称', '重命名类别', {
      confirmButtonText: '保存',
      cancelButtonText: '取消',
      inputValue: row.name,
      inputPattern: /\S+/,
      inputErrorMessage: '名称不能为空'
    });
    await updateKnowledgeCategory(activeSpaceId.value, row.id, { name: value.trim() });
    ElMessage.success('已更新（关联文档类别名已同步；向量库建议重索引）');
    await refreshCategories();
    await refreshSources({ force: true });
  } catch (e) {
    if (e !== 'cancel') ElMessage.error(getErrorMessage(e));
  }
}

async function toggleCategoryActive(row: KnowledgeCategoryItem, active: boolean) {
  if (!activeSpaceId.value || isUncategorized(row)) return;
  try {
    await updateKnowledgeCategory(activeSpaceId.value, row.id, { isActive: active });
    await refreshCategories();
  } catch (e) {
    ElMessage.error(getErrorMessage(e));
  }
}

async function removeCategory(row: KnowledgeCategoryItem) {
  if (!activeSpaceId.value || isUncategorized(row)) return;
  try {
    await ElMessageBox.confirm(
      row.documentCount > 0
        ? `「${row.name}」仍有 ${row.documentCount} 份文档，无法删除。请先改类。`
        : `确认删除类别「${row.name}」？`,
      '删除类别',
      { type: 'warning' }
    );
    if (row.documentCount > 0) return;
    await deleteKnowledgeCategory(activeSpaceId.value, row.id);
    ElMessage.success('已删除');
    await refreshCategories();
  } catch (e) {
    if (e !== 'cancel') ElMessage.error(getErrorMessage(e));
  }
}

async function changeSourceCategory(sourceId: string, categoryId: string) {
  try {
    await updateKnowledgeSourceCategory(sourceId, categoryId);
    ElMessage.success('已改类并排队重索引以刷新向量类别');
    await refreshSources({ force: true });
    await refreshCategories();
  } catch (e) {
    ElMessage.error(getErrorMessage(e));
  }
}

function onChangeSourceCategory(sourceId: string, categoryId: unknown) {
  if (categoryId == null || categoryId === '') return;
  void changeSourceCategory(sourceId, String(categoryId));
}

async function runCrawl(id: string) {
  try {
    await runKnowledgeCrawl(id);
    ElMessage.success('已排队同步');
    await refreshSources({ force: true });
  } catch (e) {
    ElMessage.error(getErrorMessage(e));
  }
}

async function reindex(id: string) {
  try {
    await reindexKnowledgeSource(id);
    ElMessage.success('已按新策略排队重索引（父子块 + 多模态）');
    await refreshSources({ force: true });
  } catch (e) {
    ElMessage.error(getErrorMessage(e));
  }
}

async function extractGraph(id: string) {
  try {
    if (activeOntologyCode.value === 'dam_safety') {
      await ElMessageBox.confirm(
        '当前空间本体是「大坝安全」，对软件/产品类文档几乎抽不出节点。建议先切到「通用知识」再抽取。仍要继续吗？',
        '本体可能不匹配',
        { type: 'warning', confirmButtonText: '仍要抽取', cancelButtonText: '先去改本体' }
      );
    }
    await extractKnowledgeGraph(id);
    ElMessage.success('已排队深度抽取（知识图谱）');
    await refreshSources({ force: true });
  } catch (e) {
    if (e !== 'cancel') ElMessage.error(getErrorMessage(e, '抽取入队失败'));
  }
}

async function removeSource(id: string) {
  try {
    await ElMessageBox.confirm('确认删除该资料及其向量？', '删除确认', { type: 'warning' });
    await deleteKnowledgeSource(id);
    if (selectedSourceId.value === id) {
      selectedSourceId.value = '';
      selectedChunks.value = [];
    }
    await refreshSources({ force: true });
  } catch (e) {
    if (e !== 'cancel') ElMessage.error(getErrorMessage(e));
  }
}

onMounted(async () => {
  try {
    ontologyTemplates.value = await listOntologyTemplates();
    if (ontologyTemplates.value.length) {
      newSpaceOntology.value = ontologyTemplates.value[0].code;
    }
    await refreshSpaces();
    await onSpaceChange();
    pollTimer = window.setInterval(() => {
      void refreshSources();
    }, 4000);
  } catch (e) {
    ElMessage.error(getErrorMessage(e));
  }
});

onBeforeUnmount(() => {
  if (pollTimer) window.clearInterval(pollTimer);
  for (const url of Object.values(childThumbUrls.value)) URL.revokeObjectURL(url);
  childThumbUrls.value = {};
});
</script>

<style scoped>
.ka-shell {
  display: grid;
  grid-template-columns: 320px 1fr;
  height: 100%;
  min-height: 0;
  gap: 0;
  background: linear-gradient(160deg, #f3f6f4 0%, #e8eef2 48%, #f7f4ef 100%);
}

.ka-left {
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 16px;
  border-right: 1px solid rgba(20, 40, 35, 0.08);
  background: rgba(255, 255, 255, 0.72);
  backdrop-filter: blur(8px);
  min-height: 0;
}

.ka-left__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
}

.ka-left__head h2 {
  margin: 0;
  font-family: 'Segoe UI', 'PingFang SC', sans-serif;
  font-size: 1.15rem;
  letter-spacing: 0.02em;
}

.ka-space-select,
.ka-filters,
.ka-ingest-cat {
  width: 100%;
}

.ka-view-tabs {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 6px;
}

.ka-view-tab {
  border: 1px solid rgba(20, 40, 35, 0.12);
  background: rgba(255, 255, 255, 0.7);
  border-radius: 8px;
  padding: 6px 8px;
  cursor: pointer;
  font-size: 13px;
}

.ka-view-tab.active {
  border-color: #2f6f5e;
  color: #1f4f43;
  background: rgba(47, 111, 94, 0.1);
  font-weight: 600;
}

.ka-toolbar {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  align-items: center;
}

.ka-cat-hint,
.ka-legacy-tip {
  font-size: 12px;
  line-height: 1.5;
  color: rgba(20, 40, 35, 0.65);
  margin: 8px 0 0;
}

.ka-filters {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 6px;
}

.ka-hint {
  font-size: 12px;
  line-height: 1.45;
  color: #5a6b66;
}

.ka-hint--warn {
  margin: 0;
  padding: 8px 10px;
  border-radius: 8px;
  background: rgba(180, 120, 20, 0.1);
  color: rgba(120, 70, 10, 0.92);
}

.ka-source-list {
  flex: 1;
  min-height: 0;
}

.ka-source {
  padding: 10px;
  border-radius: 8px;
  cursor: pointer;
  margin-bottom: 8px;
  border: 1px solid transparent;
  background: rgba(255, 255, 255, 0.55);
}

.ka-source.active {
  border-color: rgba(46, 125, 98, 0.35);
  background: rgba(46, 125, 98, 0.08);
}

.ka-source__title {
  font-weight: 600;
  font-size: 13px;
  margin-bottom: 4px;
}

.ka-source__meta,
.ka-source__tree {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  align-items: center;
  font-size: 12px;
  color: #60706b;
}

.ka-source__err {
  margin-top: 4px;
  font-size: 11px;
  color: #b42318;
}

.ka-source__actions {
  margin-top: 4px;
}

.ka-pill {
  display: inline-block;
  padding: 0 6px;
  border-radius: 4px;
  background: rgba(20, 40, 35, 0.06);
  font-size: 11px;
}

.ka-jobs {
  border-top: 1px solid rgba(20, 40, 35, 0.08);
  padding-top: 8px;
}

.ka-jobs__title {
  font-size: 12px;
  font-weight: 600;
  margin-bottom: 6px;
}

.ka-job {
  font-size: 11px;
  margin-bottom: 6px;
}

.ka-main {
  display: flex;
  flex-direction: column;
  flex: 1;
  min-width: 0;
  min-height: 0;
  padding: 18px 22px;
}

.ka-main__head {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  margin-bottom: 12px;
}

.ka-main__head h3 {
  margin: 0;
  font-size: 1.2rem;
}

.ka-sub {
  margin: 4px 0 0;
  color: #60706b;
  font-size: 12px;
}

.ka-tree {
  flex: 1;
  min-height: 0;
}

.ka-parent {
  margin-bottom: 14px;
  padding: 12px 14px;
  border-left: 3px solid #2e7d62;
  background: rgba(255, 255, 255, 0.7);
}

.ka-parent__head,
.ka-child__head {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  align-items: center;
  margin-bottom: 6px;
  font-size: 13px;
}

.ka-parent__body,
.ka-child p {
  margin: 0;
  font-size: 13px;
  line-height: 1.5;
  color: #24332e;
  white-space: pre-wrap;
}

.ka-child {
  margin: 8px 0 0 16px;
  padding: 10px 12px;
  background: rgba(46, 125, 98, 0.06);
  border-radius: 6px;
}

.ka-child__thumb {
  display: block;
  max-width: 240px;
  max-height: 140px;
  margin: 6px 0;
  border-radius: 4px;
  object-fit: contain;
  cursor: zoom-in;
}

.ka-image-preview {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 12px;
  max-height: 78vh;
}

.ka-image-preview img {
  max-width: 100%;
  max-height: 70vh;
  object-fit: contain;
  border-radius: 8px;
  background: rgba(20, 40, 35, 0.04);
}

.ka-image-preview__meta {
  margin: 0;
  width: 100%;
  font-size: 13px;
  line-height: 1.5;
  color: #556660;
  white-space: pre-wrap;
  word-break: break-word;
}

.ka-empty {
  color: #7a8a84;
  font-size: 13px;
  padding: 12px;
}

.ka-empty--main {
  margin-top: 40px;
  text-align: center;
}

.ka-crawl-list {
  margin-top: 8px;
}

.ka-crawl-item {
  display: flex;
  justify-content: space-between;
  gap: 8px;
  align-items: center;
  font-size: 12px;
  margin-bottom: 6px;
}

.mt {
  margin-top: 10px;
}

@media (max-width: 960px) {
  .ka-shell {
    grid-template-columns: 1fr;
  }
}
</style>
