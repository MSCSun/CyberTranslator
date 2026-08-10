<template>
  <CyberCard>
    <div class="novel-hero">
      <div class="novel-hero__icon" aria-hidden="true">✨</div>
      <div>
        <h2 class="novel-hero__title">
          AI <span class="gradient">小说创作</span>
        </h2>
        <p class="novel-hero__subtitle">详情描述或上传参考 TXT，智能生成人物库与世界观</p>
      </div>
    </div>

    <el-tabs v-model="activeTab" class="entry-tabs">
      <el-tab-pane label="详情创建" name="brief">
        <div class="novel-soft-panel">
        <el-form label-position="top">
          <el-form-item label="小说名称" required>
            <el-input v-model="briefTitle" placeholder="输入小说标题..." clearable />
          </el-form-item>
          <el-form-item label="大体概要" required>
            <el-input
              v-model="briefOverview"
              type="textarea"
              :rows="4"
              placeholder="描述故事主线、核心冲突、结局走向..."
            />
          </el-form-item>
          <el-form-item label="风格描述" required>
            <el-input
              v-model="briefStyle"
              type="textarea"
              :rows="3"
              placeholder="如：轻松幽默、悬疑紧张、史诗宏大..."
            />
          </el-form-item>
          <el-form-item label="类型（可选）">
            <div class="novel-genre-chips">
              <button
                v-for="g in genreOptions"
                :key="g"
                type="button"
                class="novel-genre-chip"
                :class="{ 'is-active': briefGenre === g }"
                @click="briefGenre = briefGenre === g ? '' : g"
              >
                {{ g }}
              </button>
            </div>
          </el-form-item>
          <el-form-item label="受众">
            <el-radio-group v-model="briefAudienceGender">
              <el-radio-button :value="1">男频</el-radio-button>
              <el-radio-button :value="2">女频</el-radio-button>
              <el-radio-button :value="3">通用</el-radio-button>
            </el-radio-group>
          </el-form-item>
          <el-form-item label="参考库（可选，叠加参考）">
            <el-select
              v-model="selectedReferenceId"
              placeholder="选择已解析的参考库"
              clearable
              filterable
              style="width: 100%"
              @visible-change="onReferenceDropdown"
            >
              <el-option
                v-for="ref in parsedReferences"
                :key="ref.id"
                :label="ref.title"
                :value="ref.id"
              />
            </el-select>
          </el-form-item>
        </el-form>
        <div class="novel-hint">
          <span class="novel-hint__icon">💡</span>
          <span>提示：填写概要与风格后点击确认；若选择参考库，将基于参考内容进行二创生成。</span>
        </div>
        <div class="action-row">
          <CyberButton
            :disabled="!canCreateBrief || store.currentLoading"
            @click="onCreateBrief"
          >
            {{ store.currentLoading ? '创建中...' : '✨ 确认创建' }}
          </CyberButton>
        </div>
        </div>
      </el-tab-pane>

      <el-tab-pane label="参考库解析" name="reference">
        <div class="novel-soft-panel">
        <el-form label-position="top">
          <el-row :gutter="16">
            <el-col :xs="24" :md="12">
              <el-form-item label="参考书名（库内标识）" required>
                <el-input v-model="refTitle" placeholder="用于参考库列表显示" clearable />
              </el-form-item>
            </el-col>
            <el-col :xs="24" :md="12">
              <el-form-item label="参考小说 TXT" required>
                <el-upload
                  drag
                  accept=".txt"
                  :auto-upload="false"
                  :limit="1"
                  :on-change="onRefUploadChange"
                  :on-remove="removeRefFile"
                  :file-list="refFileList"
                >
                  <el-icon class="el-icon--upload"><UploadFilled /></el-icon>
                  <div class="el-upload__text">拖拽 TXT 或 <em>点击选择</em></div>
                </el-upload>
              </el-form-item>
            </el-col>
          </el-row>
        </el-form>
        <div class="novel-hint">
          <span class="novel-hint__icon">💡</span>
          <span>提示：上传 TXT 后系统将自动切割章节、采样分析并生成人物 MD 库与世界观大纲。</span>
        </div>
        <div class="action-row">
          <CyberButton
            :disabled="!canUploadReference || store.isParsingReference || store.currentLoading"
            @click="onUploadAndParse"
          >
            {{ store.isParsingReference ? '解析中...' : '📖 上传并解析' }}
          </CyberButton>
        </div>
        </div>

        <div
          v-if="store.isParsingReference || store.parseReferenceSteps.length"
          ref="parseProgressRef"
          class="parse-progress"
        >
          <el-timeline>
            <el-timeline-item
              v-for="(step, i) in store.parseReferenceSteps"
              :key="i"
              :type="step.step === 'complete' ? 'success' : 'primary'"
            >
              <div class="step-text">{{ step.text }}</div>
            </el-timeline-item>
          </el-timeline>
        </div>

        <StreamConsole
          :key="store.referenceStreamKey"
          :visible="store.isParsingReference || !!referenceStreamText"
          title="🤖 模型交互"
          :badge="currentAiOperationLabel || undefined"
          :text="referenceStreamText"
          :typewriter="false"
          class-name="reference-ai-stream"
        />

        <el-divider v-if="store.referenceParseJobs.length" content-position="left">历史解析任务</el-divider>
        <div v-if="store.referenceParseJobs.length" class="reference-jobs">
          <div v-for="job in store.referenceParseJobs" :key="job.id" class="reference-job-item">
            <div class="reference-job-meta">
              <el-tag size="small" :type="jobStatusTag(job.status)">{{ jobStatusLabel(job.status) }}</el-tag>
              <span class="reference-job-title">{{ store.referenceTitleForJob(job) }}</span>
              <span v-if="job.currentStep" class="reference-job-step">{{ job.currentStep }}</span>
            </div>
            <el-progress :percentage="Math.round(job.progress)" :status="job.status === 4 ? 'exception' : undefined" />
            <div class="reference-job-actions">
              <CyberButton
                v-if="job.status === 1"
                plain
                @click="store.pauseJobViaHub(job.id)"
              >
                暂停
              </CyberButton>
              <CyberButton
                v-if="job.status === 2 || job.status === 4"
                plain
                @click="onResumeReferenceJob(job.id)"
              >
                继续解析
              </CyberButton>
              <CyberButton
                v-if="job.status === 2 || job.status === 4 || job.status === 5"
                plain
                @click="onDeleteReferenceJob(job.id)"
              >
                删除
              </CyberButton>
              <CyberButton
                v-if="job.status === 1 || job.status === 2"
                plain
                @click="store.cancelJobViaHub(job.id)"
              >
                取消
              </CyberButton>
            </div>
          </div>
        </div>

        <el-divider content-position="left">已解析参考库</el-divider>
        <el-table
          :data="store.referenceProjects"
          size="small"
          v-loading="store.referencesLoading"
          @row-click="onReferenceRowClick"
        >
          <el-table-column prop="title" label="书名" min-width="140" />
          <el-table-column label="状态" width="100">
            <template #default="{ row }">
              <el-tag size="small" :type="parseStatusType(row.parseStatus)">
                {{ parseStatusLabel(row.parseStatus) }}
              </el-tag>
            </template>
          </el-table-column>
          <el-table-column prop="chapterCount" label="章节" width="70" />
          <el-table-column prop="characterCount" label="人物" width="70" />
          <el-table-column label="操作" width="160">
            <template #default="{ row }">
              <el-button size="small" link type="primary" @click.stop="viewReference(row.id)">预览</el-button>
              <el-button
                v-if="row.parseStatus === 3"
                size="small"
                link
                type="success"
                @click.stop="openRemixDialog(row.id, row.title)"
              >
                二创
              </el-button>
            </template>
          </el-table-column>
        </el-table>
      </el-tab-pane>
    </el-tabs>

    <el-alert
      v-if="store.error"
      :title="store.error"
      type="error"
      show-icon
      :closable="false"
      class="error-alert"
    />

    <div v-if="store.projects.length > 0" class="existing-projects">
      <el-divider content-position="left">创作项目列表</el-divider>
      <el-table
        :data="store.projects"
        size="small"
        highlight-current-row
        :row-class-name="projectRowClass"
        @row-click="onProjectRowClick"
      >
        <el-table-column prop="title" label="标题" min-width="160" />
        <el-table-column label="状态" width="100">
          <template #default="{ row }">
            <el-tag size="small">{{ statusLabel(row.status) }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="创建时间" width="140">
          <template #default="{ row }">{{ formatDate(row.createdAt) }}</template>
        </el-table-column>
      </el-table>
    </div>

    <el-dialog
      v-model="showReferenceViewer"
      title="参考库详情"
      width="80%"
      destroy-on-close
      class="novel-dialog"
    >
      <NovelReferenceViewer
        v-if="viewingReferenceId"
        :reference-id="viewingReferenceId"
        @remix="openRemixDialog"
      />
    </el-dialog>

    <el-dialog
      v-model="showRemixDialog"
      title="基于此参考二创"
      width="560px"
      destroy-on-close
      class="novel-dialog"
    >
      <el-form label-position="top">
        <el-form-item label="新书名称（可选，AI 可自动生成）">
          <el-input v-model="remixTitle" placeholder="留空则由 AI 生成" />
        </el-form-item>
        <el-form-item label="二创创意概述">
          <el-input
            v-model="remixBrief"
            type="textarea"
            :rows="4"
            placeholder="描述二创方向：保留什么结构、改什么设定..."
          />
        </el-form-item>
        <el-form-item label="受众">
          <el-radio-group v-model="remixAudienceGender">
            <el-radio-button :value="1">男频</el-radio-button>
            <el-radio-button :value="2">女频</el-radio-button>
            <el-radio-button :value="3">通用</el-radio-button>
          </el-radio-group>
        </el-form-item>
        <el-row :gutter="12">
          <el-col :span="12">
            <el-form-item label="章节数">
              <el-input-number v-model="remixChapterCount" :min="1" :max="200" />
            </el-form-item>
          </el-col>
          <el-col :span="12">
            <el-form-item label="每章字数">
              <el-input-number v-model="remixWordCount" :min="500" :max="20000" :step="500" />
            </el-form-item>
          </el-col>
        </el-row>
      </el-form>
      <template #footer>
        <CyberButton plain @click="showRemixDialog = false">取消</CyberButton>
        <CyberButton :disabled="store.currentLoading" @click="onConfirmRemix">
          {{ store.currentLoading ? '创建中...' : '✨ 开始二创' }}
        </CyberButton>
      </template>
    </el-dialog>
  </CyberCard>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import type { UploadFile, UploadUserFile } from 'element-plus';
import { UploadFilled } from '@element-plus/icons-vue';
import { useNovelStore } from '../../stores/novel';
import { useAutoScroll } from '../../composables/useAutoScroll';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import NovelReferenceViewer from './NovelReferenceViewer.vue';
import StreamConsole from './StreamConsole.vue';

const store = useNovelStore();

const emit = defineEmits<{
  created: [id: string];
}>();

const activeTab = ref('brief');
const briefTitle = ref('');
const briefOverview = ref('');
const briefStyle = ref('');
const briefGenre = ref('');
const briefAudienceGender = ref(3);
const selectedReferenceId = ref<string>();

const refTitle = ref('');
const refFile = ref<File | null>(null);
const refFileList = ref<UploadUserFile[]>([]);

const showReferenceViewer = ref(false);
const viewingReferenceId = ref<string | null>(null);

const showRemixDialog = ref(false);
const remixReferenceId = ref('');
const remixTitle = ref('');
const remixBrief = ref('');
const remixChapterCount = ref(20);
const remixWordCount = ref(3000);
const remixAudienceGender = ref(3);

const genreOptions = ['玄幻', '仙侠', '都市', '悬疑', '科幻', '言情', '历史', '奇幻', '武侠', '推理', '其他'];

const parsedReferences = computed(() =>
  store.referenceProjects.filter(r => r.parseStatus === 3)
);

const canCreateBrief = computed(() =>
  briefTitle.value.trim() && briefOverview.value.trim() && briefStyle.value.trim()
);

const canUploadReference = computed(() =>
  refTitle.value.trim() && refFile.value !== null
);

const parseProgressStepCount = computed(() => store.parseReferenceSteps.length);
const { containerRef: parseProgressRef } = useAutoScroll(parseProgressStepCount);

const referenceStreamText = computed(() => {
  if (store.aiStreamText.trim()) return store.aiStreamText;
  if (!store.isParsingReference) return '';
  return store.buildReferenceParseProgressPreview();
});

const currentAiOperationLabel = computed(() => {
  const op = store.referenceAiOperation;
  if (op.startsWith('chapter_analysis:')) {
    return `章节分析 · 第 ${op.split(':')[1]} 章`;
  }
  const map: Record<string, string> = {
    splitting: '章节切割',
    cleaning: '内容清洗',
    sampling: '采样标记',
    chapter_analysis: '章节分析',
    character_merge: '人物合并',
    synthesizing: '世界观推理',
    synthesize_reference: '世界观推理',
    reference_parse: '参考库解析'
  };
  return map[op] ?? (store.isParsingReference ? '模型输出中' : '');
});

onMounted(() => {
  store.loadReferences();
  store.loadProjects();
  void store.loadReferenceJobs();
});

function onReferenceDropdown(visible: boolean) {
  if (visible) store.loadReferences();
}

async function onCreateBrief() {
  if (selectedReferenceId.value) {
    const result = await store.runCreateFromReference({
      referenceId: selectedReferenceId.value,
      creativeBrief: `【概要】${briefOverview.value}\n【风格】${briefStyle.value}`,
      newTitle: briefTitle.value,
      chapterCount: 20,
      wordCountPerChapter: 3000,
      audienceGender: briefAudienceGender.value
    });
    if (result?.novelId) emit('created', result.novelId);
    return;
  }

  const project = await store.createProjectFromBrief(
    briefTitle.value,
    briefOverview.value,
    briefStyle.value,
    briefGenre.value || undefined,
    briefAudienceGender.value
  );
  if (project) emit('created', project.id);
}

function onRefUploadChange(uploadFile: UploadFile) {
  const file = uploadFile.raw;
  if (file?.name.endsWith('.txt')) {
    refFile.value = file;
    refFileList.value = [uploadFile];
  } else {
    refFile.value = null;
    refFileList.value = [];
  }
}

function removeRefFile() {
  refFile.value = null;
  refFileList.value = [];
}

async function onUploadAndParse() {
  if (!refFile.value) return;
  const ref = await store.uploadReference(refTitle.value, refFile.value);
  if (ref) {
    store.referenceAiOperation = 'splitting';
    await store.runParseReference(ref.id);
    await store.loadReferenceDetail(ref.id);
  }
}

async function onResumeReferenceJob(jobId: string) {
  await store.resumeReferenceParse(jobId);
}

async function onDeleteReferenceJob(jobId: string) {
  await store.deleteReferenceParseJob(jobId);
}

function jobStatusLabel(status: number) {
  return ['待处理', '运行中', '已暂停', '已完成', '失败', '已取消'][status] ?? '未知';
}

function jobStatusTag(status: number): 'success' | 'warning' | 'danger' | 'info' {
  if (status === 1) return 'success';
  if (status === 2) return 'warning';
  if (status === 4) return 'danger';
  return 'info';
}

function viewReference(id: string) {
  viewingReferenceId.value = id;
  store.loadReferenceDetail(id);
  showReferenceViewer.value = true;
}

function openRemixDialog(id: string, title?: string) {
  remixReferenceId.value = id;
  remixTitle.value = title ? `二创：${title}` : '';
  remixBrief.value = '';
  showRemixDialog.value = true;
}

async function onConfirmRemix() {
  const result = await store.runCreateFromReference({
    referenceId: remixReferenceId.value,
    creativeBrief: remixBrief.value || undefined,
    newTitle: remixTitle.value || undefined,
    chapterCount: remixChapterCount.value,
    wordCountPerChapter: remixWordCount.value,
    audienceGender: remixAudienceGender.value
  });
  if (result?.novelId) {
    showRemixDialog.value = false;
    emit('created', result.novelId);
  }
}

function onReferenceRowClick(row: { id: string }) {
  viewReference(row.id);
}

function onProjectRowClick(row: { id: string }) {
  store.selectProject(row.id);
  emit('created', row.id);
}

function statusLabel(status: number) {
  return ['初始', '已解析', '已生成角色', '已生成目录', '已完成'][status] ?? '未知';
}

function parseStatusLabel(status: number) {
  const map: Record<number, string> = { 0: '待解析', 1: '切割中', 2: '分析中', 3: '已完成', [-1]: '失败' };
  return map[status] ?? '未知';
}

function parseStatusType(status: number) {
  if (status === 3) return 'success';
  if (status < 0) return 'danger';
  if (status > 0) return 'warning';
  return 'info';
}

function formatDate(value: string) {
  return new Intl.DateTimeFormat('zh-CN', {
    month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit'
  }).format(new Date(value));
}

function projectRowClass({ row }: { row: { id: string } }) {
  return store.currentProject?.id === row.id ? 'is-current-project' : '';
}
</script>

<style scoped>
.entry-tabs {
  margin-bottom: 4px;
}

.reference-ai-stream {
  margin-top: 16px;
}

.reference-jobs {
  margin-bottom: 16px;
}

.reference-job-item {
  padding: 10px 0;
  border-bottom: 1px dashed var(--color-border, rgba(216, 180, 254, 0.35));
}

.reference-job-item:last-child {
  border-bottom: none;
}

.reference-job-meta {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 6px;
  font-size: 13px;
}

.reference-job-title {
  font-weight: 500;
}

.reference-job-step {
  color: var(--color-text-muted, #888);
}

.reference-job-actions {
  display: flex;
  gap: 6px;
  margin-top: 8px;
}
</style>
