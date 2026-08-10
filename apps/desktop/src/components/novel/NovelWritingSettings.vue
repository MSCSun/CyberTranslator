<template>
  <section class="writing-settings module-panel module-panel--stack-scroll">
    <el-header height="auto" class="topbar module-header">
      <el-row justify="space-between" align="middle" :gutter="16">
        <el-col :xs="24" :sm="14">
          <p class="eyebrow">写作系统 · 解析与性能</p>
          <h2>写作配置</h2>
        </el-col>
      </el-row>
    </el-header>

    <CyberCard title="参考库解析" class="panel-card asset-card">
      <p class="settings-desc">
        配置参考库 TXT 解析时的 AI 章节分析并发数。数值越大解析越快，但会占用更多 API 配额与算力。
      </p>

      <el-form v-loading="loading" label-width="160px" class="settings-form">
        <el-form-item label="章节分析并发量">
          <div class="concurrency-field">
            <el-slider
              v-model="form.chapterAnalysisConcurrency"
              :min="settings?.chapterAnalysisConcurrencyMin ?? 1"
              :max="settings?.chapterAnalysisConcurrencyMax ?? 8"
              :step="1"
              :disabled="!canWrite"
              show-stops
              show-input
            />
          </div>
        </el-form-item>

        <el-alert type="info" show-icon :closable="false" class="settings-tip">
          <template #title>并发说明</template>
          <ul class="tip-list">
            <li><strong>1</strong>：逐章流式输出，模型交互面板可实时查看 JSON</li>
            <li><strong>2~3</strong>：推荐值，兼顾速度与稳定性</li>
            <li><strong>4~8</strong>：适合远程 API 配额充足时加速大批量参考库解析</li>
          </ul>
        </el-alert>

        <el-divider content-position="left">当前服务端采样策略（只读）</el-divider>

        <el-descriptions :column="1" border size="small" class="readonly-meta">
          <el-descriptions-item label="首部连续采样章数">
            {{ settings?.sampleFirstChapterCount ?? '—' }}
          </el-descriptions-item>
          <el-descriptions-item label="后续采样间隔">
            每 {{ settings?.sampleInterval ?? '—' }} 章采样 1 章
          </el-descriptions-item>
          <el-descriptions-item label="最大分析章节数">
            {{ settings?.maxChaptersToAnalyze ?? '—' }}
          </el-descriptions-item>
        </el-descriptions>
      </el-form>
    </CyberCard>

    <CyberCard title="导出设置" class="panel-card asset-card">
      <p class="settings-desc">
        配置 TXT / Markdown 成品导出在<strong>服务端</strong>的保存目录。留空则使用各小说项目下的默认 exports 文件夹。
        导出后浏览器仍会下载一份副本，服务端目录便于本地归档与备份。
      </p>

      <el-form v-loading="loading" label-width="160px" class="settings-form">
        <el-form-item label="导出目录">
          <el-input
            v-model="form.exportDirectory"
            :disabled="!canWrite"
            clearable
            placeholder="例如 D:\NovelExports（留空使用默认路径）"
          />
        </el-form-item>

        <el-alert type="info" show-icon :closable="false" class="settings-tip">
          <template #title>路径说明</template>
          <ul class="tip-list">
            <li>请填写 API 服务所在机器上的绝对路径，例如 <code>D:\NovelExports</code></li>
            <li>TXT 与 Markdown 均保存到同一目录，文件名含书名与时间戳</li>
            <li v-if="settings?.exportDirectory">
              当前生效：<code>{{ settings.exportDirectory }}</code>
            </li>
            <li v-else>
              当前使用默认：<code>{{ settings?.defaultExportDirectoryHint ?? '—' }}</code>
            </li>
          </ul>
        </el-alert>
      </el-form>
    </CyberCard>

    <CyberCard title="番茄作家后台凭证" class="panel-card asset-card">
      <p class="settings-desc">
        登录 <a href="https://fanqienovel.com/main/writer/" target="_blank" rel="noreferrer">番茄作家后台</a> 后，
        在浏览器 F12 → Network 中任选一条 <code>/api/author/</code> 请求，复制请求头中的
        <code>Cookie</code> 与 <code>X-Secsdk-Csrf-Token</code>。凭证加密保存在服务端，约 1–2 个月需更新。
      </p>
      <el-form v-loading="fanqieLoading" label-width="140px" class="settings-form">
        <el-form-item label="凭证状态">
          <el-tag v-if="fanqieStatus?.configured && !fanqieStatus.isExpired" type="success">已配置</el-tag>
          <el-tag v-else-if="fanqieStatus?.configured" type="danger">已过期</el-tag>
          <el-tag v-else type="info">未配置</el-tag>
          <span v-if="fanqieStatus?.expiresAt" class="fanqie-meta">过期：{{ formatFanqieDate(fanqieStatus.expiresAt) }}</span>
        </el-form-item>
        <el-form-item label="Cookie">
          <el-input
            v-model="fanqieForm.cookie"
            type="textarea"
            :rows="3"
            :disabled="!canWrite"
            placeholder="粘贴完整 Cookie"
          />
        </el-form-item>
        <el-form-item label="CSRF Token">
          <el-input v-model="fanqieForm.csrfToken" :disabled="!canWrite" placeholder="X-Secsdk-Csrf-Token" />
        </el-form-item>
      </el-form>
      <div class="action-row inner-action-row">
        <CyberButton v-if="canWrite" :disabled="fanqieSaving" @click="saveFanqieCredential">
          {{ fanqieSaving ? '验证保存中...' : '保存番茄凭证' }}
        </CyberButton>
        <CyberButton plain :disabled="fanqieLoading" @click="loadFanqieStatus">刷新状态</CyberButton>
      </div>
    </CyberCard>

    <CyberCard title="七猫作家中心凭证" class="panel-card asset-card">
      <p class="settings-desc">
        <strong>以下均为选填。</strong>推荐使用 Playwright 浏览器发布，无需配置 Cookie。
        若需实验性 API 直连发布，可登录
        <a href="https://zuozhe.qimao.com/" target="_blank" rel="noreferrer">七猫作家中心</a> 后在 F12 → Network 复制
        <code>Cookie</code> 与 <code>X-Csrf-Token</code>。抓包步骤见 <code>docs/qimao-draft-capture.md</code>。
      </p>
      <el-form v-loading="qimaoLoading" label-width="140px" class="settings-form">
        <el-form-item label="凭证状态">
          <el-tag v-if="qimaoStatus?.configured && !qimaoStatus.isExpired" type="success">已配置</el-tag>
          <el-tag v-else-if="qimaoStatus?.configured" type="danger">已过期</el-tag>
          <el-tag v-else type="info">未配置</el-tag>
          <span v-if="qimaoStatus?.expiresAt" class="fanqie-meta">过期：{{ formatFanqieDate(qimaoStatus.expiresAt) }}</span>
        </el-form-item>
        <el-form-item label="Cookie（选填）">
          <el-input
            v-model="qimaoForm.cookie"
            type="textarea"
            :rows="3"
            :disabled="!canWrite"
            placeholder="仅 API 发布需要，Playwright 可留空"
          />
        </el-form-item>
        <el-form-item label="CSRF Token（选填）">
          <el-input v-model="qimaoForm.csrfToken" :disabled="!canWrite" placeholder="仅 API 发布需要，Playwright 可留空" />
        </el-form-item>

        <el-divider content-position="left">Playwright 浏览器发布（选填）</el-divider>

        <el-form-item label="载荷 JSON 目录（选填）">
          <el-input
            v-model="form.qimaoBrowserPublishPayloadDirectory"
            :disabled="!canWrite"
            clearable
            placeholder="例如 C:\Users\你\Downloads\qimao-publish（留空使用默认）"
          />
        </el-form-item>
        <el-form-item label="Playwright 工具目录（选填）">
          <el-input
            v-model="form.qimaoBrowserPublishToolDirectory"
            :disabled="!canWrite"
            clearable
            placeholder="例如 F:\cursorProject\90\tools\qimao-browser-publish"
          />
        </el-form-item>
        <el-alert type="info" show-icon :closable="false" class="settings-tip">
          <template #title>路径说明</template>
          <ul class="tip-list">
            <li>路径均为选填；留空则使用下方默认目录</li>
            <li>请填写 API 服务所在机器上的绝对路径；发布时 JSON 会保存到载荷目录，并自动生成带完整路径的终端命令</li>
            <li v-if="settings?.qimaoBrowserPublishPayloadDirectory">
              当前载荷目录：<code>{{ settings.qimaoBrowserPublishPayloadDirectory }}</code>
            </li>
            <li v-else>
              默认载荷目录：<code>{{ settings?.defaultQimaoBrowserPublishPayloadDirectoryHint ?? '—' }}</code>
            </li>
            <li v-if="settings?.qimaoBrowserPublishToolDirectory">
              当前工具目录：<code>{{ settings.qimaoBrowserPublishToolDirectory }}</code>
            </li>
            <li v-else>
              默认工具目录：<code>{{ settings?.defaultQimaoBrowserPublishToolDirectoryHint ?? '—' }}</code>
            </li>
          </ul>
        </el-alert>
      </el-form>
      <div class="action-row inner-action-row">
        <CyberButton v-if="canWrite" :disabled="qimaoSaving" @click="saveQimaoCredential">
          {{ qimaoSaving ? '保存中...' : '保存七猫凭证（选填）' }}
        </CyberButton>
        <CyberButton plain :disabled="qimaoLoading" @click="loadQimaoStatus">刷新状态</CyberButton>
      </div>
    </CyberCard>

    <CyberCard title="微信公众号凭证" class="panel-card asset-card">
      <p class="settings-desc">
        在<a href="https://mp.weixin.qq.com/" target="_blank" rel="noreferrer">微信公众平台</a> 获取 AppID 与 AppSecret，用于将短篇保存到<strong>草稿箱</strong>（不自动发布）。
      </p>
      <el-form label-width="140px" class="settings-form">
        <el-form-item label="AppId">
          <el-input v-model="wechatForm.appId" :disabled="!canWrite" />
        </el-form-item>
        <el-form-item label="AppSecret">
          <el-input v-model="wechatForm.appSecret" type="password" show-password :disabled="!canWrite" />
        </el-form-item>
        <el-form-item label="作者名">
          <el-input v-model="wechatForm.authorName" :disabled="!canWrite" placeholder="草稿作者字段" />
        </el-form-item>
      </el-form>
      <div class="action-row inner-action-row">
        <CyberButton v-if="canWrite" :disabled="platformSaving" @click="saveWeChat">保存公众号凭证</CyberButton>
      </div>
    </CyberCard>

    <CyberCard title="七猫 API 探测" class="panel-card asset-card">
      <p class="settings-desc">
        七猫作家后台无公开 API，抓包后将路径写入服务端
        <code>appsettings.json → Qimao</code>。凭证为选填，仅探测 API 时需要。详见 <code>docs/qimao-draft-capture.md</code>。
      </p>
      <div class="action-row inner-action-row">
        <CyberButton plain :disabled="qimaoProbeLoading || !qimaoStatus?.configured" @click="runQimaoProbe">
          {{ qimaoProbeLoading ? '探测中...' : '探测七猫 API 路径' }}
        </CyberButton>
      </div>
      <el-alert
        v-if="qimaoProbeResult?.configHint"
        type="info"
        show-icon
        :closable="false"
        class="settings-tip"
        :title="qimaoProbeResult.credentialValid ? '配置建议' : '无法探测'"
      >
        <pre class="probe-hint">{{ qimaoProbeResult.configHint }}</pre>
      </el-alert>
      <el-table
        v-if="qimaoProbeResult?.results?.length"
        :data="qimaoProbeResult.results"
        size="small"
        stripe
        class="probe-table"
      >
        <el-table-column prop="operation" label="操作" width="100" />
        <el-table-column prop="path" label="Path" min-width="220" show-overflow-tooltip />
        <el-table-column label="状态" width="100">
          <template #default="{ row }">
            <el-tag size="small" :type="probeStatusType(row.status)">{{ probeStatusLabel(row.status) }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="message" label="说明" min-width="160" show-overflow-tooltip />
      </el-table>
    </CyberCard>

    <CyberCard title="短故事 API 探测" class="panel-card asset-card">
      <p class="settings-desc">
        番茄「短故事」专区无公开 API，需在浏览器抓包后将路径写入服务端
        <code>appsettings.json → Fanqie → ShortStory*Path</code>。
        抓包步骤见项目文档 <code>docs/fanqie-short-story-capture.md</code>。
      </p>
      <div class="action-row inner-action-row">
        <CyberButton plain :disabled="probeLoading || !fanqieStatus?.configured" @click="runShortStoryProbe">
          {{ probeLoading ? '探测中...' : '探测短故事 API 路径' }}
        </CyberButton>
      </div>
      <el-alert
        v-if="probeResult?.configHint"
        type="info"
        show-icon
        :closable="false"
        class="settings-tip"
        :title="probeResult.credentialValid ? '配置建议' : '无法探测'"
      >
        <pre class="probe-hint">{{ probeResult.configHint }}</pre>
      </el-alert>
      <el-table
        v-if="probeResult?.results?.length"
        :data="probeResult.results"
        size="small"
        stripe
        class="probe-table"
      >
        <el-table-column prop="operation" label="操作" width="90" />
        <el-table-column prop="path" label="Path" min-width="220" show-overflow-tooltip />
        <el-table-column label="状态" width="100">
          <template #default="{ row }">
            <el-tag size="small" :type="probeStatusType(row.status)">{{ probeStatusLabel(row.status) }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="当前配置" width="90">
          <template #default="{ row }">{{ row.isConfigured ? '是' : '' }}</template>
        </el-table-column>
        <el-table-column prop="message" label="说明" min-width="160" show-overflow-tooltip />
      </el-table>
    </CyberCard>

    <div class="action-row">
      <CyberButton v-if="canWrite" :disabled="saving || loading" @click="onSave">
        {{ saving ? '保存中...' : '保存配置' }}
      </CyberButton>
      <el-alert v-else type="warning" show-icon :closable="false" title="当前账户无修改写作配置的权限，仅可查看。" />
      <CyberButton plain :disabled="loading" @click="loadSettings">刷新</CyberButton>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue';
import { ElMessage } from 'element-plus';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import {
  getNovelWritingSettings,
  updateNovelWritingSettings,
  type NovelWritingSettings
} from '../../api/novel';
import {
  getFanqieCredentialStatus,
  saveFanqieCredential as apiSaveFanqieCredential,
  probeFanqieShortStoryPaths,
  type FanqieCredentialStatus,
  type FanqieShortStoryProbeResult
} from '../../api/fanqie';
import {
  getQimaoCredentialStatus,
  saveQimaoCredential as apiSaveQimaoCredential,
  probeQimaoPaths,
  type QimaoCredentialStatus,
  type QimaoPathProbeResult
} from '../../api/qimao';
import {
  saveWeChatMpCredential
} from '../../api/publishPlatform';
import { getErrorMessage } from '../../api/http';
import { usePermission } from '../../composables/usePermission';
import { PermissionCodes } from '../../api/rbac';

const { hasPermission } = usePermission();
const canWrite = computed(() => hasPermission(PermissionCodes.writingSettingsWrite));

const loading = ref(false);
const saving = ref(false);
const fanqieLoading = ref(false);
const fanqieSaving = ref(false);
const qimaoLoading = ref(false);
const qimaoSaving = ref(false);
const qimaoProbeLoading = ref(false);
const qimaoProbeResult = ref<QimaoPathProbeResult | null>(null);
const probeLoading = ref(false);
const probeResult = ref<FanqieShortStoryProbeResult | null>(null);
const settings = ref<NovelWritingSettings | null>(null);
const fanqieStatus = ref<FanqieCredentialStatus | null>(null);
const qimaoStatus = ref<QimaoCredentialStatus | null>(null);

const form = reactive({
  chapterAnalysisConcurrency: 3,
  exportDirectory: '',
  qimaoBrowserPublishPayloadDirectory: '',
  qimaoBrowserPublishToolDirectory: ''
});

const fanqieForm = reactive({
  cookie: '',
  csrfToken: ''
});

const qimaoForm = reactive({
  cookie: '',
  csrfToken: ''
});

const wechatForm = reactive({
  appId: '',
  appSecret: '',
  authorName: ''
});

const platformSaving = ref(false);

onMounted(() => {
  void loadSettings();
  void loadFanqieStatus();
  void loadQimaoStatus();
});

async function loadSettings() {
  loading.value = true;
  try {
    settings.value = await getNovelWritingSettings();
    form.chapterAnalysisConcurrency = settings.value.chapterAnalysisConcurrency;
    form.exportDirectory = settings.value.exportDirectory ?? '';
    form.qimaoBrowserPublishPayloadDirectory = settings.value.qimaoBrowserPublishPayloadDirectory ?? '';
    form.qimaoBrowserPublishToolDirectory = settings.value.qimaoBrowserPublishToolDirectory ?? '';
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载写作配置失败'));
  } finally {
    loading.value = false;
  }
}

async function onSave() {
  saving.value = true;
  try {
    settings.value = await updateNovelWritingSettings({
      chapterAnalysisConcurrency: form.chapterAnalysisConcurrency,
      exportDirectory: form.exportDirectory.trim() || null,
      qimaoBrowserPublishPayloadDirectory: form.qimaoBrowserPublishPayloadDirectory.trim() || null,
      qimaoBrowserPublishToolDirectory: form.qimaoBrowserPublishToolDirectory.trim() || null
    });
    form.chapterAnalysisConcurrency = settings.value.chapterAnalysisConcurrency;
    form.exportDirectory = settings.value.exportDirectory ?? '';
    form.qimaoBrowserPublishPayloadDirectory = settings.value.qimaoBrowserPublishPayloadDirectory ?? '';
    form.qimaoBrowserPublishToolDirectory = settings.value.qimaoBrowserPublishToolDirectory ?? '';
    ElMessage.success('写作配置已保存');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存失败'));
  } finally {
    saving.value = false;
  }
}

async function loadFanqieStatus() {
  fanqieLoading.value = true;
  try {
    fanqieStatus.value = await getFanqieCredentialStatus();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载番茄凭证状态失败'));
  } finally {
    fanqieLoading.value = false;
  }
}

async function saveFanqieCredential() {
  if (!fanqieForm.cookie.trim() || !fanqieForm.csrfToken.trim()) {
    ElMessage.warning('请填写 Cookie 与 CSRF Token');
    return;
  }
  fanqieSaving.value = true;
  try {
    fanqieStatus.value = await apiSaveFanqieCredential({
      cookie: fanqieForm.cookie.trim(),
      csrfToken: fanqieForm.csrfToken.trim()
    });
    fanqieForm.cookie = '';
    fanqieForm.csrfToken = '';
    ElMessage.success('番茄凭证已保存并验证通过');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存番茄凭证失败'));
  } finally {
    fanqieSaving.value = false;
  }
}

async function loadQimaoStatus() {
  qimaoLoading.value = true;
  try {
    qimaoStatus.value = await getQimaoCredentialStatus();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载七猫凭证状态失败'));
  } finally {
    qimaoLoading.value = false;
  }
}

async function saveQimaoCredential() {
  const cookie = qimaoForm.cookie.trim();
  const csrfToken = qimaoForm.csrfToken.trim();
  if (!cookie && !csrfToken) {
    ElMessage.info('未填写凭证可跳过；Playwright 路径请在下方填写后点页面底部「保存配置」');
    return;
  }
  if (!cookie || !csrfToken) {
    ElMessage.warning('保存 API 凭证时需同时填写 Cookie 与 CSRF Token，或两项均留空');
    return;
  }
  qimaoSaving.value = true;
  try {
    qimaoStatus.value = await apiSaveQimaoCredential({
      cookie,
      csrfToken
    });
    qimaoForm.cookie = '';
    qimaoForm.csrfToken = '';
    ElMessage.success('七猫凭证已保存并验证通过');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存七猫凭证失败'));
  } finally {
    qimaoSaving.value = false;
  }
}

async function runQimaoProbe() {
  qimaoProbeLoading.value = true;
  try {
    qimaoProbeResult.value = await probeQimaoPaths();
    ElMessage.success('七猫 API 探测完成');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '探测失败'));
  } finally {
    qimaoProbeLoading.value = false;
  }
}

