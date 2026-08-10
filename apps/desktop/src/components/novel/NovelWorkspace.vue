<template>
  <div class="novel-workspace">
    <div class="novel-bg-orb novel-bg-orb--1" aria-hidden="true" />
    <div class="novel-bg-orb novel-bg-orb--2" aria-hidden="true" />
    <div class="novel-bg-orb novel-bg-orb--3" aria-hidden="true" />

    <NovelJobPanel v-if="store.currentProject" />

    <el-steps
      :active="currentStep"
      finish-status="success"
      align-center
      class="workflow-steps"
    >
      <el-step
        v-for="(step, i) in store.workflowSteps"
        :key="step.key"
        :title="step.label"
        :status="stepStatus(i, step.done)"
        class="workflow-step-item"
        @click="navigateToStep(i)"
      />
    </el-steps>

    <div v-if="store.currentProject" class="project-header">
      <div class="project-title-group">
        <h3>{{ store.currentProject.title }}</h3>
        <el-tag size="small" type="primary">{{ store.currentStatusLabel }}</el-tag>
        <el-radio-group
          v-model="audienceGender"
          size="small"
          class="audience-group"
          @change="onAudienceChange"
        >
          <el-radio-button :value="1">男频</el-radio-button>
          <el-radio-button :value="2">女频</el-radio-button>
          <el-radio-button :value="3">通用</el-radio-button>
        </el-radio-group>
      </div>
      <el-text size="small" type="info" class="project-id">
        ID: {{ store.currentProject.id.slice(0, 8) }}...
        · 创建于 {{ formatDate(store.currentProject.createdAt) }}
      </el-text>
    </div>

    <div class="step-content novel-fade-in">
      <NovelUploader v-if="currentStep === 0" @created="onProjectCreated" />
      <NovelOutline v-else-if="currentStep === 1" @next="goToStep(2)" />
      <NovelCharacterGraph v-else-if="currentStep === 2" @next="goToStep(3)" />
      <NovelChapterList v-else-if="currentStep === 3" />
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import { useNovelStore } from '../../stores/novel';
import { normalizeAudienceGender } from '../../utils/novelEngagementPresets';
import NovelUploader from './NovelUploader.vue';
import NovelOutline from './NovelOutline.vue';
import NovelCharacterGraph from './NovelCharacterGraph.vue';
import NovelChapterList from './NovelChapterList.vue';
import NovelJobPanel from './NovelJobPanel.vue';

const store = useNovelStore();
const currentStep = ref(0);
const audienceGender = ref(3);

watch(
  () => store.currentProject?.audienceGender,
  value => {
    audienceGender.value = normalizeAudienceGender(value ?? 3);
  },
  { immediate: true }
);

async function onAudienceChange(value: string | number | boolean | undefined) {
  const project = store.currentProject;
  if (!project) return;
  const gender = normalizeAudienceGender(Number(value));
  if (gender === normalizeAudienceGender(project.audienceGender)) return;
  try {
    await store.updateProjectAudience(project.id, gender);
    ElMessage.success('受众设置已更新');
  } catch {
    audienceGender.value = normalizeAudienceGender(project.audienceGender);
  }
}

function goToStep(i: number) {
  navigateToStep(i);
}

function onProjectCreated(_id: string) {
  currentStep.value = 1;
}

function navigateToStep(i: number) {
  if (i < 0 || i > 3) return;
  const stepDone = store.workflowSteps[i]?.done;
  const isBackward = i < currentStep.value;
  const isCurrent = i === currentStep.value;
  const isNextFromCompleted =
    i === currentStep.value + 1 && store.workflowSteps[currentStep.value]?.done;
  // 项目创建后、已完成步骤、回退、或从已完成步骤进入下一步
  if (i === 0 || stepDone || isBackward || isNextFromCompleted) {
    if (!isCurrent) currentStep.value = i;
    return;
  }
  // 已有章节目录时，允许进入目录与正文创作步骤
  if (i === 3 && store.chapters.length > 0) {
    currentStep.value = i;
  }
}

function resolveInitialStep() {
  if (!store.currentProject) return 0;
  const status = store.currentProject.status;
  if (status >= 3) return 3;
  if (status >= 2) return 2;
  if (status >= 1) return 1;
  return 0;
}

function stepStatus(index: number, done: boolean) {
  if (done) return 'success';
  if (index === currentStep.value) return 'process';
  if (index > currentStep.value) return 'wait';
  return 'finish';
}

function formatDate(value: string) {
  return new Intl.DateTimeFormat('zh-CN', {
    month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit'
  }).format(new Date(value));
}

watch(() => store.currentProject?.status, (status) => {
  if (status === undefined) return;
  store.syncWorkflowFromStatus();
});

watch(
  () => store.currentProject?.id,
  (id, prevId) => {
    if (!id) {
      currentStep.value = 0;
      return;
    }
    if (id !== prevId) {
      currentStep.value = resolveInitialStep();
    }
  },
  { immediate: true }
);

watch(
  () => store.chapters.length,
  () => {
    if (!store.currentProject || currentStep.value !== 0) return;
    if (store.currentProject.status >= 3 && store.chapters.length > 0) {
      currentStep.value = resolveInitialStep();
    }
  }
);
</script>

<style scoped>
.novel-workspace {
  height: 100%;
  min-height: 0;
  display: flex;
  flex-direction: column;
  gap: 16px;
  padding: 4px 2px 12px;
  overflow: hidden;
}

.workflow-steps {
  padding: 12px 16px;
  background: var(--color-surface);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  overflow-x: auto;
}

.workflow-step-item {
  cursor: pointer;
}

.project-header {
  padding: 0 4px;
}

.project-title-group {
  display: flex;
  align-items: center;
  gap: 12px;
}

.project-title-group h3 {
  color: var(--color-text);
  margin: 0;
  font-size: 1.1rem;
}

.audience-group {
  margin-left: 4px;
}

.project-id {
  display: block;
  margin-top: 4px;
}

.step-content {
  flex: 1;
  min-height: 0;
  overflow-y: auto;
  overscroll-behavior: contain;
  scrollbar-gutter: stable;
}
</style>
