import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from '../lib/args.mjs';
import { loadPayload } from '../lib/api.mjs';
import { connectCdp } from '../lib/browser.mjs';
import { ensureNativeEdgeCdp, getEdgeProfileDir } from '../lib/native-edge.mjs';
import { runPublishJob } from '../lib/publish-flow.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const profileDir = getEdgeProfileDir(path.join(__dirname, '..', 'auth'));

function waitForEnter(message) {
  return new Promise(resolve => {
    console.log(message);
    process.stdin.resume();
    process.stdin.once('data', () => resolve());
  });
}

const args = parseArgs(process.argv);
console.log('七猫发布脚本启动…');

const config = JSON.parse(await readFile(args.config, 'utf8'));
console.log('正在读取发布载荷…');
const payload = await loadPayload(args);
console.log(`载荷就绪：${payload.novelTitle}，${payload.chapters?.length ?? 0} 章`);

let browser;
let external = true; // CDP / 原生 Edge：不调用 browser.close() 关掉用户浏览器

try {
  let page;

  if (args.cdp) {
    console.log(`连接指定 CDP: ${args.cdp}`);
    ({ browser, page } = await connectCdp(args.cdp));
  } else {
    console.log('七猫会拦截 Playwright 直接启动的浏览器，改用【原生 Edge + CDP】…');
    ({ browser, page } = await ensureNativeEdgeCdp({ profileDir }));
  }

  await runPublishJob(page, config, payload, { dryRun: args.dryRun });
  console.log('全部章节处理完成。');

  if (args.pause) {
    await waitForEnter('\n按 Enter 结束（Edge 窗口可手动关闭）…');
  }
} catch (err) {
  console.error('\n发布失败：', err.message);
  if (/未在七猫首页找到作品|未找到可点击元素|未找到标题输入框/.test(err.message)) {
    console.error('\n提示：请确认七猫 Tab 绑定的书名与首页列表完全一致，或填写 qimaoBookId。');
  }
  await waitForEnter('\n请查看 Edge 页面排查。按 Enter 结束…');
  process.exitCode = 1;
} finally {
  // 仅断开 Playwright 与 CDP 的连接，不关闭用户 Edge
  if (browser) {
    await browser.close().catch(() => {});
  }
}
