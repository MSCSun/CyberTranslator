<template>
  <div class="drama-shot-table">
    <div class="toolbar">
      <CyberButton plain size="small" @click="addShot">新增镜头</CyberButton>
      <el-text size="small" type="info">共 {{ localShots.length }} 镜 · 约 {{ totalDuration }} 秒</el-text>
    </div>
    <el-table :data="localShots" size="small" stripe border max-height="480">
      <el-table-column label="#" width="48">
        <template #default="{ row }">{{ row.index }}</template>
      </el-table-column>
      <el-table-column label="预览" width="96">
        <template #default="{ row }">
          <div v-if="row.keyframePath && urlOf(row.keyframePath)" class="thumb-cell">
            <button type="button" class="thumb-btn" title="点击放大预览" @click="previewPath = row.keyframePath">
              <img class="thumb" :src="urlOf(row.keyframePath)" alt="" />
            </button>
            <el-button link type="danger" size="small" @click="removeKeyframe(row)">删图</el-button>
          </div>
          <span v-else-if="row.keyframePath" class="thumb-empty">加载中…</span>
          <span v-else class="thumb-empty">—</span>
        </template>
      </el-table-column>
      <el-table-column label="动态" width="56">
        <template #default="{ row }">
          <el-tag v-if="row.clipPath" size="small" type="success">有</el-tag>
          <span v-else class="thumb-empty">—</span>
        </template>
      </el-table-column>
      <el-table-column label="时长(s)" width="90">
        <template #default="{ row }">
          <el-input-number
            v-model="row.durationSec"
            :min="1"
            :max="120"
            :step="0.5"
            size="small"
            controls-position="right"
          />
        </template>
      </el-table-column>
      <el-table-column label="景别" width="90">
        <template #default="{ row }">
          <el-input v-model="row.shotSize" size="small" placeholder="特写" />
        </template>
      </el-table-column>
      <el-table-column label="运镜" width="90">
        <template #default="{ row }">
          <el-input v-model="row.cameraMove" size="small" placeholder="固定" />
        </template>
      </el-table-column>
      <el-table-column label="旁白" min-width="120">
        <template #default="{ row }">
          <el-input v-model="row.narration" type="textarea" :rows="2" size="small" />
        </template>
      </el-table-column>
      <el-table-column label="对白" min-width="140">
        <template #default="{ row }">
          <el-input
            :model-value="dialogueText(row)"
            type="textarea"
            :rows="2"
            size="small"
            @update:model-value="(v: string) => setDialogue(row, v)"
          />
        </template>
      </el-table-column>
      <el-table-column label="音效" width="100">
        <template #default="{ row }">
          <el-input v-model="row.sfx" size="small" />
        </template>
      </el-table-column>
      <el-table-column label="画面 Prompt" min-width="160">
        <template #default="{ row }">
          <el-input v-model="row.visualPrompt" type="textarea" :rows="2" size="small" />
        </template>
      </el-table-column>
      <el-table-column label="操作" width="148" fixed="right">
        <template #default="{ row, $index }">
          <el-button link type="primary" size="small" @click="$emit('regen-shot', row.index)">重生</el-button>
          <el-button link type="success" size="small" @click="$emit('download-shot', row.index)">素材</el-button>
          <el-button link type="danger" size="small" @click="removeShot($index)">删镜</el-button>
        </template>
      </el-table-column>
    </el-table>

    <el-dialog v-model="previewOpen" title="分镜预览" width="420px" append-to-body destroy-on-close>
      <img v-if="previewSrc" class="preview-img" :src="previewSrc" alt="分镜预览" />
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import CyberButton from '../CyberButton.vue';
import { useDramaAssetThumbs } from '../../composables/useDramaAssetThumbs';
import type { DramaScriptShot } from '../../api/drama';

