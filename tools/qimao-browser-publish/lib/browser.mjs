import { chromium } from 'playwright';

const DEFAULT_UA =
  'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36';

/** @param {'auto' | 'chromium' | 'chrome' | 'msedge'} browserName */
export function resolveBrowserCandidates(browserName) {
  if (browserName === 'chromium') return ['chromium'];
  if (browserName === 'chrome') return ['chrome'];
  if (browserName === 'msedge' || browserName === 'edge') return ['msedge'];
  // auto：优先 Chrome，其次 Edge（Windows 常见）；七猫会拦截内置 Chromium
  return ['chrome', 'msedge'];
}

/** @param {'chromium' | 'chrome' | 'msedge'} browserName */
function resolveBrowserChannel(browserName) {
  if (browserName === 'chrome') return 'chrome';
  if (browserName === 'msedge') return 'msedge';
  return undefined;
}

export async function launchBrowser({ headless = false, slowMo = 80, browser = 'auto' } = {}) {
  const candidates = resolveBrowserCandidates(browser);
  let lastError = null;

  for (let i = 0; i < candidates.length; i++) {
    const name = candidates[i];
    const channel = resolveBrowserChannel(name);
    const launchOptions = {
      headless,
      slowMo,
      args: ['--disable-blink-features=AutomationControlled']
    };
    if (channel) launchOptions.channel = channel;

    try {
      const instance = await chromium.launch(launchOptions);
      if (i > 0) {
        console.log(`已使用本机 ${name}（${candidates[0]} 未安装）`);
      }
      return { browser: instance, kind: name };
    } catch (err) {
      lastError = err;
      if (i < candidates.length - 1) {
        console.warn(`${name} 不可用：${err.message.split('\n')[0]}`);
        console.warn(`尝试 ${candidates[i + 1]}…`);
      }
    }
  }

  throw new Error(
    `无法启动浏览器（尝试过：${candidates.join(' → ')}）。\n` +
      `最后错误：${lastError?.message ?? 'unknown'}\n\n` +
      '七猫会拦截 Playwright 内置 Chromium。请安装 Google Chrome 或 Microsoft Edge，然后：\n' +
      '  npm run login\n' +
      '  npm run publish -- --payload "<json路径>"\n\n' +
      '或连接已登录的 Edge/Chrome（CDP）：\n' +
      '  msedge.exe --remote-debugging-port=9222\n' +
      '  npm run publish -- --cdp http://127.0.0.1:9222 --payload "<json>"'
  );
}

export async function newAuthenticatedContext(
  browser,
  { statePath, viewport = { width: 1440, height: 900 }, browserKind = 'chrome' } = {}
) {
  const options = {
    storageState: statePath,
    viewport,
    locale: 'zh-CN',
    extraHTTPHeaders: { 'Accept-Language': 'zh-CN,zh;q=0.9' }
  };
  if (browserKind === 'chromium') {
    options.userAgent = DEFAULT_UA;
  }
  return browser.newContext(options);
}

export async function connectCdp(cdpUrl) {
  try {
    const browser = await chromium.connectOverCDP(cdpUrl);
    const context = browser.contexts()[0] ?? await browser.newContext();
    const page = context.pages()[0] ?? await context.newPage();
    return { browser, context, page, external: true, kind: 'cdp' };
  } catch (err) {
    const refused = /ECONNREFUSED|connect.*9222/i.test(String(err));
    throw new Error(
      (refused
        ? `无法连接 CDP（${cdpUrl}）：本机没有开启远程调试端口的浏览器。\n\n` +
          'CDP 用法（两个终端）：\n' +
          '  终端 1：npm run edge:debug     # 启动 Edge 并打开七猫，保持运行\n' +
          '  终端 2：npm run publish -- --cdp http://127.0.0.1:9222 --payload "<json>"\n\n' +
          '更简单（无需 CDP）：\n' +
          '  npm run login\n' +
          '  npm run publish -- --payload "<json>"\n' +
          '  （会自动使用本机 Edge）'
        : `CDP 连接失败（${cdpUrl}）：${err.message}`) +
      ''
    );
  }
}
