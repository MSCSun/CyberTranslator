<template>
  <div class="novel-workspace book-management">
    <div class="novel-bg-orb novel-bg-orb--1" aria-hidden="true" />
    <div class="novel-bg-orb novel-bg-orb--2" aria-hidden="true" />

    <CyberCard title="书本管理" class="book-management-card">
      <div class="toolbar">
        <el-radio-group v-model="filterFormat" size="small" @change="refreshList">
          <el-radio-button value="all">全部</el-radio-button>
          <el-radio-button value="long">长篇</el-radio-button>
          <el-radio-button value="short">短篇</el-radio-button>
        </el-radio-group>
        <el-radio-group v-model="filterStatus" size="small">
          <el-radio-button value="all">全部状态</el-radio-button>
          <el-radio-button value="ongoing">连载中</el-radio-button>
          <el-radio-button value="finished">已完结</el-radio-button>
        </el-radio-group>
        <el-radio-group v-model="filterPublishMark" size="small">
          <el-radio-button value="all">全部发布</el-radio-button>
          <el-radio-button value="unpublished">未发布</el-radio-button>
          <el-radio-button value="published">已发布</el-radio-button>
        </el-radio-group>
        <el-select
          v-model="filterBatchId"
          clearable
          filterable
          placeholder="按战役筛选"
          class="batch-filter"
          @change="onBatchFilterChange"
        >
          <el-option
            v-for="batch in batchOptions"
            :key="batch.id"
            :label="`${batch.name}（${batch.doneCount}/${batch.targetCount}）`"
            :value="batch.id"
          />
        </el-select>
        <CyberButton
          v-if="filterBatchId"
          plain
          :loading="campaignPublishing"
          @click="campaignPublishVisible = true"
        >
          战役统一发布
        </CyberButton>
        <CyberButton plain @click="refreshList" :disabled="store.projectsLoading">
          {{ store.projectsLoading ? '刷新中...' : '刷新列表' }}
        </CyberButton>
        <template v-if="filteredBooks.length">
          <span class="batch-divider" aria-hidden="true" />
          <CyberButton plain @click="selectAllBooks">全选</CyberButton>
          <CyberButton plain @click="clearBookSelection">取消选择</CyberButton>
          <CyberButton
            danger
            plain
            :disabled="!selectedBookIds.length || batchDeleting"
            @click="confirmBatchDelete"
          >
            {{ batchDeleting ? '删除中...' : `批量删除 (${selectedBookIds.length})` }}
          </CyberButton>
        </template>
      </div>

      <el-alert v-if="store.error" :title="store.error" type="error" show-icon :closable="false" class="error-alert" />

      <div v-loading="store.projectsLoading" class="book-grid-wrap">
        <el-empty v-if="!filteredBooks.length && !store.projectsLoading" description="暂无书本，请前往「长中篇创作」创建项目。" />

        <div v-else class="book-grid">
          <article
            v-for="book in filteredBooks"
            :key="book.id"
            class="book-card"
            :class="{
              'book-card--selected': selectedBookIds.includes(book.id),
              'book-card--published': book.publishMark === 1
            }"
            tabindex="0"
            @click="openBook(book.id)"
            @keyup.enter="openBook(book.id)"
          >
            <el-checkbox
              :model-value="selectedBookIds.includes(book.id)"
              class="book-select-checkbox"
              @click.stop
              @update:model-value="(checked: boolean) => toggleBookSelection(book.id, !!checked)"
            />
            <div class="book-card-cover">
              <span class="book-cover-letter">{{ book.title.slice(0, 1) || '书' }}</span>
              <el-tag size="small" :type="book.fictionFormat === 1 ? 'warning' : 'primary'" class="book-format-tag">
                {{ book.fictionFormat === 1 ? '短篇' : '长篇' }}
              </el-tag>
              <el-tag size="small" :type="book.serialStatus === 1 ? 'info' : 'success'" class="book-serial-tag">
                {{ serialStatusLabel(book.serialStatus) }}
              </el-tag>
              <el-tag v-if="book.publishMark === 1" size="small" type="danger" class="book-publish-tag">
                已发布
              </el-tag>
            </div>
            <div class="book-card-body">
              <h3 class="book-title">{{ book.title }}</h3>
              <p v-if="book.genre" class="book-meta">{{ book.genre }}</p>
              <p v-if="book.protagonistName" class="book-meta">
                主角：{{ book.protagonistName }}
              </p>
              <p class="book-synopsis">
                {{ book.synopsisPreview || '暂无简介' }}
              </p>
              <div class="book-stats">
                <el-tag size="small" type="primary">{{ workflowStatusLabel(book.status, book.fictionFormat) }}</el-tag>
                <span v-if="book.fictionFormat === 1" class="book-chapter-stat">
                  {{ (book.totalWordCount ?? 0).toLocaleString() }} / {{ (book.maxWordCount ?? 10000).toLocaleString() }} 字
                </span>
                <span v-else class="book-chapter-stat">
                  正文 {{ book.generatedChapterCount }}/{{ book.chapterCount }} 章
                </span>
              </div>
            </div>
          </article>
        </div>
      </div>
    </CyberCard>

    <el-dialog
      v-model="detailVisible"
      :title="profile?.title || '书本资料'"
      width="760px"
      class="book-detail-dialog novel-dialog"
      destroy-on-close
      align-center
    >
      <div v-loading="store.bookProfileLoading" class="detail-body">
        <template v-if="profile">
          <div class="detail-tags">
            <el-tag :type="profile.fictionFormat === 1 ? 'warning' : 'primary'">
              {{ profile.fictionFormat === 1 ? '短篇' : '长篇' }}
            </el-tag>
            <el-tag :type="profile.serialStatus === 1 ? 'info' : 'success'">
              {{ serialStatusLabel(profile.serialStatus) }}
            </el-tag>
            <el-tag v-if="profile.publishMark === 1" type="danger">已发布</el-tag>
            <el-tag v-else type="info">未发布</el-tag>
            <el-tag type="primary">{{ workflowStatusLabel(profile.status, profile.fictionFormat) }}</el-tag>
            <el-tag v-if="profile.genre">{{ profile.genre }}</el-tag>
            <el-tag v-if="profile.contentTags">{{ profile.contentTags }}</el-tag>
          </div>

          <section v-if="profile.fictionFormat !== 1" class="profile-section">
            <h4>主角</h4>
            <p class="profile-text">
              {{ profile.protagonistName || '尚未设定' }}
              <span v-if="profile.protagonistDescription" class="profile-sub">
                — {{ profile.protagonistDescription }}
              </span>
            </p>
          </section>

          <section class="profile-section">
            <h4>简介</h4>
            <p class="profile-text">{{ profile.synopsis || '暂无简介' }}</p>
          </section>

          <section v-if="profile.fictionFormat !== 1" class="profile-section">
            <h4>世界观</h4>
            <pre class="profile-pre">{{ profile.worldbuildingPreview || '尚未生成世界观' }}</pre>
          </section>

          <section v-if="profile.fictionFormat !== 1" class="profile-section">
            <h4>大纲</h4>
            <pre class="profile-pre">{{ profile.outlinePreview || '尚未生成大纲' }}</pre>
          </section>

          <section class="profile-section">
            <h4>{{ profile.fictionFormat === 1 ? '正文' : '章节目录' }}</h4>
            <p v-if="profile.fictionFormat === 1" class="profile-meta">
              约 {{ (profile.totalWordCount ?? 0).toLocaleString() }} / {{ (profile.maxWordCount ?? 10000).toLocaleString() }} 字
            </p>
            <p v-else class="profile-meta">
              共 {{ profile.chapterCount }} 章，已生成正文 {{ profile.generatedChapterCount }} 章
              <span class="chapter-hint">（点击章节查看详情）</span>
            </p>
            <el-scrollbar max-height="220">
              <ul v-if="profile.chapters.length" class="chapter-list">
                <li
                  v-for="ch in profile.chapters"
                  :key="ch.id"
                  class="chapter-list-item"
                  :class="{ clickable: ch.status >= 1 }"
                  @click="openChapterDetail(ch)"
                >
                  <span>第{{ ch.chapterNumber }}章 {{ ch.title || '未命名' }}</span>
                  <el-tag size="small" :type="chapterStatusType(ch.status)">
                    {{ chapterStatusLabel(ch.status) }}
                  </el-tag>
                </li>
              </ul>
              <p v-else class="profile-text muted">尚未生成章节目录</p>
            </el-scrollbar>
          </section>

          <section v-if="profile.fictionFormat === 1" class="profile-section">
            <h4>多平台发布</h4>
            <el-tabs v-model="shortPublishTab">
              <el-tab-pane label="番茄" name="fanqie">
                <FanqieShortStoryPublishPanel
                  v-if="activeBookId && profile"
                  :novel-id="activeBookId"
                  :novel-title="profile.title"
                  :profile="profile"
                />
              </el-tab-pane>
              <el-tab-pane label="公众号" name="wechat_mp">
                <WeChatMpPublishPanel
                  v-if="activeBookId && profile"
                  :novel-id="activeBookId"
                  :profile="profile"
                />
              </el-tab-pane>
              <el-tab-pane label="七猫" name="qimao">
                <QimaoShortStoryPublishPanel
                  v-if="activeBookId && profile"
                  :novel-id="activeBookId"
                  :novel-title="profile.title"
                  :profile="profile"
                />
              </el-tab-pane>
            </el-tabs>
          </section>

          <section v-else class="profile-section">
            <h4>多平台发布</h4>
            <el-tabs v-model="longPublishTab">
              <el-tab-pane label="番茄" name="fanqie">
                <FanqiePublishPanel
                  v-if="activeBookId && profile"
                  :novel-id="activeBookId"
                  :novel-title="profile.title"
                  :profile="profile"
                />
              </el-tab-pane>
              <el-tab-pane label="七猫" name="qimao">
                <QimaoPublishPanel
                  v-if="activeBookId && profile"
                  :novel-id="activeBookId"
                  :novel-title="profile.title"
                  :profile="profile"
                />
              </el-tab-pane>
            </el-tabs>
          </section>

          <section class="profile-section profile-meta-row">
            <span>创建于 {{ formatDate(profile.createdAt) }}</span>
            <span v-if="profile.updatedAt">更新于 {{ formatDate(profile.updatedAt) }}</span>
            <span v-if="profile.publishedAt">发布于 {{ formatDate(profile.publishedAt) }}</span>
          </section>
        </template>
      </div>

      <template #footer>
        <div class="dialog-actions">
          <CyberButton
            v-if="profile && profile.serialStatus === 0"
            @click="continueWriting"
          >
            继续创作
          </CyberButton>
          <CyberButton
            v-if="profile && profile.serialStatus === 0"
            plain
            @click="markFinished"
          >
            标记完结
          </CyberButton>
          <CyberButton
            v-if="profile && profile.serialStatus === 1"
            plain
            @click="markOngoing"
          >
            恢复连载
          </CyberButton>
          <CyberButton
            v-if="profile && profile.publishMark !== 1"
            plain
            @click="markPublished"
          >
            标记已发布
          </CyberButton>
          <CyberButton
            v-if="profile && profile.publishMark === 1"
            plain
            @click="unmarkPublished"
          >
            取消发布标记
          </CyberButton>
          <CyberButton danger plain @click="confirmDelete">删除书本</CyberButton>
        </div>
      </template>
    </el-dialog>

    <el-dialog
      v-model="chapterDialogVisible"
      :title="chapterDialogTitle"
      width="680px"
      class="chapter-detail-dialog novel-dialog"
      destroy-on-close
      append-to-body
      align-center
    >
      <div v-loading="chapterContentLoading" class="chapter-detail-body">
        <template v-if="selectedChapter">
          <div class="chapter-detail-meta">
            <el-tag size="small" :type="chapterStatusType(selectedChapter.status)">
              {{ chapterStatusLabel(selectedChapter.status) }}
            </el-tag>
            <span v-if="chapterContent?.tokenCount" class="chapter-word-count">
              约 {{ chapterContent.tokenCount.toLocaleString() }} tokens
            </span>
            <span v-if="chapterContent?.aiModel" class="chapter-model">
              模型：{{ chapterContent.aiModel }}
            </span>
          </div>
          <p v-if="selectedChapter.description" class="chapter-description">
            {{ selectedChapter.description }}
          </p>
          <pre v-if="chapterContent?.content" class="chapter-content-pre">{{ chapterContent.content }}</pre>
          <el-empty v-else-if="!chapterContentLoading" description="本章尚未生成正文" />
        </template>
      </div>
      <template #footer>
        <CyberButton
          v-if="profile?.fictionFormat !== 1 && selectedChapter && chapterContent?.content"
          :loading="chapterRepublishing"
          @click="republishChapterToDraft"
        >
          重新发布到草稿箱
        </CyberButton>
        <CyberButton plain @click="chapterDialogVisible = false">关闭</CyberButton>
      </template>
    </el-dialog>

    <el-dialog
      v-model="campaignPublishVisible"
      title="战役统一发布"
      width="520px"
      destroy-on-close
      align-center
    >
      <p class="campaign-publish-desc">
        将为当前战役下<strong>已完成</strong>的短篇各创建草稿发布任务（公众号仅保存草稿）。
      </p>
      <el-form label-width="120px">
        <el-form-item label="发布平台">
          <el-checkbox-group v-model="campaignPublishPlatforms">
            <el-checkbox label="fanqie">番茄</el-checkbox>
            <el-checkbox label="wechat_mp">公众号</el-checkbox>
          </el-checkbox-group>
        </el-form-item>
        <el-form-item label="发布间隔（分钟）">
          <el-input-number v-model="campaignPublishInterval" :min="1" :max="1440" />
        </el-form-item>
      </el-form>
      <template #footer>
        <CyberButton plain @click="campaignPublishVisible = false">取消</CyberButton>
        <CyberButton :loading="campaignPublishing" @click="submitCampaignPublish">提交发布任务</CyberButton>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import { getChapterContent, type NovelChapterItem, type NovelContentItem } from '../../api/novel';
