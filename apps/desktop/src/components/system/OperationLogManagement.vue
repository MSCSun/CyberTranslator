<template>
  <section class="operation-log-management module-panel">
    <el-header height="auto" class="topbar module-header">
      <el-row justify="space-between" align="middle" :gutter="16">
        <el-col :xs="24" :sm="14">
          <p class="eyebrow">系统 · 审计</p>
          <h2>操作日志</h2>
          <p class="header-desc">记录格式：用户 + 时间 + 操作内容 + 操作结果</p>
        </el-col>
        <el-col :xs="24" :sm="10" class="toolbar-col">
          <div class="toolbar-row">
            <el-select v-model="moduleFilter" placeholder="模块" clearable style="width: 120px" @change="loadLogs(1)">
              <el-option label="系统管理" value="system" />
              <el-option label="认证" value="auth" />
              <el-option label="写作" value="writing" />
              <el-option label="翻译" value="translation" />
              <el-option label="其他" value="other" />
            </el-select>
            <el-select v-model="resultFilter" placeholder="结果" clearable style="width: 100px" @change="loadLogs(1)">
              <el-option label="成功" value="成功" />
              <el-option label="失败" value="失败" />
            </el-select>
            <el-input
              v-model="keyword"
              placeholder="搜索用户 / 操作 / 路径"
              clearable
              @keyup.enter="loadLogs(1)"
              @clear="loadLogs(1)"
            >
              <template #append>
                <el-button @click="loadLogs(1)">搜索</el-button>
              </template>
            </el-input>
          </div>
        </el-col>
      </el-row>
    </el-header>

    <CyberCard title="操作记录" class="panel-card asset-card">
      <el-table v-loading="loading" :data="logs" size="small" stripe>
        <el-table-column label="用户" min-width="120">
          <template #default="{ row }">
            <div class="user-cell">
              <strong>{{ row.userDisplay }}</strong>
              <small v-if="row.userEmail">{{ row.userEmail }}</small>
            </div>
          </template>
        </el-table-column>
        <el-table-column label="时间" width="160">
          <template #default="{ row }">{{ formatDate(row.createdAt) }}</template>
        </el-table-column>
        <el-table-column prop="operationContent" label="操作内容" min-width="160" show-overflow-tooltip />
        <el-table-column label="结果" width="90">
          <template #default="{ row }">
            <el-tag size="small" :type="row.result === '成功' ? 'success' : 'danger'">{{ row.result }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="模块" width="100">
          <template #default="{ row }">{{ moduleLabel(row.module) }}</template>
        </el-table-column>
        <el-table-column prop="ipAddress" label="IP" width="130" />
        <el-table-column label="详情" min-width="140" show-overflow-tooltip>
          <template #default="{ row }">{{ row.resultDetail || row.requestPath || '—' }}</template>
        </el-table-column>
      </el-table>

      <div v-if="total > pageSize" class="log-pager">
        <el-pagination
          v-model:current-page="page"
          :page-size="pageSize"
          :total="total"
          layout="prev, pager, next, total"
          background
          @current-change="loadLogs"
        />
      </div>
    </CyberCard>
  </section>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { ElMessage } from 'element-plus';
import CyberCard from '../CyberCard.vue';
import {
  listOperationLogs,
  OperationLogModuleLabels,
  type OperationLogItem
} from '../../api/operationLogs';

const loading = ref(false);
const logs = ref<OperationLogItem[]>([]);
const page = ref(1);
const pageSize = 20;
const total = ref(0);
const keyword = ref('');
const moduleFilter = ref('');
const resultFilter = ref<'' | '成功' | '失败'>('');

function formatDate(value?: string) {
  if (!value) return '—';
  return new Date(value).toLocaleString('zh-CN');
}

function moduleLabel(module?: string) {
  if (!module) return '—';
  return OperationLogModuleLabels[module] ?? module;
}

async function loadLogs(nextPage = page.value) {
  loading.value = true;
  page.value = nextPage;
  try {
    const result = await listOperationLogs({
      page: page.value,
      pageSize,
      keyword: keyword.value.trim() || undefined,
      module: moduleFilter.value || undefined,
      result: resultFilter.value || undefined
    });
    logs.value = result.items;
    total.value = result.total;
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '加载操作日志失败');
  } finally {
    loading.value = false;
  }
}

onMounted(() => loadLogs(1));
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

.user-cell {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.user-cell small {
  color: var(--color-text-muted);
  font-size: 0.75rem;
}

.log-pager {
  margin-top: 16px;
  display: flex;
  justify-content: flex-end;
}
</style>
