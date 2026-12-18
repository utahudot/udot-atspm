import AggregateCharts from '@/pages/aggregate-charts'
import { render, screen } from '@testing-library/react'
import {
  AggregateResult,
  useAggregateOptionsHandler,
} from '../handlers/aggregateDataHandler'
import { XAxisType } from '../types/aggregateOptionsData'

// Only showing the charts is under test, so the options and the chart canvas
// are left out.
jest.mock('../handlers/aggregateDataHandler', () => ({
  useAggregateOptionsHandler: jest.fn(),
}))
jest.mock('./aggregateDataOptions', () => ({
  AggregateDataOptions: () => null,
}))
jest.mock('@/components/RouteSelect/RouteSelect', () => ({
  RouteSelect: () => null,
}))
jest.mock('@/components/ResponsivePage', () => ({
  ResponsivePageLayout: ({ children }: { children: React.ReactNode }) => (
    <>{children}</>
  ),
}))
jest.mock('@/features/charts/components/apacheEChart', () => ({
  __esModule: true,
  default: ({ option }: { option: { title: { text: string }[] } }) => (
    <div data-testid="chart">{JSON.stringify(option.title)}</div>
  ),
}))

const resultFor = (metricType: string): AggregateResult => ({
  charts: [
    {
      identifier: '',
      locationIdentifiers: ['7115'],
      series: [
        {
          identifier: 'Redwood Road',
          dataPoints: [
            {
              identifier: 'Northbound',
              start: '2026-04-01T07:00:00',
              value: 1,
            },
          ],
        },
      ],
    },
  ],
  settings: {
    xAxisType: XAxisType.Direction,
    yAxisType: 0,
    metricType,
    averageOrSum: 0,
    visualChartType: 'line',
    startDateTime: new Date(2026, 3, 1),
    endDateTime: new Date(2026, 3, 2),
  },
})

const withResult = (result: AggregateResult | null) =>
  (useAggregateOptionsHandler as jest.Mock).mockReturnValue({ result })

describe('AggregateCharts', () => {
  it('charts a second Run Analysis after the first one is cleared', () => {
    withResult(resultFor('Approach PCD-volume'))
    const { rerender } = render(<AggregateCharts />)
    expect(screen.getByTestId('chart').textContent).toContain('Volume')

    withResult(null)
    rerender(<AggregateCharts />)
    expect(screen.queryByTestId('chart')).toBeNull()

    withResult(resultFor('Phase Pedestrian Delay-maxPedDelay'))
    rerender(<AggregateCharts />)
    expect(screen.getByTestId('chart').textContent).toContain('Max Ped Delay')
  })
})
