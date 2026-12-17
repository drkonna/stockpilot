import { AxiosError } from 'axios'

// PrimeVue's Dialog renders through a Teleport to <body>; a plain stand-in keeps the test simple.
export const DialogStub = { template: '<div><slot /><slot name="footer" /></div>' }

// The auth store reads the role from the JWT payload, so a token with just a role is enough.
export function fakeToken(role: string) {
  return `header.${btoa(JSON.stringify({ role }))}.signature`
}

// A real AxiosError, so the code under test takes its axios.isAxiosError branch.
export function axiosError(status: number, data?: unknown) {
  return new AxiosError('x', 'ERR', undefined, undefined, {
    status,
    data,
    statusText: '',
    headers: {},
    config: {},
  } as never)
}
