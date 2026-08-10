<template>
  <CyberCard title="STEP 4 — 分卷目录 & 正文创作">
    <el-empty v-if="!store.currentProject" description="请先创建或选择一个小说项目。" />

    <template v-else>
      <p class="description">先按总章节数生成分卷规划，再选择某一卷细化本卷章节目录。目录就绪后，在下方「正文创作」区逐章生成、润色与校对；发布请前往「书本管理」。</p>

      <el-alert
        v-if="store.chapters.length"
        type="info"
        show-icon
        :closable="false"
        class="progress-hint"
      >
        当前已有 {{ store.chapters.length }} 章目录，其中 {{ generatedContentCount }} 章已生成正文。
        继续创作时，展开下一卷并点击「补全章节目录」。正文生成、润色与错别字识别见本页下方「正文创作」区域；番茄发布请使用「书本管理」。
      </el-alert>

      <el-alert
        v-if="!store.volumes.length && store.chapters.length"
        type="warning"
        show-icon
        :closable="false"
        class="progress-hint"
      >
        当前为平铺章节目录（无分卷）。若要分批规划后续章节，请设置更大的总章节数后重新「生成分卷规划」。
      </el-alert>

      <el-form inline class="options-grid">
        <el-form-item label="总章节数">
          <el-input-number v-model="totalChapterCount" :min="1" :max="2000" />
        </el-form-item>
        <el-form-item label="每卷章节数">
          <el-input-number v-model="chaptersPerVolume" :min="1" :max="300" />
        </el-form-item>
        <el-form-item label="每章最少目标字数">
          <el-input-number v-model="wordCount" :min="500" :max="50000" :step="500" />
        </el-form-item>
      </el-form>

      <div class="action-row">
        <CyberButton @click="generateVolumePlan" :disabled="store.isGeneratingVolumes">
          {{ store.isGeneratingVolumes ? '生成分卷中...' : '生成分卷规划' }}
        </CyberButton>
      </div>
      <el-alert v-if="store.error" :title="store.error" type="error" show-icon :closable="false" />

      <el-scrollbar v-if="store.workflowLogs.length" max-height="180" class="cmd-panel">
        <div v-for="(log, i) in store.workflowLogs.slice(-10)" :key="i" class="cmd-line" :class="log.level">
          <span class="cmd-time">[{{ log.at }}]</span> {{ log.text }}
        </div>
      </el-scrollbar>

      <el-collapse v-if="store.volumes.length" v-model="expandedVolumeIds" class="volume-list">
        <el-collapse-item
          v-for="vol in store.volumes"
          :key="vol.id"
          :name="vol.id"
          :class="{ 'volume-pending': volumeHasMissing(vol) && vol.id === nextPendingVolumeId }"
        >
          <template #title>
            <span class="volume-title">{{ vol.name || `第${vol.volumeNumber}卷` }}</span>
            <el-tag size="small" type="info" class="volume-tag">第{{ vol.chapterStart }}–{{ vol.chapterEnd }}章</el-tag>
            <el-tag size="small" :type="volumeProgress(vol).planned >= volumeProgress(vol).total ? 'success' : 'warning'">
              {{ volumeProgress(vol).planned }}/{{ volumeProgress(vol).total }} 章目录
            </el-tag>
          </template>

          <p class="volume-desc">{{ vol.description || '暂无简介' }}</p>
          <p v-if="vol.mainPlot"><b>主线：</b>{{ vol.mainPlot }}</p>
          <p v-if="vol.emotionalArc"><b>情绪线：</b>{{ vol.emotionalArc }}</p>
          <div class="action-row small-row">
            <CyberButton
              @click.stop="generateChaptersForVolume(vol.id)"
              :disabled="store.generatingVolumeId !== null || !volumeHasMissing(vol)"
            >
              {{ volumeButtonLabel(vol) }}
            </CyberButton>
            <CyberButton
              v-if="chaptersOfVolume(vol).length"
              plain
              @click.stop="fixVolumeChapterTitles(vol.id)"
            >
              修复章标题
            </CyberButton>
          </div>

          <el-alert
            v-if="volumeMissingHint(vol)"
            type="warning"
            show-icon
            :closable="false"
            class="volume-gap-hint"
          >
            缺章：{{ volumeMissingHint(vol) }}
          </el-alert>

          <el-table
            v-if="chaptersOfVolume(vol).length"
            :key="`${vol.id}-${chaptersOfVolume(vol).length}`"
            :data="chaptersOfVolume(vol)"
            size="small"
            stripe
            class="chapter-table"
          >
            <el-table-column label="章节" width="90">
              <template #default="{ row }">第{{ row.chapterNumber }}章</template>
            </el-table-column>
            <el-table-column prop="title" label="标题" width="180" show-overflow-tooltip />
            <el-table-column prop="description" label="简介" min-width="200" show-overflow-tooltip />
            <el-table-column label="操作" width="88" fixed="right">
              <template #default="{ row }">
                <CyberButton danger plain @click.stop="confirmDeleteChapter(row)">删除</CyberButton>
              </template>
            </el-table-column>
          </el-table>
          <el-empty v-else description="本卷章节尚未生成。" :image-size="48" />
        </el-collapse-item>
      </el-collapse>

      <StreamConsole
        :visible="store.volumeChapterStreamOpen && !!store.aiStreamText"
        :text="store.aiStreamText"
        title="章节目录生成 · AI 交互"
        badge="volume_chapters"
        class="volume-stream-console"
      />
      <div v-if="store.volumeChapterStreamOpen && !store.isGeneratingChapters" class="stream-actions">
        <CyberButton plain @click="store.volumeChapterStreamOpen = false">收起 AI 交互面板</CyberButton>
      </div>

      <NovelContentViewer v-if="store.chapters.length" embedded class="content-section" />
    </template>
  </CyberCard>
