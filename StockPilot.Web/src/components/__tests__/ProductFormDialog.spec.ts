import { beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import Button from 'primevue/button'
import Select from 'primevue/select'
import ProductFormDialog from '../ProductFormDialog.vue'
import api from '@/services/api'
import type { Product } from '@/stores/products'
import { useLookupsStore } from '@/stores/lookups'
import { DialogStub, axiosError } from '@/__tests__/helpers'

vi.mock('@/services/api', () => ({ default: { get: vi.fn(), post: vi.fn(), put: vi.fn() } }))

function product(overrides: Partial<Product> = {}): Product {
  return {
    id: 9,
    name: 'Coffee',
    sku: 'C-1',
    quantityInStock: 12,
    unitPrice: 4.5,
    createdAt: '2026-01-01T00:00:00Z',
    categoryId: 2,
    categoryName: 'Drinks',
    supplierId: 3,
    supplierName: 'Acme',
    productFamilyId: null,
    productFamilyName: null,
    color: null,
    size: null,
    ...overrides,
  }
}

async function openDialog(item: Product | null = null) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const lookups = useLookupsStore()
  lookups.suppliers = [{ id: 3, name: 'Acme' }]
  lookups.categories = [{ id: 2, name: 'Drinks' }]
  lookups.productFamilies = []

  const wrapper = mount(ProductFormDialog, {
    props: { visible: false, product: item },
    global: { plugins: [pinia, PrimeVue, ToastService], stubs: { Dialog: DialogStub } },
  })
  await wrapper.setProps({ visible: true })
  return wrapper
}

type Wrapper = Awaited<ReturnType<typeof openDialog>>

const saveButton = (wrapper: Wrapper) =>
  wrapper.findAllComponents(Button).find((b) => b.props('label') === 'Save')!

const inputValue = (wrapper: Wrapper, selector: string) =>
  (wrapper.find(selector).element as HTMLInputElement).value

async function save(wrapper: Wrapper) {
  await saveButton(wrapper).trigger('click')
  await flushPromises()
}

// The first Select in the form is the supplier.
const chooseSupplier = (wrapper: Wrapper, id: number) =>
  wrapper.findAllComponents(Select)[0]!.vm.$emit('update:modelValue', id)

describe('ProductFormDialog', () => {
  // jsdom has no matchMedia, which PrimeVue's Select calls when it mounts.
  beforeAll(() => {
    window.matchMedia ??= (() => ({
      matches: false,
      addEventListener: () => {},
      removeEventListener: () => {},
    })) as never
  })

  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('asks for a supplier in create mode and calls no API without one', async () => {
    const wrapper = await openDialog()
    await wrapper.find('#name').setValue('Tea')
    await wrapper.find('#sku').setValue('T-1')

    await save(wrapper)

    expect(wrapper.text()).toContain('Select a supplier.')
    expect(api.post).not.toHaveBeenCalled()
    expect(api.put).not.toHaveBeenCalled()
    expect(wrapper.emitted('saved')).toBeUndefined()
  })

  it('prefills from the product prop and updates it with a PUT', async () => {
    const wrapper = await openDialog(product())
    vi.mocked(api.put).mockResolvedValue({ data: {} } as never)

    expect(inputValue(wrapper, '#name')).toBe('Coffee')
    expect(inputValue(wrapper, '#sku')).toBe('C-1')

    await save(wrapper)

    expect(api.put).toHaveBeenCalledWith('/products/9', {
      name: 'Coffee',
      sku: 'C-1',
      quantityInStock: 12,
      unitPrice: 4.5,
      categoryId: 2,
      supplierId: 3,
      productFamilyId: null,
      color: null,
      size: null,
    })
    expect(api.post).not.toHaveBeenCalled()
    expect(wrapper.emitted('saved')).toHaveLength(1)
    expect(wrapper.emitted('update:visible')).toEqual([[false]])
  })

  it('creates a product with a POST once a supplier is chosen', async () => {
    const wrapper = await openDialog()
    vi.mocked(api.post).mockResolvedValue({ data: {} } as never)
    await wrapper.find('#name').setValue('Tea')
    await wrapper.find('#sku').setValue('T-1')
    chooseSupplier(wrapper, 3)
    await flushPromises()

    await save(wrapper)

    expect(api.post).toHaveBeenCalledWith('/products', {
      name: 'Tea',
      sku: 'T-1',
      quantityInStock: 0,
      unitPrice: 0,
      categoryId: null,
      supplierId: 3,
      productFamilyId: null,
      color: null,
      size: null,
    })
    expect(wrapper.emitted('saved')).toHaveLength(1)
    expect(wrapper.emitted('update:visible')).toEqual([[false]])
  })

  it('sends blank color and size as null and trims the others', async () => {
    const wrapper = await openDialog(product())
    vi.mocked(api.put).mockResolvedValue({ data: {} } as never)

    await wrapper.find('#color').setValue('   ')
    await wrapper.find('#size').setValue('')
    await save(wrapper)
    expect(api.put).toHaveBeenLastCalledWith(
      '/products/9',
      expect.objectContaining({ color: null, size: null }),
    )

    await wrapper.find('#color').setValue('  red ')
    await wrapper.find('#size').setValue(' XL  ')
    await save(wrapper)
    expect(api.put).toHaveBeenLastCalledWith(
      '/products/9',
      expect.objectContaining({ color: 'red', size: 'XL' }),
    )
  })

  it('shows the backend message and stays open when the save fails', async () => {
    const wrapper = await openDialog(product())
    vi.mocked(api.put).mockRejectedValue(
      axiosError(409, { message: 'A product with this SKU already exists.' }),
    )

    await save(wrapper)

    expect(wrapper.text()).toContain('A product with this SKU already exists.')
    expect(wrapper.emitted('saved')).toBeUndefined()
    expect(wrapper.emitted('update:visible')).toBeUndefined()
  })

  it('clears the form when reopened in create mode after edit mode', async () => {
    const wrapper = await openDialog(product({ color: 'red' }))
    expect(inputValue(wrapper, '#name')).toBe('Coffee')

    await wrapper.setProps({ visible: false })
    await wrapper.setProps({ product: null })
    await wrapper.setProps({ visible: true })

    expect(inputValue(wrapper, '#name')).toBe('')
    expect(inputValue(wrapper, '#sku')).toBe('')
    expect(inputValue(wrapper, '#color')).toBe('')

    // The supplier was cleared too, so saving is refused.
    await save(wrapper)
    expect(wrapper.text()).toContain('Select a supplier.')
    expect(api.post).not.toHaveBeenCalled()
  })
})
