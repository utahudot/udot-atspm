import {
  getAggregationDataFromLocationIdentifierAndDataType,
  getEventLogDataFromLocationIdentifierAndDataType,
  getSignalTimingPlanDataFromLocationIdentifier,
} from '@/api/data'
import ExportData from '@/pages/data/export'
import { useNotificationStore } from '@/stores/notifications'
import '@testing-library/jest-dom'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { AxiosError, AxiosHeaders } from 'axios'
import type { ReactNode } from 'react'

jest.mock('nanoid', () => ({
  nanoid: () => 'test-notification-id',
}))
jest.mock('@/api/data', () => ({
  __esModule: true,
  ...jest.requireActual('@/api/data/data-api.schemas'),
  getEventLogDataFromLocationIdentifierAndDataType: jest.fn(),
  getAggregationDataFromLocationIdentifierAndDataType: jest.fn(),
  getSignalTimingPlanDataFromLocationIdentifier: jest.fn(),
}))
jest.mock('@/lib/Authorization', () => ({
  __esModule: true,
  default: ({ children }: { children: ReactNode }) => <>{children}</>,
}))
jest.mock('@/components/ResponsivePage', () => ({
  ResponsivePageLayout: ({ children }: { children: ReactNode }) => (
    <>{children}</>
  ),
}))
jest.mock('@/hooks/useMissingDays', () => ({
  __esModule: true,
  default: () => [],
}))
jest.mock('@/features/locations/components/selectLocation', () => ({
  __esModule: true,
  default: ({ setLocation }: { setLocation: (location: unknown) => void }) => (
    <button onClick={() => setLocation({ locationIdentifier: '5000' })}>
      Pick location 5000
    </button>
  ),
}))
jest.mock('@/components/selectTimeSpan', () => ({
  __esModule: true,
  default: ({ changeStartDate }: { changeStartDate: (date: Date) => void }) => (
    <button onClick={() => changeStartDate(new Date(2026, 3, 15))}>
      Pick April 15, 2026
    </button>
  ),
}))
jest.mock('@/features/data/components/dataTypeSelector', () => ({
  DataTypeSelector: ({
    setSelectedDataType,
  }: {
    setSelectedDataType: (dataType: unknown) => void
  }) => (
    <>
      <button
        onClick={() =>
          setSelectedDataType({
            name: 'ApproachSpeedAggregation',
            displayName: 'Approach Speed',
            fields: [],
            type: 'aggregation',
          })
        }
      >
        Pick Approach Speed
      </button>
      <button
        onClick={() =>
          setSelectedDataType({
            name: 'SignalTimingPlan',
            displayName: 'Signal Timing Plan',
            fields: [],
            type: 'signalTimingPlan',
          })
        }
      >
        Pick Signal Timing Plan
      </button>
    </>
  ),
}))

const mockGetEventLogData =
  getEventLogDataFromLocationIdentifierAndDataType as jest.Mock
const mockGetAggregationData =
  getAggregationDataFromLocationIdentifierAndDataType as jest.Mock
const mockGetSignalTimingPlanData =
  getSignalTimingPlanDataFromLocationIdentifier as jest.Mock

const file = new Blob(['eventCode,eventParam,locationIdentifier,timestamp\n'])

// The Data API's error body arrives as a file; the test browser cannot read file text.
const problemFile = (problem: object) => {
  const body = JSON.stringify(problem)
  return Object.assign(new Blob([body]), { text: async () => body })
}
let savedFiles: { blob: Blob; name: string }[] = []

const pickLocationAndDay = () => {
  fireEvent.click(screen.getByRole('button', { name: 'Pick location 5000' }))
  fireEvent.click(screen.getByRole('button', { name: 'Pick April 15, 2026' }))
}

const clickDownload = () =>
  fireEvent.click(screen.getByRole('button', { name: 'Download Data' }))

