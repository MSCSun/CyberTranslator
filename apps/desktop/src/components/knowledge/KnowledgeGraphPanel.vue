<template>
  <div class="kgp">
    <header class="kgp__head">
      <div>
        <p class="kgp__eyebrow">知识图谱</p>
        <h2>{{ spaceName || '当前空间' }}</h2>
      </div>
      <div class="kgp__actions">
        <el-input
          v-model="query"
          size="small"
          clearable
          placeholder="按实体名筛选"
          class="kgp__search"
          @keydown.enter="reload"
        />
        <el-button size="small" :loading="loading" :disabled="!spaceId" @click="reload">刷新</el-button>
        <el-button
          size="small"
          type="primary"
          plain
          :loading="syncing"
          :disabled="!spaceId || !status?.neo4jReachable"
          @click="syncNeo4j"
        >
          同步 Neo4j
        </el-button>
      </div>
    </header>

    <div v-if="!spaceId" class="kgp__empty">请先选择左侧知识空间。</div>
    <template v-else>
      <div class="kgp__status" :class="statusClass">
        <div>
          <strong>{{ statusTitle }}</strong>
          <span class="kgp__muted">
            Provider {{ status?.provider || '—' }} · {{ status?.httpUri || '' }}
          </span>
        </div>
        <div class="kgp__stats">
          <span>节点 {{ graph?.nodeCount ?? 0 }}</span>
          <span>边 {{ graph?.edgeCount ?? 0 }}</span>
          <span v-if="graph?.truncated">已截断显示</span>
        </div>
        <p v-if="status?.error" class="kgp__err">{{ status.error }}</p>
      </div>

      <div class="kgp__body">
        <div ref="stageRef" class="kgp__stage">
          <canvas ref="canvasRef" class="kgp__canvas" />
          <div v-if="!loading && !(graph?.nodes.length)" class="kgp__empty-overlay">
            尚无图谱节点。请到「资料」页对 Ready 文档点击「深度抽取」。
          </div>
        </div>

        <aside class="kgp__side">
          <h3>选中实体</h3>
          <template v-if="selected">
            <div class="kgp__sel-name">{{ selected.name }}</div>
            <el-tag size="small">{{ selected.type }}</el-tag>
            <div class="kgp__muted">关系度 {{ selected.degree }}</div>
            <div v-if="Object.keys(selected.props || {}).length" class="kgp__props">
              <div v-for="(v, k) in selected.props" :key="k" class="kgp__prop">
                <span>{{ k }}</span>
                <strong>{{ v }}</strong>
              </div>
            </div>
            <div class="kgp__neighbors">
              <div class="kgp__neighbors-title">邻接</div>
              <button
                v-for="n in selectedNeighbors"
                :key="n.edgeId"
                type="button"
                class="kgp__neighbor"
                @click="focusNode(n.nodeId)"
              >
                <span class="kgp__muted">{{ n.direction }} {{ n.type }}</span>
                <strong>{{ n.name }}</strong>
              </button>
            </div>
          </template>
          <div v-else class="kgp__muted">点击画布中的节点查看详情</div>
        </aside>
      </div>
    </template>
  </div>
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import { getErrorMessage } from '../../api/http';
import {
  getKnowledgeGraph,
  getKnowledgeGraphStatus,
  syncKnowledgeGraphToNeo4j,
  type KnowledgeGraphEdgeItem,
  type KnowledgeGraphNodeItem,
  type KnowledgeGraphStatusItem,
  type KnowledgeGraphView
} from '../../api/knowledge';

const props = defineProps<{
  spaceId: string;
  spaceName?: string;
}>();

interface SimNode extends KnowledgeGraphNodeItem {
  x: number;
  y: number;
  vx: number;
  vy: number;
}

const query = ref('');
const loading = ref(false);
const syncing = ref(false);
const graph = ref<KnowledgeGraphView | null>(null);
const status = ref<KnowledgeGraphStatusItem | null>(null);
const selectedId = ref('');
const stageRef = ref<HTMLElement | null>(null);
const canvasRef = ref<HTMLCanvasElement | null>(null);

const nodes = ref<SimNode[]>([]);
const edges = ref<KnowledgeGraphEdgeItem[]>([]);
const nodeMap = computed(() => new Map(nodes.value.map((n) => [n.id, n])));

const selected = computed(() => nodeMap.value.get(selectedId.value) ?? null);

const selectedNeighbors = computed(() => {
  const id = selectedId.value;
  if (!id) return [];
  const list: { edgeId: string; type: string; direction: string; nodeId: string; name: string }[] = [];
  for (const e of edges.value) {
    if (e.fromId === id) {
      const other = nodeMap.value.get(e.toId);
      if (other) list.push({ edgeId: e.id, type: e.type, direction: '→', nodeId: other.id, name: other.name });
    } else if (e.toId === id) {
      const other = nodeMap.value.get(e.fromId);
      if (other) list.push({ edgeId: e.id, type: e.type, direction: '←', nodeId: other.id, name: other.name });
    }
  }
  return list.slice(0, 40);
});

