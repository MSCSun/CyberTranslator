<template>
  <div class="novel-workspace short-story-workspace">
    <div class="novel-bg-orb novel-bg-orb--1" aria-hidden="true" />
    <div class="novel-bg-orb novel-bg-orb--2" aria-hidden="true" />

    <NovelJobPanel v-if="store.currentProject" />

    <el-steps :active="currentStep" finish-status="success" align-center class="workflow-steps">
      <el-step title="创建信息" :status="stepStatus(0)" @click="navigateToStep(0)" />
      <el-step title="正文与润色" :status="stepStatus(1)" @click="navigateToStep(1)" />
    </el-steps>

    <div v-if="store.currentProject" class="project-header">
      <div class="project-title-group">
        <h3>{{ store.currentProject.title }}</h3>
        <el-tag size="small" type="warning">短篇</el-tag>
        <el-tag size="small" type="primary">{{ store.currentStatusLabel }}</el-tag>
      </div>
      <el-text size="small" type="info" class="project-id">
        上限 {{ store.currentProject.maxWordCount?.toLocaleString?.() ?? 10000 }} 字
      </el-text>
    </div>

    <div class="step-content novel-fade-in">
      <CyberCard v-if="currentStep === 0" title="短篇创作 · 创建信息">
        <el-form label-position="top">
          <el-form-item label="标题" required>
            <el-input v-model="form.title" placeholder="输入短篇标题..." clearable />
          </el-form-item>
          <el-form-item label="概要" required>
            <el-input
              v-model="form.overview"
              type="textarea"
              :rows="5"
              placeholder="描述故事主线、核心冲突、结局走向..."
            />
          </el-form-item>
          <el-form-item label="受众">
            <el-radio-group v-model="form.audienceGender">
              <el-radio-button :value="1">男频</el-radio-button>
              <el-radio-button :value="2">女频</el-radio-button>
              <el-radio-button :value="3">通用</el-radio-button>
            </el-radio-group>
          </el-form-item>
          <el-form-item label="题材（可选）">
            <div class="novel-genre-chips">
              <button
                v-for="g in genreOptions"
                :key="g"
                type="button"
                class="novel-genre-chip"
                :class="{ 'is-active': form.genre === g }"
                @click="form.genre = form.genre === g ? '' : g"
              >
                {{ g }}
              </button>
            </div>
          </el-form-item>
          <el-form-item label="内容标签（可选）">
            <el-select
              v-model="form.contentTags"
              multiple
              filterable
              allow-create
              default-first-option
              placeholder="如：悬疑、都市、甜宠"
              style="width: 100%"
            />
          </el-form-item>
          <el-form-item label="目标字数">
            <el-input-number v-model="form.maxWordCount" :min="1000" :max="50000" :step="1000" />
          </el-form-item>
          <el-form-item label="短篇 SKILL（可多选合并）">
            <div class="skill-row">
              <el-select
                v-model="form.skillIds"
                multiple
                filterable
                collapse-tags
                collapse-tags-tooltip
                placeholder="选择 SKILL 模板"
                style="width: 100%"
              >
                <el-option
                  v-for="skill in skills"
                  :key="skill.id"
                  :label="skill.name"
                  :value="skill.id"
                />
              </el-select>
              <CyberButton plain :disabled="!form.skillIds.length" @click="previewSkills">
                合并预览
              </CyberButton>
              <CyberButton plain @click="goSkillManagement">管理 SKILL</CyberButton>
            </div>
          </el-form-item>
        </el-form>

        <el-dialog v-model="previewVisible" title="SKILL 合并预览" width="680px" destroy-on-close>
          <pre class="skill-preview">{{ skillPreview }}</pre>
        </el-dialog>

        <el-alert v-if="store.error" :title="store.error" type="error" show-icon :closable="false" class="error-alert" />

        <div class="action-row">
          <CyberButton :disabled="!canCreate || creating" @click="onCreate">
            {{ creating ? '创建中...' : '开始创作' }}
          </CyberButton>
        </div>
      </CyberCard>

      <NovelContentViewer v-else embedded short-story-mode />
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import { createShortStory } from '../../api/novel';
import { listShortStorySkills, previewCombinedShortStorySkills, type ShortStorySkillItem } from '../../api/shortStorySkill';
import { useNovelStore } from '../../stores/novel';
import { useTranslationStore } from '../../stores/translation';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import NovelContentViewer from './NovelContentViewer.vue';
import NovelJobPanel from './NovelJobPanel.vue';

