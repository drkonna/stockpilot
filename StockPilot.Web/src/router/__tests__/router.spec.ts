import { beforeEach, describe, expect, it, vi } from 'vitest'
import { reactive } from 'vue'

// Views import PrimeVue components; the guard is what is under test, so plain stand-ins are enough.
for (const view of ['Login', 'Register', 'Products', 'Stores', 'LowStock']) {
  vi.doMock(`/src/views/${view}View.vue`, () => ({ default: { template: '<div/>' } }))
}

const auth = reactive<{ token: string | null; initialize: ReturnType<typeof vi.fn> }>({
  token: null,
  initialize: vi.fn(),
})
vi.mock('@/stores/auth', () => ({ useAuthStore: () => auth }))

import router from '../index'

describe('router guard', () => {
  beforeEach(async () => {
    auth.token = null
    auth.initialize = vi.fn().mockResolvedValue(undefined)
    await router.push('/login')
  })

  it.each(['/products', '/stores', '/low-stock'])(
    'redirects %s to the login page when there is no token',
    async (path) => {
      await router.push(path)

      expect(router.currentRoute.value.name).toBe('login')
    },
  )

  it('lets a signed-in user reach a protected page', async () => {
    auth.token = 'abc'

    await router.push('/products')

    expect(router.currentRoute.value.name).toBe('products')
  })

  it.each(['/login', '/register'])('allows %s without a token', async (path) => {
    await router.push('/stores') // leave /login first so the push is a real navigation
    await router.push(path)

    expect(router.currentRoute.value.path).toBe(path)
  })

  it('waits for initialize() before checking the token', async () => {
    // Simulates the silent refresh: the token only appears once initialize() resolves.
    auth.initialize = vi.fn(async () => {
      await Promise.resolve()
      auth.token = 'refreshed'
    })

    await router.push('/products')

    expect(auth.initialize).toHaveBeenCalled()
    expect(router.currentRoute.value.name).toBe('products')
  })
})