const statusClass = computed(() => {
  if (!status.value?.enabled) return 'is-off';
  if (status.value.provider.toLowerCase() === 'neo4j' && status.value.neo4jReachable) return 'is-ok';
  if (status.value.provider.toLowerCase() === 'sqlonly') return 'is-warn';
  return 'is-bad';
});

const statusTitle = computed(() => {
  if (!status.value?.enabled) return '图谱已关闭';
  if (status.value.provider.toLowerCase() === 'neo4j' && status.value.neo4jReachable) return 'Neo4j 已连接';
  if (status.value.provider.toLowerCase() === 'sqlonly') return 'SqlOnly（可视化读 SQL）';
  return 'Neo4j 未连通';
});

const typeColors = [
  '#1f8a7a',
  '#3b6fd9',
  '#c45c26',
  '#7a5af8',
  '#b45309',
  '#0f766e',
  '#be185d',
  '#0369a1'
];

let raf = 0;
let running = false;
let dragId = '';
let width = 640;
let height = 480;
let resizeObserver: ResizeObserver | null = null;

function colorForType(type: string) {
  let h = 0;
  for (let i = 0; i < type.length; i++) h = (h * 31 + type.charCodeAt(i)) >>> 0;
  return typeColors[h % typeColors.length];
}

function layoutSeed(list: KnowledgeGraphNodeItem[], w: number, h: number): SimNode[] {
  const cx = w / 2;
  const cy = h / 2;
  const r = Math.min(w, h) * 0.32;
  return list.map((n, i) => {
    const a = (i / Math.max(list.length, 1)) * Math.PI * 2;
    return {
      ...n,
      x: cx + Math.cos(a) * r + (Math.random() - 0.5) * 20,
      y: cy + Math.sin(a) * r + (Math.random() - 0.5) * 20,
      vx: 0,
      vy: 0
    };
  });
}

function tick() {
  const ns = nodes.value;
  const es = edges.value;
  if (!ns.length) return;

  const cx = width / 2;
  const cy = height / 2;
  const repulsion = 2800;
  const spring = 0.035;
  const ideal = 90;
  const damp = 0.82;
  const center = 0.01;

  for (let i = 0; i < ns.length; i++) {
    for (let j = i + 1; j < ns.length; j++) {
      const a = ns[i];
      const b = ns[j];
      let dx = a.x - b.x;
      let dy = a.y - b.y;
      let dist2 = dx * dx + dy * dy || 1;
      const dist = Math.sqrt(dist2);
      const force = repulsion / dist2;
      const fx = (dx / dist) * force;
      const fy = (dy / dist) * force;
      if (a.id !== dragId) {
        a.vx += fx;
        a.vy += fy;
      }
      if (b.id !== dragId) {
        b.vx -= fx;
        b.vy -= fy;
      }
    }
  }

  const map = nodeMap.value;
  for (const e of es) {
    const a = map.get(e.fromId);
    const b = map.get(e.toId);
    if (!a || !b) continue;
    const dx = b.x - a.x;
    const dy = b.y - a.y;
    const dist = Math.sqrt(dx * dx + dy * dy) || 1;
    const f = (dist - ideal) * spring;
    const fx = (dx / dist) * f;
    const fy = (dy / dist) * f;
    if (a.id !== dragId) {
      a.vx += fx;
      a.vy += fy;
    }
    if (b.id !== dragId) {
      b.vx -= fx;
      b.vy -= fy;
    }
  }

  for (const n of ns) {
    if (n.id === dragId) {
      n.vx = 0;
      n.vy = 0;
      continue;
    }
    n.vx += (cx - n.x) * center;
    n.vy += (cy - n.y) * center;
    n.vx *= damp;
    n.vy *= damp;
    n.x += n.vx;
    n.y += n.vy;
    n.x = Math.min(width - 24, Math.max(24, n.x));
    n.y = Math.min(height - 24, Math.max(24, n.y));
  }
}

