<template>
  <section class="qimao-publish-panel">
    <el-alert
      type="info"
      show-icon
      :closable="false"
      class="compliance-alert"
      title="推荐：Playwright 浏览器发布"
      description="在本站选章后导出任务文件，由本地 Playwright 打开七猫页面、填入正文并点击「存草稿」。无需 API 抓包。详见 tools/qimao-browser-publish/README.md"
    />

    <div class="binding-row">
      <span class="binding-label">七猫作品：</span>
      <template v-if="binding">
        <el-tag type="success">{{ binding.qimaoBookName || binding.qimaoBookId }}</el-tag>
        <CyberButton plain @click="openBindDialog">更换绑定</CyberButton>
      </template>
      <CyberButton v-else plain @click="openBindDialog">绑定七猫作品名</CyberButton>
    </div>

    <template v-if="binding">
      <div class="chapter-select-toolbar">
        <CyberButton plain @click="selectAllPublishable">全选可发布</CyberButton>
        <CyberButton plain @click="clearSelection">清空</CyberButton>
        <span class="select-count">已选 {{ selectedChapterIds.length }} / {{ publishableChapters.length }} 章</span>
        <CyberButton
          :disabled="!selectedChapterIds.length || browserExporting"
          @click="exportBrowserPublish"
        >
          {{ browserExporting ? '准备中...' : 'Playwright 发布到草稿' }}
        </CyberButton>
      </div>

      <el-checkbox-group v-model="selectedChapterIds" class="publish-chapter-list">
        <el-checkbox
          v-for="ch in publishableChapters"
          :key="ch.id"
          :label="ch.id"
          class="publish-chapter-item"
        >
          第{{ ch.chapterNumber }}章 {{ ch.title || '未命名' }}
        </el-checkbox>
      </el-checkbox-group>
      <p v-if="!publishableChapters.length" class="muted">暂无已生成正文的章节。</p>

      <el-alert v-if="lastPublishCommand" type="success" :closable="false" class="command-hint" title="下一步：在终端执行">
        <p v-if="lastSavedFilePath" class="saved-path">载荷已保存：<code>{{ lastSavedFilePath }}</code></p>
        <pre class="command-pre">{{ lastPublishCommand }}</pre>
        <CyberButton plain size="small" @click="copyCommand">复制命令</CyberButton>
      </el-alert>

      <el-collapse class="api-collapse">
        <el-collapse-item title="实验性：API 直连发布（需抓包配置）" name="api">
          <div v-if="!credentialReady" class="credential-hint">
            <el-alert type="info" show-icon :closable="false" title="API 发布需配置七猫 Cookie（选填）；Playwright 发布无需凭证" />
          </div>
          <CyberButton
            :disabled="!selectedChapterIds.length || submitting || !credentialReady"
            @click="submitOneClickPublish"
          >
            {{ submitting ? '提交中...' : 'API 提交草稿' }}
          </CyberButton>
          <div v-if="tasks.length" class="task-section">
            <el-table :data="tasks" size="small" stripe>
              <el-table-column label="章节" width="120">
                <template #default="{ row }">第{{ row.chapterNumber }}章</template>
              </el-table-column>
              <el-table-column label="状态" width="90">
                <template #default="{ row }">{{ qimaoTaskStatusLabel(row.status) }}</template>
              </el-table-column>
              <el-table-column prop="lastError" label="错误" min-width="160" show-overflow-tooltip />
            </el-table>
          </div>
        </el-collapse-item>
      </el-collapse>
    </template>

    <el-dialog v-model="bindDialogVisible" title="绑定七猫作品（浏览器发布）" width="520px" class="novel-dialog">
      <el-alert
        type="info"
        :closable="false"
        show-icon
        title="填写与七猫后台一致的作品名称，Playwright 将在作品列表中点击该书名。"
        class="bind-hint"
      />
      <el-form label-width="100px">
        <el-form-item label="作品名称" required>
          <el-input v-model="manualBookName" :placeholder="novelTitle" />
        </el-form-item>
        <el-form-item label="作品 ID">
          <el-input v-model="manualBookId" placeholder="可选；短篇编辑页 URL 中的数字 ID" />
        </el-form-item>
      </el-form>
      <template #footer>
        <CyberButton plain @click="bindDialogVisible = false">取消</CyberButton>
        <CyberButton :disabled="bindingSaving" @click="confirmManualBind">
          {{ bindingSaving ? '保存中...' : '确认绑定' }}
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
  bindQimaoBookManual,
  exportQimaoBrowserPublish,
  getQimaoBinding,
  getQimaoCredentialStatus,
  listQimaoPublishTasks,
  qimaoTaskStatusLabel,
  submitQimaoPublish,
  type QimaoBookBindingItem,
  type QimaoCredentialStatus,
  type QimaoPublishTaskItem
} from '../../api/qimao';
import CyberButton from '../CyberButton.vue';

const props = defineProps<{
  novelId: string;
  novelTitle: string;
  profile: NovelBookProfile | null;
}>();

