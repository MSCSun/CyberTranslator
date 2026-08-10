<template>
  <div class="proto-mindmap-wrap" :class="{ 'is-editable': editable }">
    <div v-if="editable" class="proto-mindmap__toolbar">
      <button type="button" class="proto-mindmap__tool" title="在「信息架构」下添加页面 (Tab)" @click="addChildPage">
        添加子页
      </button>
      <button type="button" class="proto-mindmap__tool" title="在「信息架构」下添加同级页面 (Enter)" @click="addSiblingPage">
        添加同级
      </button>
      <button type="button" class="proto-mindmap__tool" title="删除选中节点 (Delete)" @click="removeActive">
        删除
      </button>
    </div>
    <div ref="elRef" class="proto-mindmap" />
    <div class="proto-mindmap__hint">
      <template v-if="editable">
        双击编辑 · Tab/添加子页挂到「信息架构」下 · Enter 同级 · Delete 删除 · 拖拽平移 · 滚轮缩放
      </template>
      <template v-else>按住左键拖拽平移 · 滚轮缩放</template>
    </div>
  </div>
</template>

<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
// @ts-expect-error simple-mind-map ships JS entry without perfect ESM types for Vite
import MindMap from 'simple-mind-map';
import 'simple-mind-map/dist/simpleMindMap.esm.css';
import type { PrototypePlanDocument, PrototypePlanPage } from '../../api/prototype';

const props = defineProps<{
  plan: PrototypePlanDocument | null;
  /** 外部强制刷新（保存成功后递增） */
  revision?: number;
  editable?: boolean;
}>();

const emit = defineEmits<{
  change: [plan: PrototypePlanDocument];
  dirty: [];
}>();

const elRef = ref<HTMLElement | null>(null);
let mindMap: any = null;
let resizeObserver: ResizeObserver | null = null;
let renderToken = 0;
let applyingExternal = false;
let changeTimer: ReturnType<typeof setTimeout> | null = null;

type MindNodeData = {
  text?: string;
  nodeType?: 'root' | 'summary' | 'page' | 'flow';
  key?: string;
  flowsToKey?: string;
  [k: string]: unknown;
};

type MindNode = {
  data: MindNodeData;
  children?: MindNode[];
};

function slugify(title: string): string {
  const ascii = title
    .trim()
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-|-$/g, '');
  if (ascii) return ascii.slice(0, 24);
  return `page-${Math.random().toString(36).slice(2, 8)}`;
}

function splitTitleDesc(text: string): { title: string; description: string } {
  const lines = String(text || '')
    .split(/\r?\n/)
    .map(s => s.trim())
    .filter(Boolean);
  if (!lines.length) return { title: '未命名页面', description: '' };
  return { title: lines[0], description: lines.slice(1).join('\n') };
}

function toMindData(plan: PrototypePlanDocument): MindNode {
  const pageByKey = new Map(plan.pages.map(p => [p.key, p]));
  const children: MindNode[] = plan.pages.map(page => {
    const flows = (page.flowsTo ?? [])
      .map(k => {
        const target = pageByKey.get(k);
        return {
          data: {
            text: `→ ${target?.title || k}`,
            nodeType: 'flow' as const,
            flowsToKey: k
          },
          children: [] as MindNode[]
        };
      })
      .filter(n => n.data.flowsToKey);
    return {
      data: {
        text: `${page.title}\n${page.description || ''}`.trim(),
        nodeType: 'page' as const,
        key: page.key
      },
      children: flows
    };
  });

  return {
    data: {
      text: plan.appName || 'App 页面规划',
      nodeType: 'root'
    },
    children: [
      {
        data: {
          text: plan.summary || '信息架构',
          nodeType: 'summary'
        },
        children
      }
    ]
  };
}

function collectPageNodes(root: MindNode): MindNode[] {
  const summary = (root.children ?? []).find(c => c.data?.nodeType === 'summary') ?? root.children?.[0];
  const list = summary?.children ?? [];
  return list.filter(n => {
    const t = String(n.data?.nodeType || '');
    if (t === 'flow') return false;
    if (t === 'page') return true;
    const text = String(n.data?.text || '');
    return !text.startsWith('→');
  });
}

