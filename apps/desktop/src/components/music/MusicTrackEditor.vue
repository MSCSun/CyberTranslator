<template>
  <div class="track-editor">
    <el-form label-width="80px" @submit.prevent>
      <el-form-item label="曲目标题">
        <el-input v-model="localTitle" @change="emitSave" />
      </el-form-item>
      <el-form-item label="段落">
        <el-select v-model="localSection" style="width: 100%" @change="emitSave">
          <el-option label="完整曲目" value="full" />
          <el-option label="前奏" value="intro" />
          <el-option label="主歌" value="verse" />
          <el-option label="副歌" value="chorus" />
          <el-option label="桥段" value="bridge" />
          <el-option label="BGM" value="bgm" />
        </el-select>
      </el-form-item>
      <el-form-item label="风格 Prompt">
        <el-input
          v-model="stylePromptModel"
          type="textarea"
          :rows="3"
          placeholder="英文风格描述，供 AI 音乐模型使用"
          @change="emitSave"
        />
        <CyberButton
          v-if="!compact"
          plain
          size="small"
          class="mt-8"
          :loading="generatingPrompt"
          @click="emitGeneratePrompt"
        >
          AI 生成 Prompt
        </CyberButton>
      </el-form-item>
      <el-form-item label="歌词">
        <el-input
          v-model="lyricsModel"
          type="textarea"
          :rows="8"
          placeholder="支持 [Verse]、[Chorus] 等段落标记"
          @change="emitSave"
        />
        <div v-if="!compact" class="lyrics-actions">
          <CyberButton plain size="small" :loading="generatingLyrics" @click="emitGenerateLyrics">
            AI 写歌词
          </CyberButton>
        </div>
      </el-form-item>
      <el-form-item label="SKILL">
        <el-tag v-if="skillName" size="small" type="info">{{ skillName }}</el-tag>
        <span v-else class="muted">使用项目默认 SKILL</span>
      </el-form-item>
      <el-form-item v-if="!compact">
        <CyberButton :loading="generating" @click="emitGenerate">生成音乐（Suno 参数）</CyberButton>
        <CyberButton plain :disabled="!hasAudio" @click="emitTrim">裁剪音频</CyberButton>
      </el-form-item>
    </el-form>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import CyberButton from '../CyberButton.vue';
import type { MusicTrackDetail } from '../../api/music';

const props = defineProps<{
  track: MusicTrackDetail | null;
  skillName?: string;
  generating?: boolean;
  generatingLyrics?: boolean;
  generatingPrompt?: boolean;
  /** 沉浸式工作台：隐藏底部操作按钮（由底部控制栏承担） */
  compact?: boolean;
}>();

const lyricsModel = defineModel<string>('lyrics', { default: '' });
const stylePromptModel = defineModel<string>('stylePrompt', { default: '' });

const emit = defineEmits<{
  save: [payload: { title: string; sectionType: string; lyrics: string; stylePrompt: string }];
  generate: [];
  generateLyrics: [];
  generatePrompt: [];
  trim: [];
}>();

const localTitle = ref('');
const localSection = ref('full');
const hasAudio = ref(false);

watch(
  () => props.track,
  track => {
    if (!track) return;
    localTitle.value = track.title;
    localSection.value = track.sectionType || 'full';
    lyricsModel.value = track.lyrics ?? '';
    stylePromptModel.value = track.stylePrompt ?? '';
    hasAudio.value = !!track.audioUrl;
  },
  { immediate: true }
);

function emitSave() {
  emit('save', {
    title: localTitle.value,
    sectionType: localSection.value,
    lyrics: lyricsModel.value,
    stylePrompt: stylePromptModel.value
  });
}

function emitGenerate() {
  emit('generate');
}

function emitGenerateLyrics() {
  emit('generateLyrics');
}

function emitGeneratePrompt() {
  emit('generatePrompt');
}

function emitTrim() {
  emit('trim');
}
</script>

<style scoped>
.lyrics-actions {
  margin-top: 8px;
}
.gen-params {
  display: flex;
  align-items: center;
  gap: 12px;
}
.muted {
  color: var(--el-text-color-secondary);
  font-size: 13px;
}
.mt-8 {
  margin-top: 8px;
}
</style>
