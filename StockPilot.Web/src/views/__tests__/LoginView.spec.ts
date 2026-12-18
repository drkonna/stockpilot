import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import LoginView from '../LoginView.vue'
import api from '@/services/api'

vi.mock('@/services/api', () => ({ default: { post: vi.fn() } }))

const { push } = vi.hoisted(() => ({ push: vi.fn() }))
vi.mock('vue-router', async (orig) => ({
  ...(await orig<typeof import('vue-router')>()),
  useRouter: () => ({ push }),
}))

async function submitForm(email = 'a@b.gr', password = 'secret123') {
  const pinia = createPinia()
  setActivePinia(pinia)
  const wrapper = mount(LoginView, {
    global: { plugins: [pinia, PrimeVue], stubs: { RouterLink: { template: '<a><slot /></a>' } } },
  })
  await wrapper.find('#email').setValue(email)
  await wrapper.find('input[type="password"]').setValue(password)
  await wrapper.find('form').trigger('submit')
  await flushPromises()
  return wrapper
}

describe('LoginView', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('shows an error and does not navigate when the login fails', async () => {
    vi.mocked(api.post).mockRejectedValue(new Error('401'))

    const wrapper = await submitForm()

    expect(wrapper.text()).toContain('Wrong email or password.')
    expect(push).not.toHaveBeenCalled()
  })

  it('logs in with the typed credentials and navigates to the products page', async () => {
    vi.mocked(api.post).mockResolvedValue({ data: { token: 'jwt' } } as never)

    const wrapper = await submitForm('a@b.gr', 'secret123')

    expect(api.post).toHaveBeenCalledWith(
      '/auth/login',
      { email: 'a@b.gr', password: 'secret123' },
      { skipAuth: true },
    )
    expect(push).toHaveBeenCalledWith({ name: 'products' })
    expect(wrapper.text()).not.toContain('Wrong email or password.')
  })
})
