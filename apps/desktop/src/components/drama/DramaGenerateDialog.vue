<template>
  <el-dialog
    v-model="visible"
    :title="dialogTitle"
    width="520px"
    append-to-body
    destroy-on-close
    @open="onOpen"
  >
    <el-alert
      type="info"
      :closable="false"
      show-icon
      class="mb-12"
      :title="dialogHint"
    />

    <el-form label-width="110px">
      <template v-if="isLlmStage">
        <el-form-item label="温度">
          <el-slider v-model="form.temperature" :min="0.1" :max="1.5" :step="0.1" show-input />
        </el-form-item>
        <el-form-item v-if="showMaxShots" label="最多镜头">
          <el-input-number v-model="form.maxShots" :min="4" :max="40" />
        </el-form-item>
        <el-form-item label="补充说明">
          <el-input
            v-model="form.extraHint"
            type="textarea"
            :rows="3"
            placeholder="可选：节奏、题材偏好、禁忌等"
          />
        </el-form-item>
      </template>

      <template v-else>
        <el-form-item label="Provider">
          <el-select v-model="form.providerName" clearable placeholder="默认启用项" style="width: 100%">
            <el-option
              v-for="p in filteredProviders"
              :key="p.id"
              :label="`${p.providerName} · ${p.modelName || '默认模型'}`"
              :value="p.providerName"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="画幅">
          <el-select v-model="form.aspectRatio" style="width: 100%">
            <el-option label="9:16 竖屏" value="9:16" />
            <el-option label="16:9 横屏" value="16:9" />
            <el-option label="1:1" value="1:1" />
          </el-select>
        </el-form-item>
        <el-form-item v-if="showImageSize" label="出图尺寸">
          <el-select v-model="form.imageSize" style="width: 100%">
            <el-option label="1600×2848（竖屏 2K）" value="1600x2848" />
            <el-option label="1280×720" value="1280x720" />
            <el-option label="1024×1024" value="1024x1024" />
            <el-option label="2K 档" value="2K" />
          </el-select>
        </el-form-item>
        <el-form-item v-if="showClipDuration" label="镜头时长(秒)">
          <el-input-number v-model="form.clipDurationSec" :min="4" :max="10" :step="1" />
          <p class="hint">留空则用分镜自身时长；动态镜头通常钳制在 4–10 秒</p>
        </el-form-item>
        <el-form-item v-if="jobType === DramaJobType.Motion" label="生成音频">
          <el-switch v-model="form.generateAudio" />
        </el-form-item>
        <el-form-item v-if="jobType === DramaJobType.CharacterPortrait" label="指定角色">
          <el-input v-model="form.characterName" clearable placeholder="空=全部角色" />
        </el-form-item>
        <el-form-item v-if="showShotIndexes" label="镜头范围">
          <el-input
            v-model="form.shotIndexesText"
            placeholder="如 1,2,5；空=全部镜头"
          />
        </el-form-item>
      </template>
    </el-form>

    <template #footer>
      <CyberButton plain @click="visible = false">取消</CyberButton>
      <CyberButton :loading="confirming" @click="confirm">开始</CyberButton>
    </template>
  </el-dialog>
</template>

<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue';
import CyberButton from '../CyberButton.vue';
import {
  DramaJobType,
  DramaProviderPurpose,
  listDramaProviders,
  type DramaLlmOptions,
  type DramaMediaOptions,
  type DramaProviderItem
} from '../../api/drama';

const STORAGE_KEY = 'drama-generate-options-v1';

const props = defineProps<{
  jobType: number;
  confirming?: boolean;
}>();

const emit = defineEmits<{
  confirm: [payload: DramaLlmOptions & DramaMediaOptions & { stream?: boolean }];
}>();

const visible = defineModel<boolean>({ default: false });

const providers = ref<DramaProviderItem[]>([]);

const form = reactive({
  temperature: 0.7,
  maxShots: 20,
  extraHint: '',
  providerName: '' as string,
  aspectRatio: '9:16',
  imageSize: '1600x2848',
  clipDurationSec: 8 as number | undefined,
  generateAudio: false,
  characterName: '',
  shotIndexesText: ''
});

const isLlmStage = computed(() =>
  [DramaJobType.Script, DramaJobType.Storyboard, DramaJobType.CharacterSheet].includes(props.jobType as 0 | 1 | 2)
);

const showMaxShots = computed(() =>
  props.jobType === DramaJobType.Script || props.jobType === DramaJobType.Storyboard
);

const showImageSize = computed(() =>
  props.jobType === DramaJobType.CharacterPortrait || props.jobType === DramaJobType.Keyframe
);