function draw() {
  const canvas = canvasRef.value;
  if (!canvas) return;
  const ctx = canvas.getContext('2d');
  if (!ctx) return;

  ctx.clearRect(0, 0, width, height);
  ctx.fillStyle = '#f4f6f8';
  ctx.fillRect(0, 0, width, height);

  const map = nodeMap.value;
  ctx.lineWidth = 1.2;
  for (const e of edges.value) {
    const a = map.get(e.fromId);
    const b = map.get(e.toId);
    if (!a || !b) continue;
    ctx.strokeStyle = 'rgba(40, 55, 70, 0.28)';
    ctx.beginPath();
    ctx.moveTo(a.x, a.y);
    ctx.lineTo(b.x, b.y);
    ctx.stroke();

    const mx = (a.x + b.x) / 2;
    const my = (a.y + b.y) / 2;
    ctx.fillStyle = 'rgba(40, 55, 70, 0.55)';
    ctx.font = '10px sans-serif';
    ctx.fillText(e.type, mx + 4, my - 4);
  }

  for (const n of nodes.value) {
    const r = Math.min(18, 8 + Math.sqrt(n.degree + 1) * 2.2);
    const selected = n.id === selectedId.value;
    ctx.beginPath();
    ctx.fillStyle = colorForType(n.type);
    ctx.arc(n.x, n.y, r, 0, Math.PI * 2);
    ctx.fill();
    if (selected) {
      ctx.strokeStyle = '#111';
      ctx.lineWidth = 2.5;
      ctx.stroke();
    }
    ctx.fillStyle = '#1a242f';
    ctx.font = selected ? '12px sans-serif' : '11px sans-serif';
    ctx.fillText(n.name.slice(0, 16), n.x + r + 4, n.y + 4);
  }
}

function loop() {
  if (!running) return;
  tick();
  draw();
  raf = requestAnimationFrame(loop);
}

function resize() {
  const stage = stageRef.value;
  const canvas = canvasRef.value;
  if (!stage || !canvas) return;
  const rect = stage.getBoundingClientRect();
  width = Math.max(320, Math.floor(rect.width));
  height = Math.max(360, Math.floor(rect.height));
  const dpr = window.devicePixelRatio || 1;
  canvas.width = Math.floor(width * dpr);
  canvas.height = Math.floor(height * dpr);
  canvas.style.width = `${width}px`;
  canvas.style.height = `${height}px`;
  const ctx = canvas.getContext('2d');
  ctx?.setTransform(dpr, 0, 0, dpr, 0, 0);
  draw();
}

function hitTest(x: number, y: number): SimNode | null {
  for (let i = nodes.value.length - 1; i >= 0; i--) {
    const n = nodes.value[i];
    const r = Math.min(18, 8 + Math.sqrt(n.degree + 1) * 2.2) + 4;
    const dx = n.x - x;
    const dy = n.y - y;
    if (dx * dx + dy * dy <= r * r) return n;
  }
  return null;
}

function onPointerDown(ev: PointerEvent) {
  const canvas = canvasRef.value;
  if (!canvas) return;
  const rect = canvas.getBoundingClientRect();
  const x = ev.clientX - rect.left;
  const y = ev.clientY - rect.top;
  const hit = hitTest(x, y);
  if (hit) {
    selectedId.value = hit.id;
    dragId = hit.id;
    canvas.setPointerCapture(ev.pointerId);
  }
}

function onPointerMove(ev: PointerEvent) {
  if (!dragId) return;
  const canvas = canvasRef.value;
  if (!canvas) return;
  const rect = canvas.getBoundingClientRect();
  const node = nodeMap.value.get(dragId);
  if (!node) return;
  node.x = ev.clientX - rect.left;
  node.y = ev.clientY - rect.top;
  node.vx = 0;
  node.vy = 0;
}

function onPointerUp() {
  dragId = '';
}

function focusNode(id: string) {
  selectedId.value = id;
  const n = nodeMap.value.get(id);
  if (!n) return;
  n.x = width / 2;
  n.y = height / 2;
}

async function reload() {
  if (!props.spaceId) return;
  loading.value = true;
  try {
    const [st, g] = await Promise.all([
      getKnowledgeGraphStatus(),
      getKnowledgeGraph(props.spaceId, {
        q: query.value.trim() || undefined,
        limit: 220
      })
    ]);
    status.value = st;
    graph.value = g;
    edges.value = g.edges;
    await nextTick();
    resize();
    nodes.value = layoutSeed(g.nodes, width, height);
    if (selectedId.value && !g.nodes.some((n) => n.id === selectedId.value)) {
      selectedId.value = '';
    }
    draw();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '加载图谱失败'));
  } finally {
    loading.value = false;
  }
}

async function syncNeo4j() {
  if (!props.spaceId) return;
  syncing.value = true;
  try {
    const result = await syncKnowledgeGraphToNeo4j(props.spaceId);
    ElMessage.success(result.message);
    status.value = await getKnowledgeGraphStatus();
  } catch (e) {
    ElMessage.error(getErrorMessage(e, '同步 Neo4j 失败'));
  } finally {
    syncing.value = false;
  }
}

function startLoop() {
  if (running) return;
  running = true;
  raf = requestAnimationFrame(loop);
}

function stopLoop() {
  running = false;
  if (raf) cancelAnimationFrame(raf);
  raf = 0;
}