import { getFanqieBinding, submitFanqiePublish } from '../../api/fanqie';
import {
  listShortStoryBatchItems,
  listShortStoryBatches,
  publishBatchCampaign,
  type ShortStoryBatchSummary
} from '../../api/shortStoryBatch';
import { useNovelStore } from '../../stores/novel';
import { useTranslationStore } from '../../stores/translation';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import FanqiePublishPanel from './FanqiePublishPanel.vue';
import FanqieShortStoryPublishPanel from './FanqieShortStoryPublishPanel.vue';
import QimaoPublishPanel from './QimaoPublishPanel.vue';
import QimaoShortStoryPublishPanel from './QimaoShortStoryPublishPanel.vue';
import WeChatMpPublishPanel from './WeChatMpPublishPanel.vue';

const store = useNovelStore();
const translationStore = useTranslationStore();

const filterFormat = ref<'all' | 'long' | 'short'>('all');
const filterStatus = ref<'all' | 'ongoing' | 'finished'>('all');
const filterPublishMark = ref<'all' | 'unpublished' | 'published'>('all');
const filterBatchId = ref<string | null>(null);
const batchOptions = ref<ShortStoryBatchSummary[]>([]);
const batchNovelIds = ref<Set<string>>(new Set());
const shortPublishTab = ref('fanqie');
const longPublishTab = ref('fanqie');
const detailVisible = ref(false);
const activeBookId = ref<string | null>(null);
const campaignPublishVisible = ref(false);
const campaignPublishing = ref(false);
const campaignPublishPlatforms = ref<string[]>([]);
const campaignPublishInterval = ref(30);