describe('Export Data page', () => {
  beforeEach(() => {
    jest.clearAllMocks()
    savedFiles = []
    useNotificationStore.setState({ notifications: [] })

    let lastBlob: Blob | undefined
    URL.createObjectURL = jest.fn((blob: Blob) => {
      lastBlob = blob
      return 'blob:export'
    })
    URL.revokeObjectURL = jest.fn()
    jest
      .spyOn(HTMLAnchorElement.prototype, 'click')
      .mockImplementation(function (this: HTMLAnchorElement) {
        savedFiles.push({ blob: lastBlob as Blob, name: this.download })
      })
  })

  afterEach(() => {
    jest.restoreAllMocks()
  })

  it('keeps Download Data disabled until a location is picked', () => {
    render(<ExportData />)

    expect(screen.getByRole('button', { name: 'Download Data' })).toBeDisabled()
  })

  it('saves the CSV file the Data API builds for raw events', async () => {
    mockGetEventLogData.mockResolvedValue(file)
    render(<ExportData />)

    pickLocationAndDay()
    clickDownload()

    await waitFor(() => expect(savedFiles).toHaveLength(1))
    expect(savedFiles[0]).toEqual({
      blob: file,
      name: '5000_IndianaEvent_2026-04-15T00:00:00.csv',
    })
    expect(mockGetEventLogData).toHaveBeenCalledWith(
      '5000',
      'IndianaEvent',
      {
        start: '2026-04-15T00:00:00',
        end: '2026-04-16T00:00:00',
        format: 'csv',
        casing: 'CamelCase',
        timestampFormat: 'Sql',
      },
      expect.objectContaining({ responseType: 'blob' })
    )
    expect(useNotificationStore.getState().notifications).toEqual([
      expect.objectContaining({
        type: 'success',
        title: 'Download completed.',
      }),
    ])
  })

  it.each([
    ['JSON', 'json'],
    ['PARQUET', 'parquet'],
  ])(
    'saves a %s file when that export option is picked',
    async (label, format) => {
      mockGetEventLogData.mockResolvedValue(file)
      render(<ExportData />)

      pickLocationAndDay()
      fireEvent.click(screen.getByRole('button', { name: label }))
      clickDownload()

      await waitFor(() => expect(savedFiles).toHaveLength(1))
      expect(savedFiles[0].name).toBe(
        `5000_IndianaEvent_2026-04-15T00:00:00.${format}`
      )
      expect(mockGetEventLogData).toHaveBeenCalledWith(
        '5000',
        'IndianaEvent',
        { start: '2026-04-15T00:00:00', end: '2026-04-16T00:00:00', format },
        expect.objectContaining({ responseType: 'blob' })
      )
    }
  )

  it('saves aggregation files with the end of the range in the name', async () => {
    mockGetAggregationData.mockResolvedValue(file)
    render(<ExportData />)

    pickLocationAndDay()
    fireEvent.click(screen.getByRole('button', { name: 'Pick Approach Speed' }))
    clickDownload()

    await waitFor(() => expect(savedFiles).toHaveLength(1))
    expect(savedFiles[0].name).toBe(
      '5000_ApproachSpeedAggregation_2026-04-15T00:00:00_2026-04-16T00:00:00.csv'
    )
    expect(mockGetAggregationData).toHaveBeenCalledWith(
      '5000',
      'ApproachSpeedAggregation',
      expect.objectContaining({ format: 'csv' }),
      expect.objectContaining({ responseType: 'blob' })
    )
    expect(mockGetEventLogData).not.toHaveBeenCalled()
  })

  it('saves signal timing plan files with the end of the range in the name', async () => {
    mockGetSignalTimingPlanData.mockResolvedValue(file)
    render(<ExportData />)

    pickLocationAndDay()
    fireEvent.click(
      screen.getByRole('button', { name: 'Pick Signal Timing Plan' })
    )
    clickDownload()

    await waitFor(() => expect(savedFiles).toHaveLength(1))
    expect(savedFiles[0].name).toBe(
      '5000_SignalTimingPlan_2026-04-15T00:00:00_2026-04-16T00:00:00.csv'
    )
    expect(mockGetSignalTimingPlanData).toHaveBeenCalledWith(
      '5000',
      expect.objectContaining({
        start: '2026-04-15T00:00:00',
        end: '2026-04-16T00:00:00',
        format: 'csv',
      }),
      expect.objectContaining({ responseType: 'blob' })
    )
    expect(mockGetEventLogData).not.toHaveBeenCalled()
    expect(mockGetAggregationData).not.toHaveBeenCalled()
  })

  it('saves the file under the name the Data API sends', async () => {
    mockGetEventLogData.mockResolvedValue(
      new File(['eventCode'], 'IndianaEvent_5000_2026-04-15_2026-04-16.csv')
    )
    render(<ExportData />)

    pickLocationAndDay()
    clickDownload()

    await waitFor(() => expect(savedFiles).toHaveLength(1))
    expect(savedFiles[0].name).toBe(
      'IndianaEvent_5000_2026-04-15_2026-04-16.csv'
    )
  })

  it('shows the Data API reason and saves nothing when the download fails', async () => {
    jest.spyOn(console, 'error').mockImplementation(() => undefined)
    mockGetEventLogData.mockRejectedValue(
      new AxiosError(
        'Request failed',
        'ERR_BAD_REQUEST',
        undefined,
        undefined,
        {
          status: 404,
          statusText: 'Not Found',
          data: problemFile({
            status: 404,
            title: 'Location not found',
            detail: "No location '5000' exists.",
          }),
          headers: {},
          config: { headers: new AxiosHeaders() },
        }
      )
    )
    render(<ExportData />)

    pickLocationAndDay()
    clickDownload()

    expect(
      await screen.findByText("No location '5000' exists.")
    ).toBeInTheDocument()
    expect(savedFiles).toHaveLength(0)
    expect(useNotificationStore.getState().notifications).toEqual([])
  })
})