watch(
  () => props.spaceId,
  () => {
    void reload();
  }
);

onMounted(async () => {
  const canvas = canvasRef.value;
  if (canvas) {
    canvas.addEventListener('pointerdown', onPointerDown);
    canvas.addEventListener('pointermove', onPointerMove);
    canvas.addEventListener('pointerup', onPointerUp);
    canvas.addEventListener('pointercancel', onPointerUp);
  }
  if (stageRef.value) {
    resizeObserver = new ResizeObserver(() => resize());
    resizeObserver.observe(stageRef.value);
  }
  resize();
  startLoop();
  if (props.spaceId) await reload();
});

onBeforeUnmount(() => {
  stopLoop();
  resizeObserver?.disconnect();
  const canvas = canvasRef.value;
  if (canvas) {
    canvas.removeEventListener('pointerdown', onPointerDown);
    canvas.removeEventListener('pointermove', onPointerMove);
    canvas.removeEventListener('pointerup', onPointerUp);
    canvas.removeEventListener('pointercancel', onPointerUp);
  }
});
</script>

<style scoped>
.kgp {
  display: flex;
  flex-direction: column;
  gap: 12px;
  height: 100%;
  min-height: 0;
}

.kgp__head {
  display: flex;
  justify-content: space-between;
  gap: 12px;
  align-items: flex-start;
  flex-wrap: wrap;
}

.kgp__eyebrow {
  margin: 0;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}

.kgp__head h2 {
  margin: 2px 0 0;
  font-size: 18px;
}

.kgp__actions {
  display: flex;
  gap: 8px;
  align-items: center;
  flex-wrap: wrap;
}

.kgp__search {
  width: 180px;
}

.kgp__status {
  display: flex;
  flex-direction: column;
  gap: 6px;
  padding: 10px 12px;
  border-radius: 12px;
  border: 1px solid var(--el-border-color);
  background: var(--el-fill-color-blank);
}

.kgp__status.is-ok {
  border-color: color-mix(in srgb, #1f8a7a 35%, var(--el-border-color));
  background: color-mix(in srgb, #1f8a7a 8%, transparent);
}

.kgp__status.is-warn {
  border-color: color-mix(in srgb, #b45309 35%, var(--el-border-color));
  background: color-mix(in srgb, #b45309 8%, transparent);
}

.kgp__status.is-bad,
.kgp__status.is-off {
  border-color: color-mix(in srgb, #b91c1c 30%, var(--el-border-color));
  background: color-mix(in srgb, #b91c1c 6%, transparent);
}

.kgp__muted {
  margin-left: 8px;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}

.kgp__stats {
  display: flex;
  gap: 14px;
  font-size: 12px;
  color: var(--el-text-color-regular);
}

.kgp__err {
  margin: 0;
  color: var(--el-color-danger);
  font-size: 12px;
}

.kgp__body {
  flex: 1;
  min-height: 0;
  display: grid;
  grid-template-columns: 1fr 260px;
  gap: 12px;
}

.kgp__stage {
  position: relative;
  min-height: 420px;
  border-radius: 14px;
  overflow: hidden;
  border: 1px solid var(--el-border-color);
  background: #eef1f4;
}

.kgp__canvas {
  display: block;
  width: 100%;
  height: 100%;
  touch-action: none;
  cursor: grab;
}

.kgp__empty,
.kgp__empty-overlay {
  color: var(--el-text-color-secondary);
  font-size: 13px;
}

.kgp__empty-overlay {
  position: absolute;
  inset: 0;
  display: grid;
  place-items: center;
  pointer-events: none;
  background: rgba(244, 246, 248, 0.72);
}

.kgp__side {
  border: 1px solid var(--el-border-color);
  border-radius: 14px;
  padding: 12px;
  overflow: auto;
  background: var(--el-bg-color);
}

.kgp__side h3 {
  margin: 0 0 10px;
  font-size: 14px;
}

.kgp__sel-name {
  font-weight: 700;
  margin-bottom: 6px;
}

.kgp__props {
  margin-top: 10px;
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.kgp__prop {
  display: flex;
  justify-content: space-between;
  gap: 8px;
  font-size: 12px;
}

.kgp__neighbors {
  margin-top: 12px;
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.kgp__neighbors-title {
  font-size: 12px;
  color: var(--el-text-color-secondary);
}

.kgp__neighbor {
  text-align: left;
  border: 1px solid var(--el-border-color);
  background: transparent;
  border-radius: 8px;
  padding: 6px 8px;
  cursor: pointer;
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.kgp__neighbor:hover {
  border-color: var(--el-color-primary);
}

@media (max-width: 960px) {
  .kgp__body {
    grid-template-columns: 1fr;
  }
}
</style>
