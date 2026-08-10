<template>
  <section class="qimao-short-story-panel">
    <el-alert
      type="info"
      show-icon
      :closable="false"
      title="Playwright 浏览器发布（推荐）"
      description="绑定短篇 ID 后导出任务，由 Playwright 打开七猫编辑页、填入正文并存草稿。见 tools/qimao-browser-publish/README.md"
    />

    <div class="binding-row">
      <span class="binding-label">七猫短篇：</span>
      <template v-if="binding && binding.contentKind === 1">
        <el-tag type="success">{{ binding.qimaoBookName || binding.qimaoBookId }}</el-tag>
        <CyberButton plain @click="openBindDialog">更换绑定</CyberButton>
      </template>
      <CyberButton v-else plain @click="openBindDialog">绑定短篇</CyberButton>
    </div>

    <template v-if="binding && binding.contentKind === 1">
      <div class="publish-form">
        <span class="select-count">
          正文 {{ profile.generatedChapterCount > 0 ? '已就绪' : '未生成' }}
          · 约 {{ (profile.totalWordCount ?? 0).toLocaleString() }} 字
        </span>
        <CyberButton :disabled="!canPublish || browserExporting" @click="exportBrowserPublish">
          {{ browserExporting ? '准备中...' : 'Playwright 发布到草稿' }}
        </CyberButton>
      </div>

      <el-alert v-if="lastPublishCommand" type="success" :closable="false" class="command-hint" title="终端执行">
        <p v-if="lastSavedFilePath" class="saved-path">载荷已保存：<code>{{ lastSavedFilePath }}</code></p>
        <pre class="command-pre">{{ lastPublishCommand }}</pre>
        <CyberButton plain size="small" @click="copyCommand">复制命令</CyberButton>
      </el-alert>
    </template>

    <el-dialog v-model="bindVisible" title="绑定七猫短篇" width="480px" destroy-on-close>
      <el-form label-position="top">
        <el-form-item label="短篇名称">
          <el-input v-model="manualStoryName" :placeholder="novelTitle" />
        </el-form-item>
        <el-form-item label="短篇 ID 或编辑页 URL" required>
          <el-input
            v-model="manualStoryInput"
            placeholder="123456 或 https://zuozhe.qimao.com/front/page/editor/123456"
          />
        </el-form-item>
      </el-form>
      <template #footer>
        <CyberButton plain @click="bindVisible = false">取消</CyberButton>
        <CyberButton :loading="bindingSaving" @click="confirmBind">确认绑定</CyberButton>
      </template>
    </el-dialog>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { ElMessage } from 'element-plus';
import type { NovelBookProfile } from '../../api/novel';
import {
  bindQimaoBookManual,
  exportQimaoBrowserPublish,
  getQimaoBinding,
  type QimaoBookBindingItem
} from '../../api/qimao';
import CyberButton from '../CyberButton.vue';

const props = defineProps<{
  novelId: string;
  novelTitle: string;
  profile: NovelBookProfile;
}>();

const binding = ref<QimaoBookBindingItem | null>(null);
const browserExporting = ref(false);
const bindVisible = ref(false);
const bindingSaving = ref(false);
const manualStoryInput = ref('');
const manualStoryName = ref('');
const lastSavedFilePath = ref('');
const lastPublishCommand = ref('');

const canPublish = computed(() => props.profile.generatedChapterCount > 0);

const chapterId = computed(() => {
  const ch = [...(props.profile.chapters ?? [])].sort((a, b) => a.chapterNumber - b.chapterNumber)[0];
  return ch?.id;
});

function parseStoryIdFromInput(input: string): string {
  const trimmed = input.trim();
  const patterns = [/editor\/(\d+)/i, /short-story\/(\d+)/i, /story\/(\d+)/i];
  for (const pattern of patterns) {
    const match = trimmed.match(pattern);
    if (match) return match[1];
  }
  return trimmed;
}

async function refreshBinding() {
  binding.value = await getQimaoBinding(props.novelId);
}

function openBindDialog() {
  bindVisible.value = true;
  manualStoryName.value = binding.value?.qimaoBookName ?? props.novelTitle;
  manualStoryInput.value = binding.value?.qimaoBookId?.startsWith('manual-') ? '' : (binding.value?.qimaoBookId ?? '');
}

async function confirmBind() {
  const storyId = parseStoryIdFromInput(manualStoryInput.value);
  if (!storyId) {
    ElMessage.warning('请填写短篇 ID 或编辑页 URL');
    return;
  }
  bindingSaving.value = true;
  try {
    binding.value = await bindQimaoBookManual(props.novelId, {
      qimaoBookName: manualStoryName.value.trim() || props.novelTitle,
      qimaoBookId: storyId
    });
    bindVisible.value = false;
    ElMessage.success('已绑定短篇');
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '绑定失败');
  } finally {
    bindingSaving.value = false;
  }
}

async function exportBrowserPublish() {
  if (!chapterId.value) {
    ElMessage.warning('暂无正文章节');
    return;
  }
  browserExporting.value = true;
  try {
    const result = await exportQimaoBrowserPublish(props.novelId, [chapterId.value]);
    lastSavedFilePath.value = result.savedFilePath;
    lastPublishCommand.value = result.publishCommand;
    ElMessage.success(`已保存发布任务到 ${result.savedFilePath}`);
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '导出失败');
  } finally {
    browserExporting.value = false;
  }
}

async function copyCommand() {
  if (!lastPublishCommand.value) return;
  try {
    await navigator.clipboard.writeText(lastPublishCommand.value);
    ElMessage.success('命令已复制');
  } catch {
    ElMessage.error('复制失败');
  }
}

onMounted(() => { void refreshBinding(); });
</script>

<style scoped>
.qimao-short-story-panel { margin-top: 8px; }
.binding-row { display: flex; align-items: center; flex-wrap: wrap; gap: 8px; margin-bottom: 12px; }
.binding-label { font-weight: 500; }
.publish-form { display: flex; align-items: center; flex-wrap: wrap; gap: 12px; margin-bottom: 12px; }
.select-count { font-size: 13px; color: var(--el-text-color-secondary); }
.command-hint { margin-top: 12px; }
.command-pre { margin: 8px 0; white-space: pre-wrap; font-size: 12px; }
.saved-path { margin: 0 0 8px; font-size: 12px; color: var(--el-text-color-secondary); }
</style>
