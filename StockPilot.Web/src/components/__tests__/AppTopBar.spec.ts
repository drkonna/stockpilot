import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import PrimeVue from 'primevue/config'
import AppTopBar from '../AppTopBar.vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { fakeToken } from '@/__tests__/helpers'

vi.mock('@/services/api', () => ({ default: { get: vi.fn(), post: vi.fn() } }))

// PrimeVue's Drawer teleports to <body>; this stand-in renders its slots in place while visible.
const DrawerStub = {
  props: ['visible'],
  template:
    '<div v-if="visible" data-test="drawer"><slot name="header" /><slot /><slot name="footer" /></div>',
}

const Page = { template: '<div />' }

async function mountTopBar(role = 'Admin') {
  const pinia = createPinia()
  setActivePinia(pinia)
  useAuthStore().token = fakeToken(role)

  const router = createRouter({
    history: createMemoryHistory(),
    routes: ['products', 'stores', 'low-stock', 'login'].map((name) => ({
      path: `/${name}`,
      name,
      component: Page,
    })),
  })
  await router.push('/products')

  const wrapper = mount(AppTopBar, {
    global: {
      plugins: [pinia, router, PrimeVue],
      stubs: { Drawer: DrawerStub, AlertBell: true },
    },
  })
  return { wrapper, router }
}

const burger = (wrapper: Awaited<ReturnType<typeof mountTopBar>>['wrapper']) =>
  wrapper.find('button[aria-label="Μενού"]')

describe('AppTopBar', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('opens the menu with the burger and lists the three pages', async () => {
    const { wrapper } = await mountTopBar()
    expect(wrapper.find('[data-test="drawer"]').exists()).toBe(false)
    expect(burger(wrapper).attributes('aria-expanded')).toBe('false')

    await burger(wrapper).trigger('click')

    expect(burger(wrapper).attributes('aria-expanded')).toBe('true')
    const links = wrapper.findAll('.menu-link').map((l) => l.text())
    expect(links).toEqual(['Προϊόντα', 'Καταστήματα', 'Χαμηλό απόθεμα'])
  })

  it('marks the current page and closes the menu after navigating', async () => {
    const { wrapper, router } = await mountTopBar()
    await burger(wrapper).trigger('click')
    expect(wrapper.find('.menu-link.active').text()).toBe('Προϊόντα')

    await router.push('/stores')
    await flushPromises()

    expect(wrapper.find('[data-test="drawer"]').exists()).toBe(false)
  })

  it('shows the role in the menu', async () => {
    const admin = await mountTopBar('Admin')
    await burger(admin.wrapper).trigger('click')
    expect(admin.wrapper.text()).toContain('Διαχειριστής')

    const user = await mountTopBar('User')
    await burger(user.wrapper).trigger('click')
    expect(user.wrapper.text()).toContain('Χρήστης')
  })

  it('logs out from the menu and goes to the login page', async () => {
    vi.mocked(api.post).mockResolvedValue({} as never)
    const { wrapper, router } = await mountTopBar()
    await burger(wrapper).trigger('click')

    const logout = wrapper.findAll('button').find((b) => b.text().includes('Αποσύνδεση'))!
    await logout.trigger('click')
    await flushPromises()

    expect(useAuthStore().token).toBeNull()
    expect(api.post).toHaveBeenCalledWith('/auth/logout', null, expect.anything())
    expect(router.currentRoute.value.name).toBe('login')
  })
})
