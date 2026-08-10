/** Bridge helpers for iframe srcdoc: clean UI-only HTML, stroke outline, CSS inspect. */

export interface InspectComputedRow {
  name: string;
  value: string;
}

export interface InspectPayload {
  tagName: string;
  className: string;
  selector: string;
  computed: InspectComputedRow[];
}

export interface PreviewBridgeOptions {
  playOutline?: boolean;
  outlineNonce?: number;
  inspectEnabled?: boolean;
}

const COMPUTED_KEYS = [
  'display',
  'position',
  'width',
  'height',
  'margin',
  'padding',
  'gap',
  'flex',
  'grid-template-columns',
  'color',
  'background-color',
  'background',
  'font-family',
  'font-size',
  'font-weight',
  'line-height',
  'border',
  'border-radius',
  'box-shadow',
  'opacity',
  'overflow'
];

/**
 * 将 DeepSeek 输出拆成「纯 HTML」与「结尾设计描述」。
 * 手机框只渲染 html；描述供点击机框时抽屉展示。
 */
export function splitPrototypeDocument(raw: string): { html: string; description: string } {
  if (!raw?.trim()) return { html: '', description: '' };

  let text = raw.trim();
  // 去掉外层 markdown 代码围栏
  text = text.replace(/^```(?:html|HTML|xml)?\s*\r?\n?/i, '');
  text = text.replace(/\r?\n?```\s*$/i, '');

  const parts: string[] = [];
  let html = text;

  // 1) </html> 之后的全部当作描述
  const htmlClose = html.search(/<\/html>/i);
  if (htmlClose >= 0) {
    const end = htmlClose + '</html>'.length;
    const after = html.slice(end).trim();
    html = html.slice(0, end);
    if (after) {
      parts.push(
        after
          .replace(/^```[\w]*\s*/i, '')
          .replace(/```\s*$/i, '')
          .trim()
      );
    }
  }

  // 2) 文档内 / body 内的「### 界面设计解析」等段落切出
  const descMarkers = [
    /(?:^|\n)\s*#{1,6}\s*界面设计解析[\s\S]*$/i,
    /(?:^|\n)\s*#{1,6}\s*设计解析[\s\S]*$/i,
    /(?:^|\n)\s*#{1,6}\s*解析说明[\s\S]*$/i,
    /(?:^|\n)\s*#{1,6}\s*视觉风格[\s\S]*$/i,
    /<<<ANALYSIS>>>[\s\S]*?(?:<<<END_ANALYSIS>>>|$)/i
  ];

  for (const re of descMarkers) {
    const m = html.match(re);
    if (m && m.index != null) {
      const chunk = m[0]
        .replace(/^<<<ANALYSIS>>>/i, '')
        .replace(/<<<END_ANALYSIS>>>/i, '')
        .trim();
      if (chunk.length > 20) parts.push(chunk);
      html = html.slice(0, m.index).trim();
      if (/<body/i.test(html) && !/<\/body>/i.test(html)) {
        html += '</body>';
      }
      if (/<html/i.test(html) && !/<\/html>/i.test(html)) {
        html += '</html>';
      }
      break;
    }
  }

  // 3) body 末尾纯文本 Markdown（无标题标记时的兜底）
  const bodyMatch = html.match(/<body[^>]*>([\s\S]*)<\/body>/i);
  if (bodyMatch) {
    let body = bodyMatch[1];
    const prose = body.match(
      /(?:<\/(?:div|main|section|nav|footer|header)>\s*)((?:#{1,6}\s|[*-]\s|\*\*视觉|\*\*信息架构|\*\*交互)[\s\S]+)$/i
    );
    if (prose?.[1] && prose[1].trim().length > 40) {
      parts.push(prose[1].trim());
      body = body.slice(0, body.length - prose[1].length);
      html = html.replace(bodyMatch[0], `<body>${body}</body>`);
    }
  }

  const description = dedupeDescription(parts);
  return { html: html.trim(), description };
}

function dedupeDescription(parts: string[]): string {
  const seen = new Set<string>();
  const out: string[] = [];
  for (const p of parts) {
    const key = p.replace(/\s+/g, ' ').slice(0, 80);
    if (!key || seen.has(key)) continue;
    seen.add(key);
    out.push(p.trim());
  }
  return out.join('\n\n').trim();
}

/**
 * 预览前清洗：只保留可交互 UI，去掉注释/解析说明/标注侧栏等挤压布局的内容。
 * 对已入库的历史文档同样生效。
 */
export function cleanPreviewDocument(raw: string): string {
  const trimmed = raw?.trim() || '';
  if (!trimmed) return '';

  const { html: splitHtml } = splitPrototypeDocument(trimmed);
  const source = splitHtml?.trim() || trimmed;
  if (!source) return '';

  let html = source
    // 真实注释
    .replace(/<!--[\s\S]*?-->/g, '')
    // 被错误转义后变成可见文本的注释
    .replace(/&lt;!--[\s\S]*?--&gt;/g, '')
    .replace(/<\\!--[\s\S]*?-->/g, '');

  // 去掉常见标注/说明容器
  html = html.replace(
    /<(aside|div|section|p|span)[^>]*(class|id)=["'][^"']*(annotation|annotate|label-col|desc-col|说明|标注|解析|analysis|markdown|readme|doc-note)[^"']*["'][^>]*>[\s\S]*?<\/\1>/gi,
    ''
  );

  // 去掉 writing-mode 竖排标注条（常见挤压来源）
  html = html.replace(
    /<(div|aside|span|p)[^>]*style=["'][^"']*writing-mode\s*:\s*vertical[^"']*["'][^>]*>[\s\S]*?<\/\1>/gi,
    ''
  );

  // 裸露的注释残留文本
  html = html.replace(/&lt;!--[\s\S]{0,120}?--&gt;/g, '');
  html = html.replace(/(^|>)\s*<!--?\s*[^<>]{0,80}?(导航|状态栏|搜索|分类|底部|标题|Banner)[^<>]{0,40}?-->?\s*(?=<|$)/gim, '$1');

  // 确保 viewport
  if (!/name=["']viewport["']/i.test(html)) {
    html = html.replace(
      /<head([^>]*)>/i,
      '<head$1><meta name="viewport" content="width=393, initial-scale=1, maximum-scale=1, user-scalable=no">'
    );
  }

  // 注入强制铺满手机屏的样式（覆盖模型输出的过宽/侧栏/嵌套机框布局）
  const lockCss = `
<style id="__proto_viewport_lock">
html, body {
  margin: 0 !important;
  padding: 0 !important;
  width: 100% !important;
  max-width: 393px !important;
  min-height: 100% !important;
  height: 100% !important;
  display: block !important;
  overflow-x: hidden !important;
  box-sizing: border-box !important;
  background: #f5f5f5;
}
*, *::before, *::after { box-sizing: border-box; }
body > * {
  max-width: 100% !important;
}
/* 预览区已有 iPhone 外壳：压平模型自带的 phone-frame */
body > .phone-frame,
body > .device,
body > .device-frame,
body > .screen,
body > .app,
body > .app-screen,
body > #app {
  width: 100% !important;
  max-width: 100% !important;
  min-height: 100% !important;
  margin: 0 !important;
  border: none !important;
  border-radius: 0 !important;
  box-shadow: none !important;
  transform: none !important;
  left: auto !important;
  top: auto !important;
  position: relative !important;
}
/* 隐藏残余标注类节点 */
[class*="annotation"], [class*="annotate"], [class*="分析"], [data-annotate],
.analysis, .markdown, .doc-note, .label-rail, .desc-rail {
  display: none !important;
}
</style>`;

  if (/<\/head>/i.test(html)) {
    html = html.replace(/<\/head>/i, `${lockCss}</head>`);
  } else if (/<body/i.test(html)) {
    html = html.replace(/<body([^>]*)>/i, `<body$1>${lockCss}`);
  } else {
    html = `<!DOCTYPE html><html><head><meta charset="utf-8">${lockCss}</head><body>${html}</body></html>`;
  }

  return html;
}

function injectBeforeBodyClose(documentHtml: string, injection: string): string {
  const idx = documentHtml.toLowerCase().lastIndexOf('</body>');
  if (idx >= 0) {
    return documentHtml.slice(0, idx) + injection + documentHtml.slice(idx);
  }
  return documentHtml + injection;
}

function escapeBridgeScript(js: string): string {
  return js.replace(/<\/script/gi, '<\\/script');
}

export function buildPreviewSrcdoc(fullDocument: string, options: PreviewBridgeOptions = {}): string {
  const playOutline = options.playOutline !== false;
  const outlineNonce = options.outlineNonce ?? 0;
  const inspectEnabled = !!options.inspectEnabled;

  const cleaned = cleanPreviewDocument(fullDocument);

  const bridgeScript = escapeBridgeScript(`
(function () {
  var OUTLINE_NONCE = ${JSON.stringify(String(outlineNonce))};
  var PLAY_OUTLINE = ${playOutline ? 'true' : 'false'};
  var INSPECT = ${inspectEnabled ? 'true' : 'false'};
  var KEYS = ${JSON.stringify(COMPUTED_KEYS)};

  function post(type, payload) {
    try {
      parent.postMessage({ source: 'ui-prototype-bridge', type: type, payload: payload }, '*');
    } catch (e) {}
  }

  function scrubVisibleJunk() {
    try {
      var walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
      var drop = [];
      while (walker.nextNode()) {
        var t = (walker.currentNode.nodeValue || '').trim();
        if (!t) continue;
        if (/^<!--?/.test(t) || /-->$/.test(t) || /底部导航|状态栏|搜索栏|分类导航|界面设计解析/.test(t) && t.length < 40) {
          drop.push(walker.currentNode);
        }
      }
      drop.forEach(function (n) {
        if (n.parentNode) n.parentNode.removeChild(n);
      });

      Array.prototype.slice.call(document.body.querySelectorAll('*')).forEach(function (el) {
        var cs = window.getComputedStyle(el);
        if (cs.writingMode && cs.writingMode.indexOf('vertical') === 0) {
          var txt = (el.textContent || '').trim();
          if (txt.length < 48 && /(导航|状态|搜索|分类|Banner|标题)/.test(txt)) {
            el.remove();
          }
        }
      });
    } catch (e) {}
  }

  function collectTargets() {
    var sel = 'main, section, header, footer, nav, article, aside, form, button, a, input, textarea, select, img, video, h1, h2, h3, .card, [class*="card"], [class*="panel"], [class*="hero"]';
    var nodes = Array.prototype.slice.call(document.querySelectorAll(sel));
    if (!nodes.length) {
      nodes = Array.prototype.slice.call(document.body.children);
    }
    return nodes.filter(function (el) {
      if (!el || el.id === '__proto_bridge_style' || el.id === '__proto_viewport_lock') return false;
      var r = el.getBoundingClientRect();
      return r.width > 8 && r.height > 8;
    }).slice(0, 48);
  }

  function runOutline() {
    if (!PLAY_OUTLINE) return;
    var nodes = collectTargets();
    nodes.forEach(function (el, i) {
      el.classList.remove('__proto_outline');
      void el.offsetWidth;
      el.style.animationDelay = (i * 0.06) + 's';
      el.classList.add('__proto_outline');
      setTimeout(function () {
        el.classList.remove('__proto_outline');
        el.style.animationDelay = '';
      }, 700 + i * 60);
    });
  }

  function cssEscape(value) {
    if (window.CSS && CSS.escape) return CSS.escape(value);
    return String(value).replace(/[^a-zA-Z0-9_-]/g, '\\\\$&');
  }

  function buildSelector(el) {
    if (!el || el === document.body) return 'body';
    if (el.id) return '#' + cssEscape(el.id);
    var parts = [];
    var cur = el;
    var depth = 0;
    while (cur && cur.nodeType === 1 && depth < 4) {
      var part = cur.tagName.toLowerCase();
      if (cur.classList && cur.classList.length) {
        part += '.' + Array.prototype.slice.call(cur.classList, 0, 2)
          .filter(function (c) { return c.indexOf('__proto_') !== 0; })
          .map(cssEscape).join('.');
      }
      parts.unshift(part);
      cur = cur.parentElement;
      depth++;
    }
    return parts.join(' > ');
  }

  function pickComputed(el) {
    var cs = window.getComputedStyle(el);
    return KEYS.map(function (name) {
      return { name: name, value: cs.getPropertyValue(name) || cs[name] || '' };
    }).filter(function (row) {
      return row.value && row.value !== 'none' && row.value !== 'normal' && row.value !== 'auto';
    }).slice(0, 18);
  }

  var selected = null;
  function clearSelected() {
    if (selected) {
      selected.classList.remove('__proto_selected');
      selected = null;
    }
  }

  function onClick(ev) {
    if (!INSPECT) return;
    ev.preventDefault();
    ev.stopPropagation();
    var el = ev.target;
    if (!el || el === document.documentElement || el === document.body) return;
    clearSelected();
    selected = el;
    el.classList.add('__proto_selected');
    post('inspect', {
      tagName: el.tagName,
      className: (el.className && String(el.className).replace(/__proto_\\w+/g, '').trim()) || '',
      selector: buildSelector(el),
      computed: pickComputed(el)
    });
  }

  function boot() {
    scrubVisibleJunk();
    document.documentElement.classList.toggle('__proto_inspecting', INSPECT);
    document.addEventListener('click', onClick, true);
    if (PLAY_OUTLINE) {
      setTimeout(runOutline, 80);
    }
    post('ready', { outlineNonce: OUTLINE_NONCE });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', boot);
  } else {
    boot();
  }
})();
`);

  const bridge = `
<style id="__proto_bridge_style">
  .__proto_outline {
    outline: 2px solid transparent !important;
    outline-offset: 2px !important;
    animation: __proto_stroke 0.55s ease forwards;
  }
  @keyframes __proto_stroke {
    0% { outline-color: transparent; box-shadow: 0 0 0 0 rgba(14,116,144,0); }
    35% { outline-color: rgba(14,116,144,0.85); box-shadow: 0 0 0 3px rgba(14,116,144,0.18); }
    100% { outline-color: transparent; box-shadow: 0 0 0 0 rgba(14,116,144,0); }
  }
  .__proto_selected {
    outline: 2px solid rgba(14,116,144,0.95) !important;
    outline-offset: 2px !important;
    position: relative;
  }
  .__proto_selected::after {
    content: '';
    position: absolute;
    inset: 0;
    background: rgba(14,116,144,0.12);
    pointer-events: none;
    border-radius: inherit;
  }
  html.__proto_inspecting, html.__proto_inspecting * {
    cursor: crosshair !important;
  }
</style>
<script>${bridgeScript}<\/script>`;

  return injectBeforeBodyClose(cleaned, bridge);
}