const props = defineProps<{
  shots: DramaScriptShot[];
  projectId?: string;
  episodeId?: string;
}>();
const emit = defineEmits<{
  'update:shots': [shots: DramaScriptShot[]];
  'regen-shot': [index: number];
  'download-shot': [index: number];
  'delete-asset': [relativePath: string];
}>();

const localShots = ref<DramaScriptShot[]>([]);
const syncingFromProps = ref(false);
const previewPath = ref('');

const projectIdRef = computed(() => props.projectId);
const episodeIdRef = computed(() => props.episodeId);
const assetPaths = computed(() =>
  localShots.value.map(s => s.keyframePath).filter((p): p is string => !!p)
);
const { urlOf } = useDramaAssetThumbs(projectIdRef, episodeIdRef, assetPaths);

const previewSrc = computed(() => (previewPath.value ? urlOf(previewPath.value) : ''));
const previewOpen = computed({
  get: () => !!previewPath.value && !!previewSrc.value,
  set: (v: boolean) => {
    if (!v) previewPath.value = '';
  }
});

const totalDuration = computed(
  () => Math.round(localShots.value.reduce((sum, s) => sum + (s.durationSec || 0), 0) * 10) / 10
);

watch(
  () => props.shots,
  shots => {
    syncingFromProps.value = true;
    localShots.value = (shots ?? []).map(s => ({
      ...s,
      shotSize: s.shotSize || s.camera || '',
      dialogue: s.dialogue ? s.dialogue.map(d => ({ ...d })) : [],
      characterNames: [...(s.characterNames ?? [])]
    }));
    queueMicrotask(() => {
      syncingFromProps.value = false;
    });
  },
  { immediate: true, deep: true }
);

watch(
  localShots,
  () => {
    if (syncingFromProps.value) return;
    syncEmit();
  },
  { deep: true }
);

function syncEmit() {
  localShots.value.forEach((s, i) => {
    s.index = i + 1;
  });
  emit(
    'update:shots',
    localShots.value.map(s => ({
      ...s,
      camera: s.shotSize || s.camera,
      dialogue: s.dialogue ? s.dialogue.map(d => ({ ...d })) : [],
      characterNames: [...(s.characterNames ?? [])]
    }))
  );
}

function dialogueText(row: DramaScriptShot) {
  return (row.dialogue ?? []).map(d => `${d.speaker}：${d.text}`).join('\n');
}

function setDialogue(row: DramaScriptShot, value: string) {
  row.dialogue = value
    .split('\n')
    .map(line => line.trim())
    .filter(Boolean)
    .map(line => {
      const idx = line.indexOf('：') >= 0 ? line.indexOf('：') : line.indexOf(':');
      if (idx > 0) {
        return { speaker: line.slice(0, idx).trim(), text: line.slice(idx + 1).trim() };
      }
      return { speaker: '角色', text: line };
    });
}

function addShot() {
  localShots.value.push({
    index: localShots.value.length + 1,
    durationSec: 3,
    narration: '',
    visualPrompt: '',
    shotSize: '',
    cameraMove: '',
    sfx: '',
    dialogue: [],
    characterNames: []
  });
}

function removeShot(index: number) {
  localShots.value.splice(index, 1);
}

function removeKeyframe(row: DramaScriptShot) {
  const path = row.keyframePath;
  if (!path) return;
  row.keyframePath = undefined;
  row.clipPath = undefined;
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
.thumb-cell {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 2px;
}
.thumb-btn {
  padding: 0;
  border: none;
  background: transparent;
  cursor: zoom-in;
}
.thumb {
  width: 40px;
  height: 56px;
  object-fit: cover;
  border-radius: var(--radius-sm, 8px);
  background: var(--color-surface-muted);
  border: 1px solid var(--color-border);
  display: block;
}
.thumb-empty {
  color: var(--color-text-secondary);
  font-size: 12px;
}
.preview-img {
  width: 100%;
  border-radius: var(--radius-sm, 8px);
  background: var(--color-surface-muted);
}
</style>
