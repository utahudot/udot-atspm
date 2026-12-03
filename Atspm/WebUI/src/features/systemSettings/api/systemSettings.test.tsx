import type {
  OverrideChange,
  OverrideChangeResult,
} from '@/features/systemSettings/types'
import { act, renderHook, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { QueryClient, QueryClientProvider } from 'react-query'
import { useSaveSystemSettings, useSystemSettings } from './systemSettings'

const mockGet = jest.fn()
const mockPut = jest.fn()
const mockDelete = jest.fn()

// The generated calls send every request through this one function.
jest.mock('@/lib/axios', () => ({
  configRequest: ({
    url,
    method,
    data,
  }: {
    url: string
    method: string
    data?: unknown
  }) =>
    method === 'GET'
      ? mockGet(url)
      : method === 'PUT'
        ? mockPut(url, data)
        : mockDelete(url),
}))

const AM_START = 'WatchdogConfiguration:AmStartHour'
const AM_START_PATH = '/SystemSettings/WatchdogConfiguration%3AAmStartHour'
const GENERIC_ERROR = 'Not saved. Try again.'
/** How long the page waits on a request before giving up. */
const REQUEST_LIMIT_MS = 30_000

/** A rejection shaped like an axios error with a server response. */
const httpError = (status: number, data?: unknown) => ({
  response: { status, data },
})

// A test that fails on fake timers must not leave them on for the tests after it.
afterEach(() => {
  jest.useRealTimers()
})

const createWrapper = () => {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  })
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
  )
  return { queryClient, wrapper }
}

const renderSaveHook = () => {
  const { wrapper } = createWrapper()
  return renderHook(() => useSaveSystemSettings(), { wrapper })
}

const saveWith = async (changes: OverrideChange[]) => {
  const { result } = renderSaveHook()
  let results: OverrideChangeResult[] = []
  await act(async () => {
    results = await result.current.mutateAsync(changes)
  })
  return results
}

const saveOne = async (value: string | null) => {
  const [result] = await saveWith([{ key: AM_START, value }])
  return result
}

describe('useSystemSettings', () => {
  beforeEach(() => {
    jest.resetAllMocks()
  })

  it('loads the settings list', async () => {
    const response = { value: [{ key: AM_START }] }
    mockGet.mockResolvedValue(response)
    const { wrapper } = createWrapper()

    const { result } = renderHook(() => useSystemSettings(), { wrapper })

    await waitFor(() => expect(result.current.isSuccess).toBe(true))
    expect(mockGet).toHaveBeenCalledWith('/SystemSettings')
    expect(result.current.data).toEqual(response)
  })

  it('gives up on a load the server never answers', async () => {
    jest.useFakeTimers()
    mockGet.mockReturnValue(new Promise(() => undefined))
    const errorLog = jest
      .spyOn(console, 'error')
      .mockImplementation(() => undefined)
    const { wrapper } = createWrapper()

    const { result } = renderHook(() => useSystemSettings(), { wrapper })
    await act(async () => {
      await jest.advanceTimersByTimeAsync(REQUEST_LIMIT_MS)
    })

    expect(result.current.isError).toBe(true)
    errorLog.mockRestore()
  })

  it('does not retry a failed load, even where the app retries by default', async () => {
    mockGet.mockRejectedValue(new Error('Network Error'))
    // react-query logs a failed load; keep it out of the test output.
    const errorLog = jest
      .spyOn(console, 'error')
      .mockImplementation(() => undefined)
    const queryClient = new QueryClient()
    const wrapper = ({ children }: { children: ReactNode }) => (
      <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
    )

    const { result } = renderHook(() => useSystemSettings(), { wrapper })

    await waitFor(() => expect(result.current.isError).toBe(true))
    expect(mockGet).toHaveBeenCalledTimes(1)
    errorLog.mockRestore()
  })
})

