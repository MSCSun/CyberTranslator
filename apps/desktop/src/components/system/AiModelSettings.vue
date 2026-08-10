<template>
  <section class="ai-model-settings module-panel">
    <el-header height="auto" class="topbar module-header">
      <el-row justify="space-between" align="middle">
        <el-col :span="16">
          <p class="eyebrow">系统 · AI 模型</p>
          <h2>AI 模型配置</h2>
        </el-col>
      </el-row>
    </el-header>

    <CyberCard title="按用途配置模型" class="panel-card asset-card">
      <p class="desc">
        为不同业务模块指定独立的 AI 模型。可从资料库选择渠道与模型自动填入地址；粘贴 API Key
        后保存即可。未配置远程模型时，自动回退本地 Ollama。
      </p>

      <el-tabs v-model="activePurpose" @tab-change="onPurposeChange">
        <el-tab-pane
          v-for="purpose in purposes"
          :key="purpose.code"
          :label="purpose.label"
          :name="purpose.code"
        >
          <p class="purpose-desc">{{ purpose.description }}</p>

          <el-alert
            v-if="activeSummary[purpose.code]"
            :title="`当前生效：${formatActiveModelLabel(activeSummary[purpose.code]!)}`"
            :type="activeSummary[purpose.code]!.isRemote ? 'success' : 'info'"
            show-icon
            :closable="false"
            class="active-alert"
          />

          <el-table v-loading="loading" :data="filteredProviders" size="small" stripe>
            <el-table-column prop="providerName" label="供应商" width="100" />
            <el-table-column prop="apiBaseUrl" label="API 地址" min-width="160" show-overflow-tooltip />
            <el-table-column prop="modelName" label="模型" width="140" />
            <el-table-column label="Key" width="100">
              <template #default="{ row }">{{ row.apiKeyMasked || '—' }}</template>
            </el-table-column>
            <el-table-column label="优先级" width="80" prop="priority" />
            <el-table-column label="状态" width="80">
              <template #default="{ row }">
                <el-tag :type="row.isEnabled ? 'success' : 'info'" size="small">
                  {{ row.isEnabled ? '启用' : '停用' }}
                </el-tag>
              </template>
            </el-table-column>
            <el-table-column label="操作" width="140" fixed="right">
              <template #default="{ row }">
                <el-button link type="primary" size="small" @click="openForm(row)">编辑</el-button>
                <el-button link type="danger" size="small" @click="removeProvider(row.id)">删除</el-button>
              </template>
            </el-table-column>
          </el-table>

          <el-empty v-if="!loading && filteredProviders.length === 0" description="该用途尚未配置远程模型" :image-size="48" />
        </el-tab-pane>
      </el-tabs>

      <div class="action-row">
        <CyberButton @click="openForm()">新增配置</CyberButton>
        <CyberButton plain :disabled="loading" @click="loadAll">刷新</CyberButton>
      </div>
    </CyberCard>

    <el-dialog v-model="formVisible" :title="editingId ? '编辑模型配置' : '新增模型配置'" width="580px" destroy-on-close>
      <el-form :model="form" label-width="110px">
        <el-form-item label="资料库">
          <el-select
            v-model="catalogChannelId"
            clearable
            filterable
            placeholder="选择渠道后自动填入地址"
            style="width: 100%"
            @change="onCatalogChannelChange"
          >
            <el-option
              v-for="ch in selectableChannels"
              :key="ch.id"
              :label="ch.label"
              :value="ch.id"
            />
          </el-select>
          <p v-if="selectedChannel" class="field-hint">
            {{ selectedChannel.description }}
            <a
              v-if="selectedChannel.docsUrl"
              :href="selectedChannel.docsUrl"
              target="_blank"
              rel="noopener noreferrer"
              class="docs-link"
            >
              查看文档
            </a>
          </p>
        </el-form-item>

        <el-form-item v-if="selectedChannel" label="资料库模型">
          <el-select
            v-model="catalogModelId"
            clearable
            filterable
            placeholder="选择模型后回填模型名"
            style="width: 100%"
            @change="onCatalogModelChange"
          >
            <el-option
              v-for="m in selectedChannel.models"
              :key="m.id"
              :label="m.label"
              :value="m.id"
            >
              <div class="catalog-option">
                <span>{{ m.label }}</span>
                <span v-if="m.notes" class="catalog-option__notes">{{ m.notes }}</span>
              </div>
            </el-option>
          </el-select>
        </el-form-item>

        <el-form-item
          v-if="selectedChannel?.infoOnlyCapabilities?.length"
          label="其他能力"
        >
          <div class="info-only-list">
            <div
              v-for="cap in selectedChannel.infoOnlyCapabilities"
              :key="cap.id"
              class="info-only-item"
            >
              <el-tag type="info" size="small" effect="plain" class="info-only-tag">暂不可选</el-tag>
              <div class="info-only-text">
                <strong>{{ cap.label }}</strong>
                <p>{{ cap.notes }}</p>
              </div>
            </div>
          </div>
        </el-form-item>

        <el-divider content-position="left">配置项</el-divider>

        <el-form-item label="用途" required>
          <el-select v-model="form.purpose" style="width: 100%">
            <el-option
              v-for="purpose in purposes"
              :key="purpose.code"
              :label="purpose.label"
              :value="purpose.code"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="供应商名称">
          <el-input v-model="form.providerName" placeholder="DeepSeek / OpenAI / HyunAPI" />
        </el-form-item>
        <el-form-item label="API Base URL">
          <el-input v-model="form.apiBaseUrl" placeholder="https://api.deepseek.com" />
          <p class="field-hint">填写域名即可，不要包含 /chat/completions</p>
        </el-form-item>
        <el-form-item label="API Key">
          <el-input v-model="form.apiKey" type="password" show-password placeholder="留空则不修改（编辑时）" />
        </el-form-item>
        <el-form-item label="目标模型">
          <el-input v-model="form.modelName" placeholder="deepseek-chat / gpt-4o" />
        </el-form-item>
        <el-form-item label="推理模式">
          <el-switch v-model="form.enableThinking" />
        </el-form-item>
        <el-form-item v-if="form.enableThinking" label="推理深度">
          <el-select v-model="form.reasoningEffort" style="width: 100%">
            <el-option label="低 (low)" value="low" />
            <el-option label="中 (medium)" value="medium" />
            <el-option label="高 (high)" value="high" />
          </el-select>
        </el-form-item>
        <el-form-item label="优先级">
          <el-input-number v-model="form.priority" :min="0" :max="100" />
          <p class="field-hint">同用途下数值越大越优先</p>
        </el-form-item>
        <el-form-item label="超时(秒)">
          <el-input-number v-model="form.timeoutSeconds" :min="30" :max="1800" :step="30" />
          <p class="field-hint">写作用途生成单章正文建议 ≥600 秒；启用推理模式建议 ≥900 秒</p>
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="form.isEnabled" />
        </el-form-item>
      </el-form>
      <template #footer>
        <CyberButton plain :disabled="testing || !form.apiBaseUrl || !form.modelName" @click="runTest">
          {{ testing ? '测试中...' : '测试连接' }}
        </CyberButton>
        <CyberButton :disabled="saving" @click="saveForm">{{ saving ? '保存中...' : '保存' }}</CyberButton>
      </template>
    </el-dialog>

    <el-alert
      v-if="testResult"
      :title="testResult.message"
      :type="testResult.success ? 'success' : 'error'"
      show-icon
      closable
      class="test-result"
      @close="testResult = null"
    />
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import {
  createModelProvider,
  deleteModelProvider,
  formatActiveModelLabel,
  getActiveModelProvider,
  listModelProviders,
  listModelPurposes,
  testModelConnection,
  updateModelProvider,
  ModelPurpose,
  type ActiveProviderItem,
  type ModelProviderItem,
  type PurposeItem
} from '../../api/modelProvider';
import { getErrorMessage } from '../../api/http';
import {
  findChannel,
  findModel,
  listSelectableChannels,
  matchChannelByConfig,
  type CatalogChannel
} from '../../config/aiProviderCatalog';

