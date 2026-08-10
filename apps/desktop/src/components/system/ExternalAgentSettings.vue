<template>
  <section class="external-agent-settings module-panel">
    <el-header height="auto" class="topbar module-header">
      <el-row justify="space-between" align="middle">
        <el-col :span="18">
          <p class="eyebrow">系统 · 外部 Agent</p>
          <h2>外部 Agent 路径配置</h2>
        </el-col>
      </el-row>
    </el-header>

    <CyberCard title="本机桥接路径" class="panel-card">
      <p class="desc">
        填写 Python、桥接脚本、Cursor 安装目录与续杯工具 exe。API Key 用于 Cursor SDK；留空则脚本走 fallback 草稿（便于联调）。
      </p>
      <el-form v-loading="loading" :model="form" label-width="130px" style="max-width: 720px">
        <el-form-item label="Python 路径">
          <el-input v-model="form.pythonPath" placeholder="python 或完整 python.exe" />
        </el-form-item>
        <el-form-item label="脚本路径">
          <el-input v-model="form.scriptPath" placeholder="...\tools\cursor_bridge\run_job.py" />
        </el-form-item>
        <el-form-item label="Cursor 目录">
          <el-input v-model="form.cursorHome" placeholder="D:\cursor3.5" />
        </el-form-item>
        <el-form-item label="续杯工具">
          <el-input v-model="form.relayExe" placeholder="D:\cursor-windows\版本3\续杯工具.exe" />
        </el-form-item>
        <el-form-item label="输出根目录">
          <el-input v-model="form.outputRoot" placeholder="D:\cursor-jobs" />
        </el-form-item>
        <el-form-item label="Cursor API Key">
          <el-input
            v-model="form.cursorApiKey"
            type="password"
            show-password
            :placeholder="keyPlaceholder"
          />
          <p class="field-hint">留空表示不修改已保存的 Key</p>
        </el-form-item>
        <el-form-item label="模型">
          <el-input v-model="form.model" placeholder="composer-2.5" />
        </el-form-item>
        <el-form-item label="超时(秒)">
          <el-input-number v-model="form.timeoutSeconds" :min="60" :max="7200" :step="60" />
        </el-form-item>
        <el-form-item label="同时启动 Cursor">
          <el-switch v-model="form.startCursor" />
        </el-form-item>
        <el-form-item>
          <CyberButton :disabled="saving" @click="save">{{ saving ? '保存中…' : '保存' }}</CyberButton>
          <CyberButton plain class="ml-8" :disabled="loading" @click="load">刷新</CyberButton>
        </el-form-item>
      </el-form>
    </CyberCard>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { ElMessage } from 'element-plus';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import {
  getExternalAgentSettings,
  updateExternalAgentSettings
} from '../../api/externalAgent';
import { getErrorMessage } from '../../api/http';

const loading = ref(false);
const saving = ref(false);
const hasKey = ref(false);
const masked = ref('');

const form = ref({
  pythonPath: 'python',
  scriptPath: '',
  cursorHome: 'D:\\cursor3.5',
  relayExe: 'D:\\cursor-windows\\版本3\\续杯工具.exe',
  outputRoot: 'D:\\cursor-jobs',
  cursorApiKey: '',
  model: 'composer-2.5',
  timeoutSeconds: 1800,
  startCursor: false
});

const keyPlaceholder = computed(() =>
  hasKey.value ? `已配置（${masked.value}），留空不修改` : '粘贴 CURSOR_API_KEY'
);

onMounted(() => void load());

async function load() {
  loading.value = true;
  try {
    const s = await getExternalAgentSettings();
    form.value.pythonPath = s.pythonPath;
    form.value.scriptPath = s.scriptPath;
    form.value.cursorHome = s.cursorHome;
    form.value.relayExe = s.relayExe;
    form.value.outputRoot = s.outputRoot;
    form.value.model = s.model;
    form.value.timeoutSeconds = s.timeoutSeconds;
    form.value.startCursor = s.startCursor;
    form.value.cursorApiKey = '';
    hasKey.value = s.hasCursorApiKey;
    masked.value = s.cursorApiKeyMasked;
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载配置失败'));
  } finally {
    loading.value = false;
  }
}

async function save() {
  saving.value = true;
  try {
    const updated = await updateExternalAgentSettings({
      pythonPath: form.value.pythonPath,
      scriptPath: form.value.scriptPath,
      cursorHome: form.value.cursorHome,
      relayExe: form.value.relayExe,
      outputRoot: form.value.outputRoot,
      model: form.value.model,
      timeoutSeconds: form.value.timeoutSeconds,
      startCursor: form.value.startCursor,
      cursorApiKey: form.value.cursorApiKey || undefined
    });
    hasKey.value = updated.hasCursorApiKey;
    masked.value = updated.cursorApiKeyMasked;
    form.value.cursorApiKey = '';
    ElMessage.success('已保存');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存失败'));
  } finally {
    saving.value = false;
  }
}
</script>

<style scoped>
.external-agent-settings {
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

.field-hint {
  margin: 4px 0 0;
  font-size: 12px;
  color: var(--color-text-muted);
}

.ml-8 {
  margin-left: 8px;
}
</style>
