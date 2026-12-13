import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from '@/stores/auth'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/',
      redirect: '/products',
    },
    {
      path: '/login',
      name: 'login',
      component: () => import('@/views/LoginView.vue'),
    },
    {
      path: '/register',
      name: 'register',
      component: () => import('@/views/RegisterView.vue'),
    },
    {
      path: '/products',
      name: 'products',
      component: () => import('@/views/ProductsView.vue'),
      meta: { requiresAuth: true },
    },
    {
      path: '/stores',
      name: 'stores',
      component: () => import('@/views/StoresView.vue'),
      meta: { requiresAuth: true },
    },
    {
      path: '/low-stock',
      name: 'low-stock',
      component: () => import('@/views/LowStockView.vue'),
      meta: { requiresAuth: true },
    },
  ],
})

router.beforeEach(async (to) => {
  const authStore = useAuthStore()

  // On the first navigation this does the silent refresh; later it returns at once.
  await authStore.initialize()

  if (to.meta.requiresAuth && !authStore.token) {
    return { name: 'login' }
  }
})

export default router
