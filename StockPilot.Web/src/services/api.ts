import axios from 'axios'
import { useAuthStore } from '@/stores/auth'

// Teach TypeScript about our two custom request options.
declare module 'axios' {
  // eslint-disable-next-line @typescript-eslint/no-unused-vars, @typescript-eslint/no-explicit-any
  export interface AxiosRequestConfig<D = any> {
    /** Session calls (login, refresh, logout): no Bearer header, no refresh-and-retry. */
    skipAuth?: boolean
    /** Set internally so a request is retried at most once. */
    _retried?: boolean
  }
}

// A replaceable hook, so tests can check it without a real page redirect.
export const sessionHooks = {
  onSessionExpired: () => {
    window.location.href = '/login'
  },
}

// '/api' is relative on purpose: the browser sends it to the same origin
// (Vite proxy locally, Render rewrite in production), so the cookie works.
const api = axios.create({ baseURL: '/api' })

api.interceptors.request.use((config) => {
  if (config.skipAuth) return config
  const authStore = useAuthStore()
  if (authStore.token) config.headers.Authorization = `Bearer ${authStore.token}`
  return config
})

api.interceptors.response.use(
  (response) => response,
  async (error) => {
    const config = error.config
    const isExpired = error.response?.status === 401

    if (!isExpired || !config || config.skipAuth || config._retried) {
      return Promise.reject(error)
    }

    config._retried = true
    const authStore = useAuthStore()

    try {
      await authStore.refresh()
    } catch {
      authStore.clearSession()
      sessionHooks.onSessionExpired()
      return Promise.reject(error)
    }

    // The request interceptor runs again and attaches the NEW token.
    return api(config)
  },
)

export default api
