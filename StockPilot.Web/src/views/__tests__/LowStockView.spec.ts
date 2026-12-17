import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import Tag from 'primevue/tag'
import { AxiosError } from 'axios'
import LowStockView from '../LowStockView.vue'
import api from '@/services/api'

vi.mock('@/services/api', () => ({ default: { get: vi.fn() } }))

const { add } = vi.hoisted(() => ({ add: vi.fn() }))
vi.mock('primevue/usetoast', () => ({ useToast: () => ({ add }) }))

const item = (productId: number, quantity: number) => ({
  productId,
  productName: `Product ${productId}`,
  sku: `SKU-${productId}`,
  storeId: 1,
  storeName: 'North',
  storeCode: 'NO',
  quantity,
  reorderLevel: 5,
})

async function mountView() {
  const pinia = createPinia()
  setActivePinia(pinia)
  const wrapper = mount(LowStockView, { global: { plugins: [pinia, PrimeVue, ToastService] } })
  await flushPromises()
  return wrapper
}

describe('LowStockView', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('tags quantity 0 as sold out and a positive quantity as low', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: [item(1, 0), item(2, 3)] } as never)

    const wrapper = await mountView()

    expect(api.get).toHaveBeenCalledWith('/stock/low')
    const tags = wrapper.findAllComponents(Tag).map((t) => t.props('value'))
    expect(tags).toEqual(['Εξαντλήθηκε', 'Χαμηλό'])
  })

  it('shows an error toast when loading fails', async () => {
    vi.mocked(api.get).mockRejectedValue(
      new AxiosError('x', 'ERR', undefined, undefined, {
        status: 403,
        data: undefined,
        statusText: '',
        headers: {},
        config: {},
      } as never),
    )

    await mountView()

    expect(add).toHaveBeenCalledWith(
      expect.objectContaining({
        severity: 'error',
        summary: 'Αποτυχία φόρτωσης',
        detail: 'Δεν έχεις δικαίωμα για αυτή την ενέργεια.',
      }),
    )
  })
})
