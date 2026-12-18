import { describe, expect, it } from 'vitest'
import { getApiErrorMessage } from '../apiError'
import { axiosError } from '@/__tests__/helpers'

describe('getApiErrorMessage', () => {
  it('returns the message sent by the API', () => {
    expect(getApiErrorMessage(axiosError(409, { message: 'SKU exists' }))).toBe('SKU exists')
  })

  it('prefers the API message over the 403 text', () => {
    expect(getApiErrorMessage(axiosError(403, { message: 'Not yours' }))).toBe('Not yours')
  })

  it('flattens validation errors and joins them with spaces', () => {
    const error = axiosError(400, { errors: { Name: ['a'], Sku: ['b', 'c'] } })
    expect(getApiErrorMessage(error)).toBe('a b c')
  })

  it('explains a 403 without a body', () => {
    expect(getApiErrorMessage(axiosError(403))).toBe('You do not have permission for this action.')
  })

  it('returns the default fallback for errors that are not from axios', () => {
    expect(getApiErrorMessage(new Error('boom'))).toBe('Something went wrong.')
  })

  it('uses a custom fallback for a 500 without a body', () => {
    expect(getApiErrorMessage(axiosError(500), 'Failed to save')).toBe('Failed to save')
  })
})