</template>

<script setup lang="ts">
import { ref, watch, computed } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import { useNovelStore } from '../../stores/novel';
import type { NovelChapterItem, NovelVolumeItem } from '../../api/novel';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import StreamConsole from './StreamConsole.vue';
import NovelContentViewer from './NovelContentViewer.vue';

const store = useNovelStore();

const totalChapterCount = ref(1200);
const chaptersPerVolume = ref(100);
const wordCount = ref(10000);
const expandedVolumeIds = ref<string[]>([]);

const generatedContentCount = computed(
  () => store.chapters.filter(c => c.status >= 1).length
);

const nextPendingVolumeId = computed(() => {
  const pending = store.volumes.find(v => volumeHasMissing(v));
  return pending?.id ?? null;
});

function volumeHasMissing(volume: NovelVolumeItem) {
  for (let n = volume.chapterStart; n <= volume.chapterEnd; n++) {
    if (!store.chapters.some(ch => ch.chapterNumber === n)) return true;
  }
  return false;
}

function volumeProgress(volume: NovelVolumeItem) {
  const total = volume.chapterEnd - volume.chapterStart + 1;
  const numbers = store.chapters
    .filter(ch => ch.chapterNumber >= volume.chapterStart && ch.chapterNumber <= volume.chapterEnd)
    .map(ch => ch.chapterNumber);
  const planned = new Set(numbers).size;
  return { planned, total };
}

function volumeMissingHint(volume: NovelVolumeItem) {
  const missing: number[] = [];
  for (let n = volume.chapterStart; n <= volume.chapterEnd; n++) {
    if (!store.chapters.some(ch => ch.chapterNumber === n)) {
      missing.push(n);
    }
  }
  if (!missing.length) return '';
  if (missing.length <= 8) return missing.map(n => `第${n}章`).join('、');
  return `第${missing[0]}–${missing[missing.length - 1]}章等 ${missing.length} 处`;
}

function volumeButtonLabel(volume: NovelVolumeItem) {
  if (store.generatingVolumeId === volume.id) {
    return '生成中（每批 10 章连续补全，请稍候）...';
  }
  const { planned, total } = volumeProgress(volume);
  if (!volumeHasMissing(volume)) return '本卷目录已完整';
  if (planned > 0) return `补全章节目录（${planned}/${total}）`;
  return '生成本卷章节目录';
}

