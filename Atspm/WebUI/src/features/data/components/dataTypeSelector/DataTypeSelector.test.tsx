import '@testing-library/jest-dom'
import { fireEvent, render, screen, within } from '@testing-library/react'
import { DataTypeSelector } from './DataTypeSelector'

jest.mock('@/api/data', () => ({
  useGetEventLogDataTypes: () => ({
    data: [{ name: 'IndianaEvent', description: null, properties: [] }],
    isLoading: false,
  }),
  useGetSignalTimingPlanDataTypes: () => ({
    data: [
      {
        name: 'SignalTimingPlan',
        description: 'Represents a signal timing plan.',
        properties: [
          { name: 'PlanNumber', description: null },
          {
            name: 'Valid',
            description: 'True when the end time is after the start time.',
          },
        ],
      },
    ],
    isLoading: false,
  }),
  useGetAggregationDataTypes: () => ({
    data: [
      { name: 'ApproachSpeedAggregation', description: null, properties: [] },
    ],
    isLoading: false,
  }),
}))

const signalTimingPlanRow = () =>
  screen
    .getByText('Signal Timing Plan')
    .closest('[role="button"]') as HTMLElement

describe('DataTypeSelector', () => {
  it('lists signal timing plans below raw data and above aggregations', () => {
    render(
      <DataTypeSelector
        selectedDataType={null}
        setSelectedDataType={jest.fn()}
      />
    )

    const headings = screen
      .getAllByText(/\(\d+\)$/)
      .map((heading) => heading.textContent)
    expect(headings).toEqual([
      'Raw (1)',
      'Signal Timing Plans (1)',
      'Aggregations (1)',
    ])
  })

  it('shows the details the Data API sends for signal timing plans', () => {
    render(
      <DataTypeSelector
        selectedDataType={null}
        setSelectedDataType={jest.fn()}
      />
    )

    fireEvent.click(
      within(signalTimingPlanRow()).getByRole('button', {
        name: 'Show details',
      })
    )

    expect(
      screen.getByText('Represents a signal timing plan.')
    ).toBeInTheDocument()
    expect(screen.getByText('PlanNumber')).toBeInTheDocument()
    expect(screen.getByText('Valid')).toBeInTheDocument()
  })

  it('selects signal timing plans as their own kind of data', () => {
    const setSelectedDataType = jest.fn()
    render(
      <DataTypeSelector
        selectedDataType={null}
        setSelectedDataType={setSelectedDataType}
      />
    )

    fireEvent.click(signalTimingPlanRow())

    expect(setSelectedDataType).toHaveBeenCalledWith(
      expect.objectContaining({
        name: 'SignalTimingPlan',
        displayName: 'Signal Timing Plan',
        type: 'signalTimingPlan',
      })
    )
  })
})
