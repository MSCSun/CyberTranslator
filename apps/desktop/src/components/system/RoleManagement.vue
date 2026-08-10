<template>
  <section class="role-management module-panel">
    <el-header height="auto" class="topbar module-header">
      <el-row justify="space-between" align="middle">
        <el-col :span="16">
          <p class="eyebrow">系统 · RBAC</p>
          <h2>角色管理</h2>
        </el-col>
        <el-col :span="8" class="toolbar-col">
          <CyberButton v-if="canWrite" @click="openCreate">新建角色</CyberButton>
        </el-col>
      </el-row>
    </el-header>

    <CyberCard v-if="canWrite" title="游客登录" class="panel-card asset-card guest-access-card">
      <div class="guest-access-row">
        <div>
          <p class="guest-access-title">允许游客登录</p>
          <p class="guest-access-desc">
            开启后登录页显示「游客登录」。可见页面与功能请编辑下方「游客」角色的权限。
          </p>
        </div>
        <el-switch
          v-model="guestEnabled"
          :loading="guestSaving"
          inline-prompt
          active-text="开"
          inactive-text="关"
          @change="onGuestToggle"
        />
      </div>
    </CyberCard>

    <CyberCard title="角色列表" class="panel-card asset-card">
      <el-table v-loading="loading" :data="roles" size="small" stripe>
        <el-table-column prop="code" label="编码" width="140" />
        <el-table-column prop="name" label="名称" width="140" />
        <el-table-column prop="description" label="描述" min-width="180" show-overflow-tooltip />
        <el-table-column label="类型" width="100">
          <template #default="{ row }">
            <el-tag size="small" :type="row.isSystem ? 'warning' : 'info'">
              {{ row.isSystem ? '系统' : '自定义' }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column label="权限数" width="90">
          <template #default="{ row }">{{ row.permissionCodes.length }}</template>
        </el-table-column>
        <el-table-column v-if="canWrite" label="操作" width="200" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="openPermissions(row)">权限</el-button>
            <el-button link type="primary" size="small" @click="openEdit(row)">编辑</el-button>
            <el-button
              v-if="!row.isSystem"
              link
              type="danger"
              size="small"
              @click="removeRole(row)"
            >
              删除
            </el-button>
          </template>
        </el-table-column>
      </el-table>
    </CyberCard>

    <el-dialog v-model="editVisible" :title="editMode === 'create' ? '新建角色' : '编辑角色'" width="480px">
      <el-form :model="editForm" label-width="88px">
        <el-form-item v-if="editMode === 'create'" label="编码" required>
          <el-input v-model="editForm.code" placeholder="如 Editor" />
        </el-form-item>
        <el-form-item label="名称" required>
          <el-input v-model="editForm.name" />
        </el-form-item>
        <el-form-item label="描述">
          <el-input v-model="editForm.description" type="textarea" :rows="3" />
        </el-form-item>
      </el-form>
      <template #footer>
        <CyberButton plain @click="editVisible = false">取消</CyberButton>
        <CyberButton :disabled="saving" @click="saveRole">{{ saving ? '保存中...' : '保存' }}</CyberButton>
      </template>
    </el-dialog>

    <el-dialog v-model="permVisible" title="分配权限" width="640px">
      <p v-if="editingRole" class="perm-role-name">角色：{{ editingRole.name }}（{{ editingRole.code }}）</p>
      <el-checkbox-group v-model="selectedPermissions" class="perm-grid">
        <el-checkbox
          v-for="perm in permissions"
          :key="perm.code"
          :label="perm.code"
          class="perm-item"
        >
          <span class="perm-name">{{ perm.name }}</span>
          <span class="perm-code">{{ perm.code }}</span>
        </el-checkbox>
      </el-checkbox-group>
      <template #footer>
        <CyberButton plain @click="permVisible = false">取消</CyberButton>
        <CyberButton :disabled="saving" @click="savePermissions">{{ saving ? '保存中...' : '保存权限' }}</CyberButton>
      </template>
    </el-dialog>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import {
  createRole,
  deleteRole,
  getGuestAccess,
  listPermissions,
  listRoles,
  setRolePermissions,
  updateGuestAccess,
  updateRole,
  PermissionCodes,
  type PermissionItem,
  type RoleItem
} from '../../api/rbac';
import { getErrorMessage } from '../../api/http';
import { usePermission } from '../../composables/usePermission';

const { hasPermission } = usePermission();
const canWrite = computed(() => hasPermission(PermissionCodes.rolesWrite));

const loading = ref(false);
const saving = ref(false);
const roles = ref<RoleItem[]>([]);
const permissions = ref<PermissionItem[]>([]);
const guestEnabled = ref(true);
const guestSaving = ref(false);

const editVisible = ref(false);
const permVisible = ref(false);
const editMode = ref<'create' | 'edit'>('create');
const editingRole = ref<RoleItem | null>(null);
const selectedPermissions = ref<string[]>([]);

const editForm = reactive({
  code: '',
  name: '',
  description: ''
});

onMounted(async () => {
  await Promise.all([loadRoles(), loadPermissions(), loadGuestAccess()]);
});

async function loadGuestAccess() {
  if (!canWrite.value) return;
  try {
    const access = await getGuestAccess();
    guestEnabled.value = access.enabled;
  } catch {
    /* ignore */
  }
}

async function onGuestToggle(value: string | number | boolean) {
  const enabled = Boolean(value);
  guestSaving.value = true;
  try {
    const access = await updateGuestAccess(enabled);
    guestEnabled.value = access.enabled;
    ElMessage.success(access.enabled ? '已开启游客登录' : '已关闭游客登录');
  } catch (e) {
    guestEnabled.value = !enabled;
    ElMessage.error(getErrorMessage(e, '更新游客登录开关失败'));
  } finally {
    guestSaving.value = false;
  }
}

async function loadRoles() {
  loading.value = true;
  try {
    roles.value = await listRoles();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载角色失败'));
  } finally {
    loading.value = false;
  }
}

async function loadPermissions() {
  try {
    permissions.value = await listPermissions();
  } catch {
    /* optional for read-only */
  }
}

function openCreate() {
  editMode.value = 'create';
  editForm.code = '';
  editForm.name = '';
  editForm.description = '';
  editVisible.value = true;
}

function openEdit(row: RoleItem) {
  editMode.value = 'edit';
  editingRole.value = row;
  editForm.code = row.code;
  editForm.name = row.name;
  editForm.description = row.description ?? '';
  editVisible.value = true;
}

function openPermissions(row: RoleItem) {
  editingRole.value = row;
  selectedPermissions.value = [...row.permissionCodes];
  permVisible.value = true;
}

async function saveRole() {
  if (!editForm.name.trim()) {
    ElMessage.warning('请填写角色名称');
    return;
  }
  saving.value = true;
  try {
    if (editMode.value === 'create') {
      await createRole({
        code: editForm.code.trim(),
        name: editForm.name.trim(),
        description: editForm.description.trim() || undefined
      });
    } else if (editingRole.value) {
      await updateRole(editingRole.value.id, {
        name: editForm.name.trim(),
        description: editForm.description.trim() || undefined
      });
    }
    ElMessage.success('角色已保存');
    editVisible.value = false;
    await loadRoles();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存失败'));
  } finally {
    saving.value = false;
  }
}

async function savePermissions() {
  if (!editingRole.value) return;
  saving.value = true;
  try {
    await setRolePermissions(editingRole.value.id, selectedPermissions.value);
    ElMessage.success('权限已更新');
    permVisible.value = false;
    await loadRoles();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存权限失败'));
  } finally {
    saving.value = false;
  }
}

async function removeRole(row: RoleItem) {
  try {
    await ElMessageBox.confirm(`确定删除角色「${row.name}」？`, '确认删除', { type: 'warning' });
    await deleteRole(row.id);
    ElMessage.success('角色已删除');
    await loadRoles();
  } catch (e) {
    if (e !== 'cancel') {
      ElMessage.error(getErrorMessage(e, '删除失败'));
    }
  }
}
</script>

<style scoped>
.role-management {
  display: flex;
  flex-direction: column;
  gap: 16px;
  height: 100%;
  min-height: 0;
}

.perm-role-name {
  margin: 0 0 12px;
  font-weight: 600;
}

.perm-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(280px, 1fr));
  gap: 8px;
  max-height: 420px;
  overflow-y: auto;
}

.perm-item {
  display: flex;
  align-items: flex-start;
  margin-right: 0;
  height: auto;
}

.perm-name {
  display: block;
  font-size: 13px;
}

.perm-code {
  display: block;
  font-size: 11px;
  color: var(--color-text-muted);
  font-family: ui-monospace, monospace;
}

.guest-access-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
}

.guest-access-title {
  margin: 0 0 4px;
  font-weight: 600;
}

.guest-access-desc {
  margin: 0;
  font-size: 13px;
  color: var(--color-text-muted);
}
</style>
