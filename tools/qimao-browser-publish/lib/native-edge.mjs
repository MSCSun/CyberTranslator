import { spawn } from 'node:child_process';
import { existsSync } from 'node:fs';
import { mkdir } from 'node:fs/promises';
import path from 'node:path';
import { chromium } from 'playwright';

const EDGE_CANDIDATES = [
  process.env.QIMAO_EDGE_PATH,
  'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
  'C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe'
].filter(Boolean);

export function findEdgeExecutable() {
  for (const p of EDGE_CANDIDATES) {
    if (existsSync(p)) return p;
  }
  return null;
}

export function getEdgeProfileDir(baseDir) {
  return path.join(baseDir, 'edge-profile');
}

export async function waitForCdpReady(cdpUrl, timeoutMs = 45000) {
  const start = Date.now();
  let lastLog = 0;
  while (Date.now() - start < timeoutMs) {
    try {
      const res = await fetch(`${cdpUrl}/json/version`);
      if (res.ok) return;
    } catch { /* retry */ }
    const elapsed = Date.now() - start;
    if (elapsed - lastLog > 5000) {
      console.log(`  … 等待 Edge CDP（${Math.round(elapsed / 1000)}s）`);
      lastLog = elapsed;
    }
    await new Promise(r => setTimeout(r, 500));
  }
  throw new Error(
    `等待 CDP 就绪超时（${cdpUrl}）。\n` +
      '请关闭占用 auth/edge-profile 的其他 Edge 窗口，或先执行 npm run login 并保持 Edge 不关。'
  );
}

export function spawnNativeEdge({ userDataDir, url, port = null, detached = false }) {
  const edge = findEdgeExecutable();
  if (!edge) {
    throw new Error(
      '未找到 msedge.exe。请安装 Microsoft Edge，或设置环境变量 QIMAO_EDGE_PATH 指向可执行文件。'
    );
  }

  const args = [`--user-data-dir=${userDataDir}`, '--no-first-run', '--no-default-browser-check'];
  if (port) args.unshift(`--remote-debugging-port=${port}`);
  if (url) args.push(url);

  const child = spawn(edge, args, {
    detached,
    stdio: detached ? 'ignore' : 'inherit',
    windowsHide: false
  });
  if (detached) child.unref();
  return { edge, child };
}

export function pickZuozhePage(context) {
  const pages = context.pages().filter(p => !p.isClosed());
  for (const p of pages) {
    if (/zuozhe\.qimao\.com\/front\/index/i.test(p.url())) return p;
  }
  for (const p of pages) {
    if (/zuozhe\.qimao\.com/i.test(p.url())) return p;
  }
  return pages.at(-1) ?? null;
}

/** 连接已有 CDP，或启动原生 Edge 再连接（七猫不拦截此方式）。 */
export async function ensureNativeEdgeCdp({
  profileDir,
  port = Number(process.env.QIMAO_CDP_PORT || 9222),
  startUrl = 'https://zuozhe.qimao.com/front/index'
} = {}) {
  await mkdir(profileDir, { recursive: true });
  const cdpUrl = `http://127.0.0.1:${port}`;

  const connect = async () => {
    const browser = await chromium.connectOverCDP(cdpUrl);
    const context = browser.contexts()[0] ?? await browser.newContext();
    let page = pickZuozhePage(context);
    if (!page) page = await context.newPage();
    return { browser, context, page };
  };

  try {
    const { browser, context, page } = await connect();
    console.log(`已连接本机 Edge（CDP ${cdpUrl}）`);
    console.log(`  使用标签页：${page.url()}`);
    return { browser, context, page, cdpUrl, spawned: false };
  } catch {
    console.log('正在启动原生 Edge（非 Playwright 控制，七猫可正常访问）…');
    console.log(`  配置目录：${profileDir}`);
    console.log(`  调试端口：${port}`);
    spawnNativeEdge({ userDataDir: profileDir, url: startUrl, port, detached: true });
    await waitForCdpReady(cdpUrl);
    const { browser, context, page } = await connect();
    console.log('原生 Edge 已就绪');
    console.log(`  使用标签页：${page.url()}`);
    return { browser, context, page, cdpUrl, spawned: true };
  }
}

/** 登录用：直接打开原生 Edge，不用 Playwright 启动。 */
export async function openNativeEdgeForLogin({ profileDir, url }) {
  await mkdir(profileDir, { recursive: true });
  const { edge } = spawnNativeEdge({ userDataDir: profileDir, url, detached: false });
  return edge;
}
