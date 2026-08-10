<template>
  <section class="fanqie-short-story-panel">
    <el-alert
      type="info"
      show-icon
      :closable="false"
      title="短故事默认走 article API 存草稿"
      description="编辑页 URL 如 fanqienovel.com/main/writer/publish-short/7657280206889026110，其中的数字 ID 即为绑定用的 book_id。存草稿对应 cover_article 接口；详见 docs/fanqie-short-story-capture.md。"
    />

    <div v-if="!credentialStatus?.configured || credentialStatus.isExpired" class="credential-hint">
      <el-alert
        type="error"
        show-icon
        :closable="false"
        :title="credentialStatus?.configured ? '番茄凭证已过期' : '尚未配置番茄凭证'"
      >
        请前往「写作配置」填写 Cookie 与 CSRF Token。
      </el-alert>
    </div>

    <div class="binding-row">
      <span class="binding-label">短故事作品：</span>
      <template v-if="binding && binding.contentKind === 1">
        <el-tag type="success">{{ binding.fanqieBookName || binding.fanqieBookId }}</el-tag>
        <CyberButton plain @click="openBindDialog">更换绑定</CyberButton>
      </template>
      <CyberButton v-else plain @click="openBindDialog">绑定番茄短故事</CyberButton>
    </div>

    <template v-if="binding && binding.contentKind === 1">
      <div class="publish-form">
        <el-form inline>
          <el-form-item label="发布模式">
            <el-radio-group v-model="publishMode">
              <el-radio-button value="draft">草稿上传</el-radio-button>
              <el-radio-button value="immediate">提交发布</el-radio-button>
            </el-radio-group>
          </el-form-item>
        </el-form>
      </div>

      <div class="chapter-select-toolbar">
        <span class="select-count">
          正文 {{ profile.generatedChapterCount > 0 ? '已就绪' : '未生成' }}
          · 约 {{ (profile.totalWordCount ?? 0).toLocaleString() }} 字
        </span>
        <CyberButton
          :disabled="!canPublish || publishing"
          @click="submitPublish"
        >
          {{ publishing ? '提交中...' : '提交到番茄短故事' }}
        </CyberButton>
      </div>

      <el-table v-if="tasks.length" :data="tasks" size="small" class="task-table">
        <el-table-column label="模式" width="100">
          <template #default="{ row }">{{ fanqiePublishModeLabel(row.mode) }}</template>
        </el-table-column>
        <el-table-column label="状态" width="100">
          <template #default="{ row }">{{ fanqieTaskStatusLabel(row.status) }}</template>
        </el-table-column>
        <el-table-column prop="lastError" label="说明" min-width="180" show-overflow-tooltip />
      </el-table>
    </template>

    <el-dialog v-model="bindVisible" title="绑定番茄短故事" width="560px" destroy-on-close>
      <el-tabs v-model="bindTab">
        <el-tab-pane label="选择已有" name="select">
          <CyberButton plain :loading="loadingStories" @click="loadStories">刷新短故事列表</CyberButton>
          <el-radio-group v-model="selectedStoryId" class="story-list">
            <el-radio v-for="s in remoteStories" :key="s.storyId" :value="s.storyId">
              {{ s.title }} ({{ s.storyId }})
            </el-radio>
          </el-radio-group>
          <el-empty v-if="!remoteStories.length && !loadingStories" description="暂无短故事或 API 路径需更新" />
        </el-tab-pane>
        <el-tab-pane label="编辑页 ID" name="id">
          <el-form label-position="top">
            <el-form-item label="短故事 ID 或编辑页 URL">
              <el-input
                v-model="manualStoryInput"
                placeholder="7657280206889026110 或 https://fanqienovel.com/main/writer/publish-short/7657280206889026110"
              />
            </el-form-item>
            <el-form-item label="显示名称（可选）">
              <el-input v-model="manualStoryName" :placeholder="novelTitle" />
            </el-form-item>
          </el-form>
        </el-tab-pane>
        <el-tab-pane label="创建新短故事" name="create">
          <el-alert
            type="info"
            :closable="false"
            show-icon
            title="创建接口"
            description="调用 POST /api/author/short_article/new/v0/ 获取 item_id；标题需在番茄编辑页内填写。"
            style="margin-bottom: 12px"
          />
          <el-form label-position="top">
            <el-form-item label="本地显示名称（可选，仅本系统绑定用）">
              <el-input v-model="createTitle" :placeholder="novelTitle" />
            </el-form-item>
          </el-form>
        </el-tab-pane>
      </el-tabs>
      <template #footer>
        <CyberButton plain @click="bindVisible = false">取消</CyberButton>
        <CyberButton :loading="bindingSaving" @click="confirmBind">确认绑定</CyberButton>
      </template>
    </el-dialog>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue';
