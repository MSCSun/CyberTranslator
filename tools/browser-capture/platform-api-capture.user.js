// ==UserScript==
// @name         作家后台 API 抓包助手（番茄 / 七猫）
// @namespace    cyber-translator
// @version      1.4.0
// @description  录制番茄、七猫作家后台创建作品与存草稿的 HTTPS 请求，导出供 Cursor / AI 理解的抓包报告
// @author       CyberTranslator
// @match        https://fanqienovel.com/*
// @match        https://*.fanqienovel.com/*
// @match        https://zuozhe.qimao.com/*
// @match        https://*.zuozhe.qimao.com/*
// @grant        none
// @run-at       document-start
// ==/UserScript==

/**
 * Tampermonkey 默认在「隔离环境」运行，直接改 window.fetch 拦不到页面请求。
 * 因此通过 script 标签把 hook 注入页面上下文（page world）。
 */
(function () {
  'use strict';

  if (window.__platformApiCaptureInjected) return;
  window.__platformApiCaptureInjected = true;

  const source = '(' + function installCapture() {
    if (window.__platformApiCaptureInstalled) return;
    window.__platformApiCaptureInstalled = true;

    const STORAGE_KEY = 'platformApiCapture.v1';
    const MAX_BODY_LEN = 12000;
    const MAX_RESPONSE_LEN = 12000;
    const MAX_ENTRIES = 500;

    const SENSITIVE_HEADERS = new Set([
      'cookie', 'authorization', 'x-secsdk-csrf-token', 'x-csrf-token',
      'x-xsrf-token', 'x-requested-with-token'
    ]);

    const PLATFORM_HINTS = {
      fanqie: {
        label: '番茄作家后台',
        hostPatterns: [/fanqienovel\.com/i],
        steps: [
          '1. 先点「开始录制」（角标变红）',
          '2. 创建短故事或打开 publish-short 编辑页',
          '3. 填写标题、正文，上传封面（如有）',
          '4. 点击「存草稿」',
          '5. （可选）发布',
          '6. 复制 Markdown 报告给 Cursor'
        ]
      },
      qimao: {
        label: '七猫作家中心',
        hostPatterns: [/zuozhe\.qimao\.com/i],
        steps: [
          '1. 先点「开始录制」（角标变红）',
          '2. 长篇：打开作品 → 新建章节；短篇：打开短篇编辑页',
          '3. 填写标题、正文',
          '4. 点击「存草稿」',
          '5. 复制 Markdown 报告给 Cursor',
          '6. 对照 docs/qimao-draft-capture.md 更新 appsettings Qimao 节'
        ]
      }
    };

    const FANQIE_CAPTURE_PATTERNS = [
      /\/api\/author\//i,
      /upload/i,
      /cover_article/i,
      /publish_article/i
    ];

    const QIMAO_CAPTURE_PATTERNS = [
      /\/api\//i,
      /\/front\/api\//i,
      /author/i,
      /chapter/i,
      /draft/i,
      /short_story/i,
      /short-story/i,
      /save/i,
      /upload/i
    ];

    let state = loadState();

    function loadState() {
      try {
        const raw = sessionStorage.getItem(STORAGE_KEY);
        if (raw) return JSON.parse(raw);
      } catch { /* ignore */ }
      return { recording: false, entries: [], startedAt: null, platform: null };
    }

    function saveState() {
      try {
        sessionStorage.setItem(STORAGE_KEY, JSON.stringify(state));
      } catch { /* ignore */ }
    }

    function detectPlatform(url) {
      try {
        const host = new URL(url, location.href).hostname;
        if (PLATFORM_HINTS.qimao.hostPatterns.some(p => p.test(host))) return 'qimao';
        if (PLATFORM_HINTS.fanqie.hostPatterns.some(p => p.test(host))) return 'fanqie';
      } catch { /* ignore */ }
      return null;
    }

    function shouldCapture(url, method) {
      if (!state.recording) return false;
      if (!/^https?:/i.test(url)) return false;
      try {
        const u = new URL(url, location.href);
        const blob = u.pathname + u.search;
        const platform = detectPlatform(u.href) || detectPlatform(location.href);

        if (platform === 'fanqie') {
          return FANQIE_CAPTURE_PATTERNS.some(p => p.test(blob));
        }
        if (platform === 'qimao') {
          return QIMAO_CAPTURE_PATTERNS.some(p => p.test(blob));
        }

        return FANQIE_CAPTURE_PATTERNS.some(p => p.test(blob)) || QIMAO_CAPTURE_PATTERNS.some(p => p.test(blob));
      } catch { /* ignore */ }
      return false;
    }

    function redactHeaders(headers) {
      const out = {};
      for (const [k, v] of Object.entries(headers || {})) {
        const lower = k.toLowerCase();
        if (SENSITIVE_HEADERS.has(lower)) {
          out[k] = '[REDACTED — 请在本系统写作配置中填写您账号的凭证]';
        } else if (lower.includes('token') || lower.includes('auth')) {
          out[k] = '[REDACTED]';
        } else {
          out[k] = String(v).slice(0, 500);
        }
      }
      return out;
    }

    function truncate(text, max) {
      if (!text) return null;
      const s = String(text);
      if (s.length <= max) return s;
      return s.slice(0, max) + `\n... [截断，原长 ${s.length} 字符]`;
    }

    function tryParseJson(text) {
      if (!text || typeof text !== 'string') return null;
      const t = text.trim();
      if (!t.startsWith('{') && !t.startsWith('[')) return null;
      try { return JSON.parse(t); } catch { return null; }
    }

    function inferPhase(entry) {
      const blob = `${entry.path} ${entry.requestBody || ''}`.toLowerCase();
      if (/upload|image|cover|media|file|multipart/.test(blob)) return 'upload_image';
      if (/new|create|add|init|manuscript/.test(blob)) return 'create';
      if (/stash|draft|save|operate|暂存/.test(blob)) return 'save_draft';
      if (/publish|submit|release|audit|签约/.test(blob)) return 'publish';
      if (/list|query|search/.test(blob)) return 'list';
      return 'other';
    }

    function extractIdFields(json) {
      if (!json || typeof json !== 'object') return [];
      const keys = ['id', 'item_id', 'book_id', 'story_id', 'article_id', 'contribution_id', 'draft_id', 'tab_id'];
      const found = [];
      function walk(obj, prefix) {
        if (!obj || typeof obj !== 'object') return;
        if (Array.isArray(obj)) {
          obj.slice(0, 3).forEach((v, i) => walk(v, `${prefix}[${i}]`));
          return;
        }
        for (const [k, v] of Object.entries(obj)) {
          const path = prefix ? `${prefix}.${k}` : k;
          if (keys.includes(k) && (typeof v === 'string' || typeof v === 'number')) {
            found.push({ field: path, value: String(v) });
          }
          if (typeof v === 'object' && v !== null && found.length < 20) walk(v, path);
        }
      }
      walk(json, '');
      return found;
    }

    function pushEntry(partial) {
      const entry = {
        id: state.entries.length + 1,
        ts: new Date().toISOString(),
        phase: 'other',
        status: null,
        requestHeaders: {},
        requestBody: null,
        responseHeaders: {},
        responseBody: null,
        contentType: null,
        durationMs: null,
        note: '',
        ...partial
      };
      entry.phase = inferPhase(entry);
      const platform = detectPlatform(entry.url);
      if (platform) state.platform = platform;
      state.entries.push(entry);
      if (state.entries.length > MAX_ENTRIES) state.entries.shift();
      saveState();
      refreshUI();
    }

    function readBody(body) {
      if (body == null) return null;
      if (typeof body === 'string') return truncate(body, MAX_BODY_LEN);
      if (body instanceof URLSearchParams) return truncate(body.toString(), MAX_BODY_LEN);
      if (body instanceof FormData) {
        const parts = [];
        for (const [k, v] of body.entries()) {
          if (v instanceof File) {
            parts.push(`${k}=[File:${v.name}, ${v.size} bytes, ${v.type || 'unknown'}]`);
          } else {
            parts.push(`${k}=${truncate(String(v), 2000)}`);
          }
        }
        return parts.join('\n');
      }
      if (body instanceof Blob) return `[Blob ${body.size} bytes, type=${body.type}]`;
      try { return truncate(JSON.stringify(body), MAX_BODY_LEN); } catch {
        return '[无法序列化的请求体]';
      }
    }

    function headersToObject(headers) {
      const out = {};
      if (!headers) return out;
      if (headers instanceof Headers) {
        headers.forEach((v, k) => { out[k] = v; });
        return out;
      }
      if (Array.isArray(headers)) {
        headers.forEach(([k, v]) => { out[k] = v; });
        return out;
      }
      return { ...headers };
    }

    function installNetworkHooks() {
      const nativeFetch = window.fetch.bind(window);
      window.fetch = async function (input, init) {
        const started = performance.now();
        const url = typeof input === 'string' ? input : input?.url || '';
        const method = (init?.method || (typeof input !== 'string' && input?.method) || 'GET').toUpperCase();
        const capture = shouldCapture(url, method);
        let reqHeaders = {};
        let reqBody = null;
        if (capture) {
          reqHeaders = redactHeaders(headersToObject(init?.headers));
          reqBody = readBody(init?.body);
        }
        try {
          const res = await nativeFetch(input, init);
          if (capture) {
            const clone = res.clone();
            let resText = '';
            try { resText = await clone.text(); } catch { resText = '[无法读取响应]'; }
            let path = url;
            let host = '';
            try {
              const u = new URL(url, location.href);
              path = u.pathname + u.search;
              host = u.host;
            } catch { /* ignore */ }
            pushEntry({
              method,
              url,
              path,
              host,
              status: res.status,
              requestHeaders: reqHeaders,
              requestBody: reqBody,
              responseHeaders: redactHeaders(headersToObject(res.headers)),
              responseBody: truncate(resText, MAX_RESPONSE_LEN),
              contentType: res.headers.get('content-type'),
              durationMs: Math.round(performance.now() - started)
            });
          }
          return res;
        } catch (err) {
          if (capture) {
            pushEntry({
              method,
              url,
              path: url,
              host: '',
              status: 0,
              requestHeaders: reqHeaders,
              requestBody: reqBody,
              responseBody: String(err),
              note: 'network_error'
            });
          }
          throw err;
        }
      };

      const XHR = XMLHttpRequest.prototype;
      const origOpen = XHR.open;
      const origSend = XHR.send;
      const origSetHeader = XHR.setRequestHeader;

      XHR.open = function (method, url) {
        this.__cap = { method: (method || 'GET').toUpperCase(), url: String(url), headers: {}, started: 0 };
        return origOpen.apply(this, arguments);
      };

      XHR.setRequestHeader = function (name, value) {
        if (this.__cap) this.__cap.headers[name] = value;
        return origSetHeader.apply(this, arguments);
      };

      XHR.send = function (body) {
        const cap = this.__cap;
        if (cap && shouldCapture(cap.url, cap.method)) {
          cap.started = performance.now();
          cap.requestBody = readBody(body);
          this.addEventListener('loadend', () => {
            let path = cap.url;
            let host = '';
            try {
              const u = new URL(cap.url, location.href);
              path = u.pathname + u.search;
              host = u.host;
            } catch { /* ignore */ }
            pushEntry({
              method: cap.method,
              url: cap.url,
              path,
              host,
              status: this.status,
              requestHeaders: redactHeaders(cap.headers),
              requestBody: cap.requestBody,
              responseHeaders: {},
              responseBody: truncate(this.responseText || '', MAX_RESPONSE_LEN),
              contentType: this.getResponseHeader('content-type'),
              durationMs: cap.started ? Math.round(performance.now() - cap.started) : null
            });
          });
        }
        return origSend.apply(this, arguments);
      };
    }

    function groupByPhase(entries) {
      const order = ['create', 'upload_image', 'save_draft', 'publish', 'list', 'other'];
      const groups = Object.fromEntries(order.map(k => [k, []]));
      entries.forEach(e => { (groups[e.phase] || groups.other).push(e); });
      return { order, groups };
    }

    function buildMarkdownReport() {
      const platform = state.platform || detectPlatform(location.href) || 'unknown';
      const hint = PLATFORM_HINTS[platform] || { label: platform, steps: [] };
      const { order, groups } = groupByPhase(state.entries);
      const lines = [];

      lines.push('# 短篇发布 API 抓包报告');
      lines.push('');
      lines.push(`> 平台：**${hint.label}**`);
      lines.push(`> 录制时段：${state.startedAt || '—'} ~ ${new Date().toISOString()}`);
      lines.push(`> 捕获请求数：**${state.entries.length}**`);
      lines.push(`> 页面：${location.href}`);
      lines.push('');
      lines.push('## 给 Cursor / AI 的任务说明');
      lines.push('');
      lines.push('请根据下方「按流程分组的 API」实现或补全本仓库中的远程发布客户端：');
      lines.push('- 鉴权：从写作配置读取 Cookie / CSRF / Token，不要写死在代码里');
      lines.push('- 实现：创建 →（可选）上传图片 → 存草稿；发布/提审接口单独配置');
      lines.push('- 输出：更新 `appsettings.json` 路径、请求字段映射、响应 ID 字段');
      lines.push('');
      lines.push('## 建议操作顺序（用户录制时）');
      hint.steps.forEach(s => lines.push(`- ${s}`));
      lines.push('');

      lines.push('## 流程摘要');
      lines.push('');
      lines.push('| 阶段 | 请求数 | 关键 Path |');
      lines.push('|------|--------|-----------|');
      order.forEach(phase => {
        const list = groups[phase];
        if (!list.length) return;
        const keyPath = list.map(e => e.path).sort((a, b) => a.length - b.length)[0];
        lines.push(`| ${phase} | ${list.length} | \`${keyPath}\` |`);
      });
      lines.push('');

      if (!state.recording && state.entries.length === 0) {
        lines.push('> **提示：录制时角标应为「录制中」。若显示「未录制」，请先点「开始录制」再操作。**');
        lines.push('');
      }

      lines.push('## 推荐写入 appsettings.json（待核对）');
      lines.push('');
      const create = groups.create[0];
      const save = groups.save_draft[0];
      const pub = groups.publish[0];
      lines.push('```json');
      lines.push('"Fanqie": {');
      lines.push('  "ShortStoryPublishMode": "article",');
      if (create) lines.push(`  "ShortStoryCreatePath": "${create.path.split('?')[0]}",`);
      if (save) lines.push(`  "ShortStorySavePath": "${save.path.split('?')[0]}",`);
      if (pub) lines.push(`  "ShortStoryPublishPath": "${pub.path.split('?')[0]}"`);
      lines.push('}');
      lines.push('```');
      lines.push('');

      lines.push('## 按流程分组的 API 明细');
      lines.push('');
      order.forEach(phase => {
        const list = groups[phase];
        if (!list.length) return;
        lines.push(`### ${phase}`);
        lines.push('');
        list.forEach((e, idx) => {
          lines.push(`#### ${idx + 1}. ${e.method} ${e.path}`);
          lines.push('');
          lines.push(`- 完整 URL: ${e.url}`);
          lines.push(`- 状态码: ${e.status ?? '—'}`);
          if (e.durationMs != null) lines.push(`- 耗时: ${e.durationMs}ms`);
          if (e.contentType) lines.push(`- Content-Type: ${e.contentType}`);
          lines.push('');
          lines.push('**请求头（敏感值已脱敏）**');
          lines.push('```json');
          lines.push(JSON.stringify(e.requestHeaders, null, 2));
          lines.push('```');
          lines.push('');
          if (e.requestBody) {
            lines.push('**请求体**');
            lines.push('```');
            lines.push(e.requestBody);
            lines.push('```');
            lines.push('');
          }
          const resJson = tryParseJson(e.responseBody);
          if (resJson) {
            const ids = extractIdFields(resJson);
            if (ids.length) {
              lines.push('**响应中的 ID 字段**');
              ids.forEach(({ field, value }) => lines.push(`- \`${field}\` = \`${value}\``));
              lines.push('');
            }
          }
          if (e.responseBody) {
            lines.push('**响应体**');
            lines.push('```json');
            const pretty = resJson ? JSON.stringify(resJson, null, 2) : e.responseBody;
            lines.push(pretty);
            lines.push('```');
            lines.push('');
          }
        });
      });

      lines.push('## 原始 JSON 附件');
      lines.push('');
      lines.push('完整结构化数据见同目录导出的 `platform-api-capture.json` 或面板「复制 JSON」。');
      lines.push('');
      return lines.join('\n');
    }

    function buildJsonReport() {
      return {
        meta: {
          generator: 'platform-api-capture.user.js',
          version: '1.2.0',
          platform: state.platform || detectPlatform(location.href),
          startedAt: state.startedAt,
          exportedAt: new Date().toISOString(),
          pageUrl: location.href,
          entryCount: state.entries.length,
          recording: state.recording
        },
        entries: state.entries
      };
    }

    function copyText(text) {
      if (navigator.clipboard?.writeText) {
        navigator.clipboard.writeText(text).catch(() => fallbackCopy(text));
        return true;
      }
      return fallbackCopy(text);
    }

    function fallbackCopy(text) {
      const ta = document.createElement('textarea');
      ta.value = text;
      ta.style.position = 'fixed';
      ta.style.left = '-9999px';
      document.body.appendChild(ta);
      ta.select();
      try {
        document.execCommand('copy');
        document.body.removeChild(ta);
        return true;
      } catch {
        document.body.removeChild(ta);
        return false;
      }
    }

    function downloadFile(name, content, mime) {
      const blob = new Blob([content], { type: mime });
      const a = document.createElement('a');
      a.href = URL.createObjectURL(blob);
      a.download = name;
      a.click();
      URL.revokeObjectURL(a.href);
    }

    function toast(msg) {
      const el = document.getElementById('pac-toast');
      if (!el) return;
      el.textContent = msg;
      el.style.display = 'block';
      clearTimeout(toast._t);
      toast._t = setTimeout(() => { el.style.display = 'none'; }, 2600);
    }

    function refreshUI() {
      state = loadState();
      const badge = document.getElementById('pac-badge');
      const count = document.getElementById('pac-count');
      const toggle = document.getElementById('pac-toggle');
      const platformEl = document.getElementById('pac-platform');
      const stepsEl = document.getElementById('pac-steps');
      const warn = document.getElementById('pac-warn');
      if (!badge) return;

      const platform = state.platform || detectPlatform(location.href) || 'fanqie';
      const hint = PLATFORM_HINTS[platform] || PLATFORM_HINTS.fanqie;

      badge.textContent = state.recording ? '录制中' : '未录制';
      badge.className = state.recording ? 'on' : '';
      count.textContent = `已捕获 ${state.entries.length} 条请求`;
      toggle.textContent = state.recording ? '暂停录制' : '开始录制';
      toggle.className = state.recording ? 'pac-btn danger' : 'pac-btn primary';
      platformEl.textContent = `当前站点：${hint.label}`;
      stepsEl.innerHTML = hint.steps.map(s => `<li>${s.replace(/^\d+\.\s*/, '')}</li>`).join('');

      if (warn) {
        warn.style.display = state.recording ? 'none' : 'block';
      }
    }

    function mountUI() {
      if (document.getElementById('pac-root')) {
        refreshUI();
        return;
      }

      const style = document.createElement('style');
      style.textContent = `
        #pac-root { position: fixed; right: 16px; bottom: 16px; z-index: 2147483646; font-family: system-ui, sans-serif; font-size: 13px; }
        #pac-panel { width: 340px; background: #1a1a2e; color: #eee; border-radius: 12px; box-shadow: 0 8px 32px rgba(0,0,0,.35); border: 1px solid #3d3d5c; overflow: hidden; }
        #pac-panel.collapsed #pac-body { display: none; }
        #pac-header { display: flex; align-items: center; justify-content: space-between; padding: 10px 12px; background: #16213e; cursor: pointer; user-select: none; }
        #pac-header strong { font-size: 13px; }
        #pac-badge { font-size: 11px; padding: 2px 8px; border-radius: 999px; background: #333; }
        #pac-badge.on { background: #c0392b; animation: pac-pulse 1.2s infinite; }
        @keyframes pac-pulse { 50% { opacity: .65; } }
        #pac-body { padding: 12px; max-height: 460px; overflow-y: auto; }
        #pac-body p { margin: 0 0 8px; line-height: 1.45; color: #bbb; font-size: 12px; }
        #pac-warn { background: #5a3e1b; color: #ffd59a; padding: 8px 10px; border-radius: 8px; font-size: 11px; margin-bottom: 10px; line-height: 1.4; }
        #pac-count { font-size: 12px; color: #8f8; margin-bottom: 10px; }
        .pac-btn { display: block; width: 100%; margin: 6px 0; padding: 8px 10px; border: none; border-radius: 8px; cursor: pointer; font-size: 12px; background: #0f3460; color: #fff; }
        .pac-btn:hover { background: #1a508b; }
        .pac-btn.primary { background: #533483; }
        .pac-btn.danger { background: #922b21; }
        .pac-btn.success { background: #1e6f5c; }
        #pac-steps { font-size: 11px; color: #999; margin: 8px 0; padding-left: 16px; }
        #pac-steps li { margin: 4px 0; }
        #pac-toast { position: fixed; right: 16px; bottom: 90px; background: #1e6f5c; color: #fff; padding: 8px 14px; border-radius: 8px; z-index: 2147483647; display: none; }
      `;
      document.documentElement.appendChild(style);

      const root = document.createElement('div');
      root.id = 'pac-root';
      root.innerHTML = `
        <div id="pac-panel">
          <div id="pac-header">
            <strong>API 抓包助手 v1.2</strong>
            <span id="pac-badge">未录制</span>
          </div>
          <div id="pac-body">
            <div id="pac-warn">请先点下方「开始录制」，角标变红后再操作创建/存草稿。</div>
            <p id="pac-platform"></p>
            <div id="pac-count">已捕获 0 条请求</div>
            <ol id="pac-steps"></ol>
            <button class="pac-btn primary" id="pac-toggle">开始录制</button>
            <button class="pac-btn" id="pac-clear">清空记录</button>
            <button class="pac-btn success" id="pac-md">复制 Markdown 报告</button>
            <button class="pac-btn" id="pac-json">复制 JSON</button>
            <button class="pac-btn" id="pac-dl-md">下载 .md 报告</button>
            <button class="pac-btn" id="pac-dl-json">下载 .json</button>
          </div>
        </div>
        <div id="pac-toast"></div>
      `;
      document.documentElement.appendChild(root);

      document.getElementById('pac-header').onclick = () => {
        document.getElementById('pac-panel').classList.toggle('collapsed');
      };

      document.getElementById('pac-toggle').onclick = () => {
        state.recording = !state.recording;
        if (state.recording && !state.startedAt) state.startedAt = new Date().toISOString();
        saveState();
        refreshUI();
        toast(state.recording ? '已开始录制 — 现在可以操作创建/存草稿' : '已暂停录制');
      };

      document.getElementById('pac-clear').onclick = () => {
        if (!confirm('确定清空已捕获的请求？')) return;
        state.entries = [];
        state.startedAt = null;
        saveState();
        refreshUI();
        toast('已清空');
      };

      document.getElementById('pac-md').onclick = () => {
        const md = buildMarkdownReport();
        if (copyText(md)) toast('Markdown 报告已复制到剪贴板');
        else toast('复制失败，请用下载按钮');
      };

      document.getElementById('pac-json').onclick = () => {
        const json = JSON.stringify(buildJsonReport(), null, 2);
        if (copyText(json)) toast('JSON 已复制');
        else toast('复制失败，请用下载按钮');
      };

      document.getElementById('pac-dl-md').onclick = () => {
        const platform = state.platform || 'platform';
        downloadFile(`api-capture-${platform}-${Date.now()}.md`, buildMarkdownReport(), 'text/markdown');
        toast('已下载 Markdown');
      };

      document.getElementById('pac-dl-json').onclick = () => {
        const platform = state.platform || 'platform';
        downloadFile(`api-capture-${platform}-${Date.now()}.json`, JSON.stringify(buildJsonReport(), null, 2), 'application/json');
        toast('已下载 JSON');
      };

      refreshUI();
    }

    installNetworkHooks();

    if (document.readyState === 'loading') {
      document.addEventListener('DOMContentLoaded', mountUI);
    } else {
      mountUI();
    }
  }.toString() + ')();';

  const script = document.createElement('script');
  script.textContent = source;
  (document.documentElement || document.head || document.body).appendChild(script);
  script.remove();
})();
