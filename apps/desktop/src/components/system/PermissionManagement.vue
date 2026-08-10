<template>
  <section class="permission-management module-panel">
    <el-header height="auto" class="topbar module-header">
      <el-row justify="space-between" align="middle">
        <el-col :span="16">
          <p class="eyebrow">系统 · RBAC</p>
          <h2>权限清单</h2>
        </el-col>
      </el-row>
    </el-header>

    <CyberCard title="系统权限" class="panel-card asset-card">
      <p class="desc">权限由系统预置，通过「角色管理」分配给不同角色。SuperAdmin 拥有全部权限。</p>
      <el-table v-loading="loading" :data="permissions" size="small" stripe>
        <el-table-column prop="module" label="模块" width="120" />
        <el-table-column prop="code" label="权限编码" min-width="200">
          <template #default="{ row }">
            <code>{{ row.code }}</code>
          </template>
        </el-table-column>
        <el-table-column prop="name" label="名称" width="160" />
        <el-table-column prop="description" label="说明" min-width="220" show-overflow-tooltip />
      </el-table>
    </CyberCard>
  </section>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { ElMessage } from 'element-plus';
import CyberCard from '../CyberCard.vue';
import { listPermissions, type PermissionItem } from '../../api/rbac';
import { getErrorMessage } from '../../api/http';

const loading = ref(false);
const permissions = ref<PermissionItem[]>([]);

onMounted(() => {
  void loadPermissions();
});

async function loadPermissions() {
  loading.value = true;
  try {
    permissions.value = await listPermissions();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载权限失败'));
  } finally {
    loading.value = false;
  }
}
</script>

<style scoped>
.permission-management {
  display: flex;
  flex-direction: column;
  gap: 16px;
  height: 100%;
  min-height: 0;
}

.desc {
  margin: 0 0 16px;
  color: var(--color-text-secondary);
  line-height: 1.6;
}
</style>
