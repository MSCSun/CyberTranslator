<template>
  <CyberCard title="STEP 2 — 创作框架 & 大纲">
    <el-empty v-if="!store.currentProject" description="请先创建或选择一个小说项目。" />

    <template v-else-if="needsLegacyReferenceParse && store.currentProject.status < 1 && !store.isAnalyzing && !skippedParse">
      <p class="description">已上传范本小说。范本解析为<strong>可选</strong>步骤，可深度分析后参考其结构创作，也可跳过直接填写创作概述生成框架。</p>
      <el-timeline class="feature-list">
        <el-timeline-item>提炼小说风格与叙事结构（可选）</el-timeline-item>
        <el-timeline-item>提取故事情节与人物关系（可选）</el-timeline-item>
        <el-timeline-item>生成创作大纲（含世界观、主线、分卷）</el-timeline-item>
        <el-timeline-item>生成 SKILL 写作指南（规范与节奏）</el-timeline-item>
      </el-timeline>
      <div class="action-row">
        <CyberButton @click="startAnalysis" :disabled="store.isAnalyzing">
          {{ store.isAnalyzing ? '分析中...' : '解析范本（可选）' }}
        </CyberButton>
        <CyberButton plain @click="skippedParse = true">跳过范本解析，直接创作</CyberButton>
      </div>
      <el-alert v-if="store.error" :title="store.error" type="error" show-icon :closable="false" />
    </template>

    <template v-else-if="store.isAnalyzing || analysisSteps.length > 0">
      <el-collapse v-model="dashboardOpen">
        <el-collapse-item title="分析进度看板" name="dashboard">
          <el-timeline>
            <el-timeline-item
              v-for="(step, i) in analysisSteps"
              :key="i"
              :type="i < currentStepIndex ? 'success' : i === currentStepIndex ? 'primary' : 'info'"
              :hollow="i > currentStepIndex"
            >
              <div class="step-label">{{ stepLabel(step.step) }}</div>
              <div v-if="i === currentStepIndex" ref="stepTypewriterRef" class="typewriter-text">
                {{ stepTypewriterText }}<span v-if="stepTyping" class="cursor">|</span>
              </div>
              <div v-else-if="i < currentStepIndex" class="step-result">
                <pre>{{ step.text.slice(0, 200) }}{{ step.text.length > 200 ? '...' : '' }}</pre>
              </div>
            </el-timeline-item>
          </el-timeline>
        </el-collapse-item>
      </el-collapse>

      <div v-if="typewriterDone && store.parseResult" class="results-section">
        <el-tabs v-model="activeTab" class="result-tabs">
          <el-tab-pane label="范本解析（可选）" name="analysis">
            <div class="markdown-preview">
              <div class="markdown-body" v-html="renderMarkdown(store.parseResult?.analysisMarkdown || '未进行范本解析。可直接填写创作概述生成框架。')" />
            </div>
          </el-tab-pane>
          <el-tab-pane label="大纲" name="outline">
            <div class="markdown-preview">
              <div class="markdown-body" v-html="renderMarkdown(store.parseResult.outlineMarkdown)" />
            </div>
          </el-tab-pane>
          <el-tab-pane label="SKILL 指南" name="skill">
            <div class="markdown-preview">
              <div class="markdown-body" v-html="renderMarkdown(store.parseResult.skillMarkdown)" />
              <div class="skill-actions">
                <CyberButton plain @click="showSkillModal = true">查看完整 SKILL</CyberButton>
                <CyberButton plain @click="showSkillEditor = true">新建/替换 SKILL</CyberButton>
                <CyberButton plain @click="showSkillCombiner = true">组合 SKILL</CyberButton>
              </div>
              <el-card shadow="never" class="skill-keyword-gen">
                <template #header>从关键词生成 SKILL</template>
                <p class="hint">输入模糊想法或关键词，AI 自动扩写为完整 SKILL</p>
                <div class="keyword-row">
                  <el-input
                    v-model="keywordInput"
                    placeholder="输入关键词，如：悬疑+快节奏+多重反转"
                    @keyup.enter="generateSkillFromKeywords"
                  />
                  <CyberButton @click="generateSkillFromKeywords" :disabled="isGeneratingSkill || !keywordInput.trim()">
                    {{ isGeneratingSkill ? '生成中...' : '生成 SKILL' }}
                  </CyberButton>
                </div>
              </el-card>
            </div>
          </el-tab-pane>
        </el-tabs>

        <div class="action-row">
          <CyberButton @click="$emit('next')">确认，继续下一步</CyberButton>
        </div>
      </div>
    </template>

    <template v-else-if="store.parseResult || store.currentProject.status >= 1 || store.frameworkResult || isBriefCreate || skippedParse">
      <el-alert
        v-if="isBriefCreate"
        type="info"
        :closable="false"
        show-icon
        title="原创模式：无需范本，填写创作概述后即可生成创意框架。"
        class="remix-hint"
      />
      <el-alert
        v-else-if="skippedParse && needsLegacyReferenceParse"
        type="info"
        :closable="false"
        show-icon
        title="已跳过范本解析，将完全基于你的创作概述进行原创构思。"
        class="remix-hint"
      />
      <el-alert
        v-else-if="store.currentProject.sourceReferenceId"
        type="success"
        :closable="false"
        show-icon
        title="已基于参考库完成二创框架，可直接查看大纲与 SKILL，或继续下一步。"
        class="remix-hint"
      />

      <el-form
        v-if="!store.frameworkResult && store.currentProject.status < 3"
        label-position="top"
        class="framework-panel"
      >
        <el-form-item label="新书创作详情概述">
          <el-input
            v-model="creativeBrief"
            type="textarea"
            :rows="5"
            placeholder="输入你要创作的新书核心设定、主角、题材、卖点、禁忌、目标读者等..."
          />
        </el-form-item>
        <div class="framework-options">
          <el-form-item label="章节数">
            <el-input-number v-model="frameworkChapterCount" :min="1" :max="2000" />
          </el-form-item>
          <el-form-item label="每章最少字数">
            <el-input-number v-model="frameworkWordCount" :min="500" :step="500" />
          </el-form-item>
          <CyberButton @click="generateFramework" :disabled="store.isGeneratingChapters || !creativeBrief.trim()">
            {{ store.isGeneratingChapters ? '生成创作框架中...' : '生成新书创作框架' }}
          </CyberButton>
        </div>
      </el-form>

      <StreamConsole
        :visible="store.isGeneratingChapters && !!store.aiStreamText"
        title="AI 正在生成创作框架..."
        :text="store.aiStreamText"
        class-name="ai-stream-box"
      />

      <el-scrollbar v-if="store.workflowLogs.length" max-height="180" class="cmd-panel">
        <div v-for="(log, i) in store.workflowLogs.slice(-12)" :key="i" class="cmd-line" :class="log.level">
          <span class="cmd-time">[{{ log.at }}]</span> <span>{{ log.text }}</span>
        </div>
      </el-scrollbar>

      <el-tabs v-model="activeTab" class="result-tabs">
        <el-tab-pane label="范本解析（可选）" name="analysis">
          <div class="markdown-preview">
            <div class="markdown-body" v-html="renderMarkdown(store.parseResult?.analysisMarkdown || '未进行范本解析。可直接填写创作概述生成框架。')" />
          </div>
        </el-tab-pane>
        <el-tab-pane label="大纲" name="outline">
          <div class="markdown-preview">
            <div class="markdown-body" v-html="renderMarkdown(outlineContent)" />
          </div>
        </el-tab-pane>
        <el-tab-pane label="世界观" name="world">
          <div class="markdown-preview">
            <div class="markdown-body" v-html="renderMarkdown(store.frameworkResult?.worldbuildingMarkdown || '生成新书创作框架后可查看世界观设定。')" />
          </div>
        </el-tab-pane>
        <el-tab-pane label="角色" name="roles">
          <div class="markdown-preview">
            <div class="markdown-body" v-html="renderMarkdown(store.frameworkResult?.characterMarkdown || '生成新书创作框架后可查看角色设定。')" />
          </div>
        </el-tab-pane>
        <el-tab-pane label="SKILL 指南" name="skill">
          <div class="markdown-preview">
            <div class="markdown-body" v-html="renderMarkdown(skillContent)" />
            <div class="skill-actions">
              <CyberButton plain @click="showSkillModal = true">查看完整 SKILL</CyberButton>
              <CyberButton plain @click="showSkillEditor = true">新建/替换 SKILL</CyberButton>
              <CyberButton plain @click="showSkillCombiner = true">组合 SKILL</CyberButton>
            </div>
          </div>
        </el-tab-pane>
      </el-tabs>

      <div class="action-row">
        <CyberButton @click="$emit('next')">确认大纲，继续下一步</CyberButton>
      </div>
    </template>

    <el-dialog v-model="showSkillModal" title="SKILL 写作指南" width="700px">
      <div class="skill-body" v-html="renderMarkdown(skillContent)" />
      <template #footer>
        <CyberButton @click="showSkillModal = false">关闭</CyberButton>
      </template>
    </el-dialog>

    <el-dialog v-model="showSkillEditor" :title="isNewSkill ? '新建 SKILL' : '替换 SKILL'" width="700px">
      <el-input
        v-model="editSkillContent"
        type="textarea"
        :rows="20"
        placeholder="在此编写 SKILL 内容，支持 Markdown 格式..."
      />
      <el-alert v-if="store.error" :title="store.error" type="error" show-icon :closable="false" class="dialog-error" />
      <template #footer>
        <CyberButton plain @click="showSkillEditor = false">取消</CyberButton>
        <CyberButton @click="saveSkill">{{ isNewSkill ? '创建新 SKILL' : '替换当前 SKILL' }}</CyberButton>
      </template>
    </el-dialog>

    <el-dialog v-model="showSkillCombiner" title="组合多个 SKILL" width="600px">
      <p class="hint">将多个 SKILL 合并为一个综合写作指南。</p>
      <div v-for="(_s, i) in combineSkillsList" :key="i" class="combine-item">
        <el-input v-model="combineSkillsList[i]" type="textarea" :rows="6" :placeholder="`SKILL ${i + 1}`" />
        <el-button v-if="combineSkillsList.length > 1" size="small" text type="danger" @click="removeCombineSkill(i)">移除</el-button>
      </div>
      <CyberButton plain @click="addCombineSkill">添加另一个 SKILL</CyberButton>
      <el-alert v-if="store.error" :title="store.error" type="error" show-icon :closable="false" class="dialog-error" />
      <template #footer>
        <CyberButton plain @click="showSkillCombiner = false">取消</CyberButton>
        <CyberButton @click="runCombineSkills">组合并保存</CyberButton>
      </template>
    </el-dialog>
  </CyberCard>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue';
