import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'

vi.mock('@/services/api', () => ({ default: { post: vi.fn() } }))

import api from '@/services/api'
import { useAuthStore } from '../auth'

const post = vi.mocked(api.post)

describe('auth store', () => {
  beforeEach(() => {
    localStorage.clear()
    setActivePinia(createPinia())
    vi.resetAllMocks()
  })

  it('keeps the token in memory after login, not in localStorage', async () => {
    post.mockResolvedValue({ data: { token: 'abc' } })
    const auth = useAuthStore()

    await auth.login({ email: 'a@b.c', password: 'x' })

    expect(auth.token).toBe('abc')
    expect(localStorage.getItem('token')).toBeNull()
    expect(post).toHaveBeenCalledWith(
      '/auth/login',
      { email: 'a@b.c', password: 'x' },
      { skipAuth: true },
    )
  })

  it('removes an old token left in localStorage by previous versions', () => {
    localStorage.setItem('token', 'old')

    const auth = useAuthStore()

    expect(localStorage.getItem('token')).toBeNull()
    expect(auth.token).toBeNull()
  })

  it('logout calls the API and clears the token', async () => {
    post.mockResolvedValue({})
    const auth = useAuthStore()
    auth.token = 'abc'

    await auth.logout()

    expect(post).toHaveBeenCalledWith(
      '/auth/logout',
      null,
      expect.objectContaining({ skipAuth: true }),
    )
    expect(auth.token).toBeNull()
  })

  it('logout still clears the token when the API call fails', async () => {
    post.mockRejectedValue(new Error('offline'))
    const auth = useAuthStore()
    auth.token = 'abc'

    await expect(auth.logout()).resolves.toBeUndefined()

    expect(auth.token).toBeNull()
  })

  it('initialize restores the session from the refresh cookie', async () => {
    post.mockResolvedValue({ data: { token: 'fresh' } })
    const auth = useAuthStore()

    await auth.initialize()

    expect(auth.token).toBe('fresh')
    expect(auth.isReady).toBe(true)
    expect(post).toHaveBeenCalledWith(
      '/auth/refresh',
      null,
      expect.objectContaining({ skipAuth: true }),
    )
  })

  it('initialize leaves the user logged out when there is no valid session', async () => {
    post.mockRejectedValue(new Error('401'))
    const auth = useAuthStore()

    await auth.initialize()

    expect(auth.token).toBeNull()
    expect(auth.isReady).toBe(true)
  })

  it('initialize makes only one request, even when called twice', async () => {
    post.mockResolvedValue({ data: { token: 'fresh' } })
    const auth = useAuthStore()

    await Promise.all([auth.initialize(), auth.initialize()])
    await auth.initialize()

    expect(post).toHaveBeenCalledTimes(1)
  })
})