describe('useSaveSystemSettings', () => {
  beforeEach(() => {
    jest.resetAllMocks()
  })

  it('saves a value with a PUT to the encoded setting key', async () => {
    mockPut.mockResolvedValue(undefined)

    const result = await saveOne('5')

    expect(mockPut).toHaveBeenCalledWith(AM_START_PATH, { value: '5' })
    expect(mockDelete).not.toHaveBeenCalled()
    expect(result).toEqual({ key: AM_START, error: null, isMissing: false })
  })

  it('removes an override with a DELETE', async () => {
    mockDelete.mockResolvedValue(undefined)

    const result = await saveOne(null)

    expect(mockDelete).toHaveBeenCalledWith(AM_START_PATH)
    expect(mockPut).not.toHaveBeenCalled()
    expect(result).toEqual({ key: AM_START, error: null, isMissing: false })
  })

  it('counts a removal as saved when the override is already gone', async () => {
    mockDelete.mockRejectedValue(httpError(404))

    expect(await saveOne(null)).toEqual({
      key: AM_START,
      error: null,
      isMissing: false,
    })
  })

  it('reports a removal the server could not make', async () => {
    mockDelete.mockRejectedValue(httpError(500))

    expect(await saveOne(null)).toEqual({
      key: AM_START,
      error: GENERIC_ERROR,
      isMissing: false,
    })
  })

  it('marks a setting the server no longer has as missing', async () => {
    mockPut.mockRejectedValue(httpError(404, 'Not found'))

    expect(await saveOne('5')).toEqual({
      key: AM_START,
      error: null,
      isMissing: true,
    })
  })

  it('shows the reason in a plain-text refusal', async () => {
    mockPut.mockRejectedValue(
      httpError(400, "Value 'abc' is not valid for type 'Int32'.")
    )

    expect(await saveOne('abc')).toEqual({
      key: AM_START,
      error: "Value 'abc' is not valid for type 'Int32'.",
      isMissing: false,
    })
  })

  it('shows the reason wrapped in a value', async () => {
    mockPut.mockRejectedValue(httpError(400, { value: 'Too large.' }))

    expect((await saveOne('99')).error).toBe('Too large.')
  })

  it.each([
    ['an empty body', ''],
    ['a blank body', '   '],
    ['no body', undefined],
    ['a blank value', { value: '' }],
    ['a value that is not text', { value: 42 }],
    ['an object without a value', { title: 'Bad Request' }],
  ])('asks to try again when a refusal has %s', async (_, data) => {
    mockPut.mockRejectedValue(httpError(400, data))

    expect((await saveOne('5')).error).toBe(GENERIC_ERROR)
  })

  it('asks to try again after a server error, whatever its body says', async () => {
    mockPut.mockRejectedValue(httpError(500, 'Stack trace'))

    expect((await saveOne('5')).error).toBe(GENERIC_ERROR)
  })

  it('asks to try again when the request never reaches the server', async () => {
    mockPut.mockRejectedValue(new Error('Network Error'))

    expect(await saveOne('5')).toEqual({
      key: AM_START,
      error: GENERIC_ERROR,
      isMissing: false,
    })
  })

  it('gives up on a save the server never answers', async () => {
    jest.useFakeTimers()
    mockPut.mockReturnValue(new Promise(() => undefined))
    const { result } = renderSaveHook()

    let results: OverrideChangeResult[] = []
    await act(async () => {
      const saving = result.current.mutateAsync([{ key: AM_START, value: '5' }])
      await jest.advanceTimersByTimeAsync(REQUEST_LIMIT_MS)
      results = await saving
    })

    expect(results).toEqual([
      { key: AM_START, error: GENERIC_ERROR, isMissing: false },
    ])
  })

  it('reports each change in the order it was sent', async () => {
    mockPut.mockImplementation((path: string) => {
      if (path.endsWith('AmStartHour')) {
        return new Promise((resolve) => setTimeout(resolve, 10))
      }
      if (path.endsWith('AmEndHour')) {
        return Promise.reject(httpError(400, 'Bad hour.'))
      }
      return Promise.reject(httpError(404))
    })
    mockDelete.mockResolvedValue(undefined)

    const results = await saveWith([
      { key: 'WatchdogConfiguration:AmStartHour', value: '5' },
      { key: 'WatchdogConfiguration:AmEndHour', value: '99' },
      { key: 'WatchdogConfiguration:Sort', value: null },
      { key: 'WatchdogConfiguration:Gone', value: 'x' },
    ])

    expect(results).toEqual([
      {
        key: 'WatchdogConfiguration:AmStartHour',
        error: null,
        isMissing: false,
      },
      {
        key: 'WatchdogConfiguration:AmEndHour',
        error: 'Bad hour.',
        isMissing: false,
      },
      { key: 'WatchdogConfiguration:Sort', error: null, isMissing: false },
      { key: 'WatchdogConfiguration:Gone', error: null, isMissing: true },
    ])
  })

  it('loads the settings again after a save', async () => {
    mockGet.mockResolvedValue({ value: [] })
    mockPut.mockRejectedValue(httpError(400, 'Refused.'))
    const { queryClient, wrapper } = createWrapper()
    const invalidateQueries = jest.spyOn(queryClient, 'invalidateQueries')
    const { result } = renderHook(
      () => ({ settings: useSystemSettings(), save: useSaveSystemSettings() }),
      { wrapper }
    )
    await waitFor(() => expect(result.current.settings.isSuccess).toBe(true))
    expect(mockGet).toHaveBeenCalledTimes(1)

    await act(async () => {
      await result.current.save.mutateAsync([{ key: AM_START, value: '5' }])
    })

    expect(invalidateQueries).toHaveBeenCalledWith(['/SystemSettings'])
    expect(mockGet).toHaveBeenCalledTimes(2)
  })
})
