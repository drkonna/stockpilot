import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { AxiosError, type InternalAxiosRequestConfig } from 'axios'
import api, { sessionHooks } from '../api'
import { useAuthStore } from '@/stores/auth'

// Builds a fake HTTP answer. Non-2xx answers are rejected like real axios does.
function reply(config: InternalAxiosRequestConfig, status: number, data: unknown = {}) {
  const response = { data, status, statusText: '', headers: {}, config }
  if (status >= 200 && status < 300) return Promise.resolve(response)
  return Promise.reject(new AxiosError(`HTTP ${status}`, String(status), config, null, response))
}

let calls: { url?: string; auth?: string }[]

// A fake server: /auth/refresh hands out "new"; other URLs accept only "Bearer new".
function useFakeServer(options: { refreshStatus?: number; alwaysUnauthorized?: boolean } = {}) {
  api.defaults.adapter = async (config) => {
    calls.push({ url: config.url, auth: config.headers.Authorization as string | undefined })
    if (config.url === '/auth/refresh') {
      await new Promise((resolve) => setTimeout(resolve, 10))
      return reply(config, options.refreshStatus ?? 200, { token: 'new' })
    }
    if (options.alwaysUnauthorized) return reply(config, 401)
    return config.headers.Authorization === 'Bearer new'
      ? reply(config, 200, { ok: true })
      : reply(config, 401)
  }
}

const refreshCalls = () => calls.filter((c) => c.url === '/auth/refresh')

describe('api interceptors', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    calls = []
    sessionHooks.onSessionExpired = vi.fn()
    useAuthStore().token = 'old'
  })

  it('retries once with the new token after a 401', async () => {
    useFakeServer()

    const response = await api.get('/products')

    expect(response.data).toEqual({ ok: true })
    expect(calls.map((c) => c.url)).toEqual(['/products', '/auth/refresh', '/products'])
    expect(calls[0]!.auth).toBe('Bearer old')
    expect(calls[2]!.auth).toBe('Bearer new')
  })

  it('runs a single refresh when several requests fail at the same time', async () => {
    useFakeServer()

    await Promise.all([api.get('/a'), api.get('/b'), api.get('/c')])

    expect(refreshCalls()).toHaveLength(1)
  })

  it('does not retry forever when the retry also gets a 401', async () => {
    useFakeServer({ alwaysUnauthorized: true })

    await expect(api.get('/products')).rejects.toMatchObject({ response: { status: 401 } })

    expect(calls.filter((c) => c.url === '/products')).toHaveLength(2)
    expect(refreshCalls()).toHaveLength(1)
    expect(sessionHooks.onSessionExpired).not.toHaveBeenCalled()
  })

  it('clears the session and calls the hook when the refresh fails', async () => {
    useFakeServer({ refreshStatus: 401 })
    const auth = useAuthStore()

    await expect(api.get('/products')).rejects.toBeTruthy()

    expect(auth.token).toBeNull()
    expect(sessionHooks.onSessionExpired).toHaveBeenCalledTimes(1)
    expect(refreshCalls()).toHaveLength(1)
  })

  it('never refreshes for session calls such as a wrong-password login', async () => {
    useFakeServer({ alwaysUnauthorized: true })

    await expect(api.post('/auth/login', {}, { skipAuth: true })).rejects.toBeTruthy()

    expect(calls).toHaveLength(1)
    expect(calls[0]!.auth).toBeUndefined()
    expect(sessionHooks.onSessionExpired).not.toHaveBeenCalled()
  })
})
