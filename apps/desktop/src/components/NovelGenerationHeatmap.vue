<template>
  <section class="heatmap-section">
    <div class="heatmap-header">
      <div>
        <h3>小说生成热力图</h3>
        <p class="heatmap-subtitle">过去 {{ rangeDays }} 天每日章节正文生成次数</p>
      </div>
      <div v-if="stats" class="heatmap-summary">
        <span><strong>{{ stats.totalCount }}</strong> 章</span>
        <span><strong>{{ stats.activeDays }}</strong> 活跃天</span>
        <span v-if="stats.maxDailyCount > 0">单日最高 <strong>{{ stats.maxDailyCount }}</strong></span>
      </div>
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
import { getDailyGenerationStats, type NovelDailyGenerationStatsResult } from '../api/novel';

const props = withDefaults(defineProps<{ days?: number }>(), { days: 365 });

const loading = ref(true);
const error = ref('');
const stats = ref<NovelDailyGenerationStatsResult | null>(null);
const rangeDays = computed(() => stats.value?.days.length ?? props.days);

interface DayCell {
  date: string;
  count: number;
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

const weeks = computed<DayCell[][]>(() => {
  const dayItems = stats.value?.days ?? [];
  if (dayItems.length === 0) return [];

  const countMap = new Map(dayItems.map(item => [item.date, item.count]));
  const first = parseDate(dayItems[0].date);
  const last = parseDate(dayItems[dayItems.length - 1].date);
  let cursor = startOfWeekSunday(first);
  const result: DayCell[][] = [];

  while (cursor <= addDays(last, 6)) {
    const week: DayCell[] = [];
    for (let i = 0; i < 7; i += 1) {
      const dateStr = toDateStr(cursor);
      const inRange = cursor >= first && cursor <= last;
      week.push({
        date: dateStr,
        count: inRange ? (countMap.get(dateStr) ?? 0) : 0,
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

function levelClass(count: number): string {
  if (count <= 0) return 'level-0';
  if (count === 1) return 'level-1';
  if (count <= 3) return 'level-2';
  if (count <= 6) return 'level-3';
  return 'level-4';
}

function tooltip(day: DayCell): string {
  const date = parseDate(day.date);
  const label = `${date.getFullYear()}年${date.getMonth() + 1}月${date.getDate()}日`;
  return `${label}：生成 ${day.count} 章`;
}

onMounted(async () => {
  loading.value = true;
  error.value = '';
  try {
    stats.value = await getDailyGenerationStats(props.days);
  } catch (e) {
    error.value = e instanceof Error ? e.message : '加载生成统计失败';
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
  margin-bottom: 16px;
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
}

.heatmap-summary strong {
  color: var(--el-color-primary);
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
  background: #ebe9f3;
  flex-shrink: 0;
}

.day-cell.level-empty {
  background: transparent;
}

.day-cell.level-0 {
  background: #ede9fe;
}

.day-cell.level-1 {
  background: #ddd6fe;
}

.day-cell.level-2 {
  background: #c4b5fd;
}

.day-cell.level-3 {
  background: #a78bfa;
}

.day-cell.level-4 {
  background: #7c3aed;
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