const purposes = ref<PurposeItem[]>([]);
const providers = ref<ModelProviderItem[]>([]);
const activeSummary = ref<Record<string, ActiveProviderItem>>({});
const activePurpose = ref<string>(ModelPurpose.Translation);
const loading = ref(false);
const saving = ref(false);
const testing = ref(false);
const formVisible = ref(false);
const editingId = ref<string | null>(null);
const testResult = ref<{ success: boolean; message: string } | null>(null);

const selectableChannels = listSelectableChannels();
const catalogChannelId = ref<string | null>(null);
const catalogModelId = ref<string | null>(null);

const selectedChannel = computed<CatalogChannel | undefined>(() =>
  findChannel(catalogChannelId.value)
);

const form = ref<{
  purpose: string;
  providerName: string;
  apiBaseUrl: string;
  apiKey: string;
  modelName: string;
  priority: number;
  timeoutSeconds: number;
  isEnabled: boolean;
  enableThinking: boolean;
  reasoningEffort: string;
}>({
  purpose: ModelPurpose.Translation,
  providerName: 'DeepSeek',
  apiBaseUrl: 'https://api.deepseek.com',
  apiKey: '',
  modelName: 'deepseek-chat',
  priority: 10,
  timeoutSeconds: 120,
  isEnabled: true,
  enableThinking: false,
  reasoningEffort: 'medium'
});

