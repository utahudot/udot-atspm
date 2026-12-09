import { configRequest, reportsRequest } from '@/lib/axios'
import analyzeLaneRequest from '@/pages/api/lane-reconciliation'
import '@testing-library/jest-dom'
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import type { NextApiRequest, NextApiResponse } from 'next'
import { QueryClient, QueryClientProvider } from 'react-query'
import {
  ConfigApproach,
  ConfigLocation,
  useLocationStore,
} from '../editLocation/locationStore'
import ReconcileConfigurationButton from './ReconcileConfigurationButton'
import type { LaneDeviceCapability } from './laneDecoders'

jest.mock('@/lib/axios', () => ({
  configRequest: jest.fn(),
  reportsRequest: jest.fn(),
}))
jest.mock('@/features/locations/api', () => ({
  useLatestVersionOfAllLocations: () => ({
    data: { value: [
      { id: 1, locationIdentifier: 'Site', primaryName: 'Current location' },
      { id: 2, locationIdentifier: 'Standard', primaryName: 'Standard Intersection', secondaryName: 'Template' },
    ] },
  }),
}))

beforeAll(() => {
  global.structuredClone = (value) => JSON.parse(JSON.stringify(value))
})

const originalFetch = global.fetch
beforeEach(() => {
  global.fetch = jest.fn(async (url, options) => {
    expect(url).toBe('/api/lane-reconciliation')
    let status = 200
    let payload: unknown
    const res = {
      setHeader: jest.fn(),
      status(code: number) { status = code; return this },
      json(data: unknown) { payload = data },
    } as unknown as NextApiResponse
    analyzeLaneRequest({
      method: options?.method,
      headers: { 'content-type': 'application/json' },
      body: JSON.parse(String(options?.body)),
    } as NextApiRequest, res)
    return { ok: status === 200, json: async () => payload } as Response
  })
})

afterEach(() => {
  global.fetch = originalFetch
})

