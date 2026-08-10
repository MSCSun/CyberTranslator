<template>
  <section class="short-story-skill-management module-panel">
    <el-header height="auto" class="topbar module-header">
      <el-row justify="space-between" align="middle" :gutter="16">
        <el-col :xs="24" :sm="14">
          <p class="eyebrow">写作 · 短篇</p>
          <h2>短篇 SKILL 管理</h2>
          <p class="header-desc">维护短篇创作模板，创作时可多选合并使用；可用一句话让 AI 生成</p>
        </el-col>
        <el-col :xs="24" :sm="10" class="toolbar-col">
          <CyberButton plain @click="openAiGenerate">AI 生成 SKILL</CyberButton>
          <CyberButton @click="openCreate">新建 SKILL</CyberButton>
        </el-col>
      </el-row>
    </el-header>

    <CyberCard title="SKILL 列表" class="panel-card asset-card">
      <el-table v-loading="loading" :data="skills" size="small" stripe>
        <el-table-column prop="name" label="名称" min-width="160" />
        <el-table-column prop="tags" label="标签" min-width="120" />
        <el-table-column label="类型" width="100">
          <template #default="{ row }">
            <el-tag v-if="row.isSystemDefault" size="small" type="info">系统默认</el-tag>
            <el-tag v-else size="small">自定义</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="更新时间" width="160">
          <template #default="{ row }">{{ formatDate(row.updatedAt || row.createdAt) }}</template>
        </el-table-column>
        <el-table-column label="操作" width="180" fixed="right">
          <template #default="{ row }">
            <el-button size="small" text @click="openEdit(row)">编辑</el-button>
            <el-button size="small" text @click="duplicateSkill(row)">复制</el-button>
            <el-button
              size="small"
              text
              type="danger"
              :disabled="row.isSystemDefault"
              @click="removeSkill(row)"
            >
              删除
            </el-button>
          </template>
        </el-table-column>
      </el-table>
    </CyberCard>

    <el-dialog
      v-model="dialogVisible"
      :title="editingId ? '编辑 SKILL' : '新建 SKILL'"
      width="720px"
      destroy-on-close
    >
      <el-form label-position="top">
        <el-form-item label="名称" required>
          <el-input v-model="form.name" />
        </el-form-item>
        <el-form-item label="标签">
          <el-input v-model="form.tags" placeholder="逗号分隔，如：悬疑,节奏" />
        </el-form-item>
        <el-form-item label="内容（Markdown）" required>
          <el-input v-model="form.content" type="textarea" :rows="16" />
        </el-form-item>
      </el-form>
      <template #footer>
        <CyberButton plain @click="dialogVisible = false">取消</CyberButton>
        <CyberButton :disabled="saving" @click="saveSkill">{{ saving ? '保存中...' : '保存' }}</CyberButton>
      </template>
    </el-dialog>

    <el-dialog v-model="aiDialogVisible" title="AI 生成短篇 SKILL" width="560px" destroy-on-close>
      <el-form label-position="top">
        <el-form-item label="一句话描述你想要的写作风格">
          <el-input
            v-model="aiHint"
            type="textarea"
            :rows="4"
            placeholder="例如：请仿造莫言的写法生成 skill；或：都市复仇爽文，强钩子开篇，每章必有反转"
          />
        </el-form-item>
      </el-form>
      <template #footer>
        <CyberButton plain :disabled="aiGenerating" @click="aiDialogVisible = false">取消</CyberButton>
        <CyberButton plain :loading="aiGenerating" @click="runAiGenerate(false)">
          {{ aiGenerating ? 'AI 生成中...' : '生成并编辑' }}
        </CyberButton>
        <CyberButton :loading="aiGenerating" @click="runAiGenerate(true)">
          {{ aiGenerating ? 'AI 生成中...' : '生成并保存' }}
        </CyberButton>
      </template>
    </el-dialog>
  </section>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import {
  createShortStorySkill,
  deleteShortStorySkill,
  generateShortStorySkillFromHint,
  listShortStorySkills,
  updateShortStorySkill,
  type ShortStorySkillItem
} from '../../api/shortStorySkill';
import { getErrorMessage } from '../../api/http';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';

