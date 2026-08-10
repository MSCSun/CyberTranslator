<template>
  <section class="user-management module-panel">
    <el-header height="auto" class="topbar module-header">
      <el-row justify="space-between" align="middle" :gutter="16">
        <el-col :xs="24" :sm="14">
          <p class="eyebrow">系统 · 账户与安全</p>
          <h2>用户管理</h2>
        </el-col>
        <el-col v-if="canReadAll" :xs="24" :sm="10" class="toolbar-col">
          <el-input
            v-model="keyword"
            placeholder="搜索邮箱 / 昵称"
            clearable
            @keyup.enter="loadUsers(1)"
            @clear="loadUsers(1)"
          >
            <template #append>
              <el-button @click="loadUsers(1)">搜索</el-button>
            </template>
          </el-input>
        </el-col>
      </el-row>
    </el-header>

    <CyberCard title="用户列表" class="panel-card asset-card">
      <el-table v-loading="loading" :data="users" size="small" stripe>
        <el-table-column prop="nickName" label="昵称" min-width="120">
          <template #default="{ row }">
            <span>{{ row.nickName }}</span>
            <el-tag v-if="row.isGuest || displayRoles(row).includes('Guest')" size="small" type="warning" class="guest-tag">
              游客
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="email" label="邮箱" min-width="180" show-overflow-tooltip />
        <el-table-column v-if="canReadAll" label="角色" min-width="140">
          <template #default="{ row }">
            <el-tag
              v-for="role in displayRoles(row)"
              :key="role"
              size="small"
              :type="role === 'Admin' || role === 'SuperAdmin' ? 'danger' : 'info'"
              class="role-tag"
            >
              {{ role }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column v-if="canReadAll" label="状态" width="90">
          <template #default="{ row }">
            <el-tag size="small" :type="row.status === 1 ? 'success' : 'warning'">
              {{ row.status === 1 ? '正常' : '停用' }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column label="创建时间" width="150">
          <template #default="{ row }">{{ formatDate(row.createdAt) }}</template>
        </el-table-column>
        <el-table-column label="操作" width="180" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="openEdit(row)">编辑</el-button>
            <el-button link type="warning" size="small" @click="openPassword(row)">改密</el-button>
          </template>
        </el-table-column>
      </el-table>

      <div v-if="canReadAll && total > pageSize" class="user-pager">
        <el-pagination
          v-model:current-page="page"
          :page-size="pageSize"
          :total="total"
          layout="prev, pager, next, total"
          background
          @current-change="loadUsers"
        />
      </div>
    </CyberCard>

    <el-dialog v-model="editVisible" :title="editTitle" width="480px" destroy-on-close>
      <el-form ref="editFormRef" :model="editForm" :rules="editRules" label-width="88px">
        <el-form-item label="昵称" prop="nickName">
          <el-input v-model="editForm.nickName" maxlength="100" show-word-limit />
        </el-form-item>
        <el-form-item label="邮箱" prop="email">
          <el-input v-model="editForm.email" maxlength="256" />
        </el-form-item>
        <template v-if="canWriteAll && editingUser && editingUser.id !== auth.user?.id">
          <el-form-item v-if="canAssignRoles && !isEditingGuest" label="角色">
            <el-select v-model="editForm.roleCodes" multiple style="width: 100%" placeholder="选择角色">
              <el-option
                v-for="role in availableRoles"
                :key="role.code"
                :label="`${role.name} (${role.code})`"
                :value="role.code"
              />
            </el-select>
          </el-form-item>
          <el-alert
            v-if="isEditingGuest"
            type="info"
            :closable="false"
            show-icon
            title="游客账号角色固定为 Guest，不可更改。"
            class="guest-edit-alert"
          />
          <el-form-item label="状态">
            <el-select v-model="editForm.status" style="width: 100%">
              <el-option label="正常" :value="1" />
              <el-option label="停用" :value="0" />
            </el-select>
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <CyberButton plain @click="editVisible = false">取消</CyberButton>
        <CyberButton :disabled="saving" @click="saveEdit">{{ saving ? '保存中...' : '保存' }}</CyberButton>
      </template>
    </el-dialog>

    <el-dialog v-model="passwordVisible" title="修改密码" width="480px" destroy-on-close>
      <el-form ref="passwordFormRef" :model="passwordForm" :rules="passwordRules" label-width="96px">
        <el-form-item v-if="!isAdminReset" label="当前密码" prop="currentPassword">
          <el-input v-model="passwordForm.currentPassword" type="password" show-password />
        </el-form-item>
        <el-form-item label="新密码" prop="newPassword">
          <el-input v-model="passwordForm.newPassword" type="password" show-password />
        </el-form-item>
        <el-form-item label="确认密码" prop="confirmPassword">
          <el-input v-model="passwordForm.confirmPassword" type="password" show-password />
        </el-form-item>
        <p class="password-hint">密码至少 8 位，需包含大小写字母、数字和特殊字符。</p>
      </el-form>
      <template #footer>
        <CyberButton plain @click="passwordVisible = false">取消</CyberButton>
        <CyberButton :disabled="saving" @click="savePassword">{{ saving ? '提交中...' : '确认' }}</CyberButton>
      </template>
    </el-dialog>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue';
import type { FormInstance, FormRules } from 'element-plus';
import { ElMessage } from 'element-plus';
import CyberButton from '../CyberButton.vue';
import CyberCard from '../CyberCard.vue';
import {
  changeMyPassword,
  listUsers,
  resetUserPassword,
  updateMyProfile,
  updateUser,
  type UserListItem
} from '../../api/users';
import { listRoles, setUserRoles, type RoleItem, PermissionCodes } from '../../api/rbac';
import { getErrorMessage } from '../../api/http';
import { useAuthStore, validatePassword } from '../../stores/auth';
import { usePermission } from '../../composables/usePermission';

const auth = useAuthStore();
const { hasPermission } = usePermission();

const loading = ref(false);
const saving = ref(false);
const users = ref<UserListItem[]>([]);
const availableRoles = ref<RoleItem[]>([]);
const page = ref(1);
const pageSize = ref(20);
const total = ref(0);
const keyword = ref('');

const editVisible = ref(false);
const passwordVisible = ref(false);
const editingUser = ref<UserListItem | null>(null);
const passwordTarget = ref<UserListItem | null>(null);
const isAdminReset = ref(false);

const editFormRef = ref<FormInstance>();
const passwordFormRef = ref<FormInstance>();

const editForm = reactive({
  nickName: '',
  email: '',
  roleCodes: [] as string[],
  status: 1
});

const passwordForm = reactive({
  currentPassword: '',
  newPassword: '',
  confirmPassword: ''
});

const canReadAll = computed(() => hasPermission(PermissionCodes.usersReadAll));
const canWriteAll = computed(() => hasPermission(PermissionCodes.usersWriteAll));
const canResetPassword = computed(() => hasPermission(PermissionCodes.usersPasswordReset));
const canAssignRoles = computed(() => hasPermission(PermissionCodes.rbacAssign));

const isEditingGuest = computed(() => {
  const u = editingUser.value;
  if (!u) return false;
  return Boolean(u.isGuest) || (u.roles?.includes('Guest') ?? false) || u.role === 'Guest';
});

const editTitle = computed(() => {
  if (!editingUser.value) return '编辑用户';
  if (editingUser.value.id === auth.user?.id) return '编辑我的账户';
  return `编辑用户 · ${editingUser.value.nickName}`;
});

const editRules: FormRules = {
  nickName: [{ required: true, message: '请输入昵称', trigger: 'blur' }],
  email: [
    { required: true, message: '请输入邮箱', trigger: 'blur' },
    { type: 'email', message: '邮箱格式不正确', trigger: 'blur' }
  ]
};

const passwordRules = computed<FormRules>(() => {
  const rules: FormRules = {
    newPassword: [
      { required: true, message: '请输入新密码', trigger: 'blur' },
      {
        validator: (_rule, value, callback) => {
          const msg = validatePassword(value ?? '');
          callback(msg ? new Error(msg) : undefined);
        },
        trigger: 'blur'
      }
    ],
    confirmPassword: [
      { required: true, message: '请确认新密码', trigger: 'blur' },
      {
        validator: (_rule, value, callback) => {
          if (value !== passwordForm.newPassword) {
            callback(new Error('两次输入的密码不一致'));
            return;
          }
          callback();
        },
        trigger: 'blur'
      }
    ]
  };

  if (!isAdminReset.value) {
    rules.currentPassword = [{ required: true, message: '请输入当前密码', trigger: 'blur' }];
  }

  return rules;
});

onMounted(async () => {
  if (canAssignRoles.value) {
    try {
      availableRoles.value = await listRoles();
    } catch {
      /* optional */
    }
  }
  await loadUsers(1);
});

function displayRoles(row: UserListItem) {
  return row.roles?.length ? row.roles : [row.role];
}

async function loadUsers(nextPage = page.value) {
  loading.value = true;
  page.value = nextPage;
  try {
    const result = await listUsers(page.value, pageSize.value, keyword.value.trim() || undefined);
    users.value = result.items;
    total.value = result.total;
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载用户列表失败'));
  } finally {
    loading.value = false;
  }
}

function openEdit(row: UserListItem) {
  editingUser.value = row;
  editForm.nickName = row.nickName;
  editForm.email = row.email;
  editForm.roleCodes = displayRoles(row);
  editForm.status = row.status;
  editVisible.value = true;
}

function openPassword(row: UserListItem) {
  passwordTarget.value = row;
  isAdminReset.value = canResetPassword.value && row.id !== auth.user?.id;
  passwordForm.currentPassword = '';
  passwordForm.newPassword = '';
  passwordForm.confirmPassword = '';
  passwordVisible.value = true;
}

async function saveEdit() {
  if (!editingUser.value) return;
  const valid = await editFormRef.value?.validate().catch(() => false);
  if (!valid) return;

  saving.value = true;
  try {
    const isSelf = editingUser.value.id === auth.user?.id;
    if (isSelf || !canWriteAll.value) {
      await updateMyProfile({
        nickName: editForm.nickName.trim(),
        email: editForm.email.trim()
      });
      await auth.fetchCurrentUser();
    } else {
      await updateUser(editingUser.value.id, {
        nickName: editForm.nickName.trim(),
        email: editForm.email.trim(),
        status: editForm.status
      });
      if (canAssignRoles.value && !isEditingGuest.value && editForm.roleCodes.length > 0) {
        await setUserRoles(editingUser.value.id, editForm.roleCodes);
      }
    }
    ElMessage.success('账户信息已保存');
    editVisible.value = false;
    await loadUsers(page.value);
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '保存失败'));
  } finally {
    saving.value = false;
  }
}