async function saveWeChat() {
  if (!wechatForm.appId.trim() || !wechatForm.appSecret.trim()) {
    ElMessage.warning('请填写 AppId 与 AppSecret');
    return;
  }
  platformSaving.value = true;
  try {
    await saveWeChatMpCredential({
      appId: wechatForm.appId.trim(),
      appSecret: wechatForm.appSecret.trim(),
      authorName: wechatForm.authorName.trim() || undefined
    });
    wechatForm.appSecret = '';
    ElMessage.success('公众号凭证已保存');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存失败'));
  } finally {
    platformSaving.value = false;
  }
}

function formatFanqieDate(value: string) {
  return new Intl.DateTimeFormat('zh-CN', {
    year: 'numeric', month: '2-digit', day: '2-digit'
  }).format(new Date(value));
}

function probeStatusLabel(status: string) {
  const map: Record<string, string> = {
    ok: '成功',
    reachable: '可达',
    not_found: '无效',
    auth_error: '鉴权失败',
    unknown: '未知'
  };
  return map[status] ?? status;
}

function probeStatusType(status: string) {
  if (status === 'ok') return 'success';
  if (status === 'reachable') return 'warning';
  if (status === 'auth_error') return 'danger';
  return 'info';
}

async function runShortStoryProbe() {
  probeLoading.value = true;
  try {
    probeResult.value = await probeFanqieShortStoryPaths();
    ElMessage.success('探测完成，请查看下方表格与配置建议');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '短故事 API 探测失败'));
  } finally {
    probeLoading.value = false;
  }
}
</script>

