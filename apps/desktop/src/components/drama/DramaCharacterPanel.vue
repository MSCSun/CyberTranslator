<template>
  <div class="drama-character-panel">
    <div class="toolbar">
      <CyberButton plain size="small" @click="addCharacter">新增人物</CyberButton>
      <el-text size="small" type="info">共 {{ localCharacters.length }} 人</el-text>
    </div>

    <el-collapse v-if="localCharacters.length" v-model="opened">
      <el-collapse-item v-for="(c, idx) in localCharacters" :key="`${c.name}-${idx}`" :name="idx">
        <template #title>
          <div class="title-row">
            <strong>{{ c.name || '未命名' }}</strong>
            <span class="role">{{ c.role || '角色' }}</span>
            <el-button link type="danger" size="small" @click.stop="removeCharacter(idx)">删</el-button>
            <el-button
              link
              type="primary"
              size="small"
              :disabled="!c.name"
              @click.stop="$emit('regen-portrait', c.name)"
            >
              重跑情绪版
            </el-button>
          </div>
        </template>

        <el-form label-position="top" size="small" class="char-form">
          <el-row :gutter="12">
            <el-col :span="8">
              <el-form-item label="姓名">
                <el-input v-model="c.name" />
              </el-form-item>
            </el-col>
            <el-col :span="8">
              <el-form-item label="角色定位">
                <el-input v-model="c.role" />
              </el-form-item>
            </el-col>
            <el-col :span="8">
              <el-form-item label="声线">
                <el-input v-model="c.voiceHint" />
              </el-form-item>
            </el-col>
          </el-row>
          <el-form-item label="外貌">
            <el-input v-model="c.appearance" type="textarea" :rows="2" />
          </el-form-item>
          <el-form-item label="服装">
            <el-input v-model="c.clothing" type="textarea" :rows="2" />
          </el-form-item>
          <el-form-item label="特征">
            <el-input v-model="c.features" type="textarea" :rows="2" />
          </el-form-item>
          <el-form-item label="出图提示词 imagePrompt">
            <el-input v-model="c.imagePrompt" type="textarea" :rows="2" />
          </el-form-item>
          <el-row :gutter="8">
            <el-col :span="12">
              <el-form-item label="情绪·平静">
                <el-input v-model="ensureEmotions(c).neutral" />
              </el-form-item>
            </el-col>
            <el-col :span="12">
              <el-form-item label="情绪·喜">
                <el-input v-model="ensureEmotions(c).happy" />
              </el-form-item>
            </el-col>
            <el-col :span="12">
              <el-form-item label="情绪·哀">
                <el-input v-model="ensureEmotions(c).sad" />
              </el-form-item>
            </el-col>
            <el-col :span="12">
              <el-form-item label="情绪·怒">
                <el-input v-model="ensureEmotions(c).angry" />
              </el-form-item>
            </el-col>
            <el-col :span="12">
              <el-form-item label="情绪·惊">
                <el-input v-model="ensureEmotions(c).surprised" />
              </el-form-item>
            </el-col>
          </el-row>

          <div v-if="c.referenceImagePaths?.length" class="thumbs">
            <div v-for="path in c.referenceImagePaths" :key="path" class="thumb">
              <div class="thumb-wrap">
                <button
                  type="button"
                  class="thumb-btn"
                  title="点击放大预览"
                  @click="previewPath = path"
                >
                  <img v-if="urlOf(path)" :src="urlOf(path)" :alt="path" />
                  <span v-else class="thumb-loading">…</span>
                </button>
                <el-button
                  class="thumb-del"
                  link
                  type="danger"
                  size="small"
                  @click="removeImage(idx, path)"
                >
                  删除
                </el-button>
              </div>
              <span>{{ path.split('/').pop() }}</span>
            </div>
          </div>
        </el-form>
      </el-collapse-item>
    </el-collapse>
    <el-empty v-else description="暂无人物，请先「生成人物表」" :image-size="64" />

    <el-dialog v-model="previewOpen" title="人物设定预览" width="360px" append-to-body destroy-on-close>
      <img v-if="previewSrc" class="preview-img" :src="previewSrc" alt="人物预览" />
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import CyberButton from '../CyberButton.vue';
import { useDramaAssetThumbs } from '../../composables/useDramaAssetThumbs';
import type { DramaEmotionPrompts, DramaScriptCharacter } from '../../api/drama';