async function savePassword() {
  if (!passwordTarget.value) return;
  const valid = await passwordFormRef.value?.validate().catch(() => false);
  if (!valid) return;

  saving.value = true;
  try {
    if (isAdminReset.value) {
      await resetUserPassword(passwordTarget.value.id, {
        newPassword: passwordForm.newPassword
      });
    } else {
      await changeMyPassword({
        currentPassword: passwordForm.currentPassword,
        newPassword: passwordForm.newPassword
      });
    }
    ElMessage.success('密码已更新');
    passwordVisible.value = false;
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '修改密码失败'));
  } finally {
    saving.value = false;
  }
}

function formatDate(value: string) {
  return new Intl.DateTimeFormat('zh-CN', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit'
  }).format(new Date(value));
}
</script>

<style scoped>
.user-management {
  display: flex;
  flex-direction: column;
  gap: 16px;
  height: 100%;
  min-height: 0;
}

.user-pager {
  display: flex;
  justify-content: flex-end;
  margin-top: 16px;
}

.password-hint {
  margin: 0;
  font-size: 12px;
  color: var(--color-text-muted);
}

.role-tag + .role-tag {
  margin-left: 4px;
}

.guest-tag {
  margin-left: 6px;
  vertical-align: middle;
}

.guest-edit-alert {
  margin-bottom: 12px;
}
</style>