function fromMindData(tree: MindNode, prev: PrototypePlanDocument | null): PrototypePlanDocument {
  const root = tree;
  const appName = String(root.data?.text || prev?.appName || 'App').trim() || 'App';
  const summaryNode =
    (root.children ?? []).find(c => c.data?.nodeType === 'summary') ?? root.children?.[0];
  const summary = String(summaryNode?.data?.text || prev?.summary || '').trim();

  const pageNodes = collectPageNodes(root);
  const used = new Set<string>();
  const draft = pageNodes.map((n, i) => {
    const { title, description } = splitTitleDesc(String(n.data?.text || ''));
    let key = String(n.data?.key || '').trim() || slugify(title) || `page-${i + 1}`;
    const base = key;
    let nSuffix = 2;
    while (used.has(key.toLowerCase())) {
      key = `${base}-${nSuffix}`;
      nSuffix += 1;
    }
    used.add(key.toLowerCase());
    return { node: n, key, title, description };
  });

  const titleToKey = new Map(draft.map(d => [d.title, d.key]));

  const pages: PrototypePlanPage[] = draft.map(({ node, key, title, description }) => {
    const flowsTo = (node.children ?? [])
      .map(c => {
        if (c.data?.flowsToKey) return String(c.data.flowsToKey);
        const label = String(c.data?.text || '')
          .replace(/^→\s*/, '')
          .trim();
        return titleToKey.get(label) || '';
      })
      .filter(Boolean);

    return {
      key,
      title,
      description,
      flowsTo: flowsTo.length ? flowsTo : undefined
    };
  });

  return {
    appName,
    summary,
    pages,
    questions: prev?.questions,
    extraNote: prev?.extraNote
  };
}

function ensurePageMetaOnNewNodes() {
  if (!mindMap || !props.editable) return;
  try {
    const raw = mindMap.getData(false) as MindNode;
    const walk = (node: MindNode, depth: number) => {
      if (!node?.data) return;
      const text = String(node.data.text || '');
      if (depth === 0) {
        node.data.nodeType = 'root';
      } else if (depth === 1) {
        node.data.nodeType = 'summary';
      } else if (text.startsWith('→') || node.data.nodeType === 'flow') {
        node.data.nodeType = 'flow';
      } else {
        node.data.nodeType = 'page';
        if (!node.data.key) {
          const { title } = splitTitleDesc(text || '未命名页面');
          node.data.key = slugify(title);
        }
      }
      (node.children || []).forEach(ch => walk(ch, depth + 1));
    };
    walk(raw, 0);
  } catch {
    /* ignore */
  }
}

function emitPlanChange() {
  if (!mindMap || applyingExternal || !props.plan) return;
  ensurePageMetaOnNewNodes();
  try {
    const tree = mindMap.getData(false) as MindNode;
    const next = fromMindData(tree, props.plan);
    emit('change', next);
    emit('dirty');
  } catch {
    /* ignore */
  }
}

function scheduleEmitChange() {
  if (changeTimer) clearTimeout(changeTimer);
  changeTimer = setTimeout(() => {
    changeTimer = null;
    emitPlanChange();
  }, 120);
}

function destroyMap() {
  resizeObserver?.disconnect();
  resizeObserver = null;
  if (changeTimer) {
    clearTimeout(changeTimer);
    changeTimer = null;
  }
  if (mindMap) {
    try {
      mindMap.off?.('data_change', onDataChange);
      mindMap.destroy();
    } catch {
      /* ignore */
    }
    mindMap = null;
  }
}

function onDataChange() {
  if (applyingExternal) return;
  scheduleEmitChange();
}

async function waitForContainerSize(el: HTMLElement, tries = 24): Promise<boolean> {
  for (let i = 0; i < tries; i += 1) {
    const { width, height } = el.getBoundingClientRect();
    if (width > 0 && height > 0) return true;
    await new Promise<void>(resolve => requestAnimationFrame(() => resolve()));
  }
  return false;
}