import { useNovelStore } from '../../stores/novel';
import { createNovelHub } from '../../api/novelHub';
import { useTypewriter } from '../../composables/useTypewriter';
import { useAutoScroll } from '../../composables/useAutoScroll';
import { getSkill, updateSkill, combineSkills, generateSkillFromKeywords as apiGenerateSkill } from '../../api/novel';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import StreamConsole from './StreamConsole.vue';

const store = useNovelStore();
const emit = defineEmits<{ next: [] }>();

const skippedParse = ref(false);

const needsLegacyReferenceParse = computed(() => {
  const p = store.currentProject;
  return !!p?.referenceFileName && !p?.sourceReferenceId;
});

const isBriefCreate = computed(() => {
  const p = store.currentProject;
  return p && !p.referenceFileName && !p.sourceReferenceId && p.status === 0;
});

watch(
  () => store.currentProject?.id,
  () => {
    skippedParse.value = false;
  }
);

// ─── Analysis dashboard state ────────────────────────────
const analysisSteps = ref<Array<{ step: string; text: string }>>([]);
const currentStepIndex = ref(0);
const dashboardOpen = ref(['dashboard']);

// Typewriter for current analysis step
const currentStepText = computed(() => analysisSteps.value[currentStepIndex.value]?.text ?? '');
const { displayed: stepTypewriterText, isTyping: stepTyping } = useTypewriter(currentStepText);
const typewriterDone = ref(false);
const { containerRef: stepTypewriterRef } = useAutoScroll(stepTypewriterText);
let isAnalyzing = false;

