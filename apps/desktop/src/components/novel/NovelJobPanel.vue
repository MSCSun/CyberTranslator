<template>
  <el-card v-if="store.activeJobs.length || store.pausedJobs.length" shadow="never" class="job-panel">
    <template #header>
      <div class="panel-header">
        <span>后台任务</span>
        <el-button link size="small" @click="store.loadJobs()">刷新</el-button>
      </div>
    </template>

    <div v-for="job in visibleJobs" :key="job.id" class="job-item">
      <div class="job-meta">
        <el-tag size="small" :type="statusTagType(job.status)">{{ statusLabel(job.status) }}</el-tag>
        <span class="job-type">{{ jobTypeLabel(job.jobType) }}</span>
        <span v-if="job.currentStep" class="job-step">{{ job.currentStep }}</span>
      </div>
      <el-progress :percentage="Math.round(job.progress)" :status="job.status === 4 ? 'exception' : undefined" />
      <StreamConsole
        v-if="job.streamText"
        :text="job.streamText"
        title="模型交互"
        :badge="jobTypeLabel(job.jobType)"
        :typewriter="job.status === 1"
        :max-height="220"
        class-name="job-stream-console"
      />
      <el-alert
        v-if="job.lastError && (job.status === 4 || job.status === 2)"
        :title="job.lastError"
        type="error"
        show-icon
        :closable="false"
        class="job-error"
      />
      <div class="job-actions">
        <CyberButton v-if="job.status === 1" plain @click="store.pauseJobViaHub(job.id)">暂停</CyberButton>
        <CyberButton v-if="job.status === 2 || job.status === 4" plain @click="store.resumeJobViaHub(job.id)">继续</CyberButton>
        <CyberButton v-if="job.status === 1 || job.status === 2" plain @click="store.cancelJobViaHub(job.id)">取消</CyberButton>
        <CyberButton v-if="canDeleteJob(job.status)" plain @click="deleteJob(job.id)">删除</CyberButton>
      </div>
    </div>
  </el-card>
</template>

<script setup lang="ts">
import { computed, watch, onMounted } from 'vue';
import { useNovelStore } from '../../stores/novel';
import CyberButton from '../CyberButton.vue';
import StreamConsole from './StreamConsole.vue';

const store = useNovelStore();

const visibleJobs = computed(() =>
  [...store.activeJobs, ...store.pausedJobs].slice(0, 8)
);

function canDeleteJob(status: number) {
  return status === 2 || status === 4 || status === 5;
}

async function deleteJob(jobId: string) {
  try {
    await store.deleteJobViaHub(jobId);
  } catch {
    /* store.error set */
  }
}

function statusLabel(status: number) {
  return ['待处理', '运行中', '已暂停', '已完成', '失败', '已取消'][status] ?? '未知';
}

function statusTagType(status: number): 'success' | 'warning' | 'danger' | 'info' {
  if (status === 1) return 'success';
  if (status === 2) return 'warning';
  if (status === 4) return 'danger';
  return 'info';
}

function jobTypeLabel(type: string) {
  const map: Record<string, string> = {
    chapter_content: '章节正文生成',
    reference_parse: '参考库解析',
    creative_framework: '创意框架',
    generate_characters: '角色生成',
    generate_volumes: '分卷规划',
    volume_chapters: '卷章目录',
    polish: '润色/一致性'
  };
  return map[type] ?? type;
}

watch(() => store.currentProject?.id, (id) => {
  if (id) store.loadJobs(id);
});

onMounted(() => {
  if (store.currentProject?.id) {
    store.loadJobs(store.currentProject.id);
  }
});
</script>

<style scoped>
.job-panel {
  border: 1px solid var(--color-border);
  background: var(--color-surface);
}

.panel-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.job-item {
  padding: 8px 0;
  border-bottom: 1px dashed var(--color-border);
}

.job-item:last-child {
  border-bottom: none;
}

.job-meta {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 6px;
  font-size: 13px;
}

.job-type {
  font-weight: 500;
}

.job-step {
  color: var(--color-text-muted);
}

.job-error {
  margin: 6px 0;
}

.job-actions {
  display: flex;
  gap: 6px;
  margin-top: 6px;
  flex-wrap: wrap;
}

.job-stream-console {
  margin: 8px 0;
}
</style>
