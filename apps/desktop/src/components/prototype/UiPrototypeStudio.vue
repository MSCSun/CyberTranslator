<template>
  <CreativeWorkspaceShell
    ref="shellRef"
    appearance="theme"
    eyebrow="UI 原型 · 想法工作台"
    :title="store.currentProject?.title || '输入想法开始'"
    :subtitle="workspaceSubtitle"
    :error="store.error || undefined"
    :empty="false"
    rail-label="项目"
    editor-label="想法与规划"
    :ai-visible="true"
    :ai-status="aiStatus"
    :phase="workspacePhase"
    :accent-hue="198"
  >
    <template #header-actions>
      <CyberButton plain :loading="store.projectsLoading" @click="store.loadProjects()">
        刷新列表
      </CyberButton>
      <CyberButton plain :disabled="store.generating" @click="onNewProject">新建项目</CyberButton>
    </template>

    <template #rail>
      <div v-loading="store.projectsLoading" class="proto-rail">
        <button
          v-for="p in store.projects"
          :key="p.id"
          type="button"
          class="proto-rail__item"
          :class="{ 'is-active': store.currentProject?.id === p.id }"
          @click="openProject(p.id)"
        >
          <strong>{{ p.title }}</strong>
          <span>{{ p.ideaPreview }}</span>
          <em>{{ projectStatusLabel(p.status) }} · {{ p.generationCount }} 次</em>
        </button>
        <el-empty v-if="!store.projects.length" description="暂无项目" :image-size="64" />
      </div>
    </template>

    <template #stage>
      <div class="proto-stage">
        <div class="proto-stage__toolbar">
          <div class="proto-stage__tabs">
            <button
              type="button"
              class="proto-stage__tab"
              :class="{ 'is-active': stageView === 'plan' }"
              @click="stageView = 'plan'"
            >
              页面规划
            </button>
            <button
              type="button"
              class="proto-stage__tab"
              :class="{ 'is-active': stageView === 'preview' }"
              :disabled="!store.previewDocument && !store.screens.length"
              @click="stageView = 'preview'"
            >
              机型预览
            </button>
          </div>
          <div v-if="stageView === 'plan' && canEditPlan" class="proto-stage__actions">
            <CyberButton plain size="small" :loading="savingPlan" @click="onSavePlan">
              保存规划
            </CyberButton>
          </div>
          <div v-if="stageView === 'preview'" class="proto-stage__actions">
            <div class="proto-scale">
              <span>比例</span>
              <el-slider
                v-model="previewScalePercent"
                :min="35"
                :max="120"
                :step="5"
                :show-tooltip="true"
                :format-tooltip="formatScaleTooltip"
                class="proto-scale__slider"
              />
              <em>{{ previewScalePercent }}%</em>
              <CyberButton plain size="small" @click="fitPreviewScale">适应</CyberButton>
            </div>
            <CyberButton
              v-if="store.hasIncompleteScreens"
              plain
              size="small"
              :loading="resuming"
              @click="onResumeIncomplete"
            >
              继续未完成
            </CyberButton>
            <CyberButton plain size="small" :disabled="!store.previewDocument" @click="replayOutline">
              重播勾勒
            </CyberButton>
            <CyberButton
              plain
              size="small"
              :disabled="!store.previewDocument"
              @click="inspectMode = !inspectMode"
            >
              {{ inspectMode ? '检查中' : '检查 CSS' }}
            </CyberButton>
          </div>
        </div>

        <!-- 规划：思维导图 + 确认问答 -->
        <div v-if="stageView === 'plan'" class="proto-plan">
          <div class="proto-plan__map">
            <PrototypeMindMap
              ref="mindMapRef"
              :plan="displayPlan"
              :revision="planRevision"
              :editable="canEditPlan"
              @change="onPlanDraftChange"
            />
            <el-empty
              v-if="!displayPlan?.pages?.length"
              class="proto-plan__empty"
              description="输入想法后先规划页面，再批量生成"
            />
          </div>

          <aside v-if="store.awaitingConfirm || displayPlan?.pages?.length" class="proto-plan__side">
            <div class="proto-plan__side-head">
              <h4>{{ displayPlan?.appName || '页面清单' }}</h4>
              <CyberButton
                v-if="canEditPlan"
                plain
                size="small"
                :loading="savingPlan"
                @click="onSavePlan"
              >
                保存
              </CyberButton>
            </div>
            <p v-if="displayPlan?.summary" class="proto-plan__summary">{{ displayPlan.summary }}</p>
            <p v-if="canEditPlan" class="proto-plan__edit-hint">
              可在导图中增删改页面节点，保存后会更新解析说明，并按节点增减待生成页面
            </p>
            <ul class="proto-plan__pages">
              <li v-for="page in displayPlan?.pages ?? []" :key="page.key">
                <strong>{{ page.title }}</strong>
                <span>{{ page.description }}</span>
              </li>
            </ul>

            <template v-if="store.awaitingConfirm">
              <div
                v-for="q in pendingQuestions"
                :key="q.id"
                class="proto-plan__q"
              >
                <label>{{ q.prompt }}</label>
                <el-radio-group v-if="q.options?.length" v-model="answers[q.id]">
                  <el-radio v-for="opt in q.options" :key="opt" :value="opt">{{ opt }}</el-radio>
                </el-radio-group>
                <el-input v-else v-model="answers[q.id]" placeholder="请输入你的选择" />
              </div>
              <el-input
                v-model="extraNote"
                type="textarea"
                :rows="2"
                placeholder="补充说明（可选）"
                class="proto-plan__note"
              />
              <div class="proto-plan__actions">
                <CyberButton plain :disabled="confirming || savingPlan" @click="onRejectPlan">
                  取消
                </CyberButton>
                <CyberButton
                  :loading="confirming"
                  :disabled="savingPlan"
                  @click="onApprovePlan"
                >
                  同意并批量生成
                </CyberButton>
              </div>
            </template>
          </aside>
        </div>

        <!-- 预览：居中 iPhone 15 -->
        <div v-else class="proto-preview">
          <div v-if="store.screens.length" class="proto-preview__screens">
            <button
              v-for="s in store.screens"
              :key="s.key"
              type="button"
              class="proto-preview__screen-btn"
              :class="{
                'is-active': store.activeScreenKey === s.key,
                'is-ready': store.isScreenReady(s),
                'is-pending': !store.isScreenReady(s) && s.status !== 'failed' && s.status !== 'running',
                'is-running': s.status === 'running',
                'is-failed': s.status === 'failed'
              }"
              :title="screenTabTitle(s)"
              :disabled="resuming"
              @click="onScreenTabClick(s)"
            >
              {{ s.title }}
              <span v-if="!store.isScreenReady(s)" class="proto-preview__screen-badge">
                {{ screenBadge(s) }}
              </span>
            </button>
          </div>
          <p v-if="store.hasIncompleteScreens" class="proto-preview__resume-hint">
            生成中断时，可点击未完成页面，从该页继续生成
          </p>

          <div ref="previewStageRef" class="proto-preview__stage">
            <div v-if="frameSrcdoc" class="iphone15-mount">
              <div class="iphone15-inner" :style="iphoneInnerStyle">
                <div
                  class="iphone15__frame"
                  :class="{ 'is-clickable': !!screenDescription }"
                  title="点击机框查看设计说明"
                  @click="onBezelClick"
                >
                  <div class="iphone15__dynamic-island" aria-hidden="true" />
                  <div class="iphone15__screen" @click.stop>
                    <iframe
                      :key="previewIframeKey"
                      ref="iframeRef"
                      class="iphone15__iframe"
                      title="UI 原型预览"
                      sandbox="allow-scripts allow-same-origin"
                      :srcdoc="frameSrcdoc"
                    />
                  </div>
                  <div class="iphone15__home-indicator" aria-hidden="true" />
                </div>
              </div>
            </div>
            <p v-if="frameSrcdoc" class="iphone15__caption">
              iPhone 15 · 393×852 · {{ previewScalePercent }}%
              <template v-if="screenDescription"> · 点击机框查看设计说明</template>
            </p>
            <el-empty
              v-else-if="store.previewDocument"
              description="预览 HTML 解析失败，可尝试重新生成或切换历史记录"
            />
            <el-empty v-else description="确认规划并生成后，将在此预览" />
          </div>

          <el-drawer
            v-model="descDrawerOpen"
            title="界面设计解析"
            direction="rtl"
            size="380px"
            append-to-body
          >
            <div class="proto-desc-drawer">
              <pre class="proto-desc-drawer__body">{{ screenDescription || '暂无设计说明' }}</pre>
            </div>
          </el-drawer>

          <aside v-if="inspected" class="proto-inspect">
            <div class="proto-inspect__head">
              <strong>{{ inspected.tagName }}</strong>
              <code v-if="inspected.selector">{{ inspected.selector }}</code>
              <CyberButton plain size="small" @click="inspected = null">关闭</CyberButton>
            </div>
            <p v-if="inspected.className" class="proto-inspect__meta">class: {{ inspected.className }}</p>
            <div class="proto-inspect__grid">
              <div v-for="row in inspected.computed" :key="row.name" class="proto-inspect__row">
                <span>{{ row.name }}</span>
                <code>{{ row.value }}</code>
              </div>
            </div>
            <CyberButton plain size="small" class="proto-inspect__copy" @click="copyInspectCss">
              复制 CSS 片段
            </CyberButton>
          </aside>
        </div>
      </div>
    </template>

    <template #editor>
      <div class="proto-editor">
        <el-form label-position="top">
          <el-form-item label="项目标题（可选）">
            <el-input v-model="draftTitle" maxlength="80" placeholder="默认取想法前几字" />
          </el-form-item>
          <el-form-item label="想法描述">
            <el-input
              v-model="draftIdea"
              type="textarea"
              :rows="5"
              placeholder="例如：帮我生成超市购物的 App UI，要有首页、分类、搜索、购物车、订单…"
            />
          </el-form-item>
          <el-form-item label="UI SKILL">
            <div class="proto-editor__skill-row">
              <el-select
                v-model="selectedSkillId"
                placeholder="选择视觉规范模板"
                filterable
                style="flex: 1; min-width: 0"
                :loading="skillsLoading"
              >
                <el-option
                  v-for="s in skills"
                  :key="s.id"
                  :label="s.isSystemDefault ? `${s.name}（默认）` : s.name"
                  :value="s.id"
                />
              </el-select>
              <CyberButton
                plain
                size="small"
                :loading="aiSkillGenerating"
                :disabled="store.generating"
                @click="openAiSkillDialog"
              >
                AI 生成
              </CyberButton>
            </div>
            <p class="proto-editor__skill-hint">
              用 AI 根据想法生成设计规范，或到「UI SKILL」管理模板
            </p>
          </el-form-item>
        </el-form>
        <div class="proto-editor__actions">
          <CyberButton
            :loading="store.generating"
            :disabled="!draftIdea.trim()"
            @click="onGenerateSuite"
          >
            {{ store.currentProject ? '重新规划套装' : '规划并生成套装' }}
          </CyberButton>
          <CyberButton
            plain
            :loading="store.generating"
            :disabled="!draftIdea.trim()"
            @click="onGenerateSingle"
          >
            仅生成单页
          </CyberButton>
          <CyberButton plain :disabled="!store.currentProject || store.generating" @click="onSaveIdea">
            保存想法
          </CyberButton>
          <CyberButton
            plain
            danger
            :disabled="!store.currentProject || store.generating"
            @click="onDeleteProject"
          >
            删除项目
          </CyberButton>
        </div>

        <div v-if="store.analysisText" class="proto-analysis">
          <h4>解析说明</h4>
          <p>{{ store.analysisText }}</p>
        </div>

        <div v-if="store.currentProject?.generations?.length" class="proto-gens">
          <h4>历史生成</h4>
          <button
            v-for="g in store.currentProject.generations"
            :key="g.id"
            type="button"
            class="proto-gens__item"
            :class="{ 'is-active': store.currentGeneration?.id === g.id }"
            @click="onSelectGeneration(g.id)"
          >
            <span>{{ formatTime(g.createdAt) }}</span>
            <em>{{ generationStatusLabel(g.status) }}</em>
            <small>{{ g.mode === 'single' ? '单页' : '套装' }} · {{ g.modelName || '' }}</small>
          </button>
        </div>
      </div>
    </template>

    <template #ai-badge>
      <el-tag size="small" effect="plain">过程</el-tag>
    </template>

    <template #ai>
      <div class="proto-ai">
        <el-progress
          v-if="store.activeGeneration || store.awaitingConfirm"
          :percentage="Math.round((store.activeGeneration?.progress || store.currentGeneration?.progress || 0) * 100)"
          :status="store.awaitingConfirm ? 'warning' : store.generating ? undefined : 'success'"
        />
        <p v-if="store.activeGeneration?.currentStep || store.currentGeneration?.currentStep" class="proto-ai__step">
          {{ store.activeGeneration?.currentStep || store.currentGeneration?.currentStep }}
        </p>
        <div class="proto-ai__log">
          <div
            v-for="evt in displayEvents"
            :key="evt.id"
            class="proto-ai__line"
            :class="`is-${evt.kind}`"
          >
            <span class="proto-ai__kind">{{ evt.kind }}</span>
            <pre>{{ evt.message }}</pre>
          </div>
          <pre v-if="store.streamBuffer" class="proto-ai__stream">{{ store.streamBuffer }}</pre>
        </div>
      </div>
    </template>
  </CreativeWorkspaceShell>

  <el-dialog
    v-model="aiSkillDialogVisible"
    title="AI 生成 UI SKILL"
    width="560px"
    destroy-on-close
    append-to-body
  >
    <el-form label-position="top">
      <el-form-item label="描述你想要的 UI 风格 / 规范">
        <el-input
          v-model="aiSkillHint"
          type="textarea"
          :rows="5"
          placeholder="例如：电商极简风，大图商品卡，青绿主色，圆角卡片，信息密度适中；或直接沿用上方的产品想法"
        />
      </el-form-item>
      <el-checkbox v-model="aiSkillUseIdea">用当前「想法描述」作为参考</el-checkbox>
    </el-form>
    <template #footer>
      <CyberButton plain @click="aiSkillDialogVisible = false">取消</CyberButton>
      <CyberButton :loading="aiSkillGenerating" @click="runAiSkillGenerate">
        {{ aiSkillGenerating ? '生成中…' : '生成并选用' }}
      </CyberButton>
    </template>
  </el-dialog>
