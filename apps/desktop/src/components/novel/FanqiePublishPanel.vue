<template>
  <section class="fanqie-publish-panel">
    <el-alert
      type="warning"
      show-icon
      :closable="false"
      class="compliance-alert"
      title="番茄发布为第三方接口对接，请遵守平台规则。上传前建议人工审阅正文，Cookie 约 1–2 个月需更新。"
    />

    <div v-if="!credentialStatus?.configured || credentialStatus.isExpired" class="credential-hint">
      <el-alert
        type="error"
        show-icon
        :closable="false"
        :title="credentialStatus?.configured ? '番茄凭证已过期' : '尚未配置番茄凭证'"
      >
        请前往「写作系统 → 写作配置」填写 Cookie 与 CSRF Token。
      </el-alert>
    </div>

    <div class="binding-row">
      <span class="binding-label">番茄作品：</span>
      <template v-if="binding">
        <el-tag type="success">{{ binding.fanqieBookName || binding.fanqieBookId }}</el-tag>
        <CyberButton plain @click="openBindDialog">更换绑定</CyberButton>
        <CyberButton plain :disabled="syncing" @click="syncRemote">{{ syncing ? '同步中...' : '同步番茄章节' }}</CyberButton>
      </template>
      <CyberButton v-else plain @click="openBindDialog">绑定番茄作品</CyberButton>
    </div>

    <template v-if="binding">
      <div class="publish-form">
        <el-form inline>
          <el-form-item label="发布模式">
            <el-radio-group v-model="publishMode">
              <el-radio-button value="draft">草稿上传</el-radio-button>
              <el-radio-button value="immediate">立即发布</el-radio-button>
              <el-radio-button value="scheduled">定时发布</el-radio-button>
            </el-radio-group>
          </el-form-item>
          <el-form-item v-if="publishMode === 'scheduled'" label="首章时间">
            <el-date-picker
              v-model="firstPublishAt"
              type="datetime"
              placeholder="选择首发时间"
              value-format="YYYY-MM-DDTHH:mm:ss"
            />
          </el-form-item>
          <el-form-item v-if="publishMode === 'scheduled'" label="逐章间隔(h)">
            <el-input-number v-model="intervalHours" :min="1" :max="168" />
          </el-form-item>
        </el-form>
      </div>

      <el-alert
        v-if="publishMode === 'draft'"
        type="info"
        show-icon
        :closable="false"
        class="mode-hint"
        title="草稿上传不受单日 5 万字限制，可一次提交多章到番茄草稿箱。"
        description="已上传过的章节在草稿模式下可重新选择，将以最新正文再次提交到草稿箱。"
      />
      <el-alert
        v-else-if="publishMode === 'immediate' && exceedsImmediateLimit"
        type="warning"
        show-icon
        :closable="false"
        class="mode-hint"
        title="立即发布建议单日不超过 5 万字"
        description="当前选中约超过上限，请减少章节、改用草稿上传或定时发布。"
      />

      <div class="chapter-select-toolbar">
        <CyberButton plain @click="selectAllPublishable">全选可发布</CyberButton>
        <CyberButton plain @click="clearSelection">清空</CyberButton>
        <span class="select-count">已选 {{ selectedChapterIds.length }} 章</span>
        <span v-if="selectedChapterIds.length && selectedWordCount" class="word-hint">
          目标约 {{ selectedWordCount.toLocaleString() }} 字（实际上传以服务端统计为准）
        </span>
        <CyberButton
          :disabled="!selectedChapterIds.length || submitting || !credentialReady || exceedsImmediateLimit"
          @click="submitPublish"
        >
          {{ submitting ? '提交中...' : publishMode === 'draft' && hasSelectedRepublish ? '重新提交草稿' : '提交到番茄' }}
        </CyberButton>
      </div>

      <el-checkbox-group v-model="selectedChapterIds" class="publish-chapter-list">
        <el-checkbox
          v-for="ch in publishableChapters"
          :key="ch.id"
          :label="ch.id"
          :disabled="publishMode !== 'draft' && isChapterSynced(ch.id)"
          class="publish-chapter-item"
        >
          第{{ ch.chapterNumber }}章 {{ ch.title || '未命名' }}
          <el-tag v-if="isChapterSynced(ch.id)" size="small" :type="publishMode === 'draft' ? 'warning' : 'success'">
            {{ publishMode === 'draft' ? '已上传·可重发' : '已同步' }}
          </el-tag>
        </el-checkbox>
      </el-checkbox-group>
      <p v-if="!publishableChapters.length" class="muted">暂无已生成正文的章节。</p>

      <div v-if="tasks.length" class="task-section">
        <h4>发布任务</h4>
        <el-table :data="tasks" size="small" stripe>
          <el-table-column label="章节" width="160">
            <template #default="{ row }">第{{ row.chapterNumber }}章</template>
          </el-table-column>
          <el-table-column label="模式" width="100">
            <template #default="{ row }">{{ fanqiePublishModeLabel(row.mode) }}</template>
          </el-table-column>
          <el-table-column label="状态" width="100">
            <template #default="{ row }">
              <el-tag size="small" :type="taskTagType(row.status)">{{ fanqieTaskStatusLabel(row.status) }}</el-tag>
            </template>
          </el-table-column>
          <el-table-column prop="scheduledUploadAt" label="计划时间" min-width="150">
            <template #default="{ row }">{{ formatDate(row.scheduledUploadAt) }}</template>
          </el-table-column>
          <el-table-column prop="lastError" label="错误" min-width="180" show-overflow-tooltip />
          <el-table-column label="操作" width="88">
            <template #default="{ row }">
              <CyberButton
                v-if="row.status === 0"
                danger
                plain
                @click="cancelTask(row.id)"
              >
                取消
              </CyberButton>
            </template>
          </el-table-column>
        </el-table>
      </div>
    </template>

    <el-dialog v-model="bindDialogVisible" title="绑定番茄作品" width="520px" class="novel-dialog">
      <el-tabs v-model="bindTab">
        <el-tab-pane label="选择已有作品" name="existing">
          <div v-loading="loadingBooks" class="remote-book-list">
            <el-empty v-if="!remoteBooks.length && !loadingBooks" description="暂无作品或凭证无效" />
            <el-radio-group v-model="selectedRemoteBookId" class="remote-book-group">
              <el-radio v-for="book in remoteBooks" :key="book.bookId" :label="book.bookId" class="remote-book-item">
                {{ book.bookName }}（{{ book.bookId }}）
              </el-radio>
            </el-radio-group>
          </div>
        </el-tab-pane>
        <el-tab-pane label="创建新书" name="create">
          <el-form label-width="90px">
            <el-form-item label="书名">
              <el-input v-model="newBookTitle" :placeholder="novelTitle" />
            </el-form-item>
            <el-form-item label="分类">
              <el-select v-model="newBookCategoryId" placeholder="选择分类" filterable style="width: 100%">
                <el-option
                  v-for="cat in categories"
                  :key="cat.categoryId"
                  :label="cat.name"
                  :value="cat.categoryId"
                />
              </el-select>
            </el-form-item>
          </el-form>
        </el-tab-pane>
      </el-tabs>
      <template #footer>
        <CyberButton plain @click="bindDialogVisible = false">取消</CyberButton>
        <CyberButton :disabled="bindingSaving" @click="confirmBind">
          {{ bindingSaving ? '绑定中...' : '确认绑定' }}
        </CyberButton>
      </template>
    </el-dialog>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import type { NovelBookProfile } from '../../api/novel';
