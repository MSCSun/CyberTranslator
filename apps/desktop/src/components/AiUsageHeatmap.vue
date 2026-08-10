<template>
  <section class="heatmap-section ai-usage">
    <div class="heatmap-header">
      <div>
        <h3>AI 用量热力图</h3>
        <p class="heatmap-subtitle">过去 {{ rangeDays }} 天全系统 LLM 调用次数（按日）</p>
      </div>
      <div v-if="stats" class="heatmap-summary">
        <span>今日 <strong>{{ stats.todayRequests }}</strong> 次</span>
        <span>今日 Token <strong>{{ formatTokens(stats.todayTokens) }}</strong></span>
        <span>累计 <strong>{{ stats.totalRequests }}</strong> 次</span>
        <span>Token <strong>{{ formatTokens(stats.totalTokensIn + stats.totalTokensOut) }}</strong></span>
        <span><strong>{{ stats.activeDays }}</strong> 活跃天</span>
      </div>
    </div>

    <div v-if="stats?.byPurpose?.length" class="purpose-chips">
      <span
        v-for="p in stats.byPurpose.slice(0, 6)"
        :key="p.purpose"
        class="purpose-chip"
        :title="`${p.purposeLabel}：${p.requestCount} 次 · ${formatTokens(p.tokensIn + p.tokensOut)} tokens`"
      >
        {{ p.purposeLabel }}
        <em>{{ p.requestCount }}</em>
      </span>
    </div>

    <div v-if="loading" class="heatmap-loading">
      <el-skeleton :rows="4" animated />
    </div>

    <div v-else-if="error" class="heatmap-error">
      <el-alert :title="error" type="warning" show-icon :closable="false" />
    </div>

    <div v-else class="heatmap-wrap">
      <div class="heatmap-scroll">
        <div class="month-row">
          <span class="weekday-spacer" />
          <div class="month-track" :style="{ width: `${weeks.length * 15}px` }">
            <span
              v-for="label in monthLabels"
              :key="`${label.text}-${label.offset}`"
              class="month-label"
              :style="{ left: `${label.offset * 15}px` }"
            >
              {{ label.text }}
            </span>
          </div>
        </div>

        <div class="heatmap-body">
          <div class="weekday-labels">
            <span>一</span>
            <span>三</span>
            <span>五</span>
          </div>

          <div class="week-grid">
            <div v-for="(week, wi) in weeks" :key="wi" class="week-column">
              <div
                v-for="(day, di) in week"
                :key="`${wi}-${di}`"
                class="day-cell"
                :class="[
                  day.inRange ? levelClass(day.count) : 'level-empty',
                  { 'is-future': !day.inRange }
                ]"
                :title="day.inRange ? tooltip(day) : ''"
              />
            </div>
          </div>
        </div>
      </div>

      <div class="heatmap-legend">
        <span class="legend-label">少</span>
        <span class="day-cell level-0" />
        <span class="day-cell level-1" />
        <span class="day-cell level-2" />
        <span class="day-cell level-3" />
        <span class="day-cell level-4" />
        <span class="legend-label">多</span>
      </div>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { getAiDailyUsageStats, type AiDailyUsageStatsResult } from '../api/modelProvider';

const props = withDefaults(defineProps<{ days?: number }>(), { days: 365 });

const loading = ref(true);
const error = ref('');
const stats = ref<AiDailyUsageStatsResult | null>(null);
const rangeDays = computed(() => stats.value?.days.length ?? props.days);

interface DayCell {
  date: string;
  count: number;
  tokens: number;
  inRange: boolean;
}

interface MonthLabel {
  text: string;
  offset: number;
}

function parseDate(dateStr: string): Date {
  const [y, m, d] = dateStr.split('-').map(Number);
  return new Date(y, m - 1, d);
}

function addDays(date: Date, amount: number): Date {
  const next = new Date(date);
  next.setDate(next.getDate() + amount);
  return next;
}

