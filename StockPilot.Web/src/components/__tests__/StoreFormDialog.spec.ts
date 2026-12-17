import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import Button from 'primevue/button'
import StoreFormDialog from '../StoreFormDialog.vue'
import api from '@/services/api'
import type { Store } from '@/stores/stores'
import { DialogStub, axiosError } from '@/__tests__/helpers'

vi.mock('@/services/api', () => ({ default: { get: vi.fn(), post: vi.fn(), put: vi.fn() } }))

const { add } = vi.hoisted(() => ({ add: vi.fn() }))
vi.mock('primevue/usetoast', () => ({ useToast: () => ({ add }) }))

async function openDialog(store: Store | null = null) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const wrapper = mount(StoreFormDialog, {
    props: { visible: false, store },
    global: { plugins: [pinia, PrimeVue, ToastService], stubs: { Dialog: DialogStub } },
  })
  await wrapper.setProps({ visible: true })
  return wrapper
}

type Wrapper = Awaited<ReturnType<typeof openDialog>>

const saveButton = (wrapper: Wrapper) =>
  wrapper.findAllComponents(Button).find((b) => b.props('label') === 'Αποθήκευση')!

async function fill(wrapper: Wrapper, name: string, code: string) {
  await wrapper.find('#store-name').setValue(name)
  await wrapper.find('#store-code').setValue(code)
}

describe('StoreFormDialog', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('enables save only when name and code have at least 2 characters after trimming', async () => {
    const wrapper = await openDialog()
    expect(saveButton(wrapper).attributes('disabled')).toBeDefined()

    await fill(wrapper, ' a ', 'NO')
    expect(saveButton(wrapper).attributes('disabled')).toBeDefined()

    await fill(wrapper, 'North', ' b ')
    expect(saveButton(wrapper).attributes('disabled')).toBeDefined()

    await fill(wrapper, 'North', 'NO')
    expect(saveButton(wrapper).attributes('disabled')).toBeUndefined()
  })

  it('creates a store with trimmed values, toasts and closes', async () => {
    const wrapper = await openDialog()
    vi.mocked(api.post).mockResolvedValue({ data: {} } as never)
    await fill(wrapper, '  North  ', ' no ')

    await saveButton(wrapper).trigger('click')
    await flushPromises()

    expect(api.post).toHaveBeenCalledWith('/stores', { name: 'North', code: 'no' })
    expect(add).toHaveBeenCalledWith(
      expect.objectContaining({ severity: 'success', summary: 'Το κατάστημα δημιουργήθηκε' }),
    )
    expect(wrapper.emitted('saved')).toHaveLength(1)
    expect(wrapper.emitted('update:visible')).toEqual([[false]])
  })

  it('prefills from the store prop and updates it with a PUT', async () => {
    const wrapper = await openDialog({ id: 5, name: 'Main', code: 'MAIN', isCentral: true })
    vi.mocked(api.put).mockResolvedValue({ data: {} } as never)

    expect((wrapper.find('#store-name').element as HTMLInputElement).value).toBe('Main')
    expect((wrapper.find('#store-code').element as HTMLInputElement).value).toBe('MAIN')

    await wrapper.find('#store-name').setValue('Main Hub')
    await saveButton(wrapper).trigger('click')
    await flushPromises()

    expect(api.put).toHaveBeenCalledWith('/stores/5', { name: 'Main Hub', code: 'MAIN' })
    expect(api.post).not.toHaveBeenCalled()
    expect(add).toHaveBeenCalledWith(
      expect.objectContaining({ severity: 'success', summary: 'Το κατάστημα ενημερώθηκε' }),
    )
    expect(wrapper.emitted('saved')).toHaveLength(1)
  })

  it('shows an error toast with the backend message and stays open when saving fails', async () => {
    const wrapper = await openDialog()
    vi.mocked(api.post).mockRejectedValue(
      axiosError(409, { message: 'Υπάρχει ήδη κατάστημα με αυτόν τον κωδικό.' }),
    )
    await fill(wrapper, 'North', 'NO')

    await saveButton(wrapper).trigger('click')
    await flushPromises()

    expect(add).toHaveBeenCalledWith(
      expect.objectContaining({
        severity: 'error',
        summary: 'Αποτυχία αποθήκευσης',
        detail: 'Υπάρχει ήδη κατάστημα με αυτόν τον κωδικό.',
      }),
    )
    expect(wrapper.emitted('saved')).toBeUndefined()
    expect(wrapper.emitted('update:visible')).toBeUndefined()
  })
})