<style scoped>
.writing-settings {
  display: flex;
  flex-direction: column;
  gap: 16px;
  height: auto;
  min-height: min-content;
  overflow: visible;
  padding-bottom: 24px;
}

.writing-settings :deep(.panel-card),
.writing-settings :deep(.asset-card) {
  flex: none;
  min-height: unset;
  height: auto;
  overflow: visible;
}

.writing-settings :deep(.el-card__body) {
  overflow: visible;
}

.settings-desc {
  margin: 0 0 20px;
  color: var(--color-text-secondary);
  line-height: 1.65;
}

.settings-form {
  max-width: 720px;
}

.concurrency-field {
  width: min(100%, 520px);
}

.settings-tip {
  margin: 8px 0 20px;
}

.tip-list {
  margin: 8px 0 0;
  padding-left: 18px;
  line-height: 1.7;
}

.readonly-meta {
  margin-bottom: 20px;
}

.action-row {
  display: flex;
  gap: 12px;
  flex-wrap: wrap;
}

.inner-action-row {
  margin-top: 4px;
}

.fanqie-meta {
  margin-left: 10px;
  font-size: 12px;
  color: var(--color-text-muted);
}

.probe-hint {
  white-space: pre-wrap;
  margin: 0;
  font-size: 13px;
  line-height: 1.6;
}

.probe-table {
  margin-top: 12px;
}
</style>