import {
  bindFanqieBook,
  cancelFanqiePublishTask,
  createFanqieBook,
  fanqiePublishModeLabel,
  fanqieTaskStatusLabel,
  getFanqieBinding,
  getFanqieCredentialStatus,
  listFanqieBooks,
  listFanqieCategories,
  listFanqiePublishTasks,
  submitFanqiePublish,
  syncFanqieRemoteChapters,
  type FanqieBookBindingItem,
  type FanqieBookSummary,
  type FanqieCategoryItem,
  type FanqieCredentialStatus,
  type FanqiePublishTaskItem
} from '../../api/fanqie';
import CyberButton from '../CyberButton.vue';

const props = defineProps<{
  novelId: string;
  novelTitle: string;
  profile: NovelBookProfile | null;
}>();

const credentialStatus = ref<FanqieCredentialStatus | null>(null);
const binding = ref<FanqieBookBindingItem | null>(null);
const tasks = ref<FanqiePublishTaskItem[]>([]);
const remoteBooks = ref<FanqieBookSummary[]>([]);
const categories = ref<FanqieCategoryItem[]>([]);
const syncedChapterIds = ref<Set<string>>(new Set());

const bindDialogVisible = ref(false);
const bindTab = ref<'existing' | 'create'>('existing');
const selectedRemoteBookId = ref('');
const newBookTitle = ref('');
const newBookCategoryId = ref<number | undefined>();
const loadingBooks = ref(false);
const bindingSaving = ref(false);
const syncing = ref(false);
const submitting = ref(false);