</template>

<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, reactive, ref, watch } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import CreativeWorkspaceShell from '../workspace/CreativeWorkspaceShell.vue';
import CyberButton from '../CyberButton.vue';
import PrototypeMindMap from './PrototypeMindMap.vue';
import {
  generationStatusLabel,
  projectStatusLabel,
  PrototypeGenerationMode,
  PrototypeGenerationStatus,
  type PrototypeEventItem,
  type PrototypeGenerationDetail,
  type PrototypeGenerationSummary,
  type PrototypePlanDocument,
  type PrototypeScreenItem
} from '../../api/prototype';
import { getSharedPrototypeHub, stopSharedPrototypeHub } from '../../api/prototypeHub';
import {
  createPrototypeSkill,
  generatePrototypeSkillFromHint,
  listPrototypeSkills,
  type PrototypeSkillItem
} from '../../api/prototypeSkill';
import { getErrorMessage } from '../../api/http';
import { usePrototypeStore } from '../../stores/prototype';
import { buildPreviewSrcdoc, splitPrototypeDocument, type InspectPayload } from './prototypePreviewBridge';

/** iPhone 15 逻辑分辨率（屏幕）+ 机框外沿 */
const IPHONE_W = 393;
const IPHONE_H = 852;
const FRAME_PAD = 24; // 左右/上下边框合计近似
const FRAME_W = IPHONE_W + FRAME_PAD;
const FRAME_H = IPHONE_H + FRAME_PAD;
const SCALE_STORAGE_KEY = 'prototype.previewScalePercent';

