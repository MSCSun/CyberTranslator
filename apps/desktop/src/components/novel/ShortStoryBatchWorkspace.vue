<template>

  <div class="short-story-batch-workspace">

    <CyberCard title="AI 选题助手（可选）" class="topic-assistant-card">

      <p class="assistant-desc">

        输入创作方向或素材要求（如「标题要吸引大众」「偏悬疑反转」），AI 将生成本批题材列表。

        勾选后填入下方选题 CSV，再创建战役。标题或概要含逗号时会自动加引号，无需担心错列。

      </p>

      <el-form label-position="top">

        <el-form-item label="创作方向 / 素材要求">

          <el-input

            v-model="topicForm.material"

            type="textarea"

            :rows="3"

            placeholder="例如：标题要吸引大众，偏都市情感，每篇要有强反转"

          />

        </el-form-item>

        <el-row :gutter="16">

          <el-col :span="8">

            <el-form-item label="生成数量">

              <el-input-number v-model="topicForm.count" :min="3" :max="30" />

            </el-form-item>

          </el-col>

          <el-col :span="16">

            <el-form-item label="题材偏好（可选）">

              <el-input v-model="topicForm.genreHint" placeholder="如：都市、言情、悬疑" />

            </el-form-item>

          </el-col>

        </el-row>

        <div class="assistant-actions">

          <CyberButton :loading="suggesting" @click="onSuggestTopics">

            {{ suggesting ? 'AI 生成中...' : '生成题材列表' }}

          </CyberButton>

          <CyberButton

            v-if="suggestedTopics.length"

            plain

            :disabled="!selectedTopics.length"

            @click="fillCsvFromSelection"

          >

            填入选题 CSV（{{ selectedTopics.length }}）

          </CyberButton>

          <CyberButton

            v-if="selectedTopics.length"

            plain

            @click="downloadSelectedCsv"

          >

            下载选题 CSV

          </CyberButton>

        </div>

      </el-form>



      <StreamConsole

        v-if="aiInteraction || suggesting"

        :text="aiInteraction"

        title="模型交互"

        badge="选题 JSON"

        :typewriter="!suggesting"

        :max-height="280"

        class="interaction-console"

      />



      <el-table

        v-if="suggestedTopics.length"

        ref="topicTableRef"

        :data="suggestedTopics"

        size="small"

        class="topic-table"

        max-height="360"

        @selection-change="onTopicSelectionChange"

      >

        <el-table-column type="selection" width="48" />

        <el-table-column prop="title" label="标题" min-width="140" show-overflow-tooltip />

        <el-table-column prop="overview" label="概要" min-width="220" show-overflow-tooltip />

        <el-table-column prop="genre" label="题材" width="80" />

        <el-table-column prop="tags" label="标签" width="120" show-overflow-tooltip />

      </el-table>

    </CyberCard>



    <section
      id="batch-create-section"
      ref="batchCreateSectionRef"
      class="batch-create-section"
      :class="{ 'batch-create-section--highlight': highlightBatchCreate }"
    >
    <CyberCard title="短篇批量生产">

      <el-form label-position="top" class="create-form">

        <el-form-item label="战役名称">

          <el-input v-model="form.name" placeholder="如：6月日更50篇" />

        </el-form-item>

        <el-row :gutter="16">

          <el-col :span="8">

            <el-form-item label="生成数量（无 CSV 时）">

              <el-input-number v-model="form.targetCount" :min="1" :max="200" />

            </el-form-item>

          </el-col>

          <el-col :span="8">

            <el-form-item label="并发数">

              <el-input-number v-model="form.concurrency" :min="1" :max="2" />

              <div class="form-hint">HyunAPI Free 约 1 RPM，建议保持 1；后端会按分钟排队请求</div>

            </el-form-item>

          </el-col>

          <el-col :span="8">

            <el-form-item label="目标字数">

              <el-input-number v-model="form.maxWordCount" :min="1000" :max="50000" :step="1000" />

              <div class="form-hint">按目标篇幅生成（约 75%~100%），不是随便写短一点</div>

            </el-form-item>

          </el-col>

        </el-row>

        <el-form-item label="选题 CSV（title,overview,genre,tags；含逗号字段请用双引号包裹）">

          <el-input v-model="form.csvText" type="textarea" :rows="6" placeholder="标题,概要,都市,悬疑&#10;..." />

        </el-form-item>

        <el-form-item label="短篇 SKILL">

          <el-select v-model="form.skillIds" multiple filterable collapse-tags style="width: 100%">

            <el-option v-for="s in skills" :key="s.id" :label="s.name" :value="s.id" />

          </el-select>

        </el-form-item>

        <el-form-item label="受众">

          <el-radio-group v-model="form.audienceGender">

            <el-radio-button :value="1">男频</el-radio-button>

            <el-radio-button :value="2">女频</el-radio-button>

            <el-radio-button :value="3">通用</el-radio-button>

          </el-radio-group>

        </el-form-item>

        <el-form-item>

          <el-checkbox v-model="form.autoPolish">生成后自动润色</el-checkbox>

        </el-form-item>

        <el-form-item label="完成后自动发布平台（可选）">

          <el-checkbox-group v-model="form.autoPublishPlatforms">

            <el-checkbox label="fanqie">番茄</el-checkbox>

            <el-checkbox label="wechat_mp">公众号</el-checkbox>

          </el-checkbox-group>

        </el-form-item>

        <el-form-item v-if="form.autoPublishPlatforms.length" label="发布间隔（分钟）">

          <el-input-number v-model="form.publishIntervalMinutes" :min="1" :max="1440" />

        </el-form-item>

        <CyberButton :loading="creating" @click="onCreate">创建战役</CyberButton>

      </el-form>

    </CyberCard>
    </section>



    <CyberCard title="战役列表" class="list-card">

      <CyberButton plain :loading="loading" @click="loadBatches">刷新</CyberButton>

      <el-table :data="batches" size="small" class="batch-table" @row-click="selectBatch">

        <el-table-column prop="name" label="名称" min-width="140" />

        <el-table-column label="状态" width="90">

          <template #default="{ row }">{{ batchRunStatusLabel(row.status) }}</template>

        </el-table-column>

        <el-table-column label="进度" width="160">

          <template #default="{ row }">

            完成 {{ row.doneCount }}/{{ row.targetCount }} · 失败 {{ row.failedCount }}

          </template>

        </el-table-column>

        <el-table-column label="操作" width="320">

          <template #default="{ row }">

            <CyberButton v-if="row.status !== 1" plain size="small" @click.stop="startBatch(row.id)">启动</CyberButton>

            <CyberButton v-if="row.status === 1" plain size="small" @click.stop="pauseBatch(row.id)">暂停</CyberButton>

            <CyberButton
              v-if="row.failedCount > 0"
              plain
              size="small"
              @click.stop="retryBatch(row.id)"
            >重试失败</CyberButton>

            <CyberButton plain size="small" @click.stop="openBatchInBooks(row.id)">书本管理</CyberButton>

          </template>

        </el-table-column>

      </el-table>

    </CyberCard>



    <CyberCard v-if="activeBatch" id="batch-detail-section" :title="`战役明细 · ${activeBatch.name}`">

      <div class="detail-toolbar">

        <CyberButton plain size="small" @click="openBatchInBooks(activeBatch.id)">在书本管理中查看 / 发布</CyberButton>

        <CyberButton
          v-if="activeBatch.failedCount > 0 || activeBatch.needsReviewCount > 0"
          plain
          size="small"
          :loading="retryingBatch"
          @click="retryBatch(activeBatch.id)"
        >重试全部失败</CyberButton>

      </div>

      <StreamConsole
        v-if="batchGenStream"
        :text="cleanedBatchGenStream"
        title="模型交互"
        :badge="batchGenLabel || '批量生成'"
        :typewriter="activeBatch.status === 1"
        :max-height="320"
        class-name="batch-gen-console"
      />

      <el-table :data="batchItems" size="small" max-height="420">

        <el-table-column prop="sortOrder" label="#" width="50" />

        <el-table-column prop="title" label="标题" min-width="120" show-overflow-tooltip />

        <el-table-column label="状态" width="90">

          <template #default="{ row }">{{ batchItemStatusLabel(row.status) }}</template>

        </el-table-column>

        <el-table-column prop="error" label="说明" min-width="140" show-overflow-tooltip />

        <el-table-column label="书本" width="100">

          <template #default="{ row }">

            <CyberButton v-if="row.novelId" plain size="small" @click="openBook(row.novelId!)">查看</CyberButton>

          </template>

        </el-table-column>

        <el-table-column label="操作" width="100" fixed="right">

          <template #default="{ row }">

            <CyberButton
              v-if="row.status === 5 || row.status === 6"
              plain
              size="small"
              :loading="retryingItemId === row.id"
              @click="retryItem(row)"
            >重试</CyberButton>

          </template>

        </el-table-column>

      </el-table>

    </CyberCard>

  </div>

