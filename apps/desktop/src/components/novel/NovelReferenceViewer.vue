<template>
  <div v-loading="!store.currentReference" class="reference-viewer">
    <template v-if="store.currentReference">
      <div class="ref-header">
        <div class="novel-hero__icon ref-icon" aria-hidden="true">📚</div>
        <div class="ref-title-block">
          <h4>{{ store.currentReference.title }}</h4>
          <span class="meta">
            {{ store.currentReference.chapterCount }} 章 ·
            {{ store.currentReference.characterCount }} 人物 ·
            采样 {{ store.currentReference.sampledChapterCount }} 章
          </span>
        </div>
        <el-tag :type="parseStatusType(store.currentReference.parseStatus)" class="ref-status">
          {{ parseStatusLabel(store.currentReference.parseStatus) }}
        </el-tag>
      </div>

      <el-tabs v-model="activeTab" class="ref-tabs">
        <el-tab-pane label="世界观 / 大纲" name="overview">
          <el-collapse class="ref-collapse">
            <el-collapse-item v-if="store.currentReference.outlinePreview" title="大纲预览" name="outline">
              <pre class="preview-text">{{ store.currentReference.outlinePreview }}</pre>
            </el-collapse-item>
            <el-collapse-item v-if="store.currentReference.worldbuildingPreview" title="世界观预览" name="world">
              <pre class="preview-text">{{ store.currentReference.worldbuildingPreview }}</pre>
            </el-collapse-item>
            <el-collapse-item v-if="store.currentReference.analysisPreview" title="分析文档预览" name="analysis">
              <pre class="preview-text">{{ store.currentReference.analysisPreview }}</pre>
            </el-collapse-item>
          </el-collapse>
        </el-tab-pane>

        <el-tab-pane label="章节概要" name="chapters">
          <el-collapse v-if="store.referenceChapters.length" class="ref-collapse">
            <el-collapse-item
              v-for="ch in store.referenceChapters.filter(c => c.summary)"
              :key="ch.id"
              :title="`第${ch.chapterNumber}章 ${ch.title ?? ''}${ch.isSampled ? ' · 采样' : ''}`"
            >
              <pre class="preview-text">{{ ch.summary }}</pre>
            </el-collapse-item>
          </el-collapse>
          <el-empty v-else description="暂无章节概要（解析未完成或未采样）" />
        </el-tab-pane>

        <el-tab-pane label="人物库" name="characters">
          <el-row :gutter="14">
            <el-col v-for="char in store.referenceCharacters" :key="char.id" :xs="24" :md="12">
              <div class="novel-char-card" @click="selectedChar = char">
                <div class="novel-char-card__head">
                  <div class="novel-char-avatar">{{ char.name.slice(0, 1) }}</div>
                  <div>
                    <div class="novel-char-card__name">{{ char.name }}</div>
                    <div class="novel-char-card__role">{{ displayRole(char) }}</div>
                  </div>
                </div>
                <div class="novel-char-card__plot">{{ displayPlot(char) }}</div>
              </div>
            </el-col>
          </el-row>
          <el-empty v-if="!store.referenceCharacters.length" description="暂无人物数据" />
        </el-tab-pane>
      </el-tabs>

      <div v-if="store.currentReference.parseStatus === 3" class="action-row">
        <CyberButton @click="emit('remix', referenceId, store.currentReference.title)">
          ✨ 基于此参考二创
        </CyberButton>
      </div>

      <el-dialog v-model="showCharMd" title="人物档案" width="640px" class="novel-dialog">
        <pre v-if="selectedChar?.mdContent" class="md-preview">{{ selectedChar.mdContent }}</pre>
        <el-empty v-else description="无 MD 内容" />
      </el-dialog>
    </template>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref, watch } from 'vue';
import { useNovelStore } from '../../stores/novel';
import type { ReferenceCharacterItem } from '../../api/novel';
import CyberButton from '../CyberButton.vue';

const props = defineProps<{
  referenceId: string;
}>();

const emit = defineEmits<{
  remix: [id: string, title?: string];
}>();

const store = useNovelStore();
const activeTab = ref('overview');
const selectedChar = ref<ReferenceCharacterItem | null>(null);
const showCharMd = ref(false);

watch(selectedChar, (c) => {
  if (c) showCharMd.value = true;
});

watch(showCharMd, (v) => {
  if (!v) selectedChar.value = null;
});

onMounted(() => {
  void store.loadReferenceDetail(props.referenceId);
});

watch(() => props.referenceId, (id) => {
  if (id) void store.loadReferenceDetail(id);
});

function displayRole(char: ReferenceCharacterItem) {
  const role = char.role?.trim();
  if (role) return role;
  const fromMd = extractMdField(char.mdContent, '角色定位');
  if (fromMd) return fromMd;
  const inferred = inferRoleFromText(char.description, char.personality, char.plotState);
  return inferred || '未知定位';
}

const ROLE_KEYWORD_HINTS: Array<[string, string]> = [
  ['女主角', '女主角'],
  ['男主角', '男主角'],
  ['女主', '女主'],
  ['男主', '男主'],
  ['主角', '主角'],
  ['反派', '反派'],
  ['配角', '配角'],
  ['龙套', '龙套']
];

function inferRoleFromText(...sources: Array<string | undefined>) {
  for (const src of sources) {
    if (!src?.trim()) continue;
    for (const [keyword, label] of ROLE_KEYWORD_HINTS) {
      if (src.includes(keyword)) return label;
    }
  }
  return '';
}

function displayPlot(char: ReferenceCharacterItem) {
  const plot = char.plotState?.trim();
  if (plot) return plot;
  const desc = char.description?.trim();
  if (desc) return desc;
  const fromMd = extractMdField(char.mdContent, '当前剧情状态');
  return fromMd || '暂无剧情状态';
}

/** 从人物 MD 档案中兜底提取字段（兼容 role/plotState 入库为空） */
function extractMdField(md: string | undefined, label: string): string {
  if (!md) return '';
  const re = new RegExp(`[-*\\s]*${label}[：:]\\s*(.+?)(?:\\n|$)`, 'm');
  const m = md.match(re);
  return m?.[1]?.trim() ?? '';
}

function parseStatusLabel(status: number) {
  const map: Record<number, string> = { 0: '待解析', 1: '切割中', 2: '分析中', 3: '已完成', [-1]: '失败' };
  return map[status] ?? '未知';
}

function parseStatusType(status: number) {
  if (status === 3) return 'success';
  if (status < 0) return 'danger';
  if (status > 0) return 'warning';
  return 'info';
}
</script>

<style scoped>
.ref-header {
  display: flex;
  align-items: center;
  gap: 14px;
  margin-bottom: 20px;
  padding-bottom: 16px;
  border-bottom: 1px solid rgba(216, 180, 254, 0.35);
}

.ref-icon {
  width: 48px;
  height: 48px;
  font-size: 22px;
}

.ref-title-block {
  flex: 1;
  min-width: 0;
}

.ref-header h4 {
  margin: 0;
  font-size: 1.1rem;
  font-weight: 700;
  background: linear-gradient(120deg, #9333ea, #ec4899);
  -webkit-background-clip: text;
  background-clip: text;
  -webkit-text-fill-color: transparent;
}

.meta {
  display: block;
  margin-top: 4px;
  font-size: 12px;
  color: #9ca3af;
}

.ref-status {
  flex-shrink: 0;
  border-radius: 999px;
}

.action-row {
  margin-top: 20px;
}
</style>