const selectedBookIds = ref<string[]>([]);
const batchDeleting = ref(false);

const chapterDialogVisible = ref(false);
const chapterContentLoading = ref(false);
const chapterRepublishing = ref(false);
const selectedChapter = ref<NovelChapterItem | null>(null);
const chapterContent = ref<NovelContentItem | null>(null);

const profile = computed(() => store.bookProfile);

const chapterDialogTitle = computed(() => {
  if (!selectedChapter.value) return '章节详情';
  const ch = selectedChapter.value;
  return `第${ch.chapterNumber}章 ${ch.title || '未命名'}`;
});

const filteredBooks = computed(() => {
  let books = store.projects;
  if (filterFormat.value === 'long') books = books.filter(b => (b.fictionFormat ?? 0) === 0);
  if (filterFormat.value === 'short') books = books.filter(b => b.fictionFormat === 1);
  if (filterStatus.value === 'ongoing') books = books.filter(b => b.serialStatus === 0);
  if (filterStatus.value === 'finished') books = books.filter(b => b.serialStatus === 1);
  if (filterPublishMark.value === 'unpublished') books = books.filter(b => (b.publishMark ?? 0) !== 1);
  if (filterPublishMark.value === 'published') books = books.filter(b => b.publishMark === 1);
  if (filterBatchId.value && batchNovelIds.value.size > 0) {
    books = books.filter(b => batchNovelIds.value.has(b.id));
  }
  return books;
});