const loading = ref(false);
const saving = ref(false);
const aiGenerating = ref(false);
const skills = ref<ShortStorySkillItem[]>([]);
const dialogVisible = ref(false);
const aiDialogVisible = ref(false);
const editingId = ref<string | null>(null);
const aiHint = ref('');

const form = reactive({
  name: '',
  tags: '',
  content: ''
});

function formatDate(value: string) {
  return new Intl.DateTimeFormat('zh-CN', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit'
  }).format(new Date(value));
}

async function loadSkills() {
  loading.value = true;
  try {
    skills.value = await listShortStorySkills();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载 SKILL 列表失败'));
  } finally {
    loading.value = false;
  }
}

function resetForm() {
  form.name = '';
  form.tags = '';
  form.content = '';
  editingId.value = null;
}

function openCreate() {
  resetForm();
  dialogVisible.value = true;
}

function openEdit(row: ShortStorySkillItem) {
  editingId.value = row.id;
  form.name = row.name;
  form.tags = row.tags || '';
  form.content = row.content;
  dialogVisible.value = true;
}

function duplicateSkill(row: ShortStorySkillItem) {
  editingId.value = null;
  form.name = `${row.name}（副本）`;
  form.tags = row.tags || '';
  form.content = row.content;
  dialogVisible.value = true;
}

function openAiGenerate() {
  aiHint.value = '';
  aiDialogVisible.value = true;
}

async function runAiGenerate(autoSave: boolean) {
  if (!aiHint.value.trim()) {
    ElMessage.warning('请输入一句话描述');
    return;
  }
  aiGenerating.value = true;
  try {
    const draft = await generateShortStorySkillFromHint(aiHint.value.trim());
    if (autoSave) {
      await createShortStorySkill({
        name: draft.name.trim(),
        content: draft.content.trim(),
        tags: draft.tags?.trim() || undefined
      });
      aiDialogVisible.value = false;
      await loadSkills();
      ElMessage.success(`已生成并保存「${draft.name}」`);
      return;
    }

    editingId.value = null;
    form.name = draft.name;
    form.tags = draft.tags ?? '';
    form.content = draft.content;
    aiDialogVisible.value = false;
    dialogVisible.value = true;
    ElMessage.success('已生成 SKILL 草稿，请确认后保存');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, 'AI 生成失败，请确认已在「AI 模型配置」中设置写作模型'));
  } finally {
    aiGenerating.value = false;
  }
}

async function saveSkill() {
  if (!form.name.trim() || !form.content.trim()) {
    ElMessage.warning('请填写名称和内容');
    return;
  }
  saving.value = true;
  try {
    const payload = {
      name: form.name.trim(),
      content: form.content.trim(),
      tags: form.tags.trim() || undefined
    };
    if (editingId.value) {
      await updateShortStorySkill(editingId.value, payload);
      ElMessage.success('已更新');
    } else {
      await createShortStorySkill(payload);
      ElMessage.success('已创建');
    }
    dialogVisible.value = false;
    await loadSkills();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存失败'));
  } finally {
    saving.value = false;
  }
}

async function removeSkill(row: ShortStorySkillItem) {
  try {
    await ElMessageBox.confirm(`确定删除「${row.name}」？`, '删除 SKILL', { type: 'warning' });
    await deleteShortStorySkill(row.id);
    ElMessage.success('已删除');
    await loadSkills();
  } catch {
    /* cancelled */
  }
}

onMounted(loadSkills);
</script>

<style scoped>
.toolbar-col {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
  flex-wrap: wrap;
}

.header-desc {
  margin: 6px 0 0;
  color: var(--el-text-color-secondary);
  font-size: 13px;
}
</style>