function bindResizeObserver(el: HTMLElement) {
  resizeObserver?.disconnect();
  resizeObserver = new ResizeObserver(() => {
    if (!mindMap) return;
    try {
      mindMap.resize();
      mindMap.view?.fit?.();
    } catch {
      /* ignore */
    }
  });
  resizeObserver.observe(el);
}

function createMindMap(el: HTMLElement, data: MindNode) {
  mindMap = new MindMap({
    el,
    data,
    readonly: !props.editable,
    theme: 'default',
    themeConfig: {
      backgroundColor: 'transparent',
      lineColor: '#0e7490',
      root: {
        fillColor: '#0e7490',
        color: '#fff'
      },
      second: {
        fillColor: '#ecfeff',
        color: '#134e4a',
        borderColor: '#99f6e4'
      },
      node: {
        fillColor: '#ffffff',
        color: '#334155',
        borderColor: '#cbd5e1'
      }
    },
    layout: 'logicalStructure',
    initRootNodePosition: ['center', 'center'],
    isDisableDrag: false,
    useLeftKeySelectionRightKeyDrag: false,
    mousewheelAction: 'zoom',
    mouseScaleCenterUseMousePosition: true
  });
  mindMap.on?.('data_change', onDataChange);
  // Tab/Enter 默认插在选中节点下；页面节点必须挂在「信息架构」下才能被保存识别
  mindMap.keyCommand?.removeShortcut?.('Tab');
  mindMap.keyCommand?.removeShortcut?.('Insert');
  mindMap.keyCommand?.removeShortcut?.('Enter');
  mindMap.keyCommand?.addShortcut?.('Tab', () => {
    if (props.editable) addChildPage();
  });
  mindMap.keyCommand?.addShortcut?.('Insert', () => {
    if (props.editable) addChildPage();
  });
  mindMap.keyCommand?.addShortcut?.('Enter', () => {
    if (props.editable) addSiblingPage();
  });
  bindResizeObserver(el);
  mindMap.view?.fit?.();
}

/** 定位「信息架构」节点（root 下第一层 summary） */
function findSummaryNode(): any | null {
  const root = mindMap?.renderer?.root;
  if (!root) return null;
  const children: any[] = root.children ?? [];
  return (
    children.find((n: any) => n?.getData?.('nodeType') === 'summary') ??
    children[0] ??
    null
  );
}

async function renderMap() {
  const token = ++renderToken;
  await nextTick();
  const el = elRef.value;
  if (!el || !props.plan?.pages?.length) {
    destroyMap();
    return;
  }

  const ready = await waitForContainerSize(el);
  if (token !== renderToken || !elRef.value) return;
  if (!ready) {
    console.warn('[PrototypeMindMap] container size is 0, skip render');
    return;
  }

  const data = toMindData(props.plan);
  applyingExternal = true;
  try {
    if (!mindMap) {
      createMindMap(el, data);
    } else {
      mindMap.setData(data);
      mindMap.setMode?.(props.editable ? 'edit' : 'readonly');
      mindMap.view?.fit?.();
    }
  } catch (err) {
    console.error('[PrototypeMindMap] render failed', err);
    destroyMap();
    if (token !== renderToken || !elRef.value) return;
    try {
      createMindMap(elRef.value, data);
    } catch (retryErr) {
      console.error('[PrototypeMindMap] retry render failed', retryErr);
    }
  } finally {
    applyingExternal = false;
  }
}

function addChildPage() {
  if (!mindMap || !props.editable) return;
  const appointData = {
    text: '新页面\n页面说明',
    nodeType: 'page',
    key: slugify(`page-${Date.now()}`)
  };
  // 始终挂到「信息架构」下，保证保存时识别为页面节点
  const summaryNode = findSummaryNode();
  if (summaryNode) {
    mindMap.execCommand?.('INSERT_CHILD_NODE', true, [summaryNode], appointData);
  } else {
    mindMap.execCommand?.('INSERT_CHILD_NODE', true, [], appointData);
  }
  scheduleEmitChange();
}