const props = defineProps<{
  characters: DramaScriptCharacter[];
  projectId?: string;
  episodeId?: string;
}>();

const emit = defineEmits<{
  'update:characters': [characters: DramaScriptCharacter[]];
  'regen-portrait': [name: string];
  'delete-asset': [relativePath: string];
}>();

const localCharacters = ref<DramaScriptCharacter[]>([]);
const syncingFromProps = ref(false);
const opened = ref<(string | number)[]>([0]);
const previewPath = ref('');

const projectIdRef = computed(() => props.projectId);
const episodeIdRef = computed(() => props.episodeId);
const assetPaths = computed(() =>
  localCharacters.value.flatMap(c => c.referenceImagePaths ?? []).filter(Boolean)
);
const { urlOf } = useDramaAssetThumbs(projectIdRef, episodeIdRef, assetPaths);

const previewSrc = computed(() => (previewPath.value ? urlOf(previewPath.value) : ''));
const previewOpen = computed({
  get: () => !!previewPath.value && !!previewSrc.value,
  set: (v: boolean) => {
    if (!v) previewPath.value = '';
  }
});

watch(
  () => props.characters,
  chars => {
    syncingFromProps.value = true;
    localCharacters.value = (chars ?? []).map(c => ({
      ...c,
      emotionPrompts: { ...(c.emotionPrompts ?? {}) },
      referenceImagePaths: [...(c.referenceImagePaths ?? [])]
    }));
    queueMicrotask(() => {
      syncingFromProps.value = false;
    });
  },
  { immediate: true, deep: true }
);

watch(
  localCharacters,
  () => {
    if (syncingFromProps.value) return;
    emit(
      'update:characters',
      localCharacters.value.map(c => ({
        ...c,
        emotionPrompts: { ...(c.emotionPrompts ?? {}) },
        referenceImagePaths: [...(c.referenceImagePaths ?? [])]
      }))
    );
  },
  { deep: true }
);

function ensureEmotions(c: DramaScriptCharacter): DramaEmotionPrompts {
  if (!c.emotionPrompts) c.emotionPrompts = {};
  return c.emotionPrompts;
}

function addCharacter() {
  localCharacters.value.push({
    name: `角色${localCharacters.value.length + 1}`,
    role: '',
    appearance: '',
    clothing: '',
    features: '',
    imagePrompt: '',
    emotionPrompts: {},
    referenceImagePaths: []
  });
  opened.value = [localCharacters.value.length - 1];
}

function removeCharacter(index: number) {
  localCharacters.value.splice(index, 1);
}

function removeImage(charIndex: number, path: string) {
  const c = localCharacters.value[charIndex];
  if (!c?.referenceImagePaths) return;
  c.referenceImagePaths = c.referenceImagePaths.filter(p => p !== path);
  emit('delete-asset', path);
}
</script>

<style scoped>
.toolbar {
  display: flex;
  align-items: center;
  gap: 12px;
  margin-bottom: 12px;
}
.title-row {
  display: flex;
  align-items: center;
  gap: 10px;
  width: 100%;
  padding-right: 8px;
  color: var(--color-text);
}
.role {
  color: var(--color-text-secondary);
  font-size: 12px;
}
.char-form {
  padding-top: 4px;
}
.thumbs {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 8px;
}
.thumb {
  width: 88px;
  text-align: center;
}
.thumb-wrap {
  position: relative;
}
.thumb-btn {
  display: block;
  width: 88px;
  height: 120px;
  padding: 0;
  border: none;
  background: transparent;
  cursor: zoom-in;
}
.thumb-btn img {
  width: 88px;
  height: 120px;
  object-fit: cover;
  border-radius: var(--radius-sm, 8px);
  background: var(--color-surface-muted);
  border: 1px solid var(--color-border);
  display: block;
}
.thumb-loading {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 88px;
  height: 120px;
  border-radius: var(--radius-sm, 8px);
  background: var(--color-surface-muted);
  border: 1px solid var(--color-border);
  color: var(--color-text-secondary);
}
.thumb-del {
  display: block;
  margin: 2px auto 0;
}
.thumb > span {
  display: block;
  font-size: 10px;
  color: var(--color-text-secondary);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.preview-img {
  width: 100%;
  border-radius: var(--radius-sm, 8px);
  background: var(--color-surface-muted);
}
</style>
