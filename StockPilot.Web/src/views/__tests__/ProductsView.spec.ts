import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import DataTable from 'primevue/datatable'
import ProductsView from '../ProductsView.vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { fakeToken } from '@/__tests__/helpers'

vi.mock('@/services/api', () => ({
  default: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() },
}))

const { require, push } = vi.hoisted(() => ({ require: vi.fn(), push: vi.fn() }))
vi.mock('primevue/useconfirm', () => ({ useConfirm: () => ({ require }) }))
vi.mock('vue-router', async (orig) => ({
  ...(await orig<typeof import('vue-router')>()),
  useRouter: () => ({ push }),
}))

const product = (id: number) => ({
  id,
  name: `Product ${id}`,
  sku: `SKU-${id}`,
  quantityInStock: 5,
  unitPrice: 9.5,
  createdAt: '2026-01-01T00:00:00Z',
  categoryId: null,
  categoryName: null,
  supplierId: 1,
  supplierName: 'Acme',
  productFamilyId: null,
  productFamilyName: null,
  color: null,
  size: null,
})

// Each call to /products takes the next queued response; the last one repeats.
let productResponses: { total: number }[] = []

function mockApi() {
  let call = 0
  vi.mocked(api.get).mockImplementation((url: string) => {
    if (url === '/products') {
      const r = productResponses[Math.min(call++, productResponses.length - 1)]!
      return Promise.resolve({
        data: [product(1)],
        headers: { 'x-total-count': String(r.total) },
      }) as never
    }
    return Promise.resolve({ data: [] }) as never
  })
}

const productCalls = () => vi.mocked(api.get).mock.calls.filter(([url]) => url === '/products')
const pages = () =>
  productCalls().map(([, config]) => (config as { params: { page: number } }).params.page)

async function mountView(role: 'Admin' | 'User' = 'Admin') {
  const pinia = createPinia()
  setActivePinia(pinia)
  useAuthStore().token = fakeToken(role)
  mockApi()
  const wrapper = mount(ProductsView, {
    global: {
      plugins: [pinia, PrimeVue, ToastService],
      stubs: {
        ProductFormDialog: true,
        ProductStockDialog: true,
        ProductImportDialog: true,
        RouterLink: { template: '<a><slot /></a>' },
      },
    },
  })
  await flushPromises()
  return wrapper
}

describe('ProductsView', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    productResponses = [{ total: 100 }]
  })

  it('shows the create, import, edit and delete actions to an admin', async () => {
    const wrapper = await mountView('Admin')

    expect(wrapper.text()).toContain('Import')
    expect(wrapper.text()).toContain('New product')
    expect(wrapper.find('button[aria-label="Edit"]').exists()).toBe(true)
    expect(wrapper.find('button[aria-label="Delete"]').exists()).toBe(true)
  })

  // The API rejects these for non-admins anyway; the UI must not offer them either.
  it('hides the create, import, edit and delete actions from a non-admin', async () => {
    const wrapper = await mountView('User')

    expect(wrapper.text()).not.toContain('Import')
    expect(wrapper.text()).not.toContain('New product')
    expect(wrapper.find('button[aria-label="Edit"]').exists()).toBe(false)
    expect(wrapper.find('button[aria-label="Delete"]').exists()).toBe(false)
    // Viewing the stock per store stays available to everyone.
    expect(wrapper.find('button[aria-label="Stock per store"]').exists()).toBe(true)
  })

  it('shows prices in euros with the en-GB format', async () => {
    productResponses = [{ total: 1 }]
    const wrapper = await mountView()

    expect(wrapper.text()).toContain('€9.50')
  })

  it('goes back to page 1 when a filter is applied from a later page', async () => {
    const wrapper = await mountView()
    wrapper.findComponent(DataTable).vm.$emit('page', { first: 20, rows: 10, page: 2 })
    await flushPromises()
    expect(pages().at(-1)).toBe(3)

    await wrapper.find('input[placeholder="Search (name/SKU)"]').setValue('shirt')
    await wrapper
      .findAll('button')
      .find((b) => b.text() === 'Filter')!
      .trigger('click')
    await flushPromises()

    const [, config] = productCalls().at(-1)!
    expect((config as { params: object }).params).toMatchObject({ page: 1, search: 'shirt' })
  })

  it('moves back one page after deleting the only product of the last page', async () => {
    const wrapper = await mountView()
    // page 3 load (21 products: page 3 holds one), then the reload after the delete reports 20
    productResponses = [{ total: 21 }, { total: 20 }]
    mockApi()
    wrapper.findComponent(DataTable).vm.$emit('page', { first: 20, rows: 10, page: 2 })
    await flushPromises()
    vi.mocked(api.delete).mockResolvedValue({} as never)

    await wrapper.find('button:has(.pi-trash)').trigger('click')
    await require.mock.calls[0]![0].accept()
    await flushPromises()

    expect(api.delete).toHaveBeenCalledWith('/products/1')
    expect(pages().slice(-2)).toEqual([3, 2])
  })

  // PrimeVue's paginator steps back by itself when the total shrinks, except when it drops to 0;
  // that case is left to the view's own reloadCurrentPage.
  it('returns to page 1 when no products are left after a delete on a later page', async () => {
    const wrapper = await mountView()
    productResponses = [{ total: 11 }, { total: 0 }]
    mockApi()
    wrapper.findComponent(DataTable).vm.$emit('page', { first: 10, rows: 10, page: 1 })
    await flushPromises()
    vi.mocked(api.delete).mockResolvedValue({} as never)

    await wrapper.find('button:has(.pi-trash)').trigger('click')
    await require.mock.calls[0]![0].accept()
    await flushPromises()

    expect(pages().slice(-2)).toEqual([2, 1])
  })
})
