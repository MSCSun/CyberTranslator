<template>
  <section class="login-session-management module-panel">
    <el-header height="auto" class="topbar module-header">
      <el-row justify="space-between" align="middle" :gutter="16">
        <el-col :xs="24" :sm="14">
          <p class="eyebrow">系统 · 安全审计</p>
          <h2>登录管理</h2>
          <p class="header-desc">记录登录 IP、客户端来源与解析地址。在线以最近活跃为准（默认约 75 分钟无请求视为离线），支持强制下线。</p>
        </el-col>
        <el-col :xs="24" :sm="10" class="toolbar-col">
          <div class="toolbar-row">
            <el-select v-model="statusFilter" placeholder="状态" clearable style="width: 120px" @change="loadSessions(1)">
              <el-option label="全部" value="" />
              <el-option label="在线" value="online" />
              <el-option label="已离线" value="offline" />
              <el-option label="已强制下线" value="revoked" />
            </el-select>
            <el-input
              v-model="keyword"
              placeholder="搜索邮箱 / IP / 来源 / 地址"
              clearable
              @keyup.enter="loadSessions(1)"
              @clear="loadSessions(1)"
            >
              <template #append>
                <el-button @click="loadSessions(1)">搜索</el-button>
              </template>
            </el-input>
          </div>
        </el-col>
      </el-row>
    </el-header>

    <CyberCard title="登录会话列表" class="panel-card asset-card">
      <div v-if="summary" class="summary-row">
        <el-tag type="success">当前在线 {{ summary.onlineCount }}</el-tag>
        <el-tag type="info">共 {{ summary.total }} 条记录</el-tag>
      </div>

      <el-table v-loading="loading" :data="sessions" size="small" stripe>
        <el-table-column prop="nickName" label="用户" min-width="110" />
        <el-table-column prop="email" label="邮箱" min-width="160" show-overflow-tooltip />
        <el-table-column label="状态" width="100">
          <template #default="{ row }">
            <el-tag size="small" :type="statusTagType(row)">{{ row.status }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="ipAddress" label="IP" width="130" />
        <el-table-column prop="clientSource" label="来源" width="120" show-overflow-tooltip />
        <el-table-column prop="loginLocation" label="登录地址" min-width="160" show-overflow-tooltip />
        <el-table-column label="登录时间" width="150">
          <template #default="{ row }">{{ formatDate(row.loginAt) }}</template>
        </el-table-column>
        <el-table-column label="最后活跃" width="150">
          <template #default="{ row }">{{ formatDate(row.lastActiveAt) }}</template>
        </el-table-column>
        <el-table-column label="操作" width="180" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="openDetail(row)">详情</el-button>
            <el-button
              v-if="canRevoke && row.isOnline"
              link
              type="danger"
              size="small"
              @click="confirmRevoke(row)"
            >
              强制下线
            </el-button>
            <el-button
              v-if="canRevoke && row.isOnline"
              link
              type="warning"
              size="small"
              @click="confirmRevokeAll(row)"
            >
              下线全部
            </el-button>
          </template>
        </el-table-column>
      </el-table>

      <div v-if="total > pageSize" class="session-pager">
        <el-pagination
          v-model:current-page="page"
          :page-size="pageSize"
          :total="total"
          layout="prev, pager, next, total"
          background
          @current-change="loadSessions"
        />
      </div>
    </CyberCard>

    <el-dialog v-model="detailVisible" title="登录详情" width="560px" destroy-on-close>
      <el-descriptions v-if="selected" :column="1" border size="small">
        <el-descriptions-item label="用户">{{ selected.nickName }} ({{ selected.email }})</el-descriptions-item>
        <el-descriptions-item label="状态">
          <el-tag size="small" :type="statusTagType(selected)">{{ selected.status }}</el-tag>
        </el-descriptions-item>
        <el-descriptions-item label="IP">{{ selected.ipAddress || '—' }}</el-descriptions-item>
        <el-descriptions-item label="来源">{{ selected.clientSource || '—' }}</el-descriptions-item>
        <el-descriptions-item label="登录地址">{{ selected.loginLocation || '—' }}</el-descriptions-item>
        <el-descriptions-item label="国家/地区">{{ locationDetail(selected) }}</el-descriptions-item>
        <el-descriptions-item label="User-Agent">
          <span class="ua-text">{{ selected.userAgent || '—' }}</span>
        </el-descriptions-item>
        <el-descriptions-item label="登录时间">{{ formatDate(selected.loginAt) }}</el-descriptions-item>
        <el-descriptions-item label="最后活跃">{{ formatDate(selected.lastActiveAt) }}</el-descriptions-item>
        <el-descriptions-item label="退出时间">{{ formatDate(selected.logoutAt) }}</el-descriptions-item>
      </el-descriptions>
    </el-dialog>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import CyberCard from '../CyberCard.vue';
import {
  listLoginSessions,
  revokeAllLoginSessionsForUser,
  revokeLoginSession,
  type LoginSessionItem
} from '../../api/sessions';
import { PermissionCodes } from '../../api/rbac';
import { useAuthStore } from '../../stores/auth';

const auth = useAuthStore();

const loading = ref(false);
const sessions = ref<LoginSessionItem[]>([]);
const page = ref(1);
const pageSize = 20;
const total = ref(0);
const onlineCount = ref(0);
const keyword = ref('');
const statusFilter = ref<'' | 'online' | 'offline' | 'revoked'>('');
const detailVisible = ref(false);
const selected = ref<LoginSessionItem | null>(null);

const canRevoke = computed(() => auth.permissions.includes(PermissionCodes.sessionsRevoke));
const summary = computed(() => ({ total: total.value, onlineCount: onlineCount.value }));

function formatDate(value?: string) {
  if (!value) return '—';
  return new Date(value).toLocaleString('zh-CN');
}

function statusTagType(row: LoginSessionItem) {
  if (row.isOnline) return 'success';
  if (row.status === '已强制下线') return 'danger';
  return 'info';
}

function locationDetail(row: LoginSessionItem) {
  const parts = [row.country, row.region, row.city].filter(Boolean);
  return parts.length ? parts.join(' / ') : '—';
}

async function loadSessions(nextPage = page.value) {
  loading.value = true;
  page.value = nextPage;
  try {
    const result = await listLoginSessions({
      page: page.value,
      pageSize,
      keyword: keyword.value.trim() || undefined,
      status: statusFilter.value || undefined
    });
    sessions.value = result.items;
    total.value = result.total;
    onlineCount.value = result.onlineCount;
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '加载登录记录失败');
  } finally {
    loading.value = false;
  }
}