const store = usePrototypeStore();
const shellRef = ref<InstanceType<typeof CreativeWorkspaceShell> | null>(null);
const iframeRef = ref<HTMLIFrameElement | null>(null);
const previewStageRef = ref<HTMLElement | null>(null);
const mindMapRef = ref<InstanceType<typeof PrototypeMindMap> | null>(null);

const draftIdea = ref('');
const draftTitle = ref('');
const inspectMode = ref(false);
const inspected = ref<InspectPayload | null>(null);
const outlineNonce = ref(0);
const stageView = ref<'plan' | 'preview'>('plan');
const confirming = ref(false);
const resuming = ref(false);
const savingPlan = ref(false);
const planRevision = ref(0);
const draftPlan = ref<PrototypePlanDocument | null>(null);
const extraNote = ref('');
const skills = ref<PrototypeSkillItem[]>([]);
const skillsLoading = ref(false);
const selectedSkillId = ref<string | null>(null);
const aiSkillDialogVisible = ref(false);
const aiSkillHint = ref('');
const aiSkillUseIdea = ref(true);
const aiSkillGenerating = ref(false);
const answers = reactive<Record<string, string>>({});
const previewScalePercent = ref(55);
const descDrawerOpen = ref(false);

const splitPreview = computed(() => splitPrototypeDocument(store.previewDocument || ''));