function toDateStr(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function startOfWeekSunday(date: Date): Date {
  const start = new Date(date);
  start.setDate(start.getDate() - start.getDay());
  start.setHours(0, 0, 0, 0);
  return start;
}

function formatTokens(n: number): string {
  if (n >= 1_000_000) return `${(n / 1_000_000).toFixed(1)}M`;
  if (n >= 1000) return `${(n / 1000).toFixed(1)}k`;
  return String(n);
}

const weeks = computed<DayCell[][]>(() => {
  const dayItems = stats.value?.days ?? [];
  if (dayItems.length === 0) return [];

  const countMap = new Map(
    dayItems.map(item => [
      item.date,
      { count: item.requestCount, tokens: item.tokensIn + item.tokensOut }
    ])
  );
  const first = parseDate(dayItems[0].date);
  const last = parseDate(dayItems[dayItems.length - 1].date);
  let cursor = startOfWeekSunday(first);
  const result: DayCell[][] = [];

  while (cursor <= addDays(last, 6)) {
    const week: DayCell[] = [];
    for (let i = 0; i < 7; i += 1) {
      const dateStr = toDateStr(cursor);
      const inRange = cursor >= first && cursor <= last;
      const hit = countMap.get(dateStr);
      week.push({
        date: dateStr,
        count: inRange ? (hit?.count ?? 0) : 0,
        tokens: inRange ? (hit?.tokens ?? 0) : 0,
        inRange
      });
      cursor = addDays(cursor, 1);
    }
    result.push(week);
    if (cursor > addDays(last, 7)) break;
  }

  return result;
});

const monthLabels = computed<MonthLabel[]>(() => {
  const labels: MonthLabel[] = [];
  let lastMonth = -1;

  weeks.value.forEach((week, weekIndex) => {
    const visibleDay = week.find(day => day.inRange);
    if (!visibleDay) return;

    const date = parseDate(visibleDay.date);
    const month = date.getMonth();
    if (month === lastMonth) return;

    lastMonth = month;
    labels.push({
      text: `${month + 1}月`,
      offset: weekIndex
    });
  });

  return labels;
});

const maxCount = computed(() => stats.value?.maxDailyRequests ?? 0);

function levelClass(count: number): string {
  if (count <= 0) return 'level-0';
  const max = Math.max(maxCount.value, 1);
  const ratio = count / max;
  if (ratio <= 0.2) return 'level-1';
  if (ratio <= 0.4) return 'level-2';
  if (ratio <= 0.7) return 'level-3';
  return 'level-4';
}

function tooltip(day: DayCell): string {
  const date = parseDate(day.date);
  const label = `${date.getFullYear()}年${date.getMonth() + 1}月${date.getDate()}日`;
  return `${label}：${day.count} 次调用 · ${formatTokens(day.tokens)} tokens`;
}

onMounted(async () => {
  loading.value = true;
  error.value = '';
  try {
    stats.value = await getAiDailyUsageStats(props.days);
  } catch (e) {
    error.value = e instanceof Error ? e.message : '加载 AI 用量失败';
  } finally {
    loading.value = false;
  }
});
</script>

<style scoped>
.heatmap-section {
  margin-top: 24px;
  padding: 18px 20px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md, 12px);
  background: rgba(255, 255, 255, 0.92);
}

.heatmap-header {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 16px;
  margin-bottom: 12px;
}

.heatmap-header h3 {
  margin: 0;
  font-size: 1rem;
  font-weight: 600;
}

.heatmap-subtitle {
  margin: 4px 0 0;
  font-size: 0.82rem;
  color: var(--color-text-muted);
}

.heatmap-summary {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
  font-size: 0.82rem;
  color: var(--color-text-secondary);
  justify-content: flex-end;
}

.heatmap-summary strong {
  color: #0f766e;
  font-weight: 600;
}

.purpose-chips {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-bottom: 14px;
}

.purpose-chip {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 2px 10px;
  border-radius: 999px;
  font-size: 12px;
  color: #0f766e;
  background: color-mix(in srgb, #14b8a6 12%, white);
  border: 1px solid color-mix(in srgb, #14b8a6 28%, transparent);
}

.purpose-chip em {
  font-style: normal;
  font-weight: 600;
}

.heatmap-scroll {
  overflow-x: auto;
  padding-bottom: 4px;
}

.month-row {
  display: flex;
  align-items: center;
  margin-bottom: 6px;
}

.weekday-spacer {
  width: 28px;
  flex-shrink: 0;
}

.month-track {
  position: relative;
  height: 16px;
}

.month-label {
  position: absolute;
  top: 0;
  font-size: 0.72rem;
  color: var(--color-text-muted);
  white-space: nowrap;
}

.heatmap-body {
  display: flex;
  gap: 6px;
}

.weekday-labels {
  display: flex;
  flex-direction: column;
  justify-content: space-between;
  width: 22px;
  padding: 1px 0;
  font-size: 0.68rem;
  color: var(--color-text-muted);
  line-height: 1;
}

.weekday-labels span {
  height: 11px;
  display: flex;
  align-items: center;
}

.week-grid {
  display: flex;
  gap: 3px;
}

.week-column {
  display: flex;
  flex-direction: column;
  gap: 3px;
}

.day-cell {
  width: 11px;
  height: 11px;
  border-radius: 2px;
  background: #e7e5e4;
  flex-shrink: 0;
}

.day-cell.level-empty {
  background: transparent;
}

.day-cell.level-0 {
  background: #ecfdf5;
}

.day-cell.level-1 {
  background: #a7f3d0;
}

.day-cell.level-2 {
  background: #6ee7b7;
}

.day-cell.level-3 {
  background: #34d399;
}

.day-cell.level-4 {
  background: #059669;
}

.heatmap-legend {
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 4px;
  margin-top: 12px;
}

.legend-label {
  font-size: 0.72rem;
  color: var(--color-text-muted);
  margin: 0 2px;
}

.heatmap-loading,
.heatmap-error {
  min-height: 80px;
}
</style>