async function confirmDeleteChapter(chapter: NovelChapterItem) {
  const hasContent = chapter.status >= 1;
  try {
    await ElMessageBox.confirm(
      hasContent
        ? `第${chapter.chapterNumber}章已有正文，删除后目录与正文草稿均不可恢复。`
        : `确定删除第${chapter.chapterNumber}章「${chapter.title || '未命名'}」的目录吗？`,
      '删除章节目录',
      { type: 'warning', confirmButtonText: '删除', cancelButtonText: '取消' }
    );
    await store.deleteChapter(chapter.id);
    ElMessage.success(`已删除第${chapter.chapterNumber}章`);
  } catch {
    /* cancelled or failed */
  }
}

async function fixVolumeChapterTitles(volumeId: string) {
  try {
    await store.renormalizeVolumeChapters(volumeId);
    ElMessage.success('已修复本卷章标题（去除「结尾」等 AI 结构词）');
  } catch {
    /* error handled in store */
  }
}

async function generateChaptersForVolume(volumeId: string) {
  try {
    const result = await store.runGenerateVolumeChapters(volumeId, wordCount.value);
    if (result.added > 0) {
      ElMessage.success(`已新增 ${result.added} 章目录，本卷共 ${result.total}/${result.expected} 章`);
    } else {
      ElMessage.success(`本卷目录已更新，共 ${result.total}/${result.expected} 章`);
    }
  } catch {
    ElMessage.error(store.error || '生成本卷章节目录失败');
  }
}

async function generateVolumePlan() {
  await store.runGenerateVolumes(totalChapterCount.value, chaptersPerVolume.value, wordCount.value);
  expandedVolumeIds.value = store.volumes.slice(0, 2).map(v => v.id);
  if (nextPendingVolumeId.value) {
    expandedVolumeIds.value = [nextPendingVolumeId.value, ...expandedVolumeIds.value];
  }
}

watch(() => store.currentProject?.id, () => {
  if (!store.chapters.length && !store.volumes.length) return;
  const maxChapter = store.chapters.reduce((max, ch) => Math.max(max, ch.chapterNumber), 0);
  const maxVolumeEnd = store.volumes.reduce((max, v) => Math.max(max, v.chapterEnd), 0);
  const baseline = Math.max(maxChapter, maxVolumeEnd, store.chapters.length);
  if (baseline > totalChapterCount.value) {
    totalChapterCount.value = baseline;
  }
}, { immediate: true });

watch(() => store.volumes, (volumes) => {
  if (volumes.length && expandedVolumeIds.value.length === 0) {
    const focus = nextPendingVolumeId.value ?? volumes[0]?.id;
    expandedVolumeIds.value = focus ? [focus] : volumes.slice(0, 2).map(v => v.id);
  }
});

function chaptersOfVolume(volume: NovelVolumeItem) {
  return store.chapters
    .filter(ch => ch.chapterNumber >= volume.chapterStart && ch.chapterNumber <= volume.chapterEnd)
    .sort((a, b) => a.chapterNumber - b.chapterNumber);
}
</script>

<style scoped>
.options-grid {
  margin-bottom: 16px;
}

.volume-list {
  margin-top: 12px;
}

.volume-title {
  font-weight: 600;
  margin-right: 8px;
}

.volume-tag {
  margin-right: 8px;
}

.volume-desc {
  color: var(--color-text-secondary);
  margin-bottom: 8px;
}

.small-row {
  margin: 8px 0;
}

.chapter-table {
  margin-top: 10px;
}

.progress-hint {
  margin-bottom: 12px;
}

.volume-pending :deep(.el-collapse-item__header) {
  border-left: 3px solid var(--el-color-warning);
  padding-left: 8px;
}

.volume-gap-hint {
  margin: 8px 0;
}

.volume-stream-console {
  margin-top: 12px;
}

.stream-actions {
  margin-top: 8px;
}

.content-section {
  margin-top: 20px;
  padding-top: 16px;
  border-top: 1px solid var(--color-border);
}
</style>