</template>



<script setup lang="ts">

import { computed, nextTick, onMounted, onUnmounted, reactive, ref, watch } from 'vue';

import type { TableInstance } from 'element-plus';

import { ElMessage } from 'element-plus';

import {

  batchItemStatusLabel,

  batchRunStatusLabel,

  createShortStoryBatch,

  getShortStoryBatch,

  importShortStoryTopicsCsv,

  listShortStoryBatchItems,

  listShortStoryBatches,

  parseTopicsFromInteraction,

  pauseShortStoryBatch,

  retryFailedShortStoryBatch,

  retryShortStoryBatchItem,

  startShortStoryBatch,

  streamSuggestShortStoryTopics,

  topicsToCsvText,

  type ShortStoryBatchDetail,

  type ShortStoryBatchItemDto,

  type ShortStoryBatchSummary,

  type ShortStoryBatchTopicInput

} from '../../api/shortStoryBatch';

import { getActiveNovelJob } from '../../api/novel';

import { listShortStorySkills, type ShortStorySkillItem } from '../../api/shortStorySkill';

import { useTranslationStore } from '../../stores/translation';

import { stripGeneratedMetaKeepPrompt } from '../../utils/novelContentClean';

import CyberButton from '../CyberButton.vue';

import CyberCard from '../CyberCard.vue';

