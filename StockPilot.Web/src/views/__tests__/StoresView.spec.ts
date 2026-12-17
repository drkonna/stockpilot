import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import StoresView from '../StoresView.vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { fakeToken, axiosError } from '@/__tests__/helpers'

vi.mock('@/services/api', () => ({
  default: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() },
}))

const { add, require } = vi.hoisted(() => ({ add: vi.fn(), require: vi.fn() }))
vi.mock('primevue/usetoast', () => ({ useToast: () => ({ add }) }))
vi.mock('primevue/useconfirm', () => ({ useConfirm: () => ({ require }) }))

const stores = [
  { id: 1, name: 'Central', code: 'CEN', isCentral: true },
  { id: 2, name: 'North', code: 'NO', isCentral: false },
]

async function mountView(role: 'Admin' | 'User') {
  const pinia = createPinia()
  setActivePinia(pinia)
  useAuthStore().token = fakeToken(role)
  vi.mocked(api.get).mockResolvedValue({ data: stores } as never)
  const wrapper = mount(StoresView, {
    global: {
      plugins: [pinia, PrimeVue, ToastService],
      stubs: { StoreFormDialog: true },
    },
  })
  await flushPromises()
  return wrapper
}

describe('StoresView', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('hides the create button and the actions column for a non-admin', async () => {
    const wrapper = await mountView('User')

    expect(wrapper.text()).toContain('North')
    expect(wrapper.text()).not.toContain('Νέο κατάστημα')
    expect(wrapper.text()).not.toContain('Ενέργειες')
    expect(wrapper.find('.pi-trash').exists()).toBe(false)
    expect(wrapper.find('.pi-pencil').exists()).toBe(false)
  })

  it('disables delete for the central store only', async () => {
    const wrapper = await mountView('Admin')

    expect(wrapper.text()).toContain('Νέο κατάστημα')
    const buttons = wrapper.findAll('button:has(.pi-trash)')
    expect(buttons).toHaveLength(2)
    expect(buttons[0]!.attributes('disabled')).toBeDefined()
    expect(buttons[1]!.attributes('disabled')).toBeUndefined()
  })

  it('shows the backend message in an error toast when delete fails', async () => {
    const wrapper = await mountView('Admin')
    vi.mocked(api.delete).mockRejectedValue(
      axiosError(409, { message: 'Το κατάστημα έχει απόθεμα.' }),
    )

    await wrapper.findAll('button:has(.pi-trash)')[1]!.trigger('click')
    await require.mock.calls[0]![0].accept()

    expect(api.delete).toHaveBeenCalledWith('/stores/2')
    expect(add).toHaveBeenCalledWith(
      expect.objectContaining({
        severity: 'error',
        summary: 'Αποτυχία διαγραφής',
        detail: 'Το κατάστημα έχει απόθεμα.',
      }),
    )
    expect(api.get).toHaveBeenCalledTimes(1)
  })

  it('toasts and reloads the stores after a successful delete', async () => {
    const wrapper = await mountView('Admin')
    vi.mocked(api.delete).mockResolvedValue({} as never)

    await wrapper.findAll('button:has(.pi-trash)')[1]!.trigger('click')
    await require.mock.calls[0]![0].accept()

    expect(add).toHaveBeenCalledWith(
      expect.objectContaining({ severity: 'success', summary: 'Το κατάστημα διαγράφηκε' }),
    )
    expect(api.get).toHaveBeenCalledTimes(2)
    expect(api.get).toHaveBeenLastCalledWith('/stores')
  })
})