import { ElMessage } from 'element-plus';
import type { NovelBookProfile } from '../../api/novel';
import {
  bindFanqieShortStory,
  fanqiePublishModeLabel,
  fanqieTaskStatusLabel,
  getFanqieBinding,
  getFanqieCredentialStatus,
  listFanqiePublishTasks,
  listFanqieRemoteShortStoriesForNovel,
  submitFanqieShortStoryPublish,
  type FanqieBookBindingItem,
  type FanqieCredentialStatus,
  type FanqiePublishTaskItem,
  type FanqieShortStorySummary
} from '../../api/fanqie';
import CyberButton from '../CyberButton.vue';

const props = defineProps<{
  novelId: string;
  novelTitle: string;
  profile: NovelBookProfile;
}>();

const credentialStatus = ref<FanqieCredentialStatus | null>(null);
const binding = ref<FanqieBookBindingItem | null>(null);
const tasks = ref<FanqiePublishTaskItem[]>([]);
const publishMode = ref<'draft' | 'immediate'>('draft');
const publishing = ref(false);

const bindVisible = ref(false);
const bindTab = ref<'select' | 'id' | 'create'>('id');
const loadingStories = ref(false);
const bindingSaving = ref(false);
const remoteStories = ref<FanqieShortStorySummary[]>([]);
const selectedStoryId = ref('');
const manualStoryInput = ref('');
const manualStoryName = ref('');
const createTitle = ref('');

let pollTimer: ReturnType<typeof setInterval> | null = null;

const canPublish = computed(() => props.profile.generatedChapterCount > 0);

async function refreshCredential() {
  credentialStatus.value = await getFanqieCredentialStatus();
}

async function refreshBinding() {
  binding.value = await getFanqieBinding(props.novelId);
}

async function refreshTasks() {
  tasks.value = await listFanqiePublishTasks(props.novelId);
}

async function loadStories() {
  loadingStories.value = true;
  try {
    remoteStories.value = await listFanqieRemoteShortStoriesForNovel(props.novelId);
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '加载短故事列表失败');
  } finally {
    loadingStories.value = false;
  }
}

async function openBindDialog() {
  bindVisible.value = true;
  createTitle.value = props.novelTitle;
  await loadStories();
}

function parseStoryIdFromInput(input: string): string {
  const trimmed = input.trim();
  const match = trimmed.match(/publish-short\/(\d+)/i);
  if (match) return match[1];
  return trimmed;
}

async function confirmBind() {
  bindingSaving.value = true;
  try {
    if (bindTab.value === 'select') {
      if (!selectedStoryId.value) {
        ElMessage.warning('请选择短故事');
        return;
      }
      const story = remoteStories.value.find(s => s.storyId === selectedStoryId.value);
      binding.value = await bindFanqieShortStory(props.novelId, {
        fanqieStoryId: selectedStoryId.value,
        fanqieStoryName: story?.title
      });
    } else if (bindTab.value === 'id') {
      const storyId = parseStoryIdFromInput(manualStoryInput.value);
      if (!storyId || !/^\d+$/.test(storyId)) {
        ElMessage.warning('请输入有效的短故事 ID 或 publish-short 编辑页 URL');
        return;
      }
      binding.value = await bindFanqieShortStory(props.novelId, {
        fanqieStoryId: storyId,
        fanqieStoryName: manualStoryName.value || props.novelTitle
      });
    } else {
      binding.value = await bindFanqieShortStory(props.novelId, {
        createTitle: createTitle.value || props.novelTitle,
        gender: props.profile.audienceGender || 0
      });
    }
    bindVisible.value = false;
    ElMessage.success('短故事绑定成功');
    await refreshTasks();
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '绑定失败');
  } finally {
    bindingSaving.value = false;
  }
}

async function submitPublish() {
  publishing.value = true;
  try {
    await submitFanqieShortStoryPublish(props.novelId, publishMode.value);
    ElMessage.success('已提交番茄短故事发布任务');
    await refreshTasks();
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '提交失败');
  } finally {
    publishing.value = false;
  }
}

onMounted(async () => {
  await refreshCredential();
  await refreshBinding();
  await refreshTasks();
  pollTimer = setInterval(refreshTasks, 5000);
});

onUnmounted(() => {
  if (pollTimer) clearInterval(pollTimer);
});
</script>

<style scoped>
.binding-row,
.chapter-select-toolbar,
.publish-form {
  margin: 12px 0;
}

.story-list {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 8px;
  margin-top: 12px;
}

.task-table {
  margin-top: 12px;
}
</style>