const frameSrcdoc = computed(() => {
  const raw = store.previewDocument?.trim() || '';
  if (!raw) return '';
  const html = splitPreview.value.html?.trim() || raw;
  return buildPreviewSrcdoc(html, {
    playOutline: true,
    outlineNonce: outlineNonce.value,
    inspectEnabled: inspectMode.value
  });
});

/** 机框抽屉：优先用从文档切开的结尾描述，否则用分析说明 */
const screenDescription = computed(() => {
  const fromDoc = splitPreview.value.description?.trim() || '';
  if (fromDoc) return fromDoc;
  return store.analysisText?.trim() || '';
});

const previewScale = computed(() => previewScalePercent.value / 100);

const previewIframeKey = computed(
  () => `${store.activeScreenKey || 'main'}-${outlineNonce.value}-${inspectMode.value ? 1 : 0}`
);

/** 用 zoom 缩放（同时缩小占位），避免 transform 导致 iframe 空白 */
const iphoneInnerStyle = computed(() => ({
  zoom: String(previewScale.value)
}));

const pendingQuestions = computed(() =>
  (store.plan?.questions ?? []).filter(q => !q.answer?.trim())
);

const canEditPlan = computed(() => {
  if (!store.plan?.pages?.length || store.generating) return false;
  const status = store.currentGeneration?.status;
  return (
    status === PrototypeGenerationStatus.AwaitingConfirm ||
    status === PrototypeGenerationStatus.Failed ||
    status === PrototypeGenerationStatus.Completed
  );
});

const displayPlan = computed(() => draftPlan.value ?? store.plan);

function onPlanDraftChange(plan: PrototypePlanDocument) {
  draftPlan.value = plan;
}

watch(
  () => store.currentGeneration?.planJson,
  () => {
    draftPlan.value = null;
  }
);

const workspaceSubtitle = computed(() => {
  if (store.awaitingConfirm) return '请确认页面规划与问题后，再批量生成';
  if (store.generating) return '正在规划或生成页面…';
  if (store.previewDocument) return '可切换页面、勾勒动画与 CSS 检查';
  return '先规划页面清单，确认后批量生成整套 UI';
});

const workspacePhase = computed(() => {
  if (store.generating) return 'generating' as const;
  if (store.previewDocument) return 'preview' as const;
  if (store.awaitingConfirm) return 'focus' as const;
  return 'idle' as const;
});

const aiStatus = computed(() => {
  if (store.awaitingConfirm) return '待你确认规划';
  if (store.generating) return store.activeGeneration?.currentStep || '生成中…';
  if (store.currentGeneration?.status === 2) return '已完成';
  if (store.currentGeneration?.status === 3) return '失败';
  return '待命';
});

const displayEvents = computed(() => store.liveEvents.filter(e => e.kind !== 'chunk'));

function onBezelClick() {
  if (!screenDescription.value) {
    ElMessage.info('当前页面暂无设计说明');
    return;
  }
  descDrawerOpen.value = true;
}

function formatScaleTooltip(v: number) {
  return `${v}%`;
}

function formatTime(iso: string) {
  try {
    return new Date(iso).toLocaleString();
  } catch {
    return iso;
  }
}

function fitPreviewScale() {
  const el = previewStageRef.value;
  if (!el) {
    previewScalePercent.value = 55;
    return;
  }
  const pad = 32;
  const availW = Math.max(200, el.clientWidth - pad);
  const availH = Math.max(240, el.clientHeight - pad - 28);
  const scale = Math.min(availW / FRAME_W, availH / FRAME_H, 1);
  previewScalePercent.value = Math.max(35, Math.min(120, Math.round((scale * 100) / 5) * 5));
}

function loadSavedScale() {
  try {
    const raw = localStorage.getItem(SCALE_STORAGE_KEY);
    const n = raw ? Number(raw) : NaN;
    if (!Number.isNaN(n) && n >= 35 && n <= 120) {
      previewScalePercent.value = n;
      return true;
    }
  } catch {
    /* ignore */
  }
  return false;
}

async function openProject(id: string) {
  await store.openProject(id);
  syncDraftFromProject();
  inspected.value = null;
  stageView.value = store.previewDocument ? 'preview' : 'plan';
  hydrateAnswers();
}

function syncDraftFromProject() {
  draftIdea.value = store.currentProject?.idea ?? '';
  draftTitle.value = store.currentProject?.title ?? '';
}

function hydrateAnswers() {
  extraNote.value = store.plan?.extraNote ?? '';
  for (const q of store.plan?.questions ?? []) {
    if (q.id) answers[q.id] = q.answer ?? '';
  }
}

function onNewProject() {
  store.resetWorkspace();
  draftIdea.value = '';
  draftTitle.value = '';
  inspected.value = null;
  stageView.value = 'plan';
  extraNote.value = '';
  Object.keys(answers).forEach(k => delete answers[k]);
}

async function onSaveIdea() {
  if (!store.currentProject) return;
  try {
    await store.saveIdea(draftIdea.value, draftTitle.value || undefined);
    ElMessage.success('已保存');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存失败'));
  }
}

async function onDeleteProject() {
  if (!store.currentProject) return;
  try {
    await ElMessageBox.confirm('确定删除该项目及全部生成记录？', '删除确认', { type: 'warning' });
    await store.removeProject(store.currentProject.id);
    onNewProject();
    ElMessage.success('已删除');
  } catch {
    /* cancelled */
  }
}

async function ensureProject() {
  const idea = draftIdea.value.trim();
  if (!idea) {
    ElMessage.warning('请输入想法描述');
    return false;
  }
  store.clearError();
  inspected.value = null;
  if (!store.currentProject) {
    await store.createProject(idea, draftTitle.value.trim() || undefined);
    syncDraftFromProject();
  }
  return true;
}