import StreamConsole from './StreamConsole.vue';



const translationStore = useTranslationStore();

const WORKSPACE_STORAGE_KEY = 'shortStoryBatch.workspace.v1';

interface BatchWorkspacePersist {
  activeBatchId?: string;
  aiInteraction?: string;
  suggestedTopics?: ShortStoryBatchTopicInput[];
  topicForm?: { material: string; count: number; genreHint: string };
  form?: {
    name?: string;
    targetCount?: number;
    concurrency?: number;
    maxWordCount?: number;
    csvText?: string;
    skillIds?: string[];
    audienceGender?: number;
    autoPolish?: boolean;
    autoPublishPlatforms?: string[];
    publishIntervalMinutes?: number;
  };
}

function saveWorkspaceState() {
  const payload: BatchWorkspacePersist = {
    activeBatchId: activeBatch.value?.id,
    aiInteraction: aiInteraction.value || undefined,
    suggestedTopics: suggestedTopics.value.length ? suggestedTopics.value : undefined,
    topicForm: { ...topicForm },
    form: { ...form }
  };
  sessionStorage.setItem(WORKSPACE_STORAGE_KEY, JSON.stringify(payload));
}

function restoreWorkspaceState() {
  const raw = sessionStorage.getItem(WORKSPACE_STORAGE_KEY);
  if (!raw) return null;
  try {
    return JSON.parse(raw) as BatchWorkspacePersist;
  } catch {
    return null;
  }
}

