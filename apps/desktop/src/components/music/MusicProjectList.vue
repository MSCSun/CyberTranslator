<template>
  <div class="music-projects">
    <CyberCard title="音乐项目">
      <div class="toolbar">
        <CyberButton @click="showCreate = true">新建项目</CyberButton>
        <CyberButton plain :disabled="store.projectsLoading" @click="store.loadProjects">
          {{ store.projectsLoading ? '刷新中...' : '刷新' }}
        </CyberButton>
      </div>

      <el-alert v-if="store.error" :title="store.error" type="error" show-icon :closable="false" class="mb-12" />

      <div v-loading="store.projectsLoading" class="grid-wrap">
        <el-empty v-if="!store.projects.length && !store.projectsLoading" description="暂无音乐项目" />
        <div v-else class="project-grid">
          <article
            v-for="project in store.projects"
            :key="project.id"
            class="project-card"
            tabindex="0"
            @click="openStudio(project.id)"
            @keyup.enter="openStudio(project.id)"
          >
            <div class="cover">{{ project.title.slice(0, 1) || '乐' }}</div>
            <div class="body">
              <h3>{{ project.title }}</h3>
              <p>{{ project.genre || '未设风格' }} · {{ project.moodTags || '未设情绪' }}</p>
              <el-tag size="small">{{ project.readyTrackCount }}/{{ project.trackCount }} 就绪</el-tag>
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

    <el-dialog v-model="showCreate" title="新建音乐项目" width="520px" destroy-on-close>
      <el-form :model="form" label-width="80px">
        <el-form-item label="创作方向">
          <el-input
            v-model="aiHint"
            type="textarea"
            :rows="2"
            placeholder="可选：描述你想要的歌曲场景，如「夏天海边的治愈流行歌」"
          />
        </el-form-item>
        <el-form-item label="快速选择">
          <div class="preset-row">
            <el-tag
              v-for="preset in presets"
              :key="preset.label"
              class="preset-tag"
              :effect="activePreset === preset.label ? 'dark' : 'plain'"
              @click="applyPreset(preset)"
            >
              {{ preset.label }}
            </el-tag>
          </div>
        </el-form-item>
        <el-form-item>
          <CyberButton plain :loading="generatingIdea" @click="fillWithAi">
            {{ generatingIdea ? 'AI 生成中...' : 'AI 灵感填充' }}
          </CyberButton>
        </el-form-item>
        <el-divider />
        <el-form-item label="创作 SKILL">
          <el-select v-model="form.skillId" placeholder="默认使用第一个 SKILL" clearable style="width: 100%">
            <el-option v-for="skill in skills" :key="skill.id" :label="skill.name" :value="skill.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="标题" required>
          <el-input v-model="form.title" placeholder="例如：都市夜景主题曲" />
        </el-form-item>
        <el-form-item label="风格">
          <el-input v-model="form.genre" placeholder="流行 / 电子 / 古风" />
        </el-form-item>
        <el-form-item label="情绪标签">
          <el-input v-model="form.moodTags" placeholder="温暖、励志、悬疑" />
        </el-form-item>
        <el-form-item label="描述">
          <el-input v-model="form.description" type="textarea" :rows="3" />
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
import { useMusicStore } from '../../stores/music';
import { useTranslationStore } from '../../stores/translation';
import { generateMusicProjectIdea } from '../../api/music';
import { listMusicSkills, type MusicSkillItem } from '../../api/musicSkill';
import { getErrorMessage } from '../../api/http';

const emit = defineEmits<{ openStudio: [projectId: string] }>();

const presets = [
  { label: '随机灵感', hint: '', genre: '', mood: '' },
  { label: '都市夜景', hint: '现代都市夜晚，霓虹与孤独感', genre: '流行', mood: '梦幻,城市感' },
  { label: '古风仙侠', hint: '仙侠江湖，剑意与山水', genre: '古风', mood: '空灵,侠义' },
  { label: '励志电子', hint: '运动与突破自我的能量感', genre: '电子', mood: '励志,热血' },
  { label: '治愈民谣', hint: '午后阳光下的温柔陪伴', genre: '民谣', mood: '温暖,治愈' }
] as const;

const store = useMusicStore();
const navStore = useTranslationStore();
const showCreate = ref(false);
const creating = ref(false);
const generatingIdea = ref(false);
const aiHint = ref('');
const activePreset = ref('');
const skills = ref<MusicSkillItem[]>([]);
const form = reactive({ title: '', genre: '', moodTags: '', description: '', skillId: '' as string | undefined });

function applyPreset(preset: (typeof presets)[number]) {
  activePreset.value = preset.label;
  aiHint.value = preset.hint;
  if (preset.genre) form.genre = preset.genre;
  if (preset.mood) form.moodTags = preset.mood;
}

async function fillWithAi() {
  generatingIdea.value = true;
  try {
    const idea = await generateMusicProjectIdea({
      hint: aiHint.value.trim() || undefined,
      genrePreference: form.genre.trim() || undefined,
      moodPreference: form.moodTags.trim() || undefined,
      skillId: form.skillId || undefined
    });
    form.title = idea.title;
    form.genre = idea.genre ?? form.genre;
    form.moodTags = idea.moodTags ?? form.moodTags;
    form.description = idea.description ?? '';
    ElMessage.success('已填充 AI 生成的项目信息');
  } catch (e) {
    ElMessage.error(getErrorMessage(e, 'AI 生成失败，请确认已在「AI 模型配置」中设置音乐用途模型'));
  } finally {
    generatingIdea.value = false;
  }
}

function resetCreateForm() {
  form.title = '';
  form.genre = '';
  form.moodTags = '';
  form.description = '';
  form.skillId = skills.value[0]?.id;
  aiHint.value = '';
  activePreset.value = '';
}

async function handleCreate() {
  if (!form.title.trim()) {
    ElMessage.warning('请输入项目标题');
    return;
  }
  creating.value = true;
  try {
    const project = await store.createProject({
      title: form.title.trim(),
      genre: form.genre,
      moodTags: form.moodTags,
      description: form.description,
      skillId: form.skillId || undefined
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
  navStore.activeModule = 'music-studio';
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

void store.loadProjects();
onMounted(async () => {
  try {
    skills.value = await listMusicSkills();
    form.skillId = skills.value[0]?.id;
  } catch {
    /* optional */
  }
});
</script>

<style scoped>
.toolbar {
  display: flex;
  gap: 8px;
  margin-bottom: 16px;
}
.preset-row {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}
.preset-tag {
  cursor: pointer;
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
  border-radius: 10px;
  cursor: pointer;
  transition: border-color 0.2s;
}
.project-card:hover {
  border-color: var(--el-color-primary);
}
.cover {
  width: 56px;
  height: 56px;
  border-radius: 8px;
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
}
.body p {
  margin: 0 0 6px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
</style>
