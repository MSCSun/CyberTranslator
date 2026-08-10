import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from '../lib/args.mjs';
import { getEdgeProfileDir, spawnNativeEdge, waitForCdpReady } from '../lib/native-edge.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const authDir = path.join(__dirname, '..', 'auth');
const profileDir = getEdgeProfileDir(authDir);
const baseUrl = 'https://zuozhe.qimao.com/front/index';
const port = Number(process.env.QIMAO_CDP_PORT || 9222);

parseArgs(process.argv);

console.log('将用【原生 Edge】打开七猫（非 Playwright 控制）。');
console.log(`配置目录：${profileDir}`);
console.log(`CDP 端口：${port}（publish 将复用此 Edge，无需重开）`);
console.log('');
console.log('请在 Edge 中登录，确认能看到作品首页。');
console.log('');
console.log('⚠️  登录完成后请【只按 Enter 键】，不要在此输入 publish 命令！');
console.log('    （若输入了整行命令，会被本脚本吞掉，不会执行）');
console.log('');

spawnNativeEdge({ userDataDir: profileDir, url: baseUrl, port, detached: true });

try {
  await waitForCdpReady(`http://127.0.0.1:${port}`, 20000);
} catch {
  console.warn('CDP 端口尚未就绪，请稍候在 Edge 中完成加载…');
}

await new Promise(resolve => {
  process.stdin.setEncoding('utf8');
  process.stdin.resume();
  process.stdin.once('data', () => {
    process.stdin.pause();
    resolve();
  });
});

console.log('');
console.log(`登录配置已保存：${profileDir}`);
console.log('');
console.log('===== 登录脚本已结束。请在下一条命令行执行 publish =====');
console.log('');
console.log('npm run publish -- --payload "C:\\path\\to\\qimao-publish-xxx.json"');
console.log('');

process.exit(0);
