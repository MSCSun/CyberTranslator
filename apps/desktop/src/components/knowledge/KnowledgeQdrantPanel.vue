<template>
  <div class="kqp">
    <header class="kqp__head">
      <div>
        <p class="kqp__eyebrow">向量库</p>
        <h2>Qdrant · {{ spaceName || '当前空间' }}</h2>
      </div>
      <el-button size="small" :loading="loading" :disabled="!spaceId" @click="reload">刷新</el-button>
    </header>

    <div v-if="!spaceId" class="kqp__empty">请先选择左侧知识空间。</div>
    <template v-else>
      <div class="kqp__status" :class="statusClass">
        <div>
          <strong>{{ statusTitle }}</strong>
          <span class="kqp__muted">{{ summary?.qdrant.baseUrl }} · {{ summary?.qdrant.collection }}</span>
        </div>
        <div class="kqp__stats">
          <span>集合点数 {{ summary?.qdrant.pointsCount ?? '—' }}</span>
          <span>本空间分块 {{ summary?.chunkCount ?? 0 }}</span>
          <span>已向量化 {{ summary?.vectorizedCount ?? 0 }}</span>
        </div>
        <p v-if="summary?.qdrant.error" class="kqp__err">{{ summary.qdrant.error }}</p>
      </div>

      <div class="kqp__grid">
        <section class="kqp__panel">
          <h3>按来源</h3>
          <el-table :data="summary?.sources || []" size="small" height="280" @row-click="onSourceRow">
            <el-table-column prop="title" label="资料" min-width="140" show-overflow-tooltip />
            <el-table-column prop="statusLabel" label="状态" width="80" />
            <el-table-column prop="chunkCount" label="分块" width="70" />
            <el-table-column prop="vectorizedCount" label="向量" width="70" />
            <el-table-column label="" width="90">
              <template #default="{ row }">
                <el-button
                  size="small"
                  text
                  type="primary"
                  :disabled="row.status !== 4"
                  @click.stop="emitReindex(row.sourceId)"
                >
                  重索引
                </el-button>
              </template>
            </el-table-column>
          </el-table>
        </section>

        <section class="kqp__panel">
          <h3>抽样点 {{ filterSourceId ? '(已按来源过滤)' : '' }}</h3>
          <div class="kqp__row">
            <el-button size="small" text :disabled="!filterSourceId" @click="clearFilter">清除过滤</el-button>
            <el-button size="small" :loading="pointsLoading" @click="loadPoints">加载抽样</el-button>
          </div>
          <el-scrollbar height="240">
            <div v-for="p in points" :key="p.chunkId" class="kqp__point">
              <div class="kqp__point-title">{{ p.title || p.chunkId }}</div>
              <div class="kqp__muted">
                {{ p.category || '未分类' }}
                <span v-if="p.tags?.length"> · {{ p.tags.join(', ') }}</span>
              </div>
            </div>
            <div v-if="!points.length && !pointsLoading" class="kqp__empty">暂无抽样（Qdrant 不可达或未入库）。</div>
          </el-scrollbar>
        </section>
      </div>

      <section class="kqp__panel kqp__search">
        <h3>调试检索</h3>
        <div class="kqp__row">
          <el-input
            v-model="debugQuery"
            size="small"
            placeholder="输入问题，查看向量命中分数"
            @keydown.enter="runDebugSearch"
          />
          <el-button type="primary" size="small" :loading="searching" :disabled="!debugQuery.trim()" @click="runDebugSearch">
            检索
          </el-button>
        </div>
        <div v-for="h in hits" :key="h.chunkId" class="kqp__hit">
          <strong>{{ h.score.toFixed(3) }}</strong>
          <span>{{ h.title }}</span>
          <span class="kqp__muted">{{ h.category || '' }}</span>
        </div>
        <div v-if="searched && !hits.length" class="kqp__empty">无命中。</div>
      </section>
    </template>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import { getErrorMessage } from '../../api/http';
import {
  getKnowledgeQdrantSummary,
  listKnowledgeQdrantPoints,
  reindexKnowledgeSource,
  searchKnowledgeQdrant,
  type KnowledgeQdrantPointItem,
  type KnowledgeQdrantSearchHit,
  type KnowledgeQdrantSpaceSummary
} from '../../api/knowledge';

const props = defineProps<{
  spaceId: string;
  spaceName?: string;
}>();

const loading = ref(false);
const pointsLoading = ref(false);
const searching = ref(false);
const summary = ref<KnowledgeQdrantSpaceSummary | null>(null);
const points = ref<KnowledgeQdrantPointItem[]>([]);
const hits = ref<KnowledgeQdrantSearchHit[]>([]);
const filterSourceId = ref('');
const debugQuery = ref('');
const searched = ref(false);