const skills = ref<ShortStorySkillItem[]>([]);

const batches = ref<ShortStoryBatchSummary[]>([]);

const batchItems = ref<ShortStoryBatchItemDto[]>([]);

const activeBatch = ref<ShortStoryBatchDetail | null>(null);

const creating = ref(false);

const loading = ref(false);

const suggesting = ref(false);

const retryingBatch = ref(false);

const retryingItemId = ref<string | null>(null);

const aiInteraction = ref('');

const suggestedTopics = ref<ShortStoryBatchTopicInput[]>([]);

const selectedTopics = ref<ShortStoryBatchTopicInput[]>([]);

const topicTableRef = ref<TableInstance>();

const batchGenStream = ref('');

const batchGenLabel = ref('');

const batchCreateSectionRef = ref<HTMLElement | null>(null);

const highlightBatchCreate = ref(false);

let batchPollTimer: ReturnType<typeof setInterval> | null = null;

const cleanedBatchGenStream = computed(() => stripGeneratedMetaKeepPrompt(batchGenStream.value));



const topicForm = reactive({

  material: '',

  count: 10,

  genreHint: ''

});



const form = reactive({

  name: '',

  targetCount: 10,

  concurrency: 1,

  maxWordCount: 10000,

  csvText: '',

  skillIds: [] as string[],

  audienceGender: 3,

  autoPolish: false,

  autoPublishPlatforms: [] as string[],

  publishIntervalMinutes: 30

});



async function loadSkills() {

  skills.value = await listShortStorySkills();

  if (!form.skillIds.length) {

    const d = skills.value.find(s => s.isSystemDefault);

    if (d) form.skillIds = [d.id];

  }

}



async function loadBatches() {

  loading.value = true;

  try {

    batches.value = await listShortStoryBatches();

  } finally {

    loading.value = false;

  }

}



async function onSuggestTopics() {

  if (!topicForm.material.trim()) {

    ElMessage.warning('请先填写创作方向或素材要求');

    return;

  }

  suggesting.value = true;

  aiInteraction.value = '';

  suggestedTopics.value = [];

  selectedTopics.value = [];

  try {

    const raw = await streamSuggestShortStoryTopics(

      {

        material: topicForm.material.trim(),

        count: topicForm.count,

        audienceGender: form.audienceGender,

        genreHint: topicForm.genreHint.trim() || undefined

      },

      chunk => { aiInteraction.value += chunk; }

    );

    const topics = parseTopicsFromInteraction(raw);

    if (!topics.length) {

      ElMessage.error('AI 未返回有效选题，请调整描述后重试');

      return;

    }

    suggestedTopics.value = topics;

    saveWorkspaceState();

    await nextTick();

    topicTableRef.value?.toggleAllSelection();

    ElMessage.success(`已生成 ${topics.length} 个题材，请勾选后填入 CSV`);

  } catch (e) {

    ElMessage.error(e instanceof Error ? e.message : 'AI 选题失败');

  } finally {

    suggesting.value = false;

  }

}



function onTopicSelectionChange(rows: ShortStoryBatchTopicInput[]) {

  selectedTopics.value = rows;

}



function fillCsvFromSelection() {

  if (!selectedTopics.value.length) {

    ElMessage.warning('请先勾选题材');

    return;

  }

  form.csvText = topicsToCsvText(selectedTopics.value);

  form.targetCount = selectedTopics.value.length;

  if (!form.name.trim()) {

    form.name = `批量短篇 ${selectedTopics.value.length}篇`;

  }

  void scrollToBatchCreate();

  ElMessage.success(`已将 ${selectedTopics.value.length} 个题材填入选题 CSV，请确认下方配置后创建战役`);

}



