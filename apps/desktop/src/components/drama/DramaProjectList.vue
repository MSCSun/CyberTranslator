<template>
  <div class="drama-projects">
    <CyberCard title="漫剧项目">
      <div class="toolbar">
        <CyberButton @click="showCreate = true">新建项目</CyberButton>
        <CyberButton plain :disabled="store.projectsLoading" @click="store.loadProjects">
          {{ store.projectsLoading ? '刷新中...' : '刷新' }}
        </CyberButton>
      </div>

      <el-alert v-if="store.error" :title="store.error" type="error" show-icon :closable="false" class="mb-12" />

      <div v-loading="store.projectsLoading" class="grid-wrap">
        <el-empty v-if="!store.projects.length && !store.projectsLoading" description="暂无漫剧项目" />
        <div v-else class="project-grid">
          <article
            v-for="project in store.projects"
            :key="project.id"
            class="project-card"
            tabindex="0"
            @click="openStudio(project.id)"
            @keyup.enter="openStudio(project.id)"
          >
            <div class="cover">{{ project.title.slice(0, 1) || '剧' }}</div>
            <div class="body">
              <h3>{{ project.title }}</h3>
              <p>{{ project.novelTitle || '未绑定小说' }} · {{ project.skillName || '默认 SKILL' }}</p>
              <el-tag size="small">{{ project.readyEpisodeCount }}/{{ project.episodeCount }} 就绪</el-tag>
            </div>
            <el-button
              class="delete-btn"
              text
              type="danger"
              @click.stop="confirmDelete(project.id, project.title)"
            >
              删除
            </el-button>
          </article>
        </div>
      </div>
    </CyberCard>

    <el-dialog v-model="showCreate" title="新建漫剧项目" width="560px" destroy-on-close>
      <el-form :model="form" label-width="90px">
        <el-form-item label="创作 SKILL">
          <el-select v-model="form.skillId" placeholder="默认使用第一个 SKILL" clearable style="width: 100%">
            <el-option v-for="skill in skills" :key="skill.id" :label="skill.name" :value="skill.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="标题" required>
          <el-input v-model="form.title" placeholder="例如：都市逆袭 第1季" />
        </el-form-item>
        <el-form-item label="绑定小说" required>
          <el-select
            v-model="form.novelId"
            filterable
            placeholder="选择来源小说"
            style="width: 100%"
            :loading="novelsLoading"
            @change="onNovelChange"
          >
            <el-option v-for="novel in novels" :key="novel.id" :label="novel.title" :value="novel.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="章节范围">
          <div class="chapter-range">
            <el-select v-model="form.chapterFromId" placeholder="起始章节" clearable style="width: 48%">
              <el-option
                v-for="ch in chapters"
                :key="ch.id"
                :label="`第${ch.chapterNumber}章 ${ch.title}`"
                :value="ch.id"
              />
            </el-select>
            <span class="range-sep">—</span>
            <el-select v-model="form.chapterToId" placeholder="结束章节" clearable style="width: 48%">
              <el-option
                v-for="ch in chapters"
                :key="ch.id"
                :label="`第${ch.chapterNumber}章 ${ch.title}`"
                :value="ch.id"
              />
            </el-select>
          </div>
        </el-form-item>
        <el-form-item label="描述">
          <el-input v-model="form.description" type="textarea" :rows="2" placeholder="可选：风格、受众、改编方向" />
        </el-form-item>
      </el-form>
      <template #footer>
        <CyberButton plain @click="showCreate = false">取消</CyberButton>
        <CyberButton :loading="creating" @click="handleCreate">创建并进入工作台</CyberButton>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import { useDramaStore } from '../../stores/drama';
import { useTranslationStore } from '../../stores/translation';
import { listDramaSkills, type DramaSkillItem } from '../../api/dramaSkill';
import { getChapters, listNovels, type NovelChapterItem, type NovelSummary } from '../../api/novel';
import { getErrorMessage } from '../../api/http';