const showClipDuration = computed(() =>
  props.jobType === DramaJobType.Keyframe || props.jobType === DramaJobType.Motion
);

const showShotIndexes = computed(() =>
  props.jobType === DramaJobType.Keyframe || props.jobType === DramaJobType.Motion
);

const providerPurpose = computed(() =>
  props.jobType === DramaJobType.Motion ? DramaProviderPurpose.Video : DramaProviderPurpose.Image
);

const filteredProviders = computed(() =>
  providers.value.filter(p => p.isEnabled && p.purpose === providerPurpose.value)
);

const dialogTitle = computed(() => {
  switch (props.jobType) {
    case DramaJobType.Script:
      return '生成参数 · 剧本';
    case DramaJobType.Storyboard:
      return '生成参数 · 分镜';
    case DramaJobType.CharacterSheet:
      return '生成参数 · 人物表';
    case DramaJobType.CharacterPortrait:
      return '生成参数 · 情绪版';
    case DramaJobType.Keyframe:
      return '生成参数 · 分镜图';
    case DramaJobType.Motion:
      return '生成参数 · 动态镜头';
    default:
      return '生成参数';
  }
});

const dialogHint = computed(() =>
  isLlmStage.value
    ? '模型在「系统 → AI 模型配置」按 DramaScript / DramaStoryboard / DramaCharacter 选择（推荐 Claude Sonnet 或 DeepSeek）。此处只调本次温度与补充说明。'
    : '图/视频在「漫剧 Provider」配置：推荐 HyunAPI（汇云）Image=FLUX、Video=可灵等；亦可用即梦。此处选择本次画幅、尺寸与时长。Free 档约 1 RPM。'
);

function loadSaved() {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return;
    const saved = JSON.parse(raw) as Record<string, unknown>;
    if (typeof saved.temperature === 'number') form.temperature = saved.temperature;
    if (typeof saved.maxShots === 'number') form.maxShots = saved.maxShots;
    if (typeof saved.aspectRatio === 'string') form.aspectRatio = saved.aspectRatio;
    if (typeof saved.imageSize === 'string') form.imageSize = saved.imageSize;
    if (typeof saved.clipDurationSec === 'number') form.clipDurationSec = saved.clipDurationSec;
    if (typeof saved.generateAudio === 'boolean') form.generateAudio = saved.generateAudio;
  } catch {
    /* ignore */
  }
}

function persist() {
  localStorage.setItem(
    STORAGE_KEY,
    JSON.stringify({
      temperature: form.temperature,
      maxShots: form.maxShots,
      aspectRatio: form.aspectRatio,
      imageSize: form.imageSize,
      clipDurationSec: form.clipDurationSec,
      generateAudio: form.generateAudio
    })
  );
}

async function onOpen() {
  loadSaved();
  form.extraHint = '';
  form.characterName = '';
  form.shotIndexesText = '';
  try {
    providers.value = await listDramaProviders();
    const match = filteredProviders.value[0];
    form.providerName = match?.providerName ?? '';
  } catch {
    providers.value = [];
  }
}

function parseShotIndexes(text: string): number[] | undefined {
  const parts = text
    .split(/[,，\s]+/)
    .map(s => s.trim())
    .filter(Boolean)
    .map(s => Number(s))
    .filter(n => Number.isFinite(n) && n > 0);
  return parts.length ? parts : undefined;
}

function confirm() {
  persist();
  if (isLlmStage.value) {
    emit('confirm', {
      temperature: form.temperature,
      extraHint: form.extraHint.trim() || undefined,
      maxShots: showMaxShots.value ? form.maxShots : undefined
    });
  } else {
    emit('confirm', {
      providerName: form.providerName || undefined,
      aspectRatio: form.aspectRatio || undefined,
      imageSize: showImageSize.value ? form.imageSize || undefined : undefined,
      clipDurationSec: showClipDuration.value ? form.clipDurationSec : undefined,
      generateAudio: props.jobType === DramaJobType.Motion ? form.generateAudio : undefined,
      characterName: form.characterName.trim() || undefined,
      shotIndexes: showShotIndexes.value ? parseShotIndexes(form.shotIndexesText) : undefined
    });
  }
}

watch(
  () => props.jobType,
  () => {
    if (visible.value) void onOpen();
  }
);
</script>

<style scoped>
.mb-12 {
  margin-bottom: 12px;
}
.hint {
  margin: 4px 0 0;
  font-size: 12px;
  color: var(--el-text-color-secondary);
  line-height: 1.4;
}
</style>
