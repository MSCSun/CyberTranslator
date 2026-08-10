<template>
  <div class="home-dashboard">
    <el-header height="auto" class="module-header home-header">
      <p class="eyebrow">{{ APP_BRAND.name }} · 工作台</p>
      <h2>欢迎回来，{{ nickName }}</h2>
      <p class="home-subtitle">左侧为用量概览，右侧为当前角色可访问的功能入口</p>
    </el-header>

    <div class="home-body">
      <aside class="home-col home-col--stats">
        <section class="heatmap-block">
          <AiUsageHeatmap />
          <NovelGenerationHeatmap />
        </section>

        <section v-if="roleTags.length" class="home-meta">
          <span class="meta-label">当前角色</span>
          <el-tag v-for="role in roleTags" :key="role" size="small" type="info">{{ role }}</el-tag>
        </section>
      </aside>

      <section class="home-col home-col--links">
        <div class="links-head">
          <h3>功能入口</h3>
          <p>点击卡片进入对应模块</p>
        </div>

        <div v-if="quickLinks.length" class="quick-grid">
          <article
            v-for="item in quickLinks"
            :key="item.key"
            class="quick-card"
            tabindex="0"
            @click="emit('navigate', item.key)"
            @keyup.enter="emit('navigate', item.key)"
          >
            <div class="quick-icon">
              <el-icon :size="20"><component :is="item.icon" /></el-icon>
            </div>
            <div class="quick-body">
              <h3>{{ item.label }}</h3>
              <p>{{ item.description || '进入功能模块' }}</p>
            </div>
          </article>
        </div>

        <el-empty v-else description="当前账号未分配任何菜单权限，请联系管理员。" />
      </section>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed } from 'vue';
import { APP_BRAND } from '../config/brand';
import { filterNavItems, type AppModuleKey } from '../config/navConfig';
import { useAuthStore } from '../stores/auth';
import AiUsageHeatmap from './AiUsageHeatmap.vue';
import NovelGenerationHeatmap from './NovelGenerationHeatmap.vue';

const emit = defineEmits<{
  navigate: [module: AppModuleKey];
}>();

const auth = useAuthStore();

const nickName = computed(() => auth.user?.nickName || '用户');
const roleTags = computed(() => auth.roles);

const quickLinks = computed(() =>
  filterNavItems(auth.permissions).filter(item => item.key !== 'home')
);
</script>

<style scoped>
.home-dashboard {
  width: 100%;
  max-width: none;
  box-sizing: border-box;
  display: flex;
  flex-direction: column;
  min-height: 0;
  height: 100%;
}

.home-header {
  flex-shrink: 0;
}

.home-header h2 {
  margin: 0;
  font-size: 26px;
  font-weight: 600;
}

.home-subtitle {
  margin: 8px 0 0;
  color: var(--color-text-secondary);
  font-size: 0.92rem;
}

.home-body {
  flex: 1;
  min-height: 0;
  display: grid;
  grid-template-columns: minmax(320px, 1.05fr) minmax(360px, 1fr);
  gap: 20px;
  margin-top: 16px;
  align-items: stretch;
}

.home-col {
  min-width: 0;
  min-height: 0;
}

.home-col--stats {
  display: flex;
  flex-direction: column;
  gap: 16px;
  overflow-x: hidden;
  overflow-y: auto;
  scrollbar-gutter: stable;
  padding-right: 4px;
}

.home-col--links {
  display: flex;
  flex-direction: column;
  min-height: 0;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md, 12px);
  background: rgba(255, 255, 255, 0.72);
  padding: 14px 14px 10px;
  overflow: hidden;
}

.links-head {
  flex-shrink: 0;
  margin-bottom: 12px;
}

.links-head h3 {
  margin: 0;
  font-size: 15px;
  font-weight: 600;
  color: var(--color-text);
}

.links-head p {
  margin: 4px 0 0;
  font-size: 12px;
  color: var(--color-text-muted);
}

.heatmap-block {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.heatmap-block :deep(.heatmap-section) {
  margin-top: 16px;
}

.heatmap-block :deep(.heatmap-section:first-child) {
  margin-top: 0;
}

.quick-grid {
  flex: 1;
  min-height: 0;
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(200px, 1fr));
  gap: 12px;
  align-content: start;
  overflow-x: hidden;
  overflow-y: auto;
  scrollbar-gutter: stable;
  padding-bottom: 8px;
  padding-right: 2px;
}

.quick-card {
  display: flex;
  gap: 10px;
  align-items: flex-start;
  padding: 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md, 12px);
  background: rgba(255, 255, 255, 0.96);
  cursor: pointer;
  transition:
    transform 0.15s ease,
    box-shadow 0.15s ease,
    border-color 0.15s ease;
}

.quick-card:hover,
.quick-card:focus-visible {
  transform: translateY(-2px);
  border-color: var(--el-color-primary-light-5);
  box-shadow: 0 8px 24px rgba(168, 85, 247, 0.12);
  outline: none;
}

.quick-icon {
  width: 36px;
  height: 36px;
  border-radius: 10px;
  display: flex;
  align-items: center;
  justify-content: center;
  background: linear-gradient(135deg, #ede9fe 0%, #fce7f3 100%);
  color: var(--el-color-primary);
  flex-shrink: 0;
}

.quick-body h3 {
  margin: 0 0 4px;
  font-size: 0.95rem;
  font-weight: 600;
  color: var(--color-text);
}

.quick-body p {
  margin: 0;
  font-size: 0.78rem;
  color: var(--color-text-muted);
  line-height: 1.45;
}

.home-meta {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
  padding-top: 12px;
  border-top: 1px solid var(--color-border);
}

.meta-label {
  font-size: 0.85rem;
  color: var(--color-text-muted);
}

@media (max-width: 1100px) {
  .home-body {
    grid-template-columns: 1fr;
    overflow: auto;
  }

  .home-col--stats,
  .home-col--links {
    overflow: visible;
  }

  .quick-grid {
    overflow: visible;
    max-height: none;
  }
}
</style>