function addSiblingPage() {
  if (!mindMap || !props.editable) return;
  const appointData = {
    text: '新页面\n页面说明',
    nodeType: 'page',
    key: slugify(`page-${Date.now()}`)
  };
  const active = mindMap.renderer?.activeNodeList ?? [];
  const summaryNode = findSummaryNode();
  const isPageActive = active.some((n: any) => {
    const t = n?.getData?.('nodeType');
    if (t === 'page') return true;
    if (t === 'flow' || t === 'summary' || t === 'root') return false;
    // 挂在信息架构下的页面层（layerIndex：root=0, summary=1, page=2）
    return (n?.layerIndex ?? 0) >= 2 && n?.parent === summaryNode;
  });
  if (isPageActive) {
    mindMap.execCommand?.('INSERT_NODE', true, [], appointData);
  } else if (summaryNode) {
    mindMap.execCommand?.('INSERT_CHILD_NODE', true, [summaryNode], appointData);
  } else {
    mindMap.execCommand?.('INSERT_NODE', true, [], appointData);
  }
  scheduleEmitChange();
}

function removeActive() {
  if (!mindMap || !props.editable) return;
  mindMap.execCommand?.('REMOVE_NODE');
  scheduleEmitChange();
}

function extractPlan(): PrototypePlanDocument | null {
  if (!mindMap || !props.plan) return props.plan;
  ensurePageMetaOnNewNodes();
  try {
    return fromMindData(mindMap.getData(false) as MindNode, props.plan);
  } catch {
    return props.plan;
  }
}

onMounted(() => {
  void renderMap();
});

onBeforeUnmount(() => {
  destroyMap();
});

watch(
  () => [props.revision, props.plan?.appName, props.plan?.pages?.length, props.plan?.summary] as const,
  () => {
    void renderMap();
  }
);

watch(
  () => props.editable,
  v => {
    if (!mindMap) return;
    try {
      mindMap.setMode?.(v ? 'edit' : 'readonly');
      mindMap.updateConfig?.({ readonly: !v });
    } catch {
      /* ignore */
    }
  }
);

defineExpose({
  extractPlan,
  addChildPage,
  addSiblingPage,
  removeActive
});
</script>

<style scoped>
.proto-mindmap-wrap {
  position: relative;
  width: 100%;
  height: 100%;
  min-height: 320px;
  border-radius: 12px;
  overflow: hidden;
  background-color: #f4f7fa;
  background-image:
    linear-gradient(rgba(14, 116, 144, 0.1) 1px, transparent 1px),
    linear-gradient(90deg, rgba(14, 116, 144, 0.1) 1px, transparent 1px);
  background-size: 24px 24px;
}

.proto-mindmap__toolbar {
  position: absolute;
  top: 8px;
  left: 8px;
  z-index: 3;
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
}

.proto-mindmap__tool {
  border: 1px solid rgba(14, 116, 144, 0.35);
  background: rgba(255, 255, 255, 0.92);
  color: #0f766e;
  border-radius: 8px;
  padding: 4px 10px;
  font-size: 12px;
  cursor: pointer;
}

.proto-mindmap__tool:hover {
  background: #ecfeff;
}

.proto-mindmap {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  cursor: grab;
}

.proto-mindmap-wrap.is-editable .proto-mindmap {
  top: 40px;
}

.proto-mindmap:active {
  cursor: grabbing;
}

.proto-mindmap__hint {
  position: absolute;
  left: 10px;
  bottom: 8px;
  z-index: 2;
  padding: 2px 8px;
  border-radius: 999px;
  font-size: 11px;
  color: #64748b;
  background: rgba(255, 255, 255, 0.82);
  border: 1px solid rgba(148, 163, 184, 0.35);
  pointer-events: none;
}

.proto-mindmap :deep(*) {
  margin: 0;
  padding: 0;
}
</style>