async function loadSkills() {
  skillsLoading.value = true;
  try {
    skills.value = await listPrototypeSkills();
    if (!selectedSkillId.value && skills.value.length) {
      const preferred = skills.value.find(s => s.isSystemDefault) ?? skills.value[0];
      selectedSkillId.value = preferred.id;
    }
  } catch (e) {
    console.warn('load prototype skills failed', e);
  } finally {
    skillsLoading.value = false;
  }
}

function openAiSkillDialog() {
  aiSkillUseIdea.value = !!draftIdea.value.trim();
  aiSkillHint.value = draftIdea.value.trim()
    ? `根据以下产品想法，提炼一套可复用的移动端 UI 设计 SKILL（视觉规范、组件气质、HTML 输出约束）：\n${draftIdea.value.trim()}`
    : '';
  aiSkillDialogVisible.value = true;
}

async function runAiSkillGenerate() {
  let hint = aiSkillHint.value.trim();
  if (aiSkillUseIdea.value && draftIdea.value.trim() && !hint.includes(draftIdea.value.trim())) {
    hint = hint
      ? `${hint}\n\n产品想法参考：\n${draftIdea.value.trim()}`
      : `根据以下产品想法，提炼一套可复用的移动端 UI 设计 SKILL：\n${draftIdea.value.trim()}`;
  }
  if (!hint) {
    ElMessage.warning('请描述 UI 风格，或勾选使用当前想法');
    return;
  }

  aiSkillGenerating.value = true;
  try {
    const draft = await generatePrototypeSkillFromHint(hint);
    const saved = await createPrototypeSkill({
      name: draft.name,
      content: draft.content,
      tags: draft.tags
    });
    await loadSkills();
    selectedSkillId.value = saved.id;
    aiSkillDialogVisible.value = false;
    ElMessage.success(`已生成并选用「${saved.name}」，可直接开始规划/生成`);
  } catch (e) {
    ElMessage.error(getErrorMessage(e, 'AI 生成 SKILL 失败，请确认已配置 UI 原型模型且有 SKILL 管理权限'));
  } finally {
    aiSkillGenerating.value = false;
  }
}

async function onGenerateSuite() {
  if (!(await ensureProject())) return;
  stageView.value = 'plan';
  shellRef.value?.openAiDrawer?.();
  try {
    await store.startGenerate(
      draftIdea.value.trim(),
      PrototypeGenerationMode.Suite,
      selectedSkillId.value
    );
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '启动规划失败'));
  }
}

async function onGenerateSingle() {
  if (!(await ensureProject())) return;
  stageView.value = 'preview';
  shellRef.value?.openAiDrawer?.();
  try {
    await store.startGenerate(
      draftIdea.value.trim(),
      PrototypeGenerationMode.Single,
      selectedSkillId.value
    );
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '生成失败'));
  }
}

async function onSelectGeneration(id: string) {
  await store.selectGeneration(id);
  hydrateAnswers();
  stageView.value = store.awaitingConfirm || !store.previewDocument ? 'plan' : 'preview';
}

async function onApprovePlan() {
  for (const q of pendingQuestions.value) {
    if (!answers[q.id]?.trim()) {
      ElMessage.warning(`请先回答：${q.prompt}`);
      return;
    }
  }
  // 同意前若有未保存的导图修改，先保存
  if (canEditPlan.value && (draftPlan.value || mindMapRef.value)) {
    try {
      await onSavePlan(true);
    } catch {
      return;
    }
  }
  confirming.value = true;
  try {
    await store.confirmPlan({
      approved: true,
      answers: Object.entries(answers)
        .filter(([, v]) => v?.trim())
        .map(([questionId, answer]) => ({ questionId, answer: answer.trim() })),
      extraNote: extraNote.value.trim() || undefined
    });
    stageView.value = 'preview';
    ElMessage.success('已开始批量生成页面');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '确认失败'));
  } finally {
    confirming.value = false;
  }
}

async function onSavePlan(silent: boolean | Event = false) {
  const isSilent = silent === true;
  if (!canEditPlan.value) {
    if (!isSilent) ElMessage.info('当前状态不可编辑规划');
    return;
  }
  const extracted = mindMapRef.value?.extractPlan?.() ?? draftPlan.value ?? store.plan;
  if (!extracted?.pages?.length) {
    ElMessage.warning('请至少保留一个页面节点');
    return;
  }
  savingPlan.value = true;
  try {
    await store.savePlan({
      ...extracted,
      extraNote: extraNote.value.trim() || extracted.extraNote
    });
    draftPlan.value = null;
    planRevision.value += 1;
    if (!isSilent) ElMessage.success('规划已保存，解析说明与待生成页面已同步');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存规划失败'));
    throw e;
  } finally {
    savingPlan.value = false;
  }
}

async function onRejectPlan() {
  confirming.value = true;
  try {
    await store.confirmPlan({ approved: false });
    ElMessage.info('已取消本次规划');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '取消失败'));
  } finally {
    confirming.value = false;
  }
}

function screenBadge(s: PrototypeScreenItem) {
  if (s.status === 'running') return '生成中';
  if (s.status === 'failed') return '失败·续';
  return '待生成';
}

function screenTabTitle(s: PrototypeScreenItem) {
  if (store.isScreenReady(s)) return `查看「${s.title}」`;
  if (s.status === 'running') return `「${s.title}」正在生成，点击可中断并从该页重试`;
  return `从「${s.title}」继续生成该页及后续页面`;
}

async function onScreenTabClick(s: PrototypeScreenItem) {
  if (store.isScreenReady(s)) {
    store.setActiveScreen(s.key);
    return;
  }
  await resumeFromKey(s.key, s.title);
}

