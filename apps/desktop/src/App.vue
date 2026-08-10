<template>
  <div v-if="auth.isBootstrapping" v-loading="true" class="app-loading" element-loading-text="正在加载...">
    <div class="app-loading__card">
      <div class="app-loading__mark">PT</div>
    </div>
  </div>
  <RouterView v-else />
  <FloatingAssistant v-if="!auth.isBootstrapping && auth.isAuthenticated" />
</template>

<script setup lang="ts">
import { RouterView } from 'vue-router';
import FloatingAssistant from './components/assistant/FloatingAssistant.vue';
import { useAuthStore } from './stores/auth';

const auth = useAuthStore();
</script>

<style scoped>
.app-loading {
  display: grid;
  place-items: center;
  height: 100%;
  min-height: 100vh;
  background: var(--color-bg);
}

.app-loading__card {
  display: grid;
  gap: 12px;
  justify-items: center;
}

.app-loading__mark {
  display: grid;
  width: 48px;
  height: 48px;
  place-items: center;
  color: #fff;
  font-weight: 700;
  background: var(--color-primary);
  border-radius: var(--radius-md);
}
</style>
