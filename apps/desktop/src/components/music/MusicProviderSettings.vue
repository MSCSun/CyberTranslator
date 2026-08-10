<template>
  <section class="music-provider-settings module-panel">
    <el-header height="auto" class="topbar module-header">
      <el-row justify="space-between" align="middle">
        <el-col :span="16">
          <p class="eyebrow">AI 音乐 · Provider</p>
          <h2>音乐 AI Provider 配置</h2>
        </el-col>
      </el-row>
    </el-header>

    <CyberCard title="音频生成 Provider" class="panel-card">
        <p class="desc">
          配置 Suno、Replicate、MusicGen Sidecar 或 Demo 等音频生成后端。歌词生成请在「系统 → AI 模型配置」的「音乐」用途下设置 DeepSeek 等 LLM。
        </p>

      <el-table v-loading="loading" :data="providers" size="small" stripe>
        <el-table-column prop="providerName" label="Provider" width="140" />
        <el-table-column prop="apiBaseUrl" label="API 地址" min-width="180" show-overflow-tooltip />
        <el-table-column prop="modelName" label="模型" width="120" />
        <el-table-column label="Key" width="100">
          <template #default="{ row }">{{ row.apiKeyMasked || '—' }}</template>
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

    <el-dialog v-model="formVisible" :title="editingId ? '编辑 Provider' : '新增 Provider'" width="520px" destroy-on-close>
      <el-form :model="form" label-width="110px">
        <el-form-item label="Provider" required>
          <el-select v-model="form.providerName" style="width: 100%" @change="onProviderChange">
            <el-option label="Suno（推荐）" value="Suno" />
            <el-option label="Replicate" value="Replicate" />
            <el-option label="MusicGen Sidecar" value="MusicGenSidecar" />
            <el-option label="Demo（开发）" value="Demo" />
          </el-select>
        </el-form-item>
        <el-form-item label="API 地址" required>
          <el-input v-model="form.apiBaseUrl" placeholder="https://www.suno-api.io 或 https://api.replicate.com" />
        </el-form-item>
        <el-form-item label="API Key">
          <el-input v-model="form.apiKey" type="password" show-password placeholder="留空则不修改" />
        </el-form-item>
        <el-form-item label="模型">
          <el-input v-model="form.modelName" placeholder="Suno: suno-v5-5；Replicate: 模型版本" />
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
import { onMounted, reactive, ref } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import {
  createMusicProvider,
  deleteMusicProvider,
  listMusicProviders,
  updateMusicProvider,
  type MusicProviderItem
} from '../../api/music';
import { getErrorMessage } from '../../api/http';

const loading = ref(false);
const saving = ref(false);
const providers = ref<MusicProviderItem[]>([]);
const formVisible = ref(false);
const editingId = ref<string | null>(null);
const form = reactive({
  providerName: 'Suno',
  apiBaseUrl: 'https://www.suno-api.io',
  apiKey: '',
  modelName: 'suno-v5-5',
  isEnabled: true,
  priority: 10,
  timeoutSeconds: 600
});

const providerDefaults: Record<string, { apiBaseUrl: string; modelName: string }> = {
  Suno: { apiBaseUrl: 'https://www.suno-api.io', modelName: 'suno-v5-5' },
  Replicate: { apiBaseUrl: 'https://api.replicate.com', modelName: '' },
  MusicGenSidecar: { apiBaseUrl: 'http://localhost:8090', modelName: '' },
  Demo: { apiBaseUrl: 'local', modelName: '' }
};

function onProviderChange(name: string) {
  const defaults = providerDefaults[name];
  if (defaults) {
    form.apiBaseUrl = defaults.apiBaseUrl;
    form.modelName = defaults.modelName;
  }
}

async function load() {
  loading.value = true;
  try {
    providers.value = await listMusicProviders();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载失败'));
  } finally {
    loading.value = false;
  }
}

function openForm(row?: MusicProviderItem) {
  editingId.value = row?.id ?? null;
  form.providerName = row?.providerName ?? 'Suno';
  const defaults = providerDefaults[form.providerName] ?? providerDefaults.Suno;
  form.apiBaseUrl = row?.apiBaseUrl ?? defaults.apiBaseUrl;
  form.apiKey = '';
  form.modelName = row?.modelName ?? defaults.modelName;
  form.isEnabled = row?.isEnabled ?? true;
  form.priority = row?.priority ?? 10;
  form.timeoutSeconds = row?.timeoutSeconds ?? 600;
  formVisible.value = true;
}

async function save() {
  saving.value = true;
  try {
    const payload = { ...form };
    if (editingId.value) {
      await updateMusicProvider(editingId.value, payload);
    } else {
      await createMusicProvider(payload);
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
    await ElMessageBox.confirm('确定删除该 Provider？', '确认', { type: 'warning' });
    await deleteMusicProvider(id);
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