function serialStatusLabel(status: number) {
  return status === 1 ? '已完结' : '连载中';
}

function workflowStatusLabel(status: number, fictionFormat = 0) {
  if (fictionFormat === 1) {
    const shortLabels = ['待生成', '生成中', '—', '待生成', '已完成'];
    return shortLabels[status] ?? '未知';
  }
  const labels = ['初始', '已解析', '已生成角色', '已生成目录', '已完成'];
  return labels[status] ?? '未知';
}

function chapterStatusLabel(status: number) {
  if (status >= 2) return '已润色';
  if (status >= 1) return '已生成';
  return '未生成';
}

function chapterStatusType(status: number) {
  if (status >= 2) return 'success';
  if (status >= 1) return 'warning';
  return 'info';
}

function formatDate(value: string) {
  return new Intl.DateTimeFormat('zh-CN', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit'
  }).format(new Date(value));
}

async function refreshList() {
  await store.loadProjects();
}

function toggleBookSelection(bookId: string, checked: boolean) {
  if (checked) {
    if (!selectedBookIds.value.includes(bookId)) {
      selectedBookIds.value = [...selectedBookIds.value, bookId];
    }
    return;
  }
  selectedBookIds.value = selectedBookIds.value.filter(id => id !== bookId);
}

function selectAllBooks() {
  selectedBookIds.value = filteredBooks.value.map(b => b.id);
}

