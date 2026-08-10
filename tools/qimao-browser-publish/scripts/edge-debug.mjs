import path from 'node:path';
import { getEdgeProfileDir, spawnNativeEdge } from '../lib/native-edge.mjs';

const PORT = Number(process.env.QIMAO_CDP_PORT || 9222);
const CDP_URL = `http://127.0.0.1:${PORT}`;
const profileDir = getEdgeProfileDir(path.join(process.cwd(), 'auth'));

console.log('正在启动原生 Edge（远程调试）…');
console.log(`  端口：${PORT}`);
console.log(`  配置：${profileDir}`);
console.log('');
console.log('请在此 Edge 登录七猫，另开终端执行：');
console.log(`  npm run publish -- --cdp ${CDP_URL} --payload "<json路径>"`);
console.log('');
console.log('或直接使用（会自动连 CDP）：npm run publish -- --payload "<json>"');
console.log('保持本窗口运行。Ctrl+C 结束。');

spawnNativeEdge({
  userDataDir: profileDir,
  url: 'https://zuozhe.qimao.com/front/index',
  port: PORT,
  detached: false
});
