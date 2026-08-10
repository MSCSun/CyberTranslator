const DEFAULT_API_BASE = 'http://localhost:5226';

/**
 * API 根地址。
 * - 未设置环境变量：开发默认直连本机 API
 * - VITE_API_BASE_URL=""（空字符串）：同源相对路径，配合 Vite 代理或 cpolar 入口
 * - VITE_API_BASE_URL="https://xxx"：绝对地址（前后端分离域名时）
 */
export function getApiBaseUrl(): string {
  const raw = import.meta.env.VITE_API_BASE_URL;
  if (raw !== undefined) {
    return String(raw).trim().replace(/\/$/, '');
  }
  return DEFAULT_API_BASE;
}

export function getHubUrl(path: string): string {
  const normalized = path.startsWith('/') ? path : `/${path}`;
  return `${getApiBaseUrl()}${normalized}`;
}