async function openReview(
  warnings: string[] = [],
  aliases = false,
  unnamed = false,
  leftCount = 20,
  rightCount = 0,
  additionalDevices: LaneDeviceCapability[] = []
) {
  jest.clearAllMocks()
  const approaches = [
    {
      id: 10,
      protectedPhaseNumber: 1,
      directionTypeId: 'NB',
      detectors: [
        {
          id: 100,
          detectorChannel: 301,
          dectectorIdentifier: 'Lane Alpha',
          movementType: 'L',
          laneType: 'V',
          laneNumber: 1,
        },
      ],
    },
  ] as unknown as ConfigApproach[]
  useLocationStore.setState({
    location: { id: 1, locationIdentifier: 'Site' } as ConfigLocation,
    approaches,
    savedApproaches: structuredClone(approaches),
  })
  const devices = [
    {
      id: 7,
      deviceIdentifier: '123',
      laneDecoders: ['VisionCameraAPI'],
      canReadZones: true,
    },
    ...(aliases
      ? [
          {
            id: 8,
            deviceIdentifier: '1',
            laneDecoders: ['VisionCameraAPI'],
            canReadZones: true,
          },
        ]
      : []),
    ...additionalDevices,
  ]
  ;(configRequest as jest.Mock).mockResolvedValue(['Lane Alpha', 'Unused'])
  ;(reportsRequest as jest.Mock).mockResolvedValue({
    warnings,
    sourceDeviceIds: [7],
    zoneEvidence: [
      {
        deviceId: 7,
        zoneName: 'Lane Alpha',
        through: 80,
        left: leftCount,
        right: rightCount,
        bins: 96,
      },
      ...(unnamed
        ? [101, 102].map((zoneId) => ({
            deviceId: 7,
            zoneId,
            zoneName: null,
            through: 3,
            left: 0,
            right: 0,
            bins: 1,
          }))
        : []),
    ],
  })
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  })
  render(
    <QueryClientProvider client={client}>
      <ReconcileConfigurationButton
        devices={devices}
        onReconcileApproaches={() => Promise.resolve()}
        approachesBusy={false}
        approachReport={<div>Mock approach results</div>}
      />
    </QueryClientProvider>
  )
  fireEvent.click(
    screen.getByRole('button', {
      name: 'Reconcile Approaches',
    })
  )
  expect(screen.getByText('Mock approach results')).toBeVisible()
  fireEvent.click(screen.getByRole('tab', { name: 'Lanes' }))
  const compare = screen.getByRole('button', { name: 'Compare lanes' })
  const picker = screen.getByLabelText('Reference template location')
  const explanation = screen.getByText(/Compare the device’s turning-movement counts/)
  expect(explanation.compareDocumentPosition(picker) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  expect(picker.compareDocumentPosition(compare) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  expect(picker).toHaveValue('')
  if (additionalDevices.some(({ laneDecoders }) => laneDecoders.some((name) => name !== 'VisionCameraAPI'))) {
    expect(compare).toBeDisabled()
    fireEvent.mouseDown(screen.getByRole('combobox', { name: 'Decoder' }))
    fireEvent.click(screen.getByRole('option', { name: 'Vision Camera API' }))
  } else {
    expect(screen.queryByLabelText('Decoder')).not.toBeInTheDocument()
  }
  await waitFor(() =>
    expect(compare).toBeEnabled()
  )
  expect(screen.queryByRole('table', { name: 'Template context' })).not.toBeInTheDocument()
  expect(configRequest).not.toHaveBeenCalled()
  fireEvent.click(compare)
  await screen.findByRole('table', { name: 'Observed zone counts' })
  return client
}

it('asks for the decoder only when more than one compatible decoder is configured', async () => {
  const client = await openReview([], false, false, 20, 0, [
    { id: 8, laneDecoders: ['FutureRadar'], canReadZones: true },
  ])
  expect(reportsRequest).toHaveBeenCalledWith(expect.objectContaining({
    data: expect.objectContaining({ decoder: 'VisionCameraAPI', deviceIds: [7] }),
  }))
  client.clear()
})

it.each([
  { zone: 'Lane Alpha', movement: 5, sameLane: true, recommended: true, context: /supports these movements on the same lane/i },
  { zone: 'Lane Alpha', movement: 3, sameLane: true, recommended: false, context: /Standard Intersection shows.*channel 301.*Left/i },
  { zone: 'Lane Alpha', movement: 5, sameLane: false, recommended: false, context: /Standard Intersection shows.*lane 2.*Through\/Left/i },
  { zone: 'Standard 301', movement: 5, sameLane: true, recommended: false, context: /uses Standard 301 at the same channel/i },
])('uses template evidence only when it agrees with the same zone, lane and movements ($zone, $movement, $sameLane)', async ({ zone, movement, sameLane, recommended, context }) => {
  const client = await openReview()
  expect(screen.getByText('Recommended lane changes (0)')).toBeVisible()
  expect(screen.getByRole('region', { name: 'Review movements' })).toBeVisible()
  ;(configRequest as jest.Mock).mockResolvedValueOnce({ id: 2, approaches: [
    { description: 'Northbound Through', directionTypeId: 1, protectedPhaseNumber: 1, detectors: [
      { detectorChannel: 301, dectectorIdentifier: zone, movementType: movement, laneType: 1, laneNumber: sameLane ? 1 : 2 },
      { detectorChannel: 319, dectectorIdentifier: 'Unused', movementType: 3, laneType: 1, laneNumber: 2 },
      { detectorChannel: 38, dectectorIdentifier: 'Lane Alpha', movementType: 3, laneType: 1, laneNumber: 1 },
    ] },
  ] })
  fireEvent.change(screen.getByRole('combobox', { name: 'Reference template location' }), {
    target: { value: 'Standard' },
  })
  fireEvent.click(await screen.findByRole('option', { name: /Standard Intersection/ }))
  expect(await screen.findByText(context)).toBeVisible()
  expect(screen.getByText(`Recommended lane changes (${recommended ? 1 : 0})`)).toBeVisible()
  expect(screen.queryByRole('table', { name: 'Template context' })).not.toBeInTheDocument()
  expect(screen.getByText(/channel 319.*lane 2.*Left/i)).toBeVisible()
  expect(configRequest).toHaveBeenCalledWith(expect.objectContaining({
    url: '/Location/2', method: 'GET',
    params: { expand: 'approaches($expand=Detectors)' },
  }))
  expect(reportsRequest).toHaveBeenCalledTimes(1)
  expect(screen.getByRole('button', { name: /Add Channel .*Lane Alpha Through/ })).toBeVisible()
  expect(useLocationStore.getState().approaches[0].detectors).toHaveLength(1)
  client.clear()
})

it('shows the Config API provider limitation instead of a generic zone failure', async () => {
  await openReview()
  ;(configRequest as jest.Mock).mockRejectedValueOnce({ response: { data: { error: {
    message: 'The built-in provider supports Econolite Vision FIR/AI cameras; other products require a compatible zone provider.',
  } } } })
  fireEvent.click(screen.getByRole('button', { name: 'Compare lanes' }))
  expect(await screen.findByText(/Get Zones failed: The built-in provider supports Econolite Vision/)).toBeVisible()
})

it('reads independent zones and report evidence, separates warnings, and stages selected changes without saving', async () => {
  const client = await openReview()
  expect(configRequest).toHaveBeenCalledWith(
    expect.objectContaining({
      url: '/Detector/retrieveDetectionData',
      method: 'POST',
    })
  )
  expect(reportsRequest).toHaveBeenCalledWith(
    expect.objectContaining({
      data: expect.objectContaining({
        reconcileLanes: true,
        decoder: 'VisionCameraAPI',
        deviceIds: [7],
      }),
    })
  )
  expect(screen.getByText(/Unused zone Unused/)).toBeInTheDocument()
  expect(screen.getByText(/reported 80 Through counts.*minimum of 25/)).toBeVisible()
  fireEvent.click(
    screen.getByRole('button', {
      name: /Add Channel .* zone Lane Alpha Through/,
    })
  )
  expect(screen.getByLabelText('Channel for Lane Alpha Through')).toHaveValue(
    65
  )
  fireEvent.change(screen.getByLabelText('Channel for Lane Alpha Through'), {
    target: { value: '302' },
  })
  expect(
    screen.getByRole('button', {
      name: 'Add Channel 302 zone Lane Alpha Through',
    })
  ).toHaveAttribute('aria-pressed', 'true')
  fireEvent.click(
    screen.getByRole('button', { name: 'Apply selected to editor' })
  )
  expect(await screen.findByText(/Changes staged/)).toBeVisible()
  expect(useLocationStore.getState().approaches[0].detectors).toHaveLength(2)
  expect(useLocationStore.getState().savedApproaches[0].detectors).toHaveLength(
    1
  )
  expect(useLocationStore.getState().hasUnsavedChanges()).toBe(true)
  expect(
    (configRequest as jest.Mock).mock.calls.every(
      ([c]) => !['PATCH', 'PUT', 'DELETE'].includes(c.method)
    )
  ).toBe(true)
  client.clear()
})

it('blocks applying stale results after review inputs change', async () => {
  const client = await openReview()
  fireEvent.click(
    screen.getByRole('button', {
      name: /Add Channel .* zone Lane Alpha Through/,
    })
  )
  fireEvent.change(screen.getByLabelText('Minimum observed count'), {
    target: { value: '10' },
  })
  expect(
    screen.getByRole('button', { name: 'Apply selected to editor' })
  ).toBeDisabled()
  expect(useLocationStore.getState().approaches[0].detectors).toHaveLength(1)
  client.clear()
})

it('keeps partial source responses diagnostic-only', async () => {
  const client = await openReview(['Device did not return one day'])
  expect(
    screen.queryByRole('button', { name: /Add Channel/ })
  ).not.toBeInTheDocument()
  expect(screen.getByText(/Resolve them and rerun/)).toBeVisible()
  client.clear()
})

it('lets the user choose removal instead of addition and stages it without saving', async () => {
  const client = await openReview([], false, false, 0)
  const remove = screen.getByRole('button', {
    name: 'Remove Channel 301 zone Lane Alpha Left',
  })
  const add = screen.getByRole('button', {
    name: /Add Channel .* zone Lane Alpha Through/,
  })
  expect(remove.closest('[role="alert"]')).toHaveTextContent('no L observed')
  expect(add.closest('[role="alert"]')).toBeNull()
  expect(remove).toHaveAttribute('aria-pressed', 'false')
  expect(add).toHaveAttribute('aria-pressed', 'false')
  fireEvent.click(add)
  fireEvent.click(remove)
  expect(add).toHaveAttribute('aria-pressed', 'false')
  expect(remove).toHaveAttribute('aria-pressed', 'true')
  fireEvent.click(
    screen.getByRole('button', { name: 'Apply selected to editor' })
  )
  expect(useLocationStore.getState().approaches[0].detectors).toHaveLength(0)
  expect(useLocationStore.getState().savedApproaches[0].detectors).toHaveLength(
    1
  )
  expect(useLocationStore.getState().hasUnsavedChanges()).toBe(true)
  expect(
    (configRequest as jest.Mock).mock.calls.every(
      ([c]) => c.url === '/Detector/retrieveDetectionData'
    )
  ).toBe(true)
  client.clear()
})

it('uses the decoder-selected owner for serial/index aliases and retains recommendations', async () => {
  const client = await openReview([], true)
  expect(reportsRequest).toHaveBeenCalledWith(
    expect.objectContaining({
      data: expect.objectContaining({ deviceIds: [7, 8] }),
    })
  )
  expect(configRequest).toHaveBeenCalledTimes(1)
  expect(configRequest).toHaveBeenCalledWith(
    expect.objectContaining({
      data: expect.objectContaining({ configurationDeviceId: 7 }),
    })
  )
  const recommendation = screen.getByRole('button', {
    name: /Add Channel .* zone Lane Alpha Through/,
  })
  fireEvent.click(recommendation)
  expect(recommendation).toHaveAttribute('aria-pressed', 'true')
  client.clear()
})

it('shows separate unnamed zone IDs without suppressing valid named recommendations', async () => {
  const client = await openReview([], false, true)
  for (const id of [101, 102]) {
    expect(
      screen.getByRole('cell', { name: `Unnamed zone ${id}` })
    ).toBeVisible()
    expect(
      screen.getByText(new RegExp(`Unnamed zone ${id} on device 7`))
    ).toBeVisible()
  }
  const recommendation = screen.getByRole('button', {
    name: /Add Channel .* zone Lane Alpha Through/,
  })
  fireEvent.click(recommendation)
  expect(recommendation).toHaveAttribute('aria-pressed', 'true')
  client.clear()
})

it('invalidates the memoized review when location configuration changes', async () => {
  const client = await openReview()
  fireEvent.click(
    screen.getByRole('button', {
      name: /Add Channel .* zone Lane Alpha Through/,
    })
  )
  act(() =>
    useLocationStore.setState({
      approaches: useLocationStore.getState().approaches.map((a) => ({
        ...a,
        detectors: a.detectors.map((d) => ({ ...d, laneNumber: 2 })),
      })),
    })
  )
  expect(
    screen.getByRole('button', { name: 'Apply selected to editor' })
  ).toBeDisabled()
  client.clear()
})

it('provides an editable channel field for every added movement', async () => {
  const client = await openReview([], false, false, 20, 30)
  const through = screen.getByLabelText('Channel for Lane Alpha Through')
  const right = screen.getByLabelText('Channel for Lane Alpha Right')
  expect(through).toHaveValue(65)
  expect(right).toHaveValue(66)
  fireEvent.change(through, { target: { value: '118' } })
  expect(right).toHaveValue(66)
  expect(
    screen.getByRole('button', {
      name: 'Add Channel 118 zone Lane Alpha Through',
    })
  ).toBeVisible()
  client.clear()
})

it('runs the real lane panel inside combined reconciliation and stages mock additions', async () => {
  const client = await openReview([], false, false, 20, 30)
  fireEvent.click(
    screen.getByRole('button', {
      name: /Add Channel 65 zone Lane Alpha Through/,
    })
  )
  fireEvent.click(
    screen.getByRole('button', { name: 'Add Channel 66 zone Lane Alpha Right' })
  )
  expect(
    screen.getByRole('button', {
      name: 'Add Channel 65 zone Lane Alpha Through',
    })
  ).toHaveAttribute('aria-pressed', 'true')
  fireEvent.click(
    screen.getByRole('button', { name: 'Apply selected to editor' })
  )
  expect(
    useLocationStore
      .getState()
      .approaches[0].detectors.map((d) => d.movementType)
  ).toEqual(['L', 'T', 'R'])
  expect(useLocationStore.getState().savedApproaches[0].detectors).toHaveLength(
    1
  )
  fireEvent.click(screen.getByRole('tab', { name: 'Approaches' }))
  expect(screen.getByText('Mock approach results')).toBeVisible()
  client.clear()
})

it.each([
  { devices: [] },
  { devices: [{ id: 8, laneDecoders: [], canReadZones: false }] },
])(
  'keeps approaches available when there is no compatible lane decoder',
  ({ devices }) => {
    jest.clearAllMocks()
    const reconcile = jest.fn().mockResolvedValue(undefined)
    render(
      <ReconcileConfigurationButton
        devices={devices}
        onReconcileApproaches={reconcile}
        approachesBusy={false}
        approachReport={null}
      />
    )
    fireEvent.click(
      screen.getByRole('button', { name: 'Reconcile Approaches' })
    )
    expect(reconcile).toHaveBeenCalledTimes(1)
    expect(screen.queryByRole('tab', { name: 'Lanes' })).not.toBeInTheDocument()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(reportsRequest).not.toHaveBeenCalled()
  }
)

it('keeps lane review selections and edited channels across tab switches', async () => {
  const client = await openReview()
  const input = screen.getByLabelText('Channel for Lane Alpha Through')
  fireEvent.change(input, { target: { value: '118' } })
  fireEvent.click(
    screen.getByRole('button', {
      name: 'Add Channel 118 zone Lane Alpha Through',
    })
  )
  const calls = (reportsRequest as jest.Mock).mock.calls.length
  fireEvent.click(screen.getByRole('tab', { name: 'Approaches' }))
  expect(screen.getByText('Mock approach results')).toBeVisible()
  fireEvent.click(screen.getByRole('tab', { name: 'Lanes' }))
  expect(screen.getByLabelText('Channel for Lane Alpha Through')).toHaveValue(
    118
  )
  expect(
    screen.getByRole('button', {
      name: 'Add Channel 118 zone Lane Alpha Through',
    })
  ).toHaveAttribute('aria-pressed', 'true')
  expect(reportsRequest).toHaveBeenCalledTimes(calls)
  client.clear()
})

it('blocks Escape, backdrop and Close while lane comparison is pending', async () => {
  const client = await openReview()
  let finish!: (value: unknown) => void
  ;(reportsRequest as jest.Mock).mockImplementationOnce(
    () =>
      new Promise((resolve) => {
        finish = resolve
      })
  )
  fireEvent.click(screen.getByRole('button', { name: 'Compare lanes' }))
  const dialog = screen.getByRole('dialog')
  fireEvent.keyDown(dialog, { key: 'Escape', code: 'Escape', keyCode: 27 })
  fireEvent.click(document.querySelector('.MuiDialog-container')!)
  expect(dialog).toBeVisible()
  expect(
    screen.getByRole('button', { name: 'Close', exact: true })
  ).toBeDisabled()
  fireEvent.click(screen.getByRole('tab', { name: 'Approaches' }))
  expect(
    screen.getByRole('button', { name: 'Close', exact: true })
  ).toBeDisabled()
  await act(async () =>
    finish({ zoneEvidence: [], sourceDeviceIds: [7], warnings: [] })
  )
  await waitFor(() =>
    expect(
      screen.getByRole('button', { name: 'Close', exact: true })
    ).toBeEnabled()
  )
  fireEvent.click(screen.getByRole('button', { name: 'Close', exact: true }))
  await waitFor(() =>
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  )
  client.clear()
})

it('does not repair a detector outside the selected source', async () => {
    const client = await openReview([], false, false, 20, 0, [
      { id: 8, deviceIdentifier: '456', laneDecoders: [], canReadZones: false },
    ])
    act(() => {
      const original = useLocationStore.getState().approaches[0]
      useLocationStore.setState({
        approaches: [
          {
            ...original,
            detectors: [
              { ...original.detectors[0], movementType: 'T' } as any,
              {
                ...original.detectors[0],
                id: 101,
                detectorChannel: 302,
                movementType: 'R',
                dectectorIdentifier: 'Other source zone',
              } as any,
            ],
          },
        ],
      })
    })
    ;(reportsRequest as jest.Mock).mockResolvedValue({
      warnings: [],
      sourceDeviceIds: [7],
      zoneEvidence: [
        {
          deviceId: 7,
          zoneName: 'Lane Alpha',
          through: 80,
          left: 0,
          right: 30,
          bins: 96,
        },
      ],
    })
    fireEvent.click(screen.getByRole('button', { name: 'Compare lanes' }))
    await screen.findByText(/another configured decoder may own/)
    expect(
      screen.queryByRole('button', { name: /Change Channel 302/ })
    ).not.toBeInTheDocument()
    client.clear()
})