async function onResumeIncomplete() {
  const next = store.screens.find(s => !store.isScreenReady(s));
  if (!next) {
    ElMessage.info('没有未完成的页面');
    return;
  }
  await resumeFromKey(next.key, next.title);
}

async function resumeFromKey(key: string, title: string) {
  if (resuming.value) return;
  const interrupting = store.generating;
  try {
    await ElMessageBox.confirm(
      interrupting
        ? `将中断当前生成，并从「${title}」开始重新生成该页及后续页面。是否继续？`
        : `从「${title}」开始生成该页及后续未完成页面？已完成的页面会保留。`,
      '继续生成',
      {
        type: interrupting ? 'warning' : 'info',
        confirmButtonText: '开始生成',
        cancelButtonText: '取消'
      }
    );
  } catch {
    return;
  }

  resuming.value = true;
  try {
    await store.resumeFromScreen(key);
    stageView.value = 'preview';
    ElMessage.success(`已从「${title}」继续生成`);
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '继续生成失败'));
  } finally {
    resuming.value = false;
  }
}

function replayOutline() {
  outlineNonce.value += 1;
}

function onWindowMessage(event: MessageEvent) {
  const data = event.data;
  if (!data || typeof data !== 'object') return;
  if (data.source !== 'ui-prototype-bridge') return;
  if (data.type === 'inspect' && data.payload) {
    inspected.value = data.payload as InspectPayload;
  }
}

async function copyInspectCss() {
  if (!inspected.value) return;
  const lines = inspected.value.computed.map(r => `  ${r.name}: ${r.value};`);
  const selector = inspected.value.selector || inspected.value.tagName.toLowerCase();
  const text = `${selector} {\n${lines.join('\n')}\n}`;
  try {
    await navigator.clipboard.writeText(text);
    ElMessage.success('已复制');
  } catch {
    ElMessage.error('复制失败');
  }
}

watch(previewScalePercent, v => {
  try {
    localStorage.setItem(SCALE_STORAGE_KEY, String(v));
  } catch {
    /* ignore */
  }
});

watch(stageView, async v => {
  if (v === 'preview') {
    await nextTick();
    if (!loadSavedScale()) fitPreviewScale();
  }
});

watch(
  () => store.previewDocument,
  async doc => {
    if (doc?.trim() && !store.awaitingConfirm) {
      stageView.value = 'preview';
      await nextTick();
      fitPreviewScale();
    }
  }
);

watch(frameSrcdoc, async doc => {
  if (!doc || stageView.value !== 'preview') return;
  await nextTick();
  fitPreviewScale();
});

async function bindHub() {
  const connection = await getSharedPrototypeHub();
  connection.off('PrototypeStarted');
  connection.off('PrototypeEvent');
  connection.off('PrototypePlanReady');
  connection.off('PrototypeScreenProgress');
  connection.off('PrototypeCompleted');
  connection.off('PrototypeFailed');

  connection.on('PrototypeStarted', (summary: PrototypeGenerationSummary) => {
    store.onGenerationStarted(summary);
    shellRef.value?.openAiDrawer?.();
  });

  connection.on(
    'PrototypeEvent',
    (payload: { generationId?: string; event?: PrototypeEventItem }) => {
      if (!payload?.generationId || !payload.event) return;
      store.onGenerationEvent(payload.generationId, payload.event);
      nextTick(() => shellRef.value?.scrollAiToBottom?.());
    }
  );

  connection.on('PrototypePlanReady', async (detail: PrototypeGenerationDetail) => {
    await store.onPlanReady(detail);
    hydrateAnswers();
    stageView.value = 'plan';
    ElMessage.success('页面规划已就绪，请确认后生成');
  });

  connection.on(
    'PrototypeScreenProgress',
    async (msg: { generationId?: string; payload?: Record<string, unknown> }) => {
      if (!msg?.generationId || !msg.payload) return;
      await store.onScreenProgress(msg.generationId, msg.payload as {
        key?: string;
        title?: string;
        index?: number;
        total?: number;
        status?: string;
      });
      stageView.value = 'preview';
    }
  );

  connection.on('PrototypeCompleted', async (detail: PrototypeGenerationDetail) => {
    await store.onGenerationCompleted(detail);
    stageView.value = 'preview';
    outlineNonce.value += 1;
    ElMessage.success('原型生成完成');
  });

  connection.on(
    'PrototypeFailed',
    (payload: { generationId?: string; message?: string }) => {
      if (!payload?.generationId) return;
      store.onGenerationFailed(payload.generationId, payload.message || '生成失败');
      ElMessage.error(payload.message || '生成失败');
    }
  );
}

watch(
  () => store.currentProject?.id,
  () => syncDraftFromProject()
);

watch(
  () => store.awaitingConfirm,
  v => {
    if (v) {
      stageView.value = 'plan';
      hydrateAnswers();
    }
  }
);

let previewStageObserver: ResizeObserver | null = null;

watch(
  [stageView, previewStageRef],
  async ([view, el]) => {
    previewStageObserver?.disconnect();
    previewStageObserver = null;
    if (view !== 'preview' || !el || typeof ResizeObserver === 'undefined') return;
    previewStageObserver = new ResizeObserver(() => fitPreviewScale());
    previewStageObserver.observe(el);
    await nextTick();
    fitPreviewScale();
  },
  { flush: 'post' }
);

onMounted(async () => {
  window.addEventListener('message', onWindowMessage);
  const hasSaved = loadSavedScale();
  await Promise.all([store.loadProjects(), loadSkills()]);
  await nextTick();
  if (!hasSaved && stageView.value === 'preview') fitPreviewScale();
  try {
    await bindHub();
  } catch (e) {
    console.warn('Prototype hub connect failed', e);
  }
});

