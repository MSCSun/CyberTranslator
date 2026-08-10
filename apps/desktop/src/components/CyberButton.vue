<template>
  <el-button
    :type="danger ? 'danger' : 'primary'"
    :plain="plain"
    v-bind="$attrs"
  >
    <slot />
  </el-button>
</template>

<script setup lang="ts">
defineProps<{
  danger?: boolean;
  plain?: boolean;
}>();
</script>
