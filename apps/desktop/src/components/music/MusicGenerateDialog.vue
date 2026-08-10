<template>
  <el-dialog
    v-model="visible"
    title="Suno 生成参数"
    width="560px"
    append-to-body
    destroy-on-close
    @open="onOpen"
  >    <el-alert
      v-if="meta.skillName"
      :title="`当前 SKILL：${meta.skillName}`"
      type="info"
      :closable="false"
      show-icon
      class="mb-12"
    />
    <el-alert
      :title="meta.usesCustomMode ? '专业模式：使用歌词 + style_tags' : '灵感模式：使用 description（无歌词）'"
      type="success"
      :closable="false"
      show-icon
      class="mb-12"
    />

    <el-form v-loading="loading" label-width="110px">
      <el-form-item label="Suno 模型">
        <el-select v-model="form.model" style="width: 100%">
          <el-option v-for="m in sunoModels" :key="m" :label="m" :value="m" />
        </el-select>
      </el-form-item>
      <el-form-item label="纯音乐">
        <el-switch v-model="form.instrumental" />
      </el-form-item>
      <el-form-item label="歌曲标题">
        <el-input v-model="form.songTitle" placeholder="song_title" />
      </el-form-item>
      <el-form-item v-if="meta.usesCustomMode" label="Style Tags">
        <el-input v-model="form.styleTags" type="textarea" :rows="2" placeholder="英文逗号分隔，如 Mandopop, R&B, warm male vocal" />
      </el-form-item>
      <el-form-item v-if="meta.usesCustomMode" label="Negative Tags">
        <el-input v-model="form.negativeTags" type="textarea" :rows="2" placeholder="不希望出现的风格，如 noise, low quality" />
      </el-form-item>
      <el-form-item v-if="!meta.usesCustomMode" label="Description">
        <el-input v-model="form.description" type="textarea" :rows="3" placeholder="灵感模式歌曲描述" />
      </el-form-item>
      <el-form-item label="时长（秒）">
        <el-input-number v-model="form.durationSeconds" :min="30" :max="360" :step="30" />
        <p class="duration-hint">写歌词时会按此时长规划段落与行数；Suno 实际成片通常在 2–4 分钟。</p>
      </el-form-item>
    </el-form>

    <template #footer>
      <CyberButton plain @click="visible = false" :disabled="submitting || confirming">取消</CyberButton>
      <CyberButton :loading="submitting || confirming" @click="confirm">开始生成</CyberButton>
    </template>
  </el-dialog>
</template>

<script setup lang="ts">
import { reactive, ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import CyberButton from '../CyberButton.vue';
import { getMusicSunoDefaults, type SunoGenerationOptions } from '../../api/music';
import { getErrorMessage } from '../../api/http';

const props = defineProps<{
  projectId?: string;
  trackId?: string;
  confirming?: boolean;
  initialDurationSeconds?: number;
}>();

const emit = defineEmits<{
  confirm: [payload: { durationSeconds: number; suno: SunoGenerationOptions }];
}>();

const visible = defineModel<boolean>({ default: false });

const sunoModels = [
  'suno-v5-5',
  'suno-v5',
  'suno-v4-5',
  'suno-v4-5-plus',
  'suno-v4'
];

const loading = ref(false);
const submitting = ref(false);
const meta = reactive({
  skillName: '',
  usesCustomMode: true
});

const form = reactive({
  model: 'suno-v5-5',
  instrumental: false,
  songTitle: '',
  styleTags: '',
  negativeTags: '',
  description: '',
  durationSeconds: 30
});

async function onOpen() {
  if (!props.projectId || !props.trackId) return;
  loading.value = true;
  try {
    if (props.initialDurationSeconds && props.initialDurationSeconds >= 30) {
      form.durationSeconds = Math.min(360, props.initialDurationSeconds);
    } else {
      const stored = sessionStorage.getItem('music-target-duration-seconds');
      const storedDuration = stored ? Number.parseInt(stored, 10) : Number.NaN;
      if (Number.isFinite(storedDuration)) {
        form.durationSeconds = Math.min(360, Math.max(30, storedDuration));
      }
    }

    const data = await getMusicSunoDefaults(props.projectId, props.trackId);
    meta.skillName = data.skillName ?? '';
    meta.usesCustomMode = data.usesCustomMode;
    form.model = data.defaults.model ?? 'suno-v5-5';
    if (!sunoModels.includes(form.model)) {
      form.model = 'suno-v5-5';
    }
    form.instrumental = data.defaults.instrumental ?? false;
    form.songTitle = data.defaults.songTitle ?? '';
    form.styleTags = data.defaults.styleTags ?? '';
    form.negativeTags = data.defaults.negativeTags ?? '';
    form.description = data.defaults.description ?? '';
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载 Suno 默认参数失败'));
  } finally {
    loading.value = false;
  }
}

function confirm() {
  if (submitting.value || props.confirming) return;
  submitting.value = true;
  try {
    const suno: SunoGenerationOptions = {
      model: form.model,
      instrumental: form.instrumental,
      songTitle: form.songTitle.trim() || undefined,
      styleTags: meta.usesCustomMode ? form.styleTags.trim() || undefined : undefined,
      negativeTags: meta.usesCustomMode ? form.negativeTags.trim() || undefined : undefined,
      description: !meta.usesCustomMode ? form.description.trim() || undefined : undefined
    };
    emit('confirm', { durationSeconds: form.durationSeconds, suno });
  } finally {
    submitting.value = false;
  }
}

watch(visible, v => {
  if (v) void onOpen();
});
</script>

<style scoped>
.mb-12 {
  margin-bottom: 12px;
}

.duration-hint {
  margin: 6px 0 0;
  font-size: 12px;
  line-height: 1.5;
  color: var(--el-text-color-secondary);
}
</style>