// ─── Tab state ──────────────────────────────────────────
const activeTab = ref<'analysis' | 'outline' | 'world' | 'roles' | 'skill'>('analysis');
const creativeBrief = ref('');
const frameworkChapterCount = ref(20);
const frameworkWordCount = ref(3000);

// ─── SKILL modal state ──────────────────────────────────
const showSkillModal = ref(false);
const showSkillEditor = ref(false);
const showSkillCombiner = ref(false);
const editSkillContent = ref('');
const isNewSkill = ref(false);
const combineSkillsList = ref<string[]>(['']);

// ─── Keyword SKILL generation ──────────────────────────
const keywordInput = ref('');
const isGeneratingSkill = ref(false);

async function generateFramework() {
  if (!creativeBrief.value.trim()) return;
  await store.runGenerateFramework(creativeBrief.value, frameworkChapterCount.value, frameworkWordCount.value);
  activeTab.value = 'outline';
}

async function generateSkillFromKeywords() {
  if (!store.currentProject || !keywordInput.value.trim() || isGeneratingSkill.value) return;
  isGeneratingSkill.value = true;
  store.error = '';
  try {
    const result = await apiGenerateSkill(store.currentProject.id, keywordInput.value);
    // Save the skill
    await store.selectProject(store.currentProject.id);
    keywordInput.value = '';
    // Show the SKILL tab
    activeTab.value = 'skill';
  } catch (e) {
    store.error = e instanceof Error ? e.message : '生成 SKILL 失败';
  } finally {
    isGeneratingSkill.value = false;
  }
}

