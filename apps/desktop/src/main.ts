import { createApp } from 'vue';
import { createPinia } from 'pinia';
import ElementPlus from 'element-plus';
import zhCn from 'element-plus/es/locale/lang/zh-cn';
import 'element-plus/dist/index.css';
import App from './App.vue';
import router from './router';
import { setUnauthorizedHandler, setRefreshTokenHandler } from './api/http';
import { setHubAccessTokenProvider } from './api/novelHub';
import { setAssistantHubAccessTokenProvider } from './api/assistantHub';
import { useAuthStore } from './stores/auth';
import './styles/theme.css';
import './styles/creative-workspace.css';
import './styles/novel.css';

async function bootstrap() {
  const app = createApp(App);
  const pinia = createPinia();

  app.use(pinia);
  app.use(router);

  const auth = useAuthStore();

  setRefreshTokenHandler(() => auth.refreshAccessToken());
  setHubAccessTokenProvider(() => auth.ensureValidToken());
  setAssistantHubAccessTokenProvider(() => auth.ensureValidToken());

  setUnauthorizedHandler(() => {
    auth.logout();
    if (router.currentRoute.value.name !== 'login') {
      void router.push({
        name: 'login',
        query: { redirect: router.currentRoute.value.fullPath }
      });
    }
  });

  await auth.bootstrap();

  app.use(ElementPlus, {
    locale: zhCn,
    size: 'default'
  });

  app.mount('#app');
}

void bootstrap();