async function scrollToBatchCreate() {

  await nextTick();

  const section = batchCreateSectionRef.value;

  const page = section?.closest('.page-content') as HTMLElement | null;

  if (section && page) {

    const top = section.offsetTop - 12;

    page.scrollTo({ top: Math.max(0, top), behavior: 'smooth' });

  } else {

    section?.scrollIntoView({ behavior: 'smooth', block: 'start' });

  }

  highlightBatchCreate.value = true;

  window.setTimeout(() => {

    highlightBatchCreate.value = false;

  }, 2200);

}



function downloadSelectedCsv() {

  if (!selectedTopics.value.length) return;

  const csv = topicsToCsvText(selectedTopics.value);

  const blob = new Blob([csv], { type: 'text/csv;charset=utf-8' });

  const url = URL.createObjectURL(blob);

  const a = document.createElement('a');

  a.href = url;

  a.download = `short-story-topics-${Date.now()}.csv`;

  a.click();

  URL.revokeObjectURL(url);

  ElMessage.success('CSV 已下载');

}



async function onCreate() {

  creating.value = true;

  try {

    let items: ShortStoryBatchTopicInput[] | undefined;

    if (form.csvText.trim()) {

      const imported = await importShortStoryTopicsCsv(form.csvText.trim());

      items = imported.items;

    }

    const batch = await createShortStoryBatch({

      name: form.name || undefined,

      targetCount: items ? undefined : form.targetCount,

      items,

      skillIds: form.skillIds,

      audienceGender: form.audienceGender,

      maxWordCount: form.maxWordCount,

      concurrency: form.concurrency,

      autoPolish: form.autoPolish,

      autoPublishPlatforms: form.autoPublishPlatforms.length ? form.autoPublishPlatforms : undefined,

      publishIntervalMinutes: form.publishIntervalMinutes

    });

    ElMessage.success('战役已创建，请点击「启动」开始批量生成');

    await loadBatches();

    await selectBatchById(batch.id);

  } catch (e) {

    ElMessage.error(e instanceof Error ? e.message : '创建失败');

  } finally {

    creating.value = false;

  }

}



async function selectBatch(row: ShortStoryBatchSummary) {

  await selectBatchById(row.id);

}



async function selectBatchById(id: string) {

  activeBatch.value = await getShortStoryBatch(id);

  batchItems.value = await listShortStoryBatchItems(id);

  await refreshBatchGenStream();

  syncBatchPollTimer();

  saveWorkspaceState();

  await nextTick();

  document.getElementById('batch-detail-section')?.scrollIntoView({ behavior: 'smooth', block: 'start' });

}



async function refreshBatchGenStream() {

  if (!activeBatch.value || activeBatch.value.status !== 1) {

    batchGenStream.value = '';

    batchGenLabel.value = '';

    return;

  }

  const activeItems = batchItems.value.filter(i => (i.status === 2 || i.status === 3) && i.novelId);

  for (const item of activeItems) {

    const jobType = item.status === 3 ? 'polish' : 'chapter_content';

    try {

      const job = await getActiveNovelJob(item.novelId!, jobType);

      if (job?.streamText) {

        batchGenStream.value = job.streamText;

        batchGenLabel.value = `${item.title} · ${item.status === 3 ? '润色' : '生成正文'}`;

        return;

      }

    } catch {

      /* ignore per-item poll errors */

    }

  }

  batchGenStream.value = '';

  batchGenLabel.value = '';

}



function syncBatchPollTimer() {

  if (batchPollTimer) {

    clearInterval(batchPollTimer);

    batchPollTimer = null;

  }

  if (activeBatch.value?.status === 1) {

    batchPollTimer = setInterval(() => {

      if (!activeBatch.value) return;

      void (async () => {

        batchItems.value = await listShortStoryBatchItems(activeBatch.value!.id);

        await refreshBatchGenStream();

        batches.value = await listShortStoryBatches();

        activeBatch.value = await getShortStoryBatch(activeBatch.value!.id);

      })();

    }, 4000);

  }

}



