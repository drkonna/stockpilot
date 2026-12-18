import { defineStore } from 'pinia'
import { ref, computed } from 'vue'
import api from '@/services/api'

interface LoginPayload {
  email: string
  password: string
}

export const useAuthStore = defineStore('auth', () => {
  // The access token lives in memory only. A page reload loses it on purpose;
  // initialize() gets a new one from the refresh cookie.
  const token = ref<string | null>(null)
  const isReady = ref(false)

  // One-time cleanup: older versions saved the token in localStorage.
  localStorage.removeItem('token')

  async function login(payload: LoginPayload) {
    const { data } = await api.post('/auth/login', payload, { skipAuth: true })
    token.value = data.token
  }

  // Single-flight: if 5 requests get a 401 at the same time, they all wait
  // for the SAME refresh call. Refresh tokens are single-use, so a second
  // parallel call would look like token reuse.
  let refreshPromise: Promise<void> | null = null
  function refresh(): Promise<void> {
    refreshPromise ??= api
      .post('/auth/refresh', null, { skipAuth: true })
      .then(({ data }) => {
        token.value = data.token
      })
      .finally(() => {
        refreshPromise = null
      })
    return refreshPromise
  }

  // Runs once at startup (memoized). If the cookie is valid we are logged in,
  // if not we stay logged out. Either way the app is "ready" afterwards.
  let initPromise: Promise<void> | null = null
  function initialize(): Promise<void> {
    initPromise ??= refresh()
      .catch(() => {
        // No valid session: the user simply stays logged out.
      })
      .finally(() => {
        isReady.value = true
      })
    return initPromise
  }

  function parseRole(jwt: string | null): string | null {
    if (!jwt) return null
    try {
      const payload = JSON.parse(atob(jwt.split('.')[1]!.replace(/-/g, '+').replace(/_/g, '/')))
      return (
        payload.role ??
        payload['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'] ??
        null
      )
    } catch {
      return null
    }
  }

  const role = computed(() => parseRole(token.value))
  const isAdmin = computed(() => role.value === 'Admin')

  function clearSession() {
    token.value = null
  }

  // Local logout first (instant), then tell the API (best effort).
  async function logout() {
    clearSession()
    try {
      await api.post('/auth/logout', null, { skipAuth: true, timeout: 5000 })
    } catch {
      // Offline or API down: the user is already logged out locally.
    }
  }

  async function register(payload: LoginPayload) {
    await api.post('/auth/register', payload, { skipAuth: true })
  }

  return {
    token,
    isReady,
    login,
    register,
    refresh,
    initialize,
    logout,
    clearSession,
    role,
    isAdmin,
  }
})
