import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mount, RouterLinkStub } from '@vue/test-utils'
import { createPinia, type Pinia } from 'pinia'
import { nextTick } from 'vue'
import PrimeVue from 'primevue/config'
import Button from 'primevue/button'
import AlertBell from '../AlertBell.vue'
import api from '@/services/api'
import { useAlertsStore, type LowStockAlert } from '@/stores/alerts'

// The real axios instance is replaced: no network, and we can count how often the bell asks.
vi.mock('@/services/api', () => ({ default: { get: vi.fn() } }))

// PrimeVue's Popover renders through a Teleport and needs a click target; a plain stand-in keeps the test simple.
const PopoverStub = { template: '<div><slot /></div>', methods: { toggle() {}, hide() {} } }

function alert(id: number): LowStockAlert {
  return {
    id,
    productId: id,
    productName: `Product ${id}`,
    sku: `P-${id}`,
    storeId: 1,
    storeName: 'Main',
    storeCode: 'MAIN',
    quantityAtDetection: 2,
    reorderLevelAtDetection: 5,
    createdAt: '2026-12-08T10:00:00Z',
  }
}

function mountBell(pinia: Pinia = createPinia()) {
  return mount(AlertBell, {
    global: {
      plugins: [pinia, PrimeVue],
      stubs: { Popover: PopoverStub, RouterLink: RouterLinkStub },
    },
  })
}

// Moves the fake clock forward and lets the pending promises and the re-render finish.
async function settle(ms = 0) {
  await vi.advanceTimersByTimeAsync(ms)
  await nextTick()
}

const badge = (wrapper: ReturnType<typeof mountBell>) =>
  wrapper.findComponent(Button).props('badge')

describe('AlertBell', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.resetAllMocks()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('shows the number of open alerts as a badge', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: [alert(1), alert(2), alert(3)] } as never)
    const wrapper = mountBell()
    await settle()

    expect(api.get).toHaveBeenCalledWith('/alerts/low-stock')
    expect(badge(wrapper)).toBe('3')
  })

  it('shows no badge when there are no alerts', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: [] } as never)
    const wrapper = mountBell()
    await settle()

    expect(badge(wrapper)).toBeFalsy() // PrimeVue's default for "no badge" is null; undefined or '' would also mean no badge
  })

  it('asks for the alerts again every 60 seconds', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: [] } as never)
    mountBell()
    await settle()
    expect(api.get).toHaveBeenCalledTimes(1)

    await settle(59_000)
    expect(api.get).toHaveBeenCalledTimes(1)

    await settle(1_000)
    expect(api.get).toHaveBeenCalledTimes(2)
  })

  it('stops polling when it is removed from the page', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: [] } as never)
    const wrapper = mountBell()
    await settle()

    wrapper.unmount()
    await settle(180_000)

    expect(api.get).toHaveBeenCalledTimes(1)
  })

  it('forgets the alerts when it is removed, so the next user does not see them', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: [alert(1)] } as never)
    const pinia = createPinia()
    const wrapper = mountBell(pinia)
    await settle()
    expect(useAlertsStore(pinia).items).toHaveLength(1)

    wrapper.unmount()

    expect(useAlertsStore(pinia).items).toEqual([])
  })

  it('keeps the previous alerts when a poll fails', async () => {
    vi.mocked(api.get)
      .mockResolvedValueOnce({ data: [alert(1), alert(2)] } as never)
      .mockRejectedValueOnce(new Error('network'))
    const wrapper = mountBell()
    await settle()
    expect(badge(wrapper)).toBe('2')

    await settle(60_000)

    expect(api.get).toHaveBeenCalledTimes(2)
    expect(badge(wrapper)).toBe('2')
  })

  it('lists the first five alerts and counts the rest', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: [1, 2, 3, 4, 5, 6, 7].map(alert) } as never)
    const wrapper = mountBell()
    await settle()

    expect(wrapper.text()).toContain('Product 5')
    expect(wrapper.text()).not.toContain('Product 6')
    expect(wrapper.text()).toContain('+2 ακόμη')
  })
})