onUnmounted(() => {
  previewStageObserver?.disconnect();
  previewStageObserver = null;
  window.removeEventListener('message', onWindowMessage);
  void stopSharedPrototypeHub();
});
</script>

<style scoped>
.proto-rail {
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 4px 0 12px;
}

.proto-rail__item {
  display: flex;
  flex-direction: column;
  gap: 4px;
  text-align: left;
  padding: 10px 12px;
  border: 1px solid color-mix(in srgb, var(--el-border-color) 80%, transparent);
  border-radius: 10px;
  background: color-mix(in srgb, var(--el-bg-color) 92%, var(--el-color-primary) 8%);
  cursor: pointer;
}

.proto-rail__item.is-active {
  border-color: var(--el-color-primary);
}

.proto-rail__item strong {
  font-size: 13px;
}

.proto-rail__item span {
  font-size: 12px;
  color: var(--el-text-color-secondary);
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.proto-rail__item em {
  font-style: normal;
  font-size: 11px;
  color: var(--el-text-color-placeholder);
}

.proto-stage {
  display: flex;
  flex-direction: column;
  height: 100%;
  min-height: 0;
  gap: 10px;
}

.proto-stage__toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}

.proto-stage__tabs {
  display: flex;
  gap: 6px;
}

.proto-stage__tab {
  border: 1px solid var(--el-border-color);
  background: transparent;
  border-radius: 999px;
  padding: 4px 12px;
  font-size: 12px;
  cursor: pointer;
  color: var(--el-text-color-regular);
}

.proto-stage__tab.is-active {
  border-color: var(--el-color-primary);
  color: var(--el-color-primary);
  background: color-mix(in srgb, var(--el-color-primary) 10%, transparent);
}

.proto-stage__tab:disabled {
  opacity: 0.45;
  cursor: not-allowed;
}

.proto-stage__actions {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 10px;
  justify-content: flex-end;
}

.proto-scale {
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 220px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}

.proto-scale__slider {
  width: 120px;
}

.proto-scale em {
  font-style: normal;
  min-width: 36px;
  color: var(--el-text-color-regular);
}

.proto-plan {
  flex: 1;
  min-height: 0;
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(240px, 300px);
  gap: 12px;
}

.proto-plan__map {
  position: relative;
  flex: 1;
  min-height: 320px;
  display: flex;
  flex-direction: column;
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 12px;
  overflow: hidden;
}

.proto-plan__empty {
  position: absolute;
  inset: 0;
  display: grid;
  place-items: center;
  pointer-events: none;
  background: color-mix(in srgb, var(--el-bg-color) 70%, transparent);
}

.proto-plan__side {
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 12px;
  padding: 12px;
  overflow: auto;
  background: color-mix(in srgb, var(--el-bg-color) 94%, #0e7490 6%);
}

.proto-plan__side-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  margin-bottom: 6px;
}

.proto-plan__side h4 {
  margin: 0;
  font-size: 14px;
}

.proto-plan__summary {
  margin: 0 0 10px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
  line-height: 1.5;
}

.proto-plan__edit-hint {
  margin: 0 0 10px;
  font-size: 12px;
  line-height: 1.5;
  color: var(--el-color-primary);
}

