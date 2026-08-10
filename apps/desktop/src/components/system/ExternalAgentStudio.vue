<template>
  <section class="external-agent-studio module-panel">
    <el-header height="auto" class="topbar module-header">
      <el-row justify="space-between" align="middle">
        <el-col :span="18">
          <p class="eyebrow">系统 · 外部 Agent</p>
          <h2>Cursor 桥接工作台</h2>
        </el-col>
      </el-row>
    </el-header>

    <CyberCard title="提交需求" class="panel-card">
      <p class="desc">
        需求将交给本机 Python 桥接脚本：保活续杯工具，调用 Cursor Agent（或 fallback）写入固定目录文档，并返回结果地址。
      </p>
      <el-form label-width="72px">
        <el-form-item label="标题">
          <el-input v-model="title" placeholder="可选，默认截取需求前若干字" maxlength="80" />
        </el-form-item>
        <el-form-item label="需求" required>
          <el-input
            v-model="prompt"
            type="textarea"
            :rows="8"
            placeholder="描述要生成的文档内容…"
          />
        </el-form-item>
        <el-form-item>
          <CyberButton :disabled="submitting || !prompt.trim()" @click="submitJob">
            {{ submitting ? '提交中…' : '提交任务' }}
          </CyberButton>
          <CyberButton plain class="ml-8" :disabled="loading" @click="loadJobs">刷新列表</CyberButton>
        </el-form-item>
      </el-form>
    </CyberCard>

    <CyberCard title="任务列表" class="panel-card">
      <el-table v-loading="loading" :data="jobs" size="small" stripe @row-click="onRowClick">
        <el-table-column prop="title" label="标题" min-width="140" show-overflow-tooltip />
        <el-table-column label="状态" width="100">
          <template #default="{ row }">
            <el-tag :type="statusType(row.status)" size="small">{{ row.statusLabel }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="createdAt" label="创建时间" width="170">
          <template #default="{ row }">{{ formatTime(row.createdAt) }}</template>
        </el-table-column>
        <el-table-column label="操作" width="120" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click.stop="viewResult(row)">查看结果</el-button>
          </template>
        </el-table-column>
      </el-table>
      <el-empty v-if="!loading && jobs.length === 0" description="暂无任务" :image-size="48" />
    </CyberCard>

    <CyberCard v-if="activeJob" :title="`结果 · ${activeJob.title || activeJob.id}`" class="panel-card">
      <p v-if="activeJob.error" class="error-text">{{ activeJob.error }}</p>
      <p v-if="activeJob.resultUrl" class="meta">调用地址：{{ activeJob.resultUrl }}</p>
      <p v-if="activeJob.resultPath" class="meta">本地路径：{{ activeJob.resultPath }}</p>
      <div v-if="resultContent" class="markdown-body">{{ resultContent }}</div>
      <el-empty v-else-if="activeJob.status === 2" description="结果文件为空" :image-size="40" />
      <p v-else-if="activeJob.status < 2" class="meta">任务进行中，请稍候…</p>
    </CyberCard>
  </section>
</template>

<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue';
import { ElMessage } from 'element-plus';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import {
  createExternalAgentJob,
  getExternalAgentJob,
  getExternalAgentResult,
  listExternalAgentJobs,
  type ExternalAgentJob
} from '../../api/externalAgent';
import { getErrorMessage } from '../../api/http';

const prompt = ref('');
const title = ref('');
const submitting = ref(false);
const loading = ref(false);
const jobs = ref<ExternalAgentJob[]>([]);
const activeJob = ref<ExternalAgentJob | null>(null);
const resultContent = ref('');
let pollTimer: ReturnType<typeof setInterval> | null = null;

onMounted(() => {
  void loadJobs();
});

onBeforeUnmount(() => stopPoll());

function statusType(status: number) {
  if (status === 2) return 'success';
  if (status === 3) return 'danger';
  if (status === 1) return 'warning';
  return 'info';
}

function formatTime(iso: string) {
  try {
    return new Date(iso).toLocaleString();
  } catch {
    return iso;
  }
}

async function loadJobs() {
  loading.value = true;
  try {
    jobs.value = await listExternalAgentJobs(40);
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载任务失败'));
  } finally {
    loading.value = false;
  }
}

async function submitJob() {
  submitting.value = true;
  try {
    const job = await createExternalAgentJob({
      prompt: prompt.value.trim(),
      title: title.value.trim() || undefined
    });
    ElMessage.success('任务已提交');
    prompt.value = '';
    title.value = '';
    await loadJobs();
    activeJob.value = job;
    resultContent.value = '';
    startPoll(job.id);
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '提交失败'));
  } finally {
    submitting.value = false;
  }
}

function onRowClick(row: ExternalAgentJob) {
  void viewResult(row);
}

async function viewResult(row: ExternalAgentJob) {
  activeJob.value = row;
  resultContent.value = '';
  if (row.status < 2) {
    startPoll(row.id);
    return;
  }
  stopPoll();
  if (row.status === 2) {
    try {
      const res = await getExternalAgentResult(row.id);
      resultContent.value = res.content ?? '';
    } catch (e) {
      ElMessage.error(getErrorMessage(e, '读取结果失败'));
    }
  }
}

function startPoll(jobId: string) {
  stopPoll();
  pollTimer = setInterval(() => void pollOnce(jobId), 2500);
  void pollOnce(jobId);
}

function stopPoll() {
  if (pollTimer) {
    clearInterval(pollTimer);
    pollTimer = null;
  }
}

async function pollOnce(jobId: string) {
  try {
    const job = await getExternalAgentJob(jobId);
    activeJob.value = job;
    const idx = jobs.value.findIndex(j => j.id === jobId);
    if (idx >= 0) jobs.value[idx] = job;
    if (job.status >= 2) {
      stopPoll();
      await loadJobs();
      if (job.status === 2) {
        const res = await getExternalAgentResult(jobId);
        resultContent.value = res.content ?? '';
      }
    }
  } catch {
    /* ignore transient */
  }
}
</script>

<style scoped>
.external-agent-studio {
  display: flex;
  flex-direction: column;
  gap: 16px;
  height: 100%;
  min-height: 0;
  overflow: auto;
}

.desc {
  margin: 0 0 12px;
  color: var(--color-text-secondary);
  font-size: 13px;
  line-height: 1.6;
}

.ml-8 {
  margin-left: 8px;
}

.meta {
  margin: 0 0 8px;
  font-size: 12px;
  color: var(--color-text-muted);
  word-break: break-all;
}

.error-text {
  color: var(--el-color-danger);
  margin: 0 0 8px;
}

.markdown-body {
  white-space: pre-wrap;
  font-size: 14px;
  line-height: 1.7;
  padding: 12px;
  border-radius: 8px;
  background: var(--el-fill-color-light);
  max-height: 480px;
  overflow: auto;
}
</style>