const FANQIE_DAILY_WORD_LIMIT = 50000;

const publishMode = ref<'draft' | 'immediate' | 'scheduled'>('draft');
const firstPublishAt = ref('');
const intervalHours = ref(24);
const selectedChapterIds = ref<string[]>([]);
let taskPollTimer: ReturnType<typeof setInterval> | null = null;

const selectedWordCount = computed(() =>
  publishableChapters.value
    .filter(ch => selectedChapterIds.value.includes(ch.id))
    .reduce((sum, ch) => sum + (ch.wordCountTarget ?? 0), 0)
);

const exceedsImmediateLimit = computed(() =>
  publishMode.value === 'immediate'
  && selectedChapterIds.value.length > 0
  && selectedWordCount.value > FANQIE_DAILY_WORD_LIMIT
);

const hasSelectedRepublish = computed(() =>
  publishMode.value === 'draft'
  && selectedChapterIds.value.some(id => isChapterSynced(id))
);

const credentialReady = computed(() => credentialStatus.value?.configured && !credentialStatus.value.isExpired);

const publishableChapters = computed(() =>
  (props.profile?.chapters ?? [])
    .filter(ch => ch.status >= 1)
    .sort((a, b) => a.chapterNumber - b.chapterNumber)
);

function isChapterSynced(chapterId: string) {
  return tasks.value.some(t => t.chapterId === chapterId && t.status === 2)
    || syncedChapterIds.value.has(chapterId);
}

function taskTagType(status: number) {
  if (status === 2) return 'success';
  if (status === 3) return 'danger';
  if (status === 1) return 'warning';
  return 'info';
}

function formatDate(value: string) {
  return new Intl.DateTimeFormat('zh-CN', {
    month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit'
  }).format(new Date(value));
}

async function refreshTasks() {
  tasks.value = await listFanqiePublishTasks(props.novelId);
}

function stopTaskPolling() {
  if (taskPollTimer) {
    clearInterval(taskPollTimer);
    taskPollTimer = null;
  }
}

function ensureTaskPolling() {
  const needsPoll = tasks.value.some(t => t.status === 0 || t.status === 1);
  if (!needsPoll) {
    stopTaskPolling();
    return;
  }
  if (taskPollTimer) return;
  taskPollTimer = setInterval(() => { void refreshTasks(); }, 5000);
}

async function loadPanelData() {
  credentialStatus.value = await getFanqieCredentialStatus();
  binding.value = await getFanqieBinding(props.novelId);
  await refreshTasks();
  ensureTaskPolling();
}

async function openBindDialog() {
  bindDialogVisible.value = true;
  bindTab.value = 'existing';
  selectedRemoteBookId.value = binding.value?.fanqieBookId ?? '';
  newBookTitle.value = props.novelTitle;
  loadingBooks.value = true;
  try {
    remoteBooks.value = await listFanqieBooks();
    categories.value = await listFanqieCategories();
    if (!newBookCategoryId.value && categories.value.length) {
      newBookCategoryId.value = categories.value[0].categoryId;
    }
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '加载番茄作品失败');
  } finally {
    loadingBooks.value = false;
  }
}

async function confirmBind() {
  bindingSaving.value = true;
  try {
    let bookId = selectedRemoteBookId.value;
    let bookName: string | undefined;
    if (bindTab.value === 'create') {
      const created = await createFanqieBook({
        title: newBookTitle.value.trim() || props.novelTitle,
        categoryId: newBookCategoryId.value
      });
      bookId = created.bookId;
      bookName = created.bookName;
    } else if (!bookId) {
      ElMessage.warning('请选择番茄作品');
      return;
    } else {
      bookName = remoteBooks.value.find(b => b.bookId === bookId)?.bookName;
    }
    binding.value = await bindFanqieBook(props.novelId, { fanqieBookId: bookId, fanqieBookName: bookName });
    bindDialogVisible.value = false;
    ElMessage.success('已绑定番茄作品');
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '绑定失败');
  } finally {
    bindingSaving.value = false;
  }
}

