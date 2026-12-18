import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import RegisterView from '../RegisterView.vue'
import api from '@/services/api'
import { axiosError } from '@/__tests__/helpers'

vi.mock('@/services/api', () => ({ default: { post: vi.fn() } }))

const { push } = vi.hoisted(() => ({ push: vi.fn() }))
vi.mock('vue-router', async (orig) => ({
  ...(await orig<typeof import('vue-router')>()),
  useRouter: () => ({ push }),
}))

async function submitForm() {
  const pinia = createPinia()
  setActivePinia(pinia)
  const wrapper = mount(RegisterView, {
    global: { plugins: [pinia, PrimeVue], stubs: { RouterLink: { template: '<a><slot /></a>' } } },
  })
  await wrapper.find('#email').setValue('a@b.gr')
  await wrapper.find('input[type="password"]').setValue('secret123')
  await wrapper.find('form').trigger('submit')
  await flushPromises()
  return wrapper
}

describe('RegisterView', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('shows the backend message when registration fails with one', async () => {
    vi.mocked(api.post).mockRejectedValue(
      axiosError(409, { message: 'This email is already in use.' }),
    )

    const wrapper = await submitForm()

    expect(wrapper.text()).toContain('This email is already in use.')
    expect(push).not.toHaveBeenCalled()
  })

  it('shows a generic message when the error is not an API error', async () => {
    vi.mocked(api.post).mockRejectedValue(new Error('network'))

    const wrapper = await submitForm()

    expect(wrapper.text()).toContain('Something went wrong while signing up.')
    expect(push).not.toHaveBeenCalled()
  })

  it('registers, then logs in with the same credentials, then navigates', async () => {
    vi.mocked(api.post).mockResolvedValue({ data: { token: 'jwt' } } as never)

    await submitForm()

    const body = { email: 'a@b.gr', password: 'secret123' }
    expect(vi.mocked(api.post).mock.calls).toEqual([
      ['/auth/register', body, { skipAuth: true }],
      ['/auth/login', body, { skipAuth: true }],
    ])
    expect(push).toHaveBeenCalledWith({ name: 'products' })
  })
})