function openDetail(row: LoginSessionItem) {
  selected.value = row;
  detailVisible.value = true;
}

async function confirmRevoke(row: LoginSessionItem) {
  try {
    await ElMessageBox.confirm(
      `确定强制下线 ${row.nickName} 的当前会话吗？`,
      '强制下线',
      { type: 'warning', confirmButtonText: '下线', cancelButtonText: '取消' }
    );
    await revokeLoginSession(row.id);
    ElMessage.success('已强制下线');
    await loadSessions();
  } catch {
    // cancelled or failed
  }
}

async function confirmRevokeAll(row: LoginSessionItem) {
  try {
    await ElMessageBox.confirm(
      `确定强制下线 ${row.nickName} 的全部在线会话吗？`,
      '全部下线',
      { type: 'warning', confirmButtonText: '全部下线', cancelButtonText: '取消' }
    );
    await revokeAllLoginSessionsForUser(row.userId);
    ElMessage.success('已下线该用户全部会话');
    await loadSessions();
  } catch {
    // cancelled or failed
  }
}

onMounted(() => loadSessions(1));
</script>

<style scoped>
.header-desc {
  margin: 8px 0 0;
  color: var(--color-text-muted);
  font-size: 0.85rem;
}

.toolbar-row {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

.summary-row {
  display: flex;
  gap: 8px;
  margin-bottom: 12px;
}

.session-pager {
  margin-top: 16px;
  display: flex;
  justify-content: flex-end;
}

.ua-text {
  word-break: break-all;
  font-size: 0.82rem;
  color: var(--color-text-secondary);
}
</style>