function clearBookSelection() {
  selectedBookIds.value = [];
}

async function confirmBatchDelete() {
  if (!selectedBookIds.value.length) return;

  const books = filteredBooks.value.filter(b => selectedBookIds.value.includes(b.id));
  const titlePreview = books.slice(0, 4).map(b => `《${b.title}》`).join('、');
  const titleSuffix = books.length > 4 ? ` 等 ${books.length} 本` : '';

  try {
    await ElMessageBox.confirm(
      `确定删除 ${books.length} 本书吗？\n${titlePreview}${titleSuffix}\n\n目录、正文与相关文件均不可恢复。`,
      '批量删除书本',
      { type: 'warning', confirmButtonText: '删除', cancelButtonText: '取消' }
    );
  } catch {
    return;
  }

  batchDeleting.value = true;
  store.error = '';
  try {
    const ids = [...selectedBookIds.value];
    const { success, failed } = await store.deleteProjects(ids);
    if (activeBookId.value && ids.includes(activeBookId.value)) {
      detailVisible.value = false;
      activeBookId.value = null;
    }
    selectedBookIds.value = [];
    if (failed) {
      ElMessage.warning(`批量删除完成：成功 ${success} 本，失败 ${failed} 本`);
    } else {
      ElMessage.success(`已成功删除 ${success} 本书`);
    }
  } finally {
    batchDeleting.value = false;
  }
}

async function loadBatchOptions() {
  batchOptions.value = await listShortStoryBatches(1, 100);
}

async function onBatchFilterChange(batchId: string | null) {
  if (!batchId) {
    batchNovelIds.value = new Set();
    return;
  }
  const items = await listShortStoryBatchItems(batchId);
  batchNovelIds.value = new Set(
    items.filter(i => i.novelId).map(i => i.novelId!)
  );
  filterFormat.value = 'short';
}

