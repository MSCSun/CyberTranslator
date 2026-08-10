import { defineConfig } from 'vite';
import vue from '@vitejs/plugin-vue';

const apiProxy = {
  '/api': {
    target: 'http://127.0.0.1:5226',
    changeOrigin: true
  },
  '/hubs': {
    target: 'http://127.0.0.1:5226',
    changeOrigin: true,
    ws: true
  }
} as const;

export default defineConfig({
  plugins: [vue()],
  optimizeDeps: {
    include: ['simple-mind-map']
  },
  server: {
    host: '127.0.0.1',
    port: 5173,
    strictPort: true,
    proxy: { ...apiProxy }
  },
  // cpolar / 生产预览：同源代理 API + SignalR
  preview: {
    host: '127.0.0.1',
    port: 4173,
    strictPort: true,
    proxy: { ...apiProxy }
  }
});