const outlineContent = computed(() => {
  if (store.parseResult?.outlineMarkdown) return store.parseResult.outlineMarkdown;
  return '(大纲内容已保存)';
});

const skillContent = computed(() => {
  if (store.parseResult?.skillMarkdown) return store.parseResult.skillMarkdown;
  return '(写作指南已保存)';
});

function stepLabel(step: string): string {
  const map: Record<string, string> = {
    reading: '📖 读取参考小说',
    analyzing: '🔍 分析风格与结构',
    outline: '📋 生成创作大纲',
    skill: '✍️ 生成 SKILL 指南',
    splitting: '📑 章节切割',
    cleaning: '🧹 内容清洗',
    sampling: '🎯 采样标记',
    chapter_analysis: '🔍 章节分析',
    character_merge: '👥 人物合并',
    character_md: '📝 人物 MD',
    synthesizing: '🌍 世界观汇总',
    complete: '✅ 分析完成'
  };
  return map[step] ?? step;
}

async function startAnalysis() {
  if (!store.currentProject || isAnalyzing) return;
  isAnalyzing = true;

  store.isParsing = true;
  store.error = '';
  analysisSteps.value = [];
  currentStepIndex.value = 0;
  typewriterDone.value = false;
  dashboardOpen.value = ['dashboard'];

  const hub = createNovelHub();

  hub.on('AnalysisStep', (payload: { step: string; text: string }) => {
    const stepIndex = analysisSteps.value.length;
    analysisSteps.value = [...analysisSteps.value, { step: payload.step, text: payload.text }];
    currentStepIndex.value = stepIndex;
  });

  hub.on('AnalysisCompleted', async () => {
    typewriterDone.value = true;
    isAnalyzing = false;
    store.isParsing = false;

    await store.selectProject(store.currentProject!.id);
    store.workflowSteps[1].done = true;

    await hub.stop();
  });

  hub.on('AnalysisFailed', (payload: { message: string }) => {
    store.error = payload.message;
    isAnalyzing = false;
    store.isParsing = false;
    hub.stop();
  });

  try {
    await hub.start();
    await hub.invoke('AnalyzeNovel', store.currentProject.id);
  } catch (e) {
    store.error = e instanceof Error ? e.message : '连接失败';
    isAnalyzing = false;
    store.isParsing = false;
  }
}

