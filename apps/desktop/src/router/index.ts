import { createRouter, createWebHistory } from 'vue-router';
import { useAuthStore } from '../stores/auth';

const router = createRouter({
  history: createWebHistory(),
  routes: [
    {
      path: '/login',
      name: 'login',
      component: () => import('../views/LoginView.vue'),
      meta: { public: true, title: '登录' }
    },
    {
      path: '/',
      name: 'home',
      component: () => import('../views/MainView.vue'),
      meta: { requiresAuth: true, title: '首页' }
    },
    {
      path: '/:pathMatch(.*)*',
      redirect: '/'
    }
  ]
});

router.beforeEach(async (to) => {
  const auth = useAuthStore();

  if (to.meta.title) {
    document.title = `${to.meta.title} · PeaceTalk`;
  }

  if (auth.isBootstrapping) {
    await auth.bootstrap();
  }

  if (to.meta.public) {
    if (auth.isAuthenticated && to.name === 'login') {
      const redirect = typeof to.query.redirect === 'string' ? to.query.redirect : '/';
      return redirect;
    }
    return true;
  }

  if (!auth.isAuthenticated) {
    return { name: 'login', query: { redirect: to.fullPath } };
  }

  if (!auth.user) {
    try {
      await auth.fetchCurrentUser();
    } catch {
      auth.logout();
      return { name: 'login', query: { redirect: to.fullPath } };
    }
  }

  return true;
});

export default router;
