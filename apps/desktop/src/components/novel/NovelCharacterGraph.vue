<template>
  <CyberCard title="STEP 3 — 角色设定" class="character-graph-card">
    <el-empty v-if="!store.currentProject" description="请先创建或选择一个小说项目。" />

    <template v-else-if="store.currentProject.status < 2">
      <p class="description">点击下方按钮，AI 将根据大纲生成角色列表。</p>
      <div class="action-row">
        <CyberButton @click="store.runGenerateCharacters()" :disabled="store.isGeneratingCharacters">
          {{ store.isGeneratingCharacters ? '生成中...' : '生成角色' }}
        </CyberButton>
      </div>
      <el-alert v-if="store.error" :title="store.error" type="error" show-icon :closable="false" />
      <StreamConsole
        :visible="store.isGeneratingCharacters"
        title="AI 正在生成角色..."
        :text="store.aiStreamText"
        class-name="ai-stream-box"
      />
    </template>

    <template v-else>
      <p class="description">
        初始人物库仅作创书参考。生成正文后会自动将本章人物合并回人物库；也可点击下方按钮，根据全部已生成正文重新校准人物库。
      </p>

      <el-row :gutter="12" class="char-grid" align="top">
        <el-col v-for="(c, i) in editableChars" :key="c.id || i" :xs="24" :sm="12" :lg="8">
          <el-card shadow="never" class="char-card">
            <div class="card-header">
              <el-input v-model="c.name" placeholder="姓名" class="title-input" />
              <el-select v-model="c.role" size="small" style="width: 120px">
                <el-option label="主角" value="主角" />
                <el-option label="反派" value="反派" />
                <el-option label="重要配角" value="重要配角" />
                <el-option label="配角" value="配角" />
              </el-select>
              <el-button size="small" text type="danger" @click="removeChar(i)">删除</el-button>
            </div>
            <el-form label-position="top" size="small" class="card-body">
              <el-form-item label="身份/标签">
                <el-input v-model="c.alias" placeholder="如：冷酷佣兵、神秘法师" />
              </el-form-item>
              <el-form-item label="性格特点">
                <el-input v-model="c.personality" type="textarea" :rows="2" placeholder="性格标签..." />
              </el-form-item>
              <el-form-item label="核心动机">
                <el-input v-model="c.goal" type="textarea" :rows="2" placeholder="角色想要什么..." />
              </el-form-item>
              <el-form-item label="背景故事">
                <el-input v-model="c.backstory" type="textarea" :rows="2" placeholder="角色背景..." />
              </el-form-item>
              <el-form-item label="外貌描写">
                <el-input v-model="c.appearance" placeholder="外貌..." />
              </el-form-item>
              <el-form-item label="简介">
                <el-input v-model="c.description" type="textarea" :rows="2" placeholder="角色简介..." />
              </el-form-item>
            </el-form>
          </el-card>
        </el-col>

        <el-col :xs="24" :sm="12" :lg="8">
          <el-card shadow="never" class="char-card add-card" @click="addChar">
            <el-empty description="添加新角色" :image-size="48" />
          </el-card>
        </el-col>
      </el-row>

      <el-card v-if="relationships.length > 0" shadow="never" class="relations-section">
        <template #header>角色关系</template>
        <el-table :data="relationships" size="small" stripe>
          <el-table-column prop="sourceName" label="角色 A" width="120" />
          <el-table-column prop="relationType" label="关系" width="100" />
          <el-table-column prop="targetName" label="角色 B" width="120" />
          <el-table-column prop="description" label="说明" min-width="160" />
        </el-table>
      </el-card>

      <StreamConsole
        :visible="store.isGeneratingCharacters"
        title="AI 正在重新生成角色..."
        :text="store.aiStreamText"
        class-name="ai-stream-box"
      />
      <el-alert v-if="store.error" :title="store.error" type="error" show-icon :closable="false" class="regen-error" />

      <el-scrollbar v-if="store.isGeneratingCharacters && store.workflowLogs.length" max-height="160" class="cmd-panel">
        <div v-for="(log, i) in store.workflowLogs.slice(-8)" :key="i" class="cmd-line" :class="log.level">
          <span class="cmd-time">[{{ log.at }}]</span> {{ log.text }}
        </div>
      </el-scrollbar>

      <div class="action-row">
        <CyberButton plain @click="store.runGenerateCharacters()" :disabled="store.isGeneratingCharacters">
          {{ store.isGeneratingCharacters ? '重新生成中...' : '重新生成角色' }}
        </CyberButton>
        <CyberButton
          plain
          @click="reconcileFromContent"
          :disabled="store.isReconcilingCharacters || store.isGeneratingCharacters"
        >
          {{ store.isReconcilingCharacters ? '正在从正文更新...' : '从正文更新人物库' }}
        </CyberButton>
        <CyberButton @click="saveChanges" :disabled="isSaving">
          {{ isSaving ? '保存中...' : '保存角色修改' }}
        </CyberButton>
        <CyberButton v-if="store.currentProject.status === 2" @click="$emit('next')">
          确认角色，继续下一步
        </CyberButton>
      </div>
    </template>
  </CyberCard>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import { useNovelStore } from '../../stores/novel';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import StreamConsole from './StreamConsole.vue';