// ─── SKILL Management ────────────────────────────────────

async function loadSkillContent() {
  if (!store.currentProject || store.currentProject.status < 1) return;
  try {
    const result = await getSkill(store.currentProject.id);
    editSkillContent.value = result.content;
  } catch { /* ignore */ }
}

async function saveSkill() {
  if (!store.currentProject || !editSkillContent.value.trim()) return;
  try {
    await updateSkill(store.currentProject.id, editSkillContent.value);
    await store.selectProject(store.currentProject.id);
    showSkillEditor.value = false;
  } catch (e) {
    store.error = e instanceof Error ? e.message : '保存 SKILL 失败';
  }
}

function addCombineSkill() {
  combineSkillsList.value.push('');
}

function removeCombineSkill(index: number) {
  combineSkillsList.value.splice(index, 1);
}

async function runCombineSkills() {
  if (!store.currentProject) return;
  const validSkills = combineSkillsList.value.filter(s => s.trim().length > 0);
  if (validSkills.length < 2) {
    store.error = '至少需要两个 SKILL 才能组合';
    return;
  }
  try {
    const result = await combineSkills(store.currentProject.id, validSkills);
    await store.selectProject(store.currentProject.id);
    showSkillCombiner.value = false;
    showSkillEditor.value = false;
    store.error = '';
  } catch (e) {
    store.error = e instanceof Error ? e.message : '组合 SKILL 失败';
  }
}

// Watch for skill editor opening
watch(showSkillEditor, (val) => {
  if (val) loadSkillContent();
});

