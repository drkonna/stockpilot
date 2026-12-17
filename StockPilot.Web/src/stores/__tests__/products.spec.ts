import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'

vi.mock('@/services/api', () => ({ default: { get: vi.fn(), put: vi.fn(), post: vi.fn() } }))

import api from '@/services/api'
import { useProductsStore, type Product } from '../products'

const product = (id: number) => ({ id, name: `P${id}` }) as Product

// A request whose response we release by hand, to control the order of arrival.
function deferred() {
  let resolve!: (value: unknown) => void
  const promise = new Promise((r) => (resolve = r))
  return { promise, resolve }
}

describe('products store', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    vi.resetAllMocks()
  })

  it('stores the products and the total from the x-total-count header', async () => {
    vi.mocked(api.get).mockResolvedValue({
      data: [product(1), product(2)],
      headers: { 'x-total-count': '42' },
    } as never)
    const store = useProductsStore()

    await store.fetchProducts()

    expect(store.products).toHaveLength(2)
    expect(store.totalCount).toBe(42)
    expect(store.loading).toBe(false)
  })

  it('falls back to the number of items when the header is missing', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: [product(1), product(2)], headers: {} } as never)
    const store = useProductsStore()

    await store.fetchProducts()

    expect(store.totalCount).toBe(2)
  })

  it('passes the query through as request params', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: [], headers: {} } as never)
    const query = { page: 2, pageSize: 10, search: 'cof' }

    await useProductsStore().fetchProducts(query)

    expect(api.get).toHaveBeenCalledWith('/products', { params: query })
  })

  it('ignores a slow older response that arrives after a newer one', async () => {
    const a = deferred()
    const b = deferred()
    vi.mocked(api.get)
      .mockReturnValueOnce(a.promise as never)
      .mockReturnValueOnce(b.promise as never)
    const store = useProductsStore()

    const first = store.fetchProducts({ page: 1 })
    const second = store.fetchProducts({ page: 2 })
    b.resolve({ data: [product(2)], headers: { 'x-total-count': '20' } })
    await second
    a.resolve({ data: [product(1)], headers: { 'x-total-count': '10' } })
    await first

    expect(store.products).toEqual([product(2)])
    expect(store.totalCount).toBe(20)
  })

  it('keeps loading true until the newest request finishes', async () => {
    const a = deferred()
    const b = deferred()
    vi.mocked(api.get)
      .mockReturnValueOnce(a.promise as never)
      .mockReturnValueOnce(b.promise as never)
    const store = useProductsStore()

    const first = store.fetchProducts()
    const second = store.fetchProducts()
    a.resolve({ data: [product(1)], headers: {} })
    await first

    expect(store.loading).toBe(true)
    expect(store.products).toEqual([])

    b.resolve({ data: [product(2)], headers: {} })
    await second

    expect(store.loading).toBe(false)
  })

  it('posts the file under the "file" key with the dryRun param and returns the result', async () => {
    const result = { dryRun: true, added: 1, updated: 0, failed: 0, errors: [] }
    vi.mocked(api.post).mockResolvedValue({ data: result } as never)
    const file = new File(['a,b'], 'products.csv', { type: 'text/csv' })

    const returned = await useProductsStore().importProducts(file, true)

    const [url, form, config] = vi.mocked(api.post).mock.calls[0]!
    expect(url).toBe('/products/import')
    expect((form as FormData).get('file')).toBe(file)
    expect(config).toEqual({ params: { dryRun: true } })
    expect(returned).toEqual(result)
  })

  it('puts the quantity and reorder level of one store', async () => {
    vi.mocked(api.put).mockResolvedValue({ data: { storeId: 3 } } as never)

    const returned = await useProductsStore().setStoreStock(1, 3, 8, null)

    expect(api.put).toHaveBeenCalledWith('/products/1/stock/3', { quantity: 8, reorderLevel: null })
    expect(returned).toEqual({ storeId: 3 })
  })
})