const filteredProviders = computed(() =>
  providers.value.filter(p => p.purpose === activePurpose.value)
);

onMounted(() => {
  void loadAll();
});

async function loadAll() {
  loading.value = true;
  try {
    purposes.value = await listModelPurposes();
    providers.value = await listModelProviders();
    await refreshActiveSummary();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载模型配置失败'));
  } finally {
    loading.value = false;
  }
}

async function refreshActiveSummary() {
  const summary: Record<string, ActiveProviderItem> = {};
  for (const purpose of purposes.value) {
    try {
      summary[purpose.code] = await getActiveModelProvider(purpose.code);
    } catch {
      /* optional */
    }
  }
  activeSummary.value = summary;
}

function onPurposeChange(name: string | number) {
  activePurpose.value = String(name);
}

function defaultTimeoutSeconds(purpose: string, enableThinking: boolean) {
  if (purpose === ModelPurpose.Translation) return 120;
  if (purpose === ModelPurpose.Assistant) return 180;
  if (purpose === ModelPurpose.Music) return 300;
  if (
    purpose === ModelPurpose.Drama ||
    purpose === ModelPurpose.DramaScript ||
    purpose === ModelPurpose.DramaStoryboard ||
    purpose === ModelPurpose.DramaCharacter
  ) {
    return 900;
  }
  if (purpose === ModelPurpose.UiPrototype) return 600;
  return enableThinking ? 900 : 600;
}

function syncCatalogSelectionFromForm() {
  const matched = matchChannelByConfig(form.value.apiBaseUrl, form.value.providerName);
  catalogChannelId.value = matched?.id ?? null;
  if (matched && matched.models.some(m => m.id === form.value.modelName)) {
    catalogModelId.value = form.value.modelName;
  } else {
    catalogModelId.value = null;
  }
}

function onCatalogChannelChange(channelId: string | null) {
  catalogModelId.value = null;
  const ch = findChannel(channelId);
  if (!ch) return;
  form.value.providerName = ch.providerName;
  form.value.apiBaseUrl = ch.apiBaseUrl;
}

function onCatalogModelChange(modelId: string | null) {
  const ch = selectedChannel.value;
  const model = findModel(ch?.id, modelId);
  if (!ch || !model) return;
  form.value.providerName = ch.providerName;
  form.value.apiBaseUrl = ch.apiBaseUrl;
  form.value.modelName = model.id;
  if (model.enableThinking) {
    form.value.enableThinking = true;
    form.value.timeoutSeconds = Math.max(
      form.value.timeoutSeconds,
      defaultTimeoutSeconds(form.value.purpose, true)
    );
  }
  if (model.suggestedPurposes?.length && !editingId.value) {
    const current = form.value.purpose;
    if (!model.suggestedPurposes.includes(current)) {
      const preferred =
        model.suggestedPurposes.find(p => p === activePurpose.value) ??
        model.suggestedPurposes[0];
      if (preferred && purposes.value.some(p => p.code === preferred)) {
        form.value.purpose = preferred;
        form.value.timeoutSeconds = defaultTimeoutSeconds(preferred, form.value.enableThinking);
      }
    }
  }
}

