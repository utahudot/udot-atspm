import { renderHook, waitFor } from '@testing-library/react'
import { format } from 'date-fns'
import useMissingDays from './useMissingDays'

const mockGetEventLogDays = jest.fn()
const mockGetAggregationDays = jest.fn()
const mockGetSignalTimingPlanDays = jest.fn()

jest.mock('@/api/data', () => ({
  getEventLogDaysWithDataFromLocationIdentifierAndDataType: (
    ...args: unknown[]
  ) => mockGetEventLogDays(...args),
  getAggregationDaysWithDataFromLocationIdentifierAndDataType: (
    ...args: unknown[]
  ) => mockGetAggregationDays(...args),
  getSignalTimingPlanDaysWithDataFromLocationIdentifier: (...args: unknown[]) =>
    mockGetSignalTimingPlanDays(...args),
}))

type Category = Parameters<typeof useMissingDays>[2]

const start = new Date(2026, 3, 1)
const end = new Date(2026, 3, 4)
const dayKeys = (days: Date[]) => days.map((day) => format(day, 'yyyy-MM-dd'))

describe('useMissingDays', () => {
  beforeEach(() => {
    jest.clearAllMocks()
  })

  it('marks the days without signal timing plans as missing', async () => {
    mockGetSignalTimingPlanDays.mockResolvedValue(['2026-04-01', '2026-04-02'])

    const { result } = renderHook(() =>
      useMissingDays('5000', 'SignalTimingPlan', 'signalTimingPlan', start, end)
    )

    await waitFor(() =>
      expect(dayKeys(result.current)).toEqual(['2026-04-03', '2026-04-04'])
    )
    expect(mockGetSignalTimingPlanDays).toHaveBeenCalledWith(
      '5000',
      { start: '2026-04-01T00:00:00', end: '2026-04-04T00:00:00' },
      undefined,
      expect.any(AbortSignal)
    )
    expect(mockGetEventLogDays).not.toHaveBeenCalled()
    expect(mockGetAggregationDays).not.toHaveBeenCalled()
  })

  it('ignores a slower answer for the previous data type', async () => {
    let answerRawRequest: (days: string[]) => void = () => undefined
    mockGetEventLogDays.mockReturnValue(
      new Promise<string[]>((resolve) => {
        answerRawRequest = resolve
      })
    )
    mockGetSignalTimingPlanDays.mockResolvedValue(['2026-04-01'])

    const { result, rerender } = renderHook(
      ({ dataType, category }: { dataType: string; category: Category }) =>
        useMissingDays('5000', dataType, category, start, end),
      { initialProps: { dataType: 'IndianaEvent', category: 'raw' } }
    )
    rerender({ dataType: 'SignalTimingPlan', category: 'signalTimingPlan' })

    await waitFor(() =>
      expect(dayKeys(result.current)).toEqual([
        '2026-04-02',
        '2026-04-03',
        '2026-04-04',
      ])
    )

    answerRawRequest(['2026-04-01', '2026-04-02', '2026-04-03', '2026-04-04'])
    await new Promise((resolve) => setTimeout(resolve, 0))

    expect(dayKeys(result.current)).toEqual([
      '2026-04-02',
      '2026-04-03',
      '2026-04-04',
    ])
  })
})