async function submitCampaignPublish() {
  if (!filterBatchId.value) return;
  if (!campaignPublishPlatforms.value.length) {
    ElMessage.warning('请至少选择一个发布平台');
    return;
  }
  campaignPublishing.value = true;
  try {
    const result = await publishBatchCampaign(
      filterBatchId.value,
      campaignPublishPlatforms.value,
      campaignPublishInterval.value
    );
    campaignPublishVisible.value = false;
    ElMessage.success(`已为 ${result.novelCount} 本书创建 ${result.tasksCreated} 个发布任务`);
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '战役发布失败');
  } finally {
    campaignPublishing.value = false;
  }
}

async function applyNavigationIntent() {
  if (translationStore.bookManagementBatchId) {
    filterBatchId.value = translationStore.bookManagementBatchId;
    translationStore.bookManagementBatchId = null;
    await onBatchFilterChange(filterBatchId.value);
  }
  if (translationStore.bookManagementOpenId) {
    const novelId = translationStore.bookManagementOpenId;
    translationStore.bookManagementOpenId = null;
    await refreshList();
    await openBook(novelId);
  }
}

watch(
  () => translationStore.bookManagementOpenId,
  id => { if (id) void applyNavigationIntent(); }
);

watch(
  () => translationStore.bookManagementBatchId,
  id => { if (id) void applyNavigationIntent(); }
);

watch([filterFormat, filterStatus, filterBatchId], () => {
  selectedBookIds.value = selectedBookIds.value.filter(id =>
    filteredBooks.value.some(b => b.id === id)
  );
});

async function openBook(id: string) {
  activeBookId.value = id;
  detailVisible.value = true;
  await store.loadBookProfile(id);
}

async function openChapterDetail(ch: NovelChapterItem) {
  if (ch.status < 1) {
    ElMessage.info('本章尚未生成正文');
    return;
  }
  if (!activeBookId.value) return;

  selectedChapter.value = ch;
  chapterContent.value = null;
  chapterDialogVisible.value = true;
  chapterContentLoading.value = true;
  try {
    chapterContent.value = await getChapterContent(activeBookId.value, ch.id);
  } catch {
    ElMessage.error('加载章节正文失败');
    chapterDialogVisible.value = false;
  } finally {
    chapterContentLoading.value = false;
  }
}

async function republishChapterToDraft() {
  if (!activeBookId.value || !selectedChapter.value) return;

  try {
    const binding = await getFanqieBinding(activeBookId.value);
    if (!binding) {
      ElMessage.warning('请先在书本详情中绑定番茄作品');
      return;
    }
    await ElMessageBox.confirm(
      `将把第${selectedChapter.value.chapterNumber}章最新正文重新提交到番茄草稿箱。`,
      '重新发布到草稿箱',
      { type: 'warning', confirmButtonText: '确认提交', cancelButtonText: '取消' }
    );
  } catch {
    return;
  }

  chapterRepublishing.value = true;
  try {
    const result = await submitFanqiePublish(activeBookId.value, {
      chapterIds: [selectedChapter.value.id],
      mode: 'draft',
      allowRepublish: true
    });
    ElMessage.success(`已创建 ${result.created} 个草稿发布任务`);
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '提交失败');
  } finally {
    chapterRepublishing.value = false;
  }
}

async function continueWriting() {
  if (!activeBookId.value || !profile.value) return;
  try {
    await store.selectProject(activeBookId.value);
    detailVisible.value = false;
    translationStore.activeModule = profile.value.fictionFormat === 1 ? 'short-story' : 'novel';
    ElMessage.success('已进入创作页面');
  } catch {
    ElMessage.error(store.error || '进入创作失败');
  }
}

async function markFinished() {
  if (!activeBookId.value) return;
  try {
    await ElMessageBox.confirm('标记为已完结后，仍可恢复连载并继续创作。', '标记完结', { type: 'info' });
    await store.updateBookSerialStatus(activeBookId.value, 1);
    await store.loadBookProfile(activeBookId.value);
    ElMessage.success('已标记为完结');
  } catch {
    /* cancelled or failed */
  }
}

async function markOngoing() {
  if (!activeBookId.value) return;
  try {
    await store.updateBookSerialStatus(activeBookId.value, 0);
    await store.loadBookProfile(activeBookId.value);
    ElMessage.success('已恢复为连载中');
  } catch {
    ElMessage.error(store.error || '更新失败');
  }
}

