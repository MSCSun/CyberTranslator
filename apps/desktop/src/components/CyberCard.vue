<template>
  <el-card shadow="never" class="cyber-card">
    <template v-if="title" #header>
      <span class="cyber-card__title">{{ title }}</span>
    </template>
    <slot />
  </el-card>
</template>

<script setup lang="ts">
defineProps<{ title?: string }>();
</script>