async function syncRemote() {
  syncing.value = true;
  try {
    const remote = await syncFanqieRemoteChapters(props.novelId);
    const synced = new Set<string>();
    for (const ch of publishableChapters.value) {
      const titlePattern = `第${ch.chapterNumber}章`;
      if (remote.some(r => r.title?.includes(titlePattern))) {
        synced.add(ch.id);
      }
    }
    syncedChapterIds.value = synced;
    ElMessage.success(`已同步 ${remote.length} 条番茄章节，匹配本地 ${synced.size} 章`);
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '同步失败');
  } finally {
    syncing.value = false;
  }
}

function selectAllPublishable() {
  selectedChapterIds.value = publishableChapters.value
    .filter(ch => publishMode.value === 'draft' || !isChapterSynced(ch.id))
    .map(ch => ch.id);
}

function clearSelection() {
  selectedChapterIds.value = [];
}

async function submitPublish() {
  if (!selectedChapterIds.value.length) return;
  if (publishMode.value === 'immediate' && exceedsImmediateLimit.value) {
    ElMessage.warning('立即发布单日建议不超过 5 万字，请改用草稿上传或定时发布。');
    return;
  }
  submitting.value = true;
  try {
    const result = await submitFanqiePublish(props.novelId, {
      chapterIds: selectedChapterIds.value,
      mode: publishMode.value,
      firstPublishAt: publishMode.value === 'scheduled' ? firstPublishAt.value : undefined,
      intervalHours: publishMode.value === 'scheduled' ? intervalHours.value : undefined,
      allowRepublish: publishMode.value === 'draft'
    });
    tasks.value = await listFanqiePublishTasks(props.novelId);
    ensureTaskPolling();
    selectedChapterIds.value = [];
    ElMessage.success(`已创建 ${result.created} 个发布任务`);
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '提交失败');
  } finally {
    submitting.value = false;
  }
}

async function cancelTask(taskId: string) {
  try {
    await cancelFanqiePublishTask(taskId);
    tasks.value = await listFanqiePublishTasks(props.novelId);
    ensureTaskPolling();
    ElMessage.success('任务已取消');
  } catch {
    ElMessage.error('取消失败');
  }
}

watch(() => props.novelId, () => { void loadPanelData(); }, { immediate: true });

watch(tasks, () => ensureTaskPolling(), { deep: true });

onMounted(() => {
  void loadPanelData();
});

onUnmounted(() => stopTaskPolling());
</script>

<style scoped>
.fanqie-publish-panel {
  margin-top: 8px;
}

.compliance-alert,
.credential-hint {
  margin-bottom: 12px;
}

.binding-row {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
  margin-bottom: 12px;
}

.binding-label {
  font-size: 0.9rem;
  color: var(--color-text-secondary);
}

.publish-form {
  margin-bottom: 10px;
}

.mode-hint {
  margin-bottom: 10px;
}

.chapter-select-toolbar {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
  margin-bottom: 10px;
}

.select-count {
  margin-left: auto;
  font-size: 12px;
  color: var(--color-text-muted);
}

.word-hint {
  font-size: 12px;
  color: var(--color-text-muted);
}

.publish-chapter-list {
  display: flex;
  flex-direction: column;
  gap: 6px;
  max-height: 180px;
  overflow-y: auto;
  margin-bottom: 12px;
}

.publish-chapter-item {
  margin-right: 0;
}

.task-section h4 {
  margin: 0 0 8px;
  font-size: 0.92rem;
}

.remote-book-list {
  min-height: 120px;
}

.remote-book-group {
  display: flex;
  flex-direction: column;
  gap: 8px;
  max-height: 260px;
  overflow-y: auto;
}

.remote-book-item {
  margin-right: 0;
}

.muted {
  color: var(--color-text-muted);
  font-size: 0.85rem;
}
</style>
