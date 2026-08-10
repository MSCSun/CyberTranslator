<template>
  <section class="drama-provider-settings module-panel">
    <el-header height="auto" class="topbar module-header">
      <el-row justify="space-between" align="middle">
        <el-col :span="16">
          <p class="eyebrow">AI 漫剧 · Provider</p>
          <h2>出图 / 视频 Provider 配置</h2>
        </el-col>
      </el-row>
    </el-header>

    <CyberCard title="漫剧出图 Provider" class="panel-card">
      <p class="desc">
        配置视觉后端：<strong>HyunAPI（汇云）</strong>、<strong>即梦</strong>、Demo、Replicate、Sidecar。
        剧本 / 分镜 / 人物表 LLM 在「系统 → AI 模型配置」设置（见 docs/hyunapi.md）。
        <br />
        <strong>HyunAPI</strong>：地址填 <code>https://ai.hyunapi.top/v1</code>，Key 填汇云令牌；
        Image 推荐 FLUX（如 <code>flux-schnell</code>），Video 推荐可灵等（如 <code>kling-v1</code>，以令牌分组可用为准）。
        Free 档约 1 RPM，与写作共用限流闸门。
        <br />
        <strong>即梦</strong>：主机 <code>https://ark.cn-beijing.volces.com</code>；
        Image 用 Seedream；Video 必须用 Seedance，不要填文本模型。
      </p>

      <el-table v-loading="loading" :data="providers" size="small" stripe>
        <el-table-column prop="providerName" label="Provider" width="120" />
        <el-table-column prop="purpose" label="用途" width="90" />
        <el-table-column prop="apiBaseUrl" label="API 地址" min-width="180" show-overflow-tooltip />
        <el-table-column prop="modelName" label="模型" width="140" show-overflow-tooltip />
        <el-table-column label="Key" width="100">
          <template #default="{ row }">{{ row.apiKeyMasked || '—' }}</template>
        </el-table-column>
        <el-table-column label="Secret" width="80">
          <template #default="{ row }">{{ row.hasApiSecret ? '已设' : '—' }}</template>
        </el-table-column>
        <el-table-column prop="priority" label="优先级" width="80" />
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
            <el-button link type="danger" size="small" @click="remove(row.id)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>

      <div class="action-row">
        <CyberButton @click="openForm()">新增 Provider</CyberButton>
        <CyberButton plain :disabled="loading" @click="load">刷新</CyberButton>
      </div>
    </CyberCard>

    <el-dialog v-model="formVisible" :title="editingId ? '编辑 Provider' : '新增 Provider'" width="560px" destroy-on-close>
      <el-form :model="form" label-width="110px">
        <el-form-item label="Provider" required>
          <el-select v-model="form.providerName" style="width: 100%" @change="onProviderChange">
            <el-option label="HyunAPI（汇云）" value="HyunAPI" />
            <el-option label="即梦（火山引擎）" value="Jimeng" />
            <el-option label="Demo（开发）" value="Demo" />
            <el-option label="Replicate" value="Replicate" />
            <el-option label="Sidecar" value="Sidecar" />
          </el-select>
        </el-form-item>
        <el-form-item label="用途" required>
          <el-select v-model="form.purpose" style="width: 100%" @change="onPurposeChange">
            <el-option label="出图 Image" :value="DramaProviderPurpose.Image" />
            <el-option label="视频 Video（生成动态）" :value="DramaProviderPurpose.Video" />
          </el-select>
        </el-form-item>
        <el-form-item label="API 地址" required>
          <el-input
            v-model="form.apiBaseUrl"
            :placeholder="apiPlaceholder"
          />
        </el-form-item>
        <el-form-item label="API Key">
          <el-input v-model="form.apiKey" type="password" show-password placeholder="留空则不修改" />
        </el-form-item>
        <el-form-item label="API Secret">
          <el-input v-model="form.apiSecret" type="password" show-password placeholder="通常不需要，留空即可" />
        </el-form-item>
        <el-form-item label="模型">
          <el-input v-model="form.modelName" :placeholder="modelPlaceholder" />
        </el-form-item>
        <el-form-item label="优先级">
          <el-input-number v-model="form.priority" :min="0" :max="100" />
        </el-form-item>
        <el-form-item label="超时（秒）">
          <el-input-number v-model="form.timeoutSeconds" :min="60" :max="3600" :step="60" />
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="form.isEnabled" />
        </el-form-item>
      </el-form>
      <template #footer>
        <CyberButton plain @click="formVisible = false">取消</CyberButton>
        <CyberButton :loading="saving" @click="save">保存</CyberButton>
      </template>
    </el-dialog>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import {
  createDramaProvider,
  deleteDramaProvider,
  DramaProviderPurpose,
  listDramaProviders,
  updateDramaProvider,
  type DramaProviderItem
} from '../../api/drama';
import { getErrorMessage } from '../../api/http';