const store = useNovelStore();
const translationStore = useTranslationStore();

const currentStep = ref(0);
const creating = ref(false);
const skills = ref<ShortStorySkillItem[]>([]);
const previewVisible = ref(false);
const skillPreview = ref('');

const genreOptions = ['都市', '悬疑', '言情', '科幻', '奇幻', '历史', '现实', '脑洞'];

const form = reactive({
  title: '',
  overview: '',
  genre: '',
  audienceGender: 3,
  contentTags: [] as string[],
  skillIds: [] as string[],
  maxWordCount: 10000
});

const canCreate = computed(() => form.title.trim().length > 0 && form.overview.trim().length > 0);

function stepStatus(index: number) {
  if (index < currentStep.value) return 'success';
  if (index === currentStep.value) return 'process';
  return 'wait';
}

function navigateToStep(i: number) {
  if (i === 0) {
    currentStep.value = 0;
    return;
  }
  if (store.currentProject && store.currentProject.fictionFormat === 1) {
    currentStep.value = 1;
  }
}

async function loadSkills() {
  try {
    skills.value = await listShortStorySkills();
    if (!form.skillIds.length) {
      const defaultSkill = skills.value.find(s => s.isSystemDefault);
      if (defaultSkill) form.skillIds = [defaultSkill.id];
    }
  } catch {
    ElMessage.error('加载短篇 SKILL 失败');
  }
}

async function previewSkills() {
  try {
    skillPreview.value = await previewCombinedShortStorySkills(form.skillIds);
    previewVisible.value = true;
  } catch {
    ElMessage.error('合并预览失败');
  }
}

function goSkillManagement() {
  translationStore.activeModule = 'short-story-skills';
}

async function onCreate() {
  creating.value = true;
  store.error = '';
  try {
    const result = await createShortStory({
      title: form.title.trim(),
      overview: form.overview.trim(),
      genre: form.genre || undefined,
      audienceGender: form.audienceGender,
      contentTags: form.contentTags.length ? form.contentTags : undefined,
      skillIds: form.skillIds.length ? form.skillIds : undefined,
      maxWordCount: form.maxWordCount
    });
    await store.selectProject(result.novelId);
    currentStep.value = 1;
    ElMessage.success('短篇项目已创建，可开始生成正文');
  } catch (e) {
    store.error = e instanceof Error ? e.message : '创建短篇失败';
  } finally {
    creating.value = false;
  }
}

watch(
  () => store.currentProject?.id,
  async id => {
    if (!id || store.currentProject?.fictionFormat !== 1) return;
    if (store.currentProject.status >= 3) currentStep.value = 1;
  },
  { immediate: true }
);

onMounted(async () => {
  await loadSkills();
  if (store.currentProject?.fictionFormat === 1 && store.currentProject.status >= 3) {
    currentStep.value = 1;
  }
});
</script>

<style scoped>
.short-story-workspace {
  height: 100%;
  min-height: 0;
  display: flex;
  flex-direction: column;
  gap: 16px;
  padding: 4px 2px 12px;
  overflow: hidden;
}

.short-story-workspace .step-content {
  flex: 1;
  min-height: 0;
  overflow-y: auto;
  overscroll-behavior: contain;
  scrollbar-gutter: stable;
}

.short-story-workspace .skill-row {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.skill-preview {
  white-space: pre-wrap;
  max-height: 420px;
  overflow: auto;
  font-size: 13px;
  line-height: 1.6;
}

.action-row {
  margin-top: 16px;
}

.error-alert {
  margin-top: 12px;
}

.novel-genre-chips {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.novel-genre-chip {
  border: 1px solid var(--el-border-color);
  background: transparent;
  border-radius: 999px;
  padding: 4px 12px;
  cursor: pointer;
}

.novel-genre-chip.is-active {
  border-color: var(--el-color-primary);
  color: var(--el-color-primary);
}
</style>