async function startBatch(id: string) {

  await startShortStoryBatch(id);

  ElMessage.success('已启动');

  await loadBatches();

  if (activeBatch.value?.id === id) await selectBatchById(id);

  syncBatchPollTimer();

}



async function pauseBatch(id: string) {

  await pauseShortStoryBatch(id);

  await loadBatches();

  if (activeBatch.value?.id === id) {

    await selectBatchById(id);

    syncBatchPollTimer();

  }

}



async function retryBatch(id: string) {

  retryingBatch.value = true;

  try {

    await retryFailedShortStoryBatch(id);

    ElMessage.success('已将失败项重新入队，请稍候（Free 档约需间隔 1 分钟）');

    await loadBatches();

    if (activeBatch.value?.id === id) await selectBatchById(id);

    else syncBatchPollTimer();

  } catch (e) {

    ElMessage.error(e instanceof Error ? e.message : '重试失败');

  } finally {

    retryingBatch.value = false;

  }

}



async function retryItem(row: ShortStoryBatchItemDto) {

  if (!activeBatch.value) return;

  retryingItemId.value = row.id;

  try {

    await retryShortStoryBatchItem(activeBatch.value.id, row.id);

    ElMessage.success('已重新入队，请稍候');

    await selectBatchById(activeBatch.value.id);

    await loadBatches();

  } catch (e) {

    ElMessage.error(e instanceof Error ? e.message : '重试失败');

  } finally {

    retryingItemId.value = null;

  }

}



function openBook(novelId: string) {

  translationStore.bookManagementOpenId = novelId;

  translationStore.activeModule = 'novel-books';

}



function openBatchInBooks(batchId: string) {

  translationStore.bookManagementBatchId = batchId;

  translationStore.activeModule = 'novel-books';

}



onMounted(async () => {

  const saved = restoreWorkspaceState();
  if (saved?.topicForm) Object.assign(topicForm, saved.topicForm);
  if (saved?.form) Object.assign(form, saved.form);
  if (saved?.aiInteraction) aiInteraction.value = saved.aiInteraction;
  if (saved?.suggestedTopics?.length) suggestedTopics.value = saved.suggestedTopics;

  await loadSkills();

  await loadBatches();

  if (saved?.activeBatchId) {
    try {
      await selectBatchById(saved.activeBatchId);
    } catch {
      /* batch may have been deleted */
    }
  }

});



watch([topicForm, form, aiInteraction, suggestedTopics], saveWorkspaceState, { deep: true });



onUnmounted(() => {

  saveWorkspaceState();

  if (batchPollTimer) clearInterval(batchPollTimer);

});

</script>



<style scoped>

.topic-assistant-card {

  margin-bottom: 16px;

}

.batch-create-section {
  scroll-margin-top: 12px;
  margin-bottom: 16px;
  border-radius: 12px;
  transition: box-shadow 0.25s ease, outline-color 0.25s ease;
}

.batch-create-section--highlight {
  outline: 2px solid rgba(147, 51, 234, 0.55);
  box-shadow: 0 0 0 4px rgba(147, 51, 234, 0.12);
}



.assistant-desc {

  margin: 0 0 16px;

  color: var(--color-text-secondary);

  line-height: 1.65;

}



.assistant-actions {

  display: flex;

  flex-wrap: wrap;

  gap: 10px;

  margin-bottom: 12px;

}



.interaction-console {

  margin: 12px 0;

}



.topic-table {

  margin-top: 12px;

}



.create-form { max-width: 880px; }

.list-card { margin-top: 16px; }

.batch-table { margin-top: 12px; }

.detail-toolbar {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-bottom: 12px;
}

.form-hint {
  margin-top: 4px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
  line-height: 1.4;
}
.batch-gen-console { margin-bottom: 12px; }

</style>