const emit = defineEmits<{ openStudio: [projectId: string] }>();

const store = useDramaStore();
const navStore = useTranslationStore();
const showCreate = ref(false);
const creating = ref(false);
const novelsLoading = ref(false);
const skills = ref<DramaSkillItem[]>([]);
const novels = ref<NovelSummary[]>([]);
const chapters = ref<NovelChapterItem[]>([]);
const form = reactive({
  title: '',
  novelId: '',
  chapterFromId: '' as string | undefined,
  chapterToId: '' as string | undefined,
  skillId: '' as string | undefined,
  description: ''
});

async function loadNovels() {
  novelsLoading.value = true;
  try {
    const result = await listNovels(1, 100);
    novels.value = result.items ?? [];
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载小说列表失败'));
  } finally {
    novelsLoading.value = false;
  }
}

async function onNovelChange(novelId: string) {
  form.chapterFromId = undefined;
  form.chapterToId = undefined;
  chapters.value = [];
  if (!novelId) return;
  try {
    chapters.value = await getChapters(novelId);
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载章节失败'));
  }
}

function resetCreateForm() {
  form.title = '';
  form.novelId = '';
  form.chapterFromId = undefined;
  form.chapterToId = undefined;
  form.skillId = skills.value[0]?.id;
  form.description = '';
  chapters.value = [];
}

async function handleCreate() {
  if (!form.title.trim()) {
    ElMessage.warning('请输入项目标题');
    return;
  }
  if (!form.novelId) {
    ElMessage.warning('请选择绑定小说');
    return;
  }
  creating.value = true;
  try {
    const project = await store.createProject({
      title: form.title.trim(),
      novelId: form.novelId,
      chapterFromId: form.chapterFromId || undefined,
      chapterToId: form.chapterToId || undefined,
      skillId: form.skillId || undefined,
      description: form.description || undefined
    });
    showCreate.value = false;
    resetCreateForm();
    openStudio(project.id);
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '创建失败'));
  } finally {
    creating.value = false;
  }
}

function openStudio(projectId: string) {
  emit('openStudio', projectId);
  navStore.activeModule = 'drama-studio';
}

async function confirmDelete(id: string, title: string) {
  try {
    await ElMessageBox.confirm(`确定删除「${title}」？`, '删除项目', { type: 'warning' });
    await store.removeProject(id);
    ElMessage.success('已删除');
  } catch {
    /* cancelled */
  }
}

onMounted(async () => {
  await store.loadProjects();
  try {
    skills.value = await listDramaSkills();
  } catch {
    /* optional */
  }
  await loadNovels();
  resetCreateForm();
});
</script>

<style scoped>
.toolbar {
  display: flex;
  gap: 8px;
  margin-bottom: 16px;
}
.mb-12 {
  margin-bottom: 12px;
}
.project-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(240px, 1fr));
  gap: 16px;
}
.project-card {
  display: grid;
  grid-template-columns: 56px 1fr auto;
  gap: 12px;
  align-items: center;
  padding: 14px;
  border: 1px solid var(--el-border-color-lighter);
  border-radius: var(--radius-md, 10px);
  background: var(--color-surface);
  cursor: pointer;
  transition: border-color 0.2s, box-shadow 0.2s;
}
.project-card:hover {
  border-color: var(--el-color-primary);
  box-shadow: var(--shadow-sm);
}
.cover {
  width: 56px;
  height: 56px;
  border-radius: var(--radius-sm, 8px);
  background: linear-gradient(135deg, var(--el-color-primary-light-3), var(--el-color-primary));
  color: #fff;
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 22px;
  font-weight: 700;
}
.body h3 {
  margin: 0 0 4px;
  font-size: 15px;
  color: var(--color-text);
}
.body p {
  margin: 0 0 6px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.delete-btn {
  align-self: start;
}
.chapter-range {
  display: flex;
  align-items: center;
  justify-content: space-between;
  width: 100%;
}
.range-sep {
  color: var(--el-text-color-secondary);
}
</style>
