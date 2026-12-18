import axios from 'axios'

export function getApiErrorMessage(error: unknown, fallback = 'Something went wrong.'): string {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data

    // Our own 400/404/409 responses: { message: "..." }
    if (data?.message) return data.message

    // Validation errors (ValidationProblem): { errors: { Name: ["..."], ... } }
    if (data?.errors) {
      return Object.values(data.errors as Record<string, string[]>)
        .flat()
        .join(' ')
    }

    if (error.response?.status === 403) {
      return 'You do not have permission for this action.'
    }
  }
  return fallback
}