.proto-plan__pages {
  list-style: none;
  margin: 0 0 12px;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.proto-plan__pages li {
  display: flex;
  flex-direction: column;
  gap: 2px;
  font-size: 12px;
}

.proto-plan__pages span {
  color: var(--el-text-color-secondary);
}

.proto-plan__q {
  display: flex;
  flex-direction: column;
  gap: 6px;
  margin-bottom: 10px;
  font-size: 12px;
}

.proto-plan__note {
  margin-bottom: 10px;
}

.proto-plan__actions {
  display: flex;
  gap: 8px;
  justify-content: flex-end;
}

.proto-preview {
  position: relative;
  flex: 1;
  min-height: 0;
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.proto-preview__screens {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
}

.proto-preview__screen-btn {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  border: 1px solid var(--el-border-color);
  background: transparent;
  border-radius: 8px;
  padding: 4px 10px;
  font-size: 12px;
  cursor: pointer;
}

.proto-preview__screen-btn.is-active {
  border-color: var(--el-color-primary);
  color: var(--el-color-primary);
}

.proto-preview__screen-btn.is-ready {
  background: color-mix(in srgb, var(--el-color-success) 8%, transparent);
}

.proto-preview__screen-btn.is-pending,
.proto-preview__screen-btn.is-failed {
  border-style: dashed;
}

.proto-preview__screen-btn.is-failed {
  border-color: var(--el-color-danger);
  color: var(--el-color-danger);
}

.proto-preview__screen-btn.is-running {
  border-color: var(--el-color-warning);
  color: var(--el-color-warning);
}

.proto-preview__screen-btn:disabled {
  opacity: 0.55;
  cursor: wait;
}

.proto-preview__screen-badge {
  font-size: 10px;
  padding: 0 5px;
  border-radius: 999px;
  line-height: 1.4;
  background: color-mix(in srgb, var(--el-color-warning) 16%, transparent);
  color: var(--el-color-warning);
}

.is-failed .proto-preview__screen-badge {
  background: color-mix(in srgb, var(--el-color-danger) 14%, transparent);
  color: var(--el-color-danger);
}

.proto-preview__resume-hint {
  margin: 0;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}

.proto-preview__stage {
  flex: 1;
  min-height: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 10px;
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 12px;
  background:
    radial-gradient(circle at 50% 20%, rgba(14, 116, 144, 0.08), transparent 45%),
    linear-gradient(180deg, #eef2f6, #e4e9ef);
  overflow: auto;
  padding: 16px 12px;
}

.iphone15-mount {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 100%;
  flex: 1;
  min-height: 0;
}

.iphone15-inner {
  flex-shrink: 0;
  width: 417px;
  height: 876px;
}

.iphone15__frame {
  position: relative;
  width: 393px;
  height: 852px;
  padding: 12px;
  border-radius: 54px;
  background: linear-gradient(160deg, #2a2a2e, #0c0c0e 55%, #1a1a1e);
  box-shadow:
    0 24px 60px rgba(15, 23, 42, 0.28),
    inset 0 0 0 2px rgba(255, 255, 255, 0.08);
  box-sizing: content-box;
}

.iphone15__frame.is-clickable {
  cursor: pointer;
}

.iphone15__frame.is-clickable:hover {
  box-shadow:
    0 24px 60px rgba(15, 23, 42, 0.28),
    inset 0 0 0 2px rgba(14, 116, 144, 0.45),
    0 0 0 2px rgba(14, 116, 144, 0.25);
}

.iphone15__dynamic-island {
  position: absolute;
  top: 22px;
  left: 50%;
  z-index: 3;
  width: 120px;
  height: 34px;
  transform: translateX(-50%);
  border-radius: 20px;
  background: #0a0a0a;
}

.iphone15__screen {
  width: 100%;
  height: 100%;
  border-radius: 42px;
  overflow: hidden;
  background: #fff;
}

.iphone15__iframe {
  width: 393px;
  height: 852px;
  border: 0;
  display: block;
  background: #fff;
}

.iphone15__home-indicator {
  position: absolute;
  left: 50%;
  bottom: 18px;
  width: 128px;
  height: 5px;
  transform: translateX(-50%);
  border-radius: 999px;
  background: rgba(0, 0, 0, 0.35);
  z-index: 3;
}

.iphone15__caption {
  margin: 0;
  font-size: 12px;
  color: var(--el-text-color-secondary);
  text-align: center;
}

.proto-desc-drawer__body {
  margin: 0;
  white-space: pre-wrap;
  word-break: break-word;
  font-family: inherit;
  font-size: 13px;
  line-height: 1.65;
  color: var(--el-text-color-primary);
}

.proto-inspect {
  position: absolute;
  right: 16px;
  bottom: 16px;
  width: min(360px, calc(100% - 32px));
  max-height: 48%;
  overflow: auto;
  padding: 12px 14px;
  border-radius: 12px;
  background: color-mix(in srgb, var(--el-bg-color) 92%, transparent);
  border: 1px solid var(--el-border-color);
  box-shadow: 0 12px 32px rgba(15, 23, 42, 0.12);
  backdrop-filter: blur(8px);
  z-index: 2;
}

.proto-inspect__head {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 8px;
}

.proto-inspect__head code {
  flex: 1;
  font-size: 11px;
  color: var(--el-color-primary);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.proto-inspect__meta {
  margin: 0 0 8px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}

.proto-inspect__grid {
  display: flex;
  flex-direction: column;
  gap: 4px;
  margin-bottom: 10px;
}

.proto-inspect__row {
  display: grid;
  grid-template-columns: 110px 1fr;
  gap: 8px;
  font-size: 12px;
}

.proto-inspect__row span {
  color: var(--el-text-color-secondary);
}

.proto-inspect__row code {
  word-break: break-all;
}

.proto-inspect__copy {
  width: 100%;
}

.proto-editor {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.proto-editor__skill-row {
  display: flex;
  align-items: center;
  gap: 8px;
  width: 100%;
}

.proto-editor__skill-hint {
  margin: 6px 0 0;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}

.proto-editor__actions {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.proto-analysis,
.proto-gens {
  border-top: 1px solid var(--el-border-color-lighter);
  padding-top: 12px;
}

.proto-analysis h4,
.proto-gens h4 {
  margin: 0 0 8px;
  font-size: 13px;
}

.proto-analysis p {
  margin: 0;
  font-size: 13px;
  line-height: 1.6;
  white-space: pre-wrap;
}

.proto-gens {
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.proto-gens__item {
  display: flex;
  flex-wrap: wrap;
  align-items: baseline;
  gap: 8px;
  text-align: left;
  padding: 8px 10px;
  border-radius: 8px;
  border: 1px solid transparent;
  background: color-mix(in srgb, var(--el-fill-color-light) 80%, transparent);
  cursor: pointer;
}

.proto-gens__item.is-active {
  border-color: var(--el-color-primary-light-5);
}

.proto-gens__item span,
.proto-gens__item em,
.proto-gens__item small {
  font-size: 12px;
}

.proto-gens__item em {
  font-style: normal;
  color: var(--el-color-primary);
}

.proto-gens__item small {
  width: 100%;
  color: var(--el-text-color-placeholder);
}

.proto-ai {
  display: flex;
  flex-direction: column;
  gap: 10px;
  height: 100%;
}

.proto-ai__step {
  margin: 0;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}

.proto-ai__log {
  flex: 1;
  overflow: auto;
  display: flex;
  flex-direction: column;
  gap: 8px;
  font-size: 12px;
}

.proto-ai__line {
  display: grid;
  grid-template-columns: 64px 1fr;
  gap: 8px;
}

.proto-ai__kind {
  font-size: 11px;
  text-transform: uppercase;
  color: var(--el-text-color-placeholder);
}

.proto-ai__line.is-error .proto-ai__kind {
  color: var(--el-color-danger);
}

.proto-ai__line.is-done .proto-ai__kind,
.proto-ai__line.is-plan .proto-ai__kind {
  color: var(--el-color-success);
}

.proto-ai__line pre,
.proto-ai__stream {
  margin: 0;
  white-space: pre-wrap;
  word-break: break-word;
  font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
  font-size: 11px;
  line-height: 1.45;
}

.proto-ai__stream {
  opacity: 0.75;
  max-height: 180px;
  overflow: auto;
}

@media (max-width: 1100px) {
  .proto-plan {
    grid-template-columns: 1fr;
  }
}
</style>
