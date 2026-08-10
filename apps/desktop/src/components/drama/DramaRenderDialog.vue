<template>
  <el-dialog
    :model-value="modelValue"
    title="出素材 / 成片"
    width="560px"
    destroy-on-close
    @update:model-value="emit('update:modelValue', $event)"
  >
    <el-alert
      type="info"
      :closable="false"
      show-icon
      class="mb-12"
      title="推荐「仅出素材」：生成各镜配音与音效，不自动拼接。下载素材库后在剪映等软件自由替换与剪辑。"
    />
    <el-form label-width="120px">
      <el-form-item label="输出模式">
        <el-radio-group v-model="form.materialsOnly">
          <el-radio :value="true">仅出素材（不拼接）</el-radio>
          <el-radio :value="false">合成成片</el-radio>
        </el-radio-group>
      </el-form-item>
      <el-form-item v-if="!form.materialsOnly" label="一键精致">
        <el-switch v-model="form.polished" @change="onPolishedToggle" />
        <el-text size="small" type="info" class="ml-8">开启后自动勾选配音 / 音效 / 智能 BGM</el-text>
      </el-form-item>
      <el-form-item label="TTS 配音">
        <el-switch v-model="form.enableTts" />
      </el-form-item>
      <el-form-item label="镜头音效">
        <el-switch v-model="form.enableSfx" />
        <el-text size="small" type="info" class="ml-8">按分镜 sfx 关键词合成环境音</el-text>
      </el-form-item>
      <template v-if="!form.materialsOnly">
        <el-form-item label="智能 BGM">
          <el-switch v-model="form.enableBgm" />
        </el-form-item>
        <el-form-item v-if="form.enableBgm" label="匹配方式">
          <el-radio-group v-model="form.autoMatchBgm">
            <el-radio :value="true">自动匹配高潮情绪</el-radio>
            <el-radio :value="false">指定音乐项目</el-radio>
          </el-radio-group>
        </el-form-item>
        <el-form-item v-if="form.enableBgm && !form.autoMatchBgm" label="音乐项目">
          <el-select
            v-model="form.bgmMusicProjectId"
            filterable
            clearable
            placeholder="选择已有成曲的音乐项目"
            style="width: 100%"
            :loading="musicLoading"
          >
            <el-option
              v-for="p in musicProjects"
              :key="p.id"
              :label="formatMusicLabel(p)"
              :value="p.id"
              :disabled="p.readyTrackCount <= 0"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="拼接 Provider">
          <el-select v-model="form.providerName" placeholder="成片拼接不依赖外部图床" clearable style="width: 100%">
            <el-option label="Demo（仅本地拼接）" value="Demo" />
            <el-option v-for="p in providers" :key="p.id" :label="p.providerName" :value="p.providerName" />
          </el-select>
        </el-form-item>
      </template>
    </el-form>
    <template #footer>
      <CyberButton plain @click="emit('update:modelValue', false)">取消</CyberButton>
      <CyberButton :loading="submitting" @click="confirm">
        {{ form.materialsOnly ? '生成素材音轨' : '开始合成' }}
      </CyberButton>
    </template>
  </el-dialog>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import CyberButton from '../CyberButton.vue';
import { listDramaProviders, type DramaProviderItem } from '../../api/drama';
import { listMusicProjects, type MusicProjectSummary } from '../../api/music';

const props = defineProps<{ modelValue: boolean }>();
const emit = defineEmits<{
  'update:modelValue': [value: boolean];
  confirm: [payload: {
    providerName?: string;
    enableTts: boolean;
    enableBgm: boolean;
    bgmMusicProjectId?: string;
    enableSfx: boolean;
    autoMatchBgm: boolean;
    materialsOnly: boolean;
  }];
}>();

const providers = ref<DramaProviderItem[]>([]);
const musicProjects = ref<MusicProjectSummary[]>([]);
const musicLoading = ref(false);
const submitting = ref(false);
const form = reactive({
  materialsOnly: true,
  polished: true,
  providerName: 'Demo' as string | undefined,
  enableTts: true,
  enableSfx: true,
  enableBgm: true,
  autoMatchBgm: true,
  bgmMusicProjectId: '' as string
});

function onPolishedToggle(on: boolean | string | number) {
  if (on) {
    form.enableTts = true;
    form.enableSfx = true;
    form.enableBgm = true;
    form.autoMatchBgm = true;
  }
}

function formatMusicLabel(p: MusicProjectSummary) {
  const ready = p.readyTrackCount > 0 ? `${p.readyTrackCount} 条成曲` : '无成曲';
  return `${p.title}（${ready}）`;
}

async function loadProviders() {
  try {
    providers.value = await listDramaProviders();
    if (!form.providerName) form.providerName = 'Demo';
  } catch {
    providers.value = [];
  }
}

async function loadMusicProjects() {
  musicLoading.value = true;
  try {
    musicProjects.value = await listMusicProjects(1, 50);
  } catch {
    musicProjects.value = [];
  } finally {
    musicLoading.value = false;
  }
}

function confirm() {
  if (!form.materialsOnly && form.enableBgm && !form.autoMatchBgm && !form.bgmMusicProjectId) {
    ElMessage.warning('请选择音乐项目，或改回「自动匹配」');
    return;
  }
  emit('confirm', {
    providerName: form.providerName || 'Demo',
    enableTts: form.enableTts,
    enableBgm: form.materialsOnly ? false : form.enableBgm,
    enableSfx: form.enableSfx,
    autoMatchBgm: form.autoMatchBgm,
    materialsOnly: form.materialsOnly,
    bgmMusicProjectId:
      !form.materialsOnly && form.enableBgm && !form.autoMatchBgm && form.bgmMusicProjectId
        ? form.bgmMusicProjectId
        : undefined
  });
}

watch(
  () => props.modelValue,
  visible => {
    if (visible) {
      void loadProviders();
      void loadMusicProjects();
    }
  }
);

onMounted(() => {
  if (props.modelValue) {
    void loadProviders();
    void loadMusicProjects();
  }
});
</script>

<style scoped>
.ml-8 {
  margin-left: 8px;
}
.mb-12 {
  margin-top: 0;
  margin-bottom: 12px;
}
</style>
