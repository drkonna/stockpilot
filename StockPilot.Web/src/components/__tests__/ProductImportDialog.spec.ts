import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import Button from 'primevue/button'
import ProductImportDialog from '../ProductImportDialog.vue'
import api from '@/services/api'
import type { ImportResult } from '@/stores/products'
import { DialogStub, axiosError } from '@/__tests__/helpers'

vi.mock('@/services/api', () => ({ default: { get: vi.fn(), post: vi.fn(), put: vi.fn() } }))

const { add } = vi.hoisted(() => ({ add: vi.fn() }))
vi.mock('primevue/usetoast', () => ({ useToast: () => ({ add }) }))

function importResult(overrides: Partial<ImportResult> = {}): ImportResult {
  return { dryRun: false, added: 3, updated: 2, failed: 0, errors: [], ...overrides }
}

async function openDialog() {
  const pinia = createPinia()
  setActivePinia(pinia)
  const wrapper = mount(ProductImportDialog, {
    props: { visible: false },
    global: { plugins: [pinia, PrimeVue, ToastService], stubs: { Dialog: DialogStub } },
  })
  await wrapper.setProps({ visible: true })
  return wrapper
}

type Wrapper = Awaited<ReturnType<typeof openDialog>>

const button = (wrapper: Wrapper, label: string) =>
  wrapper.findAllComponents(Button).find((b) => b.props('label') === label)!

const isDisabled = (wrapper: Wrapper, label: string) =>
  button(wrapper, label).attributes('disabled') !== undefined

async function selectFile(wrapper: Wrapper, name = 'MAIN_141026.csv') {
  const input = wrapper.find('input[type="file"]')
  const file = new File(['Sku,Name'], name)
  Object.defineProperty(input.element, 'files', { value: [file], configurable: true })
  await input.trigger('change')
  return file
}

describe('ProductImportDialog', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('keeps Preview and Import disabled until a file is selected', async () => {
    const wrapper = await openDialog()
    expect(isDisabled(wrapper, 'Preview')).toBe(true)
    expect(isDisabled(wrapper, 'Import')).toBe(true)

    await selectFile(wrapper)

    expect(isDisabled(wrapper, 'Preview')).toBe(false)
    expect(isDisabled(wrapper, 'Import')).toBe(false)
  })

  it('previews with dryRun true, shows the stats and keeps Import enabled', async () => {
    const wrapper = await openDialog()
    vi.mocked(api.post).mockResolvedValue({
      data: importResult({ dryRun: true, added: 7, updated: 4, failed: 1 }),
    } as never)
    const file = await selectFile(wrapper)

    await button(wrapper, 'Preview').trigger('click')
    await flushPromises()

    expect(api.post).toHaveBeenCalledWith('/products/import', expect.any(FormData), {
      params: { dryRun: true },
    })
    const form = vi.mocked(api.post).mock.calls[0]![1] as FormData
    expect((form.get('file') as File).name).toBe(file.name)
    expect(wrapper.text()).toContain('Preview: nothing has been saved.')
    expect(wrapper.text()).toContain('7')
    expect(wrapper.text()).toContain('Added')
    expect(isDisabled(wrapper, 'Import')).toBe(false)
    expect(wrapper.emitted('imported')).toBeUndefined()
    expect(add).not.toHaveBeenCalled()
  })

  it('imports with dryRun false, toasts, emits imported and blocks a second import of the same file', async () => {
    const wrapper = await openDialog()
    vi.mocked(api.post).mockResolvedValue({ data: importResult() } as never)
    await selectFile(wrapper)

    await button(wrapper, 'Import').trigger('click')
    await flushPromises()

    expect(api.post).toHaveBeenCalledWith('/products/import', expect.any(FormData), {
      params: { dryRun: false },
    })
    expect(add).toHaveBeenCalledWith(
      expect.objectContaining({ severity: 'success', summary: 'Import completed' }),
    )
    expect(wrapper.emitted('imported')).toHaveLength(1)
    expect(wrapper.text()).not.toContain('Preview: nothing')
    expect(isDisabled(wrapper, 'Import')).toBe(true)
    expect(isDisabled(wrapper, 'Preview')).toBe(false)
  })

  it('enables Import again when another file is selected after an import', async () => {
    const wrapper = await openDialog()
    vi.mocked(api.post).mockResolvedValue({ data: importResult() } as never)
    await selectFile(wrapper)
    await button(wrapper, 'Import').trigger('click')
    await flushPromises()
    expect(isDisabled(wrapper, 'Import')).toBe(true)

    await selectFile(wrapper, 'SHOP_151026.csv')

    expect(isDisabled(wrapper, 'Import')).toBe(false)
    expect(wrapper.text()).toContain('SHOP_151026.csv')
  })

  it('shows the backend message and no stats when the file is rejected', async () => {
    const wrapper = await openDialog()
    vi.mocked(api.post).mockRejectedValue(
      axiosError(400, { message: 'Unknown store in the file name.' }),
    )
    await selectFile(wrapper)

    await button(wrapper, 'Import').trigger('click')
    await flushPromises()

    expect(wrapper.text()).toContain('Unknown store in the file name.')
    expect(wrapper.text()).not.toContain('Added')
    expect(wrapper.emitted('imported')).toBeUndefined()
    expect(add).not.toHaveBeenCalled()
  })

  it('clears the file name, result and error when the dialog is reopened', async () => {
    const wrapper = await openDialog()
    vi.mocked(api.post).mockResolvedValueOnce({ data: importResult({ dryRun: true }) } as never)
    await selectFile(wrapper)
    await button(wrapper, 'Preview').trigger('click')
    await flushPromises()
    expect(wrapper.text()).toContain('Added')

    await wrapper.setProps({ visible: false })
    await wrapper.setProps({ visible: true })

    expect(wrapper.text()).not.toContain('MAIN_141026.csv')
    expect(wrapper.text()).not.toContain('Added')
    expect(isDisabled(wrapper, 'Import')).toBe(true)

    vi.mocked(api.post).mockRejectedValueOnce(axiosError(400, { message: 'Bad file.' }))
    await selectFile(wrapper)
    await button(wrapper, 'Import').trigger('click')
    await flushPromises()
    expect(wrapper.text()).toContain('Bad file.')

    await wrapper.setProps({ visible: false })
    await wrapper.setProps({ visible: true })
    expect(wrapper.text()).not.toContain('Bad file.')
  })

  it('lists the row errors when some rows failed', async () => {
    const wrapper = await openDialog()
    vi.mocked(api.post).mockResolvedValue({
      data: importResult({
        failed: 1,
        errors: [{ row: 4, sku: 'BAD-1', message: 'Wrong price.' }],
      }),
    } as never)
    await selectFile(wrapper)

    await button(wrapper, 'Import').trigger('click')
    await flushPromises()

    expect(wrapper.text()).toContain('Errors by row')
    expect(wrapper.text()).toContain('BAD-1')
    expect(wrapper.text()).toContain('Wrong price.')
  })
})