function renderMarkdown(text: string): string {
  if (!text) return '';
  let html = text
    .replace(/^### (.+)$/gm, '<h5>$1</h5>')
    .replace(/^## (.+)$/gm, '<h4>$1</h4>')
    .replace(/^# (.+)$/gm, '<h3>$1</h3>')
    .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
    .replace(/\*(.+?)\*/g, '<em>$1</em>')
    .replace(/`(.+?)`/g, '<code>$1</code>')
    .replace(/^- (.+)$/gm, '<li>$1</li>')
    .replace(/^(\d+)\. (.+)$/gm, '<li>$1. $2</li>')
    .replace(/\n\n/g, '</p><p>')
    .replace(/\n/g, '<br>');
  return `<p>${html}</p>`;
}
</script>

<style scoped>
.feature-list {
  list-style: none;
  padding: 0;
  margin: 0 0 20px;
}

.feature-list li {
  padding: 8px 12px;
  margin-bottom: 6px;
  background: var(--color-surface-muted);
  border-left: 3px solid var(--color-border-strong);
  border-radius: 0 var(--radius-sm) var(--radius-sm) 0;
  color: var(--color-text-secondary);
}

.analysis-dashboard {
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  overflow: hidden;
  background: var(--color-surface);
  margin-bottom: 16px;
}

.dashboard-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 10px 14px;
  background: var(--color-surface-muted);
  cursor: pointer;
  user-select: none;
}

.dashboard-title { color: var(--color-text); font-weight: 600; font-size: 0.9rem; }
.dashboard-toggle { color: var(--color-text-muted); font-size: 0.8rem; }
.dashboard-body { padding: 12px 14px; max-height: 400px; overflow-y: auto; }

.analysis-step {
  display: flex;
  gap: 10px;
  padding: 8px 0;
  border-bottom: 1px solid var(--color-border);
}

.analysis-step:last-child { border-bottom: none; }

.step-icon { width: 28px; text-align: center; font-size: 1rem; flex-shrink: 0; }
.step-content { flex: 1; min-width: 0; }
.step-label { color: var(--color-text-muted); font-size: 0.85rem; margin-bottom: 4px; }
.step-active .step-label { color: var(--color-text); }
.step-done { opacity: 0.85; }
.step-done .step-label { color: var(--color-success); }

.typewriter-text {
  color: var(--color-text-secondary);
  font-size: 0.85rem;
  line-height: 1.5;
  white-space: pre-wrap;
  word-break: break-word;
  max-height: 200px;
  overflow-y: auto;
}

.cursor { animation: blink 0.8s infinite; color: var(--color-text-muted); }
@keyframes blink { 0%,100% { opacity: 1; } 50% { opacity: 0; } }

.step-result pre {
  color: var(--color-text-muted);
  font-size: 0.8rem;
  line-height: 1.4;
  white-space: pre-wrap;
  margin: 0;
  max-height: 80px;
  overflow: hidden;
}

.spinner { animation: spin 1s linear infinite; }
@keyframes spin { from { transform: rotate(0deg); } to { transform: rotate(360deg); } }

.tabs {
  display: flex;
  gap: 4px;
  margin-bottom: 12px;
  border-bottom: 1px solid var(--color-border);
}

.tab {
  background: none;
  border: none;
  color: var(--color-text-muted);
  padding: 8px 16px;
  cursor: pointer;
  font-size: 0.9rem;
  border-bottom: 2px solid transparent;
  transition: all 0.2s;
}

.tab:hover { color: var(--color-text-secondary); }
.tab.active { color: var(--color-text); border-bottom-color: var(--color-text); }

.tab-content { min-height: 200px; max-height: 400px; overflow-y: auto; margin-bottom: 12px; }

.markdown-preview {
  padding: 14px;
  background: var(--color-surface-muted);
  border-radius: var(--radius-sm);
  border: 1px solid var(--color-border);
}

.markdown-body { font-size: 0.9rem; line-height: 1.7; color: var(--color-text-secondary); }
.markdown-body :deep(h3) { color: var(--color-text); margin: 16px 0 8px; font-size: 1.1rem; }
.markdown-body :deep(h4) { color: var(--color-text-secondary); margin: 12px 0 6px; font-size: 1rem; }
.markdown-body :deep(strong) { color: var(--color-text); }
.markdown-body :deep(code) { background: var(--color-surface-muted); padding: 1px 4px; border-radius: 3px; color: var(--color-text); }
.markdown-body :deep(li) { margin-bottom: 4px; color: var(--color-text-secondary); }

.skill-actions {
  display: flex;
  gap: 8px;
  margin-top: 12px;
  padding-top: 12px;
  border-top: 1px solid var(--color-border);
}

.skill-modal { width: 700px; }
.skill-body { max-height: 50vh; overflow-y: auto; font-size: 0.9rem; line-height: 1.7; color: var(--color-text-secondary); }
.editor-modal { width: 700px; }
.combiner-modal { width: 600px; }
.combine-item { display: flex; gap: 8px; align-items: flex-start; margin-bottom: 8px; }
.combine-item textarea { flex: 1; }

.skill-keyword-gen {
  margin-top: 16px;
  padding: 14px;
  background: var(--color-surface-muted);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
}

.skill-keyword-gen h4 { color: var(--color-text); margin: 0 0 4px; font-size: 0.9rem; }
.keyword-row { display: flex; gap: 8px; }
.keyword-row .cyber-input { flex: 1; }

.framework-panel {
  padding: 14px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface-muted);
  margin-bottom: 12px;
}

.framework-input { width: 100%; }
.framework-options { display: flex; gap: 10px; align-items: center; flex-wrap: wrap; margin-top: 10px; color: var(--color-text-muted); }
.framework-options input { width: 90px; }
</style>