const statusClass = computed(() => {
  const q = summary.value?.qdrant;
  if (!q) return 'is-unknown';
  if (!q.enabled) return 'is-off';
  if (!q.reachable) return 'is-down';
  return 'is-ok';
});

const statusTitle = computed(() => {
  const q = summary.value?.qdrant;
  if (!q) return '未加载';
  if (!q.enabled) return 'Qdrant 已禁用';
  if (!q.reachable) return 'Qdrant 不可达';
  if (!q.collectionExists) return '集合尚未创建';
  return 'Qdrant 正常';
});

async function reload() {
  if (!props.spaceId) {
    summary.value = null;
    points.value = [];
    return;
  }
  loading.value = true;
  try {
    summary.value = await getKnowledgeQdrantSummary(props.spaceId);
    await loadPoints();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载向量库失败'));
  } finally {
    loading.value = false;
  }
}

async function loadPoints() {
  if (!props.spaceId) return;
  pointsLoading.value = true;
  try {
    points.value = await listKnowledgeQdrantPoints(props.spaceId, {
      sourceId: filterSourceId.value || undefined,
      limit: 30
    });
  } catch (e) {
    points.value = [];
    ElMessage.error(getErrorMessage(e, '加载抽样失败'));
  } finally {
    pointsLoading.value = false;
  }
}

function onSourceRow(row: { sourceId: string }) {
  filterSourceId.value = row.sourceId;
  void loadPoints();
}

function clearFilter() {
  filterSourceId.value = '';
  void loadPoints();
}

async function emitReindex(sourceId: string) {
  try {
    await reindexKnowledgeSource(sourceId);
    ElMessage.success('已排队重索引');
    await reload();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '重索引失败'));
  }
}

async function runDebugSearch() {
  if (!props.spaceId || !debugQuery.value.trim()) return;
  searching.value = true;
  searched.value = true;
  try {
    hits.value = await searchKnowledgeQdrant(props.spaceId, {
      query: debugQuery.value.trim(),
      topK: 10
    });
  } catch (e) {
    hits.value = [];
    ElMessage.error(getErrorMessage(e, '调试检索失败'));
  } finally {
    searching.value = false;
  }
}

watch(
  () => props.spaceId,
  () => {
    filterSourceId.value = '';
    hits.value = [];
    searched.value = false;
    void reload();
  },
  { immediate: true }
);
</script>

<style scoped>
.kqp {
  display: flex;
  flex-direction: column;
  gap: 12px;
  min-height: 0;
  height: 100%;
  padding: 4px 2px;
  color: var(--color-text);
}

.kqp__head {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
}

.kqp__head h2 {
  margin: 0;
  font-size: 18px;
}

.kqp__eyebrow {
  margin: 0 0 2px;
  font-size: 12px;
  color: var(--color-text-muted);
}

.kqp__status {
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  padding: 12px 14px;
  background: var(--color-surface-muted);
}

.kqp__status.is-ok {
  border-color: color-mix(in srgb, var(--color-success, #3a9) 45%, var(--color-border));
}

.kqp__status.is-down,
.kqp__status.is-off {
  border-color: color-mix(in srgb, var(--color-danger, #c55) 40%, var(--color-border));
}

.kqp__stats {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
  margin-top: 8px;
  font-size: 13px;
}

.kqp__muted {
  color: var(--color-text-secondary);
  font-size: 12px;
  margin-left: 8px;
}

.kqp__err {
  margin: 8px 0 0;
  color: var(--color-danger);
  font-size: 12px;
}

.kqp__grid {
  display: grid;
  grid-template-columns: 1.2fr 1fr;
  gap: 12px;
  min-height: 0;
}

.kqp__panel {
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  padding: 12px;
  background: var(--color-surface);
  min-height: 0;
}

.kqp__panel h3 {
  margin: 0 0 8px;
  font-size: 14px;
}

.kqp__row {
  display: flex;
  gap: 8px;
  margin-bottom: 8px;
  align-items: center;
}

.kqp__point,
.kqp__hit {
  padding: 8px 0;
  border-bottom: 1px solid var(--color-border);
  font-size: 13px;
}

.kqp__point-title {
  font-weight: 600;
}

.kqp__hit {
  display: flex;
  gap: 10px;
  align-items: baseline;
}

.kqp__hit strong {
  font-variant-numeric: tabular-nums;
  min-width: 52px;
}

.kqp__empty {
  color: var(--color-text-secondary);
  font-size: 13px;
  padding: 16px 4px;
}

.kqp__search .el-input {
  flex: 1;
}

@media (max-width: 960px) {
  .kqp__grid {
    grid-template-columns: 1fr;
  }
}
</style>