const store = useNovelStore();
defineEmits<{ next: [] }>();

const isSaving = ref(false);

interface EditableChar {
  id?: string;
  name: string;
  alias: string;
  role: string;
  description: string;
  personality: string;
  backstory: string;
  appearance: string;
  goal: string;
  sortOrder: number;
}

const editableChars = ref<EditableChar[]>([]);
const relationships = ref<Array<{
  sourceName: string;
  targetName: string;
  relationType: string;
  description: string;
}>>([]);

watch(() => store.characters, (chars) => {
  editableChars.value = chars.map(c => ({
    id: c.id,
    name: c.name,
    alias: c.alias || '',
    role: c.role || '配角',
    description: c.description || '',
    personality: c.personality || '',
    backstory: c.backstory || '',
    appearance: c.appearance || '',
    goal: c.goal || '',
    sortOrder: c.sortOrder
  }));
}, { immediate: true, deep: true });

watch(() => store.characterGraph, (graph) => {
  if (!graph) {
    relationships.value = [];
    return;
  }
  const nameMap = new Map(graph.nodes.map(n => [n.id, n.name]));
  relationships.value = graph.edges.map(e => ({
    sourceName: nameMap.get(e.sourceId) || '?',
    targetName: nameMap.get(e.targetId) || '?',
    relationType: e.relationType || '关联',
    description: ''
  }));
}, { immediate: true });

function addChar() {
  const order = editableChars.value.length + 1;
  editableChars.value.push({
    name: '',
    alias: '',
    role: '配角',
    description: '',
    personality: '',
    backstory: '',
    appearance: '',
    goal: '',
    sortOrder: order
  });
}

function removeChar(index: number) {
  editableChars.value.splice(index, 1);
}

async function saveChanges() {
  if (!store.currentProject || isSaving.value) return;
  isSaving.value = true;
  try {
    await store.saveCharacterEdits(
      editableChars.value.map((c, index) => ({
        id: c.id,
        name: c.name.trim(),
        alias: c.alias,
        role: c.role,
        description: c.description,
        personality: c.personality,
        backstory: c.backstory,
        appearance: c.appearance,
        goal: c.goal,
        sortOrder: c.sortOrder || index + 1
      }))
    );
  } finally {
    isSaving.value = false;
  }
}

async function reconcileFromContent() {
  if (!store.currentProject || store.isReconcilingCharacters) return;
  try {
    const result = await store.runReconcileCharactersFromContent();
    if (result) {
      ElMessage.success(
        `已分析 ${result.analyzedChapterCount} 章：新增 ${result.addedCount}，更新 ${result.updatedCount}，移除 ${result.removedCount}`
      );
    }
  } catch {
    // store.error 已设置
  }
}
</script>

<style scoped>
.char-grid {
  margin-bottom: 20px;
}

.char-card {
  margin-bottom: 12px;
  height: auto;
  overflow: visible;
}

.char-card :deep(.el-card__body) {
  overflow: visible;
  height: auto;
}

.card-body {
  overflow: visible;
}

.card-body :deep(.el-form-item:last-child) {
  margin-bottom: 0;
}

.card-header {
  display: flex;
  gap: 8px;
  align-items: center;
  margin-bottom: 8px;
}

.title-input {
  flex: 1;
}

.add-card {
  cursor: pointer;
  min-height: 200px;
  display: flex;
  align-items: center;
  justify-content: center;
}

.add-card:hover {
  border-color: var(--el-color-primary);
}

.relations-section {
  margin-bottom: 16px;
}

.character-graph-card {
  min-height: 0;
  overflow: visible;
}

.action-row {
  margin-top: 16px;
  padding-bottom: 4px;
}
</style>