async function markPublished() {
  if (!activeBookId.value) return;
  try {
    await ElMessageBox.confirm(
      '标记为已发布后，可在列表中筛选识别，避免重复使用同一本书。此标记为手动管理，不影响实际平台发布状态。',
      '标记已发布',
      { type: 'info' }
    );
    await store.updateBookPublishMark(activeBookId.value, 1);
    await store.loadBookProfile(activeBookId.value);
    ElMessage.success('已标记为已发布');
  } catch {
    /* cancelled or failed */
  }
}

async function unmarkPublished() {
  if (!activeBookId.value) return;
  try {
    await store.updateBookPublishMark(activeBookId.value, 0);
    await store.loadBookProfile(activeBookId.value);
    ElMessage.success('已取消发布标记');
  } catch {
    ElMessage.error(store.error || '更新失败');
  }
}

async function confirmDelete() {
  if (!activeBookId.value || !profile.value) return;
  try {
    await ElMessageBox.confirm(
      `确定删除《${profile.value.title}》吗？目录、正文与相关文件均不可恢复。`,
      '删除书本',
      { type: 'warning', confirmButtonText: '删除', cancelButtonText: '取消' }
    );
    await store.deleteProject(activeBookId.value);
    selectedBookIds.value = selectedBookIds.value.filter(id => id !== activeBookId.value);
    detailVisible.value = false;
    activeBookId.value = null;
    ElMessage.success('书本已删除');
  } catch {
    /* cancelled or failed */
  }
}

onMounted(() => {
  void loadBatchOptions();
  void refreshList();
  void applyNavigationIntent();
});
</script>

<style scoped>
.book-management {
  height: 100%;
  min-height: 0;
  display: flex;
  flex-direction: column;
  overflow: hidden;
}

.book-management-card {
  flex: 1;
  min-height: 0;
  display: flex;
  flex-direction: column;
}

.book-management-card :deep(.el-card__body) {
  flex: 1;
  min-height: 0;
  overflow-y: auto;
}

.toolbar {
  display: flex;
  align-items: center;
  justify-content: flex-start;
  gap: 12px;
  margin-bottom: 16px;
  flex-wrap: wrap;
}

.batch-filter {
  width: min(100%, 280px);
}

.batch-divider {
  width: 1px;
  height: 20px;
  background: var(--color-border);
  margin: 0 4px;
}

.campaign-publish-desc {
  margin: 0 0 16px;
  color: var(--color-text-secondary);
  line-height: 1.65;
}

.error-alert {
  margin-bottom: 12px;
}

.book-grid-wrap {
  min-height: 200px;
}

.book-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
  gap: 16px;
}

.book-card {
  position: relative;
  border: 1px solid var(--novel-border, rgba(216, 180, 254, 0.35));
  border-radius: var(--novel-radius-lg, 18px);
  background: rgba(255, 255, 255, 0.88);
  box-shadow: var(--novel-shadow-sm, 0 4px 16px rgba(236, 72, 153, 0.1));
  overflow: hidden;
  cursor: pointer;
  transition: transform 0.2s ease, box-shadow 0.2s ease, border-color 0.2s ease;
}

.book-card--selected {
  border-color: var(--el-color-primary);
  box-shadow: 0 0 0 1px var(--el-color-primary-light-5);
}

.book-card--published {
  border-color: rgba(245, 108, 108, 0.45);
}

.book-card--published.book-card--selected {
  border-color: var(--el-color-primary);
}

.book-select-checkbox {
  position: absolute;
  top: 8px;
  left: 8px;
  z-index: 3;
  margin: 0;
  padding: 2px 4px;
  border-radius: 6px;
  background: rgba(255, 255, 255, 0.92);
}

.book-card:hover,
.book-card:focus-visible {
  transform: translateY(-2px);
  box-shadow: var(--novel-shadow, 0 8px 32px rgba(168, 85, 247, 0.14));
  outline: none;
}