const loading = ref(false);
const saving = ref(false);
const providers = ref<DramaProviderItem[]>([]);
const formVisible = ref(false);
const editingId = ref<string | null>(null);
const form = reactive({
  providerName: 'HyunAPI',
  purpose: DramaProviderPurpose.Image as string,
  apiBaseUrl: 'https://ai.hyunapi.top/v1',
  apiKey: '',
  apiSecret: '',
  modelName: 'flux-schnell',
  isEnabled: true,
  priority: 10,
  timeoutSeconds: 900
});

const jimengModels = {
  image: 'doubao-seedream-5-0-pro-260628',
  video: 'doubao-seedance-1-5-pro-251215'
};

const hyunModels = {
  image: 'flux-schnell',
  video: 'kling-v1'
};

const providerDefaults: Record<string, { apiBaseUrl: string; modelName: string }> = {
  HyunAPI: {
    apiBaseUrl: 'https://ai.hyunapi.top/v1',
    modelName: hyunModels.image
  },
  Jimeng: {
    apiBaseUrl: 'https://ark.cn-beijing.volces.com',
    modelName: jimengModels.image
  },
  Demo: { apiBaseUrl: 'local', modelName: '' },
  Replicate: { apiBaseUrl: 'https://api.replicate.com', modelName: '' },
  Sidecar: { apiBaseUrl: 'http://localhost:8091', modelName: '' }
};

const modelPlaceholder = computed(() => {
  if (form.providerName === 'HyunAPI') {
    return form.purpose === DramaProviderPurpose.Video ? hyunModels.video : hyunModels.image;
  }
  return form.purpose === DramaProviderPurpose.Video ? jimengModels.video : jimengModels.image;
});

const apiPlaceholder = computed(() =>
  form.providerName === 'HyunAPI'
    ? 'https://ai.hyunapi.top/v1'
    : form.providerName === 'Jimeng'
      ? 'https://ark.cn-beijing.volces.com（仅主机，勿带 /responses）'
      : 'API Base URL'
);

function onProviderChange(name: string) {
  const defaults = providerDefaults[name];
  if (defaults) {
    form.apiBaseUrl = defaults.apiBaseUrl;
    form.modelName = resolveModelFor(name, form.purpose) || defaults.modelName;
  }
}

function resolveModelFor(provider: string, purpose: string): string {
  if (provider === 'HyunAPI') {
    return purpose === DramaProviderPurpose.Video ? hyunModels.video : hyunModels.image;
  }
  if (provider === 'Jimeng') {
    return purpose === DramaProviderPurpose.Video ? jimengModels.video : jimengModels.image;
  }
  return '';
}

function onPurposeChange(purpose: string) {
  const m = resolveModelFor(form.providerName, purpose);
  if (m) form.modelName = m;
}

async function load() {
  loading.value = true;
  try {
    providers.value = await listDramaProviders();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载 Provider 失败'));
  } finally {
    loading.value = false;
  }
}

function openForm(row?: DramaProviderItem) {
  editingId.value = row?.id ?? null;
  form.providerName = row?.providerName ?? 'HyunAPI';
  form.purpose = row?.purpose ?? DramaProviderPurpose.Image;
  form.apiBaseUrl =
    row?.apiBaseUrl ?? providerDefaults.HyunAPI.apiBaseUrl;
  form.apiKey = '';
  form.apiSecret = '';
  form.modelName =
    row?.modelName ?? resolveModelFor(form.providerName, form.purpose) ?? providerDefaults.HyunAPI.modelName;
  form.isEnabled = row?.isEnabled ?? true;
  form.priority = row?.priority ?? 10;
  form.timeoutSeconds = row?.timeoutSeconds ?? 900;
  formVisible.value = true;
}

async function save() {
  saving.value = true;
  try {
    const payload = {
      providerName: form.providerName,
      purpose: form.purpose,
      apiBaseUrl: form.apiBaseUrl,
      apiKey: form.apiKey || undefined,
      apiSecret: form.apiSecret || undefined,
      modelName: form.modelName || undefined,
      isEnabled: form.isEnabled,
      priority: form.priority,
      timeoutSeconds: form.timeoutSeconds
    };
    if (editingId.value) {
      await updateDramaProvider(editingId.value, payload);
    } else {
      await createDramaProvider(payload);
    }
    formVisible.value = false;
    await load();
    ElMessage.success('已保存');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存失败'));
  } finally {
    saving.value = false;
  }
}

async function remove(id: string) {
  try {
    await ElMessageBox.confirm('确定删除该 Provider？', '删除', { type: 'warning' });
    await deleteDramaProvider(id);
    await load();
    ElMessage.success('已删除');
  } catch {
    /* cancelled */
  }
}

onMounted(() => void load());
</script>

<style scoped>
.desc {
  color: var(--el-text-color-secondary);
  font-size: 13px;
  margin-bottom: 16px;
}
.action-row {
  margin-top: 16px;
  display: flex;
  gap: 8px;
}
</style>