function openForm(item?: ModelProviderItem) {
  editingId.value = item?.id ?? null;
  const purpose = item?.purpose ?? activePurpose.value;
  form.value = {
    purpose,
    providerName: item?.providerName ?? 'DeepSeek',
    apiBaseUrl: item?.apiBaseUrl ?? 'https://api.deepseek.com',
    apiKey: '',
    modelName: item?.modelName ?? 'deepseek-chat',
    priority: item?.priority ?? 10,
    timeoutSeconds: item?.timeoutSeconds ?? defaultTimeoutSeconds(purpose, item?.enableThinking ?? false),
    isEnabled: item?.isEnabled ?? true,
    enableThinking: item?.enableThinking ?? false,
    reasoningEffort: item?.reasoningEffort ?? 'medium'
  };
  syncCatalogSelectionFromForm();
  testResult.value = null;
  formVisible.value = true;
}

async function saveForm() {
  saving.value = true;
  try {
    if (editingId.value) {
      await updateModelProvider(editingId.value, {
        providerName: form.value.providerName,
        apiBaseUrl: form.value.apiBaseUrl,
        apiKey: form.value.apiKey || undefined,
        modelName: form.value.modelName,
        purpose: form.value.purpose,
        priority: form.value.priority,
        timeoutSeconds: form.value.timeoutSeconds,
        isEnabled: form.value.isEnabled,
        enableThinking: form.value.enableThinking,
        reasoningEffort: form.value.reasoningEffort
      });
    } else {
      await createModelProvider({
        ...form.value,
        apiKey: form.value.apiKey || undefined
      });
    }
    ElMessage.success('配置已保存');
    formVisible.value = false;
    await loadAll();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存失败'));
  } finally {
    saving.value = false;
  }
}

async function removeProvider(id: string) {
  try {
    await ElMessageBox.confirm('确定删除该模型配置？', '确认删除', { type: 'warning' });
    await deleteModelProvider(id);
    ElMessage.success('已删除');
    await loadAll();
  } catch (e) {
    if (e !== 'cancel') {
      ElMessage.error(getErrorMessage(e, '删除失败'));
    }
  }
}

async function runTest() {
  if (!form.value.apiKey && !editingId.value) {
    ElMessage.warning('请先填写 API Key 再测试');
    return;
  }
  testing.value = true;
  testResult.value = null;
  try {
    testResult.value = await testModelConnection({
      apiBaseUrl: form.value.apiBaseUrl,
      apiKey: form.value.apiKey || 'placeholder-for-edit',
      modelName: form.value.modelName,
      enableThinking: form.value.enableThinking,
      reasoningEffort: form.value.reasoningEffort
    });
  } catch (e) {
    testResult.value = { success: false, message: getErrorMessage(e, '测试失败') };
  } finally {
    testing.value = false;
  }
}
</script>

<style scoped>
.ai-model-settings {
  display: flex;
  flex-direction: column;
  gap: 16px;
  height: 100%;
  min-height: 0;
}

.desc,
.purpose-desc {
  margin: 0 0 12px;
  color: var(--color-text-secondary);
  line-height: 1.6;
  font-size: 13px;
}

.active-alert {
  margin-bottom: 12px;
}

.action-row {
  display: flex;
  gap: 8px;
  margin-top: 16px;
}

.field-hint {
  font-size: 12px;
  color: var(--color-text-muted);
  margin: 4px 0 0;
  line-height: 1.5;
}

.docs-link {
  margin-left: 6px;
  color: var(--el-color-primary);
  text-decoration: none;
}

.docs-link:hover {
  text-decoration: underline;
}

.catalog-option {
  display: flex;
  flex-direction: column;
  line-height: 1.35;
  padding: 2px 0;
}

.catalog-option__notes {
  font-size: 11px;
  color: var(--color-text-muted);
}

.info-only-list {
  display: flex;
  flex-direction: column;
  gap: 8px;
  width: 100%;
}

.info-only-item {
  display: flex;
  gap: 8px;
  align-items: flex-start;
  padding: 8px 10px;
  border-radius: 8px;
  background: var(--el-fill-color-light);
  opacity: 0.92;
}

.info-only-tag {
  flex-shrink: 0;
  margin-top: 2px;
}

.info-only-text {
  min-width: 0;
}

.info-only-text strong {
  font-size: 13px;
  font-weight: 600;
  color: var(--color-text-secondary);
}

.info-only-text p {
  margin: 2px 0 0;
  font-size: 12px;
  line-height: 1.45;
  color: var(--color-text-muted);
}

.test-result {
  margin-top: 8px;
}
</style>