.book-card-cover {
  position: relative;
  height: 96px;
  background: linear-gradient(135deg, #ede9fe 0%, #fce7f3 100%);
  display: flex;
  align-items: center;
  justify-content: center;
}

.book-cover-letter {
  font-size: 2.4rem;
  font-weight: 700;
  background: var(--novel-gradient-text, linear-gradient(120deg, #9333ea, #ec4899));
  -webkit-background-clip: text;
  background-clip: text;
  -webkit-text-fill-color: transparent;
}

.book-format-tag {
  position: absolute;
  bottom: 10px;
  left: 10px;
}

.book-serial-tag {
  position: absolute;
  top: 10px;
  right: 10px;
}

.book-publish-tag {
  position: absolute;
  bottom: 10px;
  right: 10px;
}

.book-card-body {
  padding: 14px 16px 16px;
}

.book-title {
  margin: 0 0 6px;
  font-size: 1.05rem;
  font-weight: 700;
  color: var(--color-text);
  line-height: 1.4;
}

.book-meta {
  margin: 0 0 4px;
  font-size: 0.82rem;
  color: var(--color-text-secondary);
}

.book-synopsis {
  margin: 8px 0 12px;
  font-size: 0.88rem;
  color: var(--color-text-secondary);
  line-height: 1.6;
  display: -webkit-box;
  -webkit-line-clamp: 3;
  -webkit-box-orient: vertical;
  overflow: hidden;
  min-height: 4.2em;
}

.book-stats {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  flex-wrap: wrap;
}

.book-chapter-stat {
  font-size: 0.78rem;
  color: var(--color-text-muted);
}

.detail-body {
  min-height: 200px;
  max-height: min(72vh, 720px);
  overflow-y: auto;
  padding-right: 4px;
}

.detail-tags {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-bottom: 16px;
}

.profile-section {
  margin-bottom: 18px;
}

.profile-section h4 {
  margin: 0 0 8px;
  font-size: 0.92rem;
  color: var(--color-text);
  border-left: 3px solid var(--novel-purple, #a855f7);
  padding-left: 8px;
}

.profile-text {
  margin: 0;
  color: var(--color-text-secondary);
  line-height: 1.7;
  font-size: 0.9rem;
}

.profile-sub {
  display: block;
  margin-top: 6px;
  font-size: 0.85rem;
}

.profile-pre {
  margin: 0;
  padding: 10px 12px;
  background: var(--color-surface-muted);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  white-space: pre-wrap;
  font-size: 0.85rem;
  line-height: 1.65;
  color: var(--color-text-secondary);
  max-height: 180px;
  overflow-y: auto;
}

.profile-meta {
  margin: 0 0 8px;
  font-size: 0.85rem;
  color: var(--color-text-muted);
}

.profile-meta-row {
  display: flex;
  flex-direction: column;
  gap: 4px;
  font-size: 0.82rem;
  color: var(--color-text-muted);
  padding-top: 8px;
  border-top: 1px solid var(--color-border);
}

.chapter-list {
  list-style: none;
  margin: 0;
  padding: 0;
}

.chapter-hint {
  margin-left: 6px;
  color: var(--color-text-muted);
}

.chapter-list li {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  padding: 8px 0;
  border-bottom: 1px solid var(--color-border);
  font-size: 0.85rem;
  color: var(--color-text-secondary);
}

.chapter-list-item.clickable {
  cursor: pointer;
  border-radius: var(--radius-sm);
  padding: 8px 6px;
  margin: 0 -6px;
  transition: background 0.15s ease;
}

.chapter-list-item.clickable:hover {
  background: var(--color-surface-muted);
}

.muted {
  color: var(--color-text-muted);
}

.dialog-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  justify-content: flex-end;
}

.chapter-detail-body {
  min-height: 120px;
}

.chapter-detail-meta {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 10px;
  margin-bottom: 12px;
  font-size: 0.82rem;
  color: var(--color-text-muted);
}

.chapter-description {
  margin: 0 0 12px;
  font-size: 0.88rem;
  color: var(--color-text-secondary);
  line-height: 1.6;
}

.chapter-content-pre {
  margin: 0;
  padding: 12px 14px;
  background: var(--color-surface-muted);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  white-space: pre-wrap;
  font-size: 0.88rem;
  line-height: 1.75;
  color: var(--color-text);
  max-height: min(52vh, 480px);
  overflow-y: auto;
}
</style>
