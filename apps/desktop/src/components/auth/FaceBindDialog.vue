<template>
  <el-dialog
    :model-value="modelValue"
    title="人脸绑定"
    width="520px"
    destroy-on-close
    @update:model-value="emit('update:modelValue', $event)"
    @closed="onClosed"
  >
    <div class="face-bind">
      <el-alert
        :title="statusTitle"
        :type="faceBound ? 'success' : 'info'"
        show-icon
        :closable="false"
        class="face-bind__alert"
      />

      <FaceCapture
        v-if="modelValue"
        :busy="busy"
        :action-label="faceBound ? '重新采集并绑定' : '采集并绑定'"
        @capture="onCapture"
        @error="onError"
      />

      <el-alert
        v-if="errorMessage"
        :title="errorMessage"
        type="error"
        show-icon
        :closable="false"
      />
    </div>

    <template #footer>
      <el-button :disabled="busy" @click="emit('update:modelValue', false)">关闭</el-button>
      <el-button
        v-if="faceBound"
        type="danger"
        plain
        :loading="unbinding"
        :disabled="busy"
        @click="onUnbind"
      >
        解除绑定
      </el-button>
    </template>
  </el-dialog>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import { getErrorMessage } from '../../api/http';
import FaceCapture from './FaceCapture.vue';
import { useAuthStore } from '../../stores/auth';

const props = defineProps<{
  modelValue: boolean;
}>();

const emit = defineEmits<{
  'update:modelValue': [value: boolean];
}>();

const auth = useAuthStore();
const busy = ref(false);
const unbinding = ref(false);
const faceBound = ref(false);
const boundAt = ref<string | null>(null);
const errorMessage = ref('');

const statusTitle = computed(() => {
  if (!faceBound.value) {
    return '尚未绑定人脸。采集后即可在登录页使用人脸登录。';
  }
  const when = boundAt.value
    ? new Intl.DateTimeFormat('zh-CN', {
        dateStyle: 'medium',
        timeStyle: 'short'
      }).format(new Date(boundAt.value))
    : '';
  return when ? `已绑定人脸（${when}）` : '已绑定人脸';
});

async function refreshStatus() {
  try {
    const status = await auth.getFaceStatus();
    faceBound.value = status.bound;
    boundAt.value = status.boundAt ?? null;
  } catch (e) {
    errorMessage.value = getErrorMessage(e, '无法获取人脸绑定状态');
  }
}

watch(
  () => props.modelValue,
  (open) => {
    if (open) {
      errorMessage.value = '';
      void refreshStatus();
    }
  }
);

function onError(message: string) {
  errorMessage.value = message;
}

async function onCapture(imageBase64: string) {
  errorMessage.value = '';
  busy.value = true;
  try {
    const result = await auth.bindFace(imageBase64);
    faceBound.value = result.bound;
    boundAt.value = result.boundAt;
    ElMessage.success('人脸绑定成功');
  } catch (e) {
    errorMessage.value = getErrorMessage(e, '人脸绑定失败');
  } finally {
    busy.value = false;
  }
}

async function onUnbind() {
  try {
    await ElMessageBox.confirm('确定解除人脸绑定？之后将无法使用人脸登录。', '解除绑定', {
      type: 'warning',
      confirmButtonText: '解除',
      cancelButtonText: '取消'
    });
  } catch {
    return;
  }

  unbinding.value = true;
  errorMessage.value = '';
  try {
    await auth.unbindFace();
    faceBound.value = false;
    boundAt.value = null;
    ElMessage.success('已解除人脸绑定');
  } catch (e) {
    errorMessage.value = getErrorMessage(e, '解除绑定失败');
  } finally {
    unbinding.value = false;
  }
}

function onClosed() {
  errorMessage.value = '';
}
</script>

<style scoped>
.face-bind {
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.face-bind__alert {
  margin: 0;
}
</style>