const credentialStatus = ref<QimaoCredentialStatus | null>(null);
const binding = ref<QimaoBookBindingItem | null>(null);
const tasks = ref<QimaoPublishTaskItem[]>([]);
const bindDialogVisible = ref(false);
const manualBookName = ref('');
const manualBookId = ref('');
const bindingSaving = ref(false);
const submitting = ref(false);
const browserExporting = ref(false);
const selectedChapterIds = ref<string[]>([]);
const lastSavedFilePath = ref('');
const lastPublishCommand = ref('');
let taskPollTimer: ReturnType<typeof setInterval> | null = null;

const credentialReady = computed(() => credentialStatus.value?.configured && !credentialStatus.value.isExpired);

const publishableChapters = computed(() =>
  (props.profile?.chapters ?? [])
    .filter(ch => ch.status >= 1)
    .sort((a, b) => a.chapterNumber - b.chapterNumber)
);

async function refreshTasks() {
  tasks.value = await listQimaoPublishTasks(props.novelId);
}

function stopTaskPolling() {
  if (taskPollTimer) {
    clearInterval(taskPollTimer);
    taskPollTimer = null;
  }
}

async function loadPanelData() {
  credentialStatus.value = await getQimaoCredentialStatus();
  binding.value = await getQimaoBinding(props.novelId);
  await refreshTasks();
  if (binding.value && !selectedChapterIds.value.length) {
    selectAllPublishable();
  }
}

function openBindDialog() {
  bindDialogVisible.value = true;
  manualBookName.value = binding.value?.qimaoBookName ?? props.novelTitle;
  manualBookId.value = binding.value?.qimaoBookId?.startsWith('manual-') ? '' : (binding.value?.qimaoBookId ?? '');
}

async function confirmManualBind() {
  if (!manualBookName.value.trim()) {
    ElMessage.warning('请填写七猫作品名称');
    return;
  }
  bindingSaving.value = true;
  try {
    binding.value = await bindQimaoBookManual(props.novelId, {
      qimaoBookName: manualBookName.value.trim(),
      qimaoBookId: manualBookId.value.trim() || undefined
    });
    bindDialogVisible.value = false;
    selectAllPublishable();
    ElMessage.success('已绑定，可使用 Playwright 发布');
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '绑定失败');
  } finally {
    bindingSaving.value = false;
  }
}

function selectAllPublishable() {
  selectedChapterIds.value = publishableChapters.value.map(ch => ch.id);
}

function clearSelection() {
  selectedChapterIds.value = [];
}

async function exportBrowserPublish() {
  if (!selectedChapterIds.value.length) {
    selectAllPublishable();
  }
  if (!selectedChapterIds.value.length) {
    ElMessage.warning('没有可发布的章节');
    return;
  }
  browserExporting.value = true;
  try {
    const result = await exportQimaoBrowserPublish(props.novelId, selectedChapterIds.value);
    lastSavedFilePath.value = result.savedFilePath;
    lastPublishCommand.value = result.publishCommand;
    ElMessage.success(`已保存发布任务到 ${result.savedFilePath}`);
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '导出失败');
  } finally {
    browserExporting.value = false;
  }
}

async function copyCommand() {
  if (!lastPublishCommand.value) return;
  try {
    await navigator.clipboard.writeText(lastPublishCommand.value);
    ElMessage.success('命令已复制');
  } catch {
    ElMessage.error('复制失败');
  }
}

async function submitOneClickPublish() {
  submitting.value = true;
  try {
    const result = await submitQimaoPublish(props.novelId, {
      chapterIds: selectedChapterIds.value,
      mode: 'draft',
      allowRepublish: true
    });
    tasks.value = await listQimaoPublishTasks(props.novelId);
    ElMessage.success(`已创建 ${result.created} 个 API 任务`);
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '提交失败');
  } finally {
    submitting.value = false;
  }
}

watch(() => props.novelId, () => { void loadPanelData(); }, { immediate: true });
onMounted(() => { void loadPanelData(); });
onUnmounted(() => stopTaskPolling());
</script>

<style scoped>
.qimao-publish-panel { margin-top: 8px; }
.compliance-alert, .credential-hint, .bind-hint { margin-bottom: 12px; }
.binding-row { display: flex; align-items: center; flex-wrap: wrap; gap: 8px; margin-bottom: 12px; }
.binding-label { font-weight: 500; }
.chapter-select-toolbar { display: flex; align-items: center; flex-wrap: wrap; gap: 8px; margin-bottom: 12px; }
.select-count { font-size: 13px; color: var(--el-text-color-secondary); }
.publish-chapter-list { display: flex; flex-direction: column; gap: 6px; max-height: 200px; overflow-y: auto; }
.publish-chapter-item { margin: 0; }
.muted { color: var(--el-text-color-secondary); font-size: 13px; }
.command-hint { margin-top: 12px; }
.command-pre { margin: 8px 0; white-space: pre-wrap; font-size: 12px; }
.saved-path { margin: 0 0 8px; font-size: 12px; color: var(--el-text-color-secondary); }
.api-collapse { margin-top: 16px; }
.task-section { margin-top: 12px; }
</style>
