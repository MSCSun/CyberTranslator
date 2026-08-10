<template>

  <section class="wechat-mp-panel">

    <el-alert type="info" show-icon :closable="false" title="微信公众号 · 仅保存草稿"

      description="需在写作配置中填写 AppId / AppSecret。正文将上传到公众号草稿箱，不会自动群发或发布。" />



    <div class="publish-form">

      <CyberButton :disabled="!canPublish || publishing" @click="submitPublish">

        {{ publishing ? '提交中...' : '保存到公众号草稿' }}

      </CyberButton>

    </div>



    <el-table v-if="tasks.length" :data="tasks" size="small" class="task-table">

      <el-table-column label="状态" width="90">

        <template #default="{ row }">{{ publishTaskStatusLabel(row.status) }}</template>

      </el-table-column>

      <el-table-column prop="remoteItemId" label="草稿 ID" min-width="120" show-overflow-tooltip />

      <el-table-column prop="lastError" label="说明" min-width="160" show-overflow-tooltip />

    </el-table>

  </section>

</template>



<script setup lang="ts">

import { computed, onMounted, onUnmounted, ref } from 'vue';

import { ElMessage } from 'element-plus';

import type { NovelBookProfile } from '../../api/novel';

import {

  listPlatformPublishTasks,

  publishTaskStatusLabel,

  submitPlatformPublish,

  type PublishPlatformTaskItem

} from '../../api/publishPlatform';

import CyberButton from '../CyberButton.vue';



const props = defineProps<{

  novelId: string;

  profile: NovelBookProfile;

}>();



const publishing = ref(false);

const tasks = ref<PublishPlatformTaskItem[]>([]);

let pollTimer: ReturnType<typeof setInterval> | null = null;



const canPublish = computed(() => props.profile.generatedChapterCount > 0);



async function refreshTasks() {

  tasks.value = await listPlatformPublishTasks(props.novelId, 'wechat_mp');

}



async function submitPublish() {

  publishing.value = true;

  try {

    await submitPlatformPublish(props.novelId, 'wechat_mp', 'draft');

    ElMessage.success('已提交公众号草稿任务');

    await refreshTasks();

  } catch (e) {

    ElMessage.error(e instanceof Error ? e.message : '提交失败');

  } finally {

    publishing.value = false;

  }

}



onMounted(async () => {

  await refreshTasks();

  pollTimer = setInterval(refreshTasks, 5000);

});



onUnmounted(() => {

  if (pollTimer) clearInterval(pollTimer);

});

</script>



<style scoped>

.publish-form { margin: 12px 0; }

.task-table { margin-top: 12px; }

</style>


