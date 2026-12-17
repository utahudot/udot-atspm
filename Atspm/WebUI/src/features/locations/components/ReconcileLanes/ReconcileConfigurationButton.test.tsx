import { configRequest, reportsRequest } from '@/lib/axios'
import analyzeLaneRequest from '@/pages/api/lane-reconciliation'
import '@testing-library/jest-dom'
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import type { NextApiRequest, NextApiResponse } from 'next'
import { QueryClient, QueryClientProvider } from 'react-query'
import {
  ConfigApproach,
  ConfigLocation,
  useLocationStore,
} from '../editLocation/locationStore'
import ReconcileConfigurationButton from './ReconcileConfigurationButton'
import type { LaneDeviceCapability } from './laneDecoders'
import { useReconciliationTemplate } from './ReconciliationTemplatePicker'

function ReconcileWithTemplate(props: React.ComponentProps<typeof ReconcileConfigurationButton>) {
  const templatePicker = useReconciliationTemplate(1)
  return <ReconcileConfigurationButton {...props} templatePicker={templatePicker} />
}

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

function detectorDraft(zone = 'Lane Alpha') {
  return within(screen.getByRole('dialog', { name: `Add detector for zone ${zone}` }))
}

function changeDraftChannel(before: number, after: number) {
  const scope = detectorDraft()
  const cell = scope.getByText(String(before), { exact: true })
  fireEvent.focusIn(cell.closest('[role="gridcell"]')!)
  fireEvent.doubleClick(cell)
  const input = scope.getByDisplayValue(String(before))
  fireEvent.change(input, { target: { value: String(after) } })
  fireEvent.keyDown(input, { key: 'Enter' })
}

const resultFor = (type: string) =>
  within(screen.getByRole('list', { name: 'Lane results' })).getByText(type).closest('li')

const needsReview = () => within(screen.getByRole('list', { name: 'Lanes that need review' }))

async function openReview(
  warnings: string[] = [],
  aliases = false,
  unnamed = false,
  leftCount = 30,
  rightCount = 0,
  additionalDevices: LaneDeviceCapability[] = [],
  movementType = 'L',
  throughCount = 80,
  existingTurnDetector = false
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
          movementType,
          laneType: 'V',
          laneNumber: 1,
        },
        ...(existingTurnDetector ? [{
          id: 101, detectorChannel: 302, dectectorIdentifier: 'Old turn zone',
          movementType: 'L', laneType: 'V', laneNumber: 1,
        }] : []),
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
        through: throughCount,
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
      <ReconcileWithTemplate
        date="2026-10-01"
        onDateChange={jest.fn()}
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
  const picker = screen.getByLabelText('Reference template location')
  expect(picker).toBeVisible()
  const date = screen.getByLabelText('Reconciliation date')
  expect(date.compareDocumentPosition(picker) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  const multipleDecoders = additionalDevices.some(({ laneDecoders }) =>
    laneDecoders.some((name) => name !== 'VisionCameraAPI'))
  const lanes = screen.getByRole('tab', { name: 'Lanes' })
  // Lanes are compared with the approaches. The tab opens once the cameras are read.
  if (!multipleDecoders) expect(lanes).toBeDisabled()
  await waitFor(() => expect(lanes).toBeEnabled())
  fireEvent.click(lanes)
  const compare = screen.getByRole('button', { name: 'Compare' })
  expect(screen.getByLabelText('Reference template location')).toBe(picker)
  expect(picker.compareDocumentPosition(compare) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  expect(picker).toHaveValue('')
  if (multipleDecoders) {
    expect(screen.getByText('Choose a Decoder to check the lanes.')).toBeVisible()
    fireEvent.mouseDown(screen.getByRole('combobox', { name: 'Decoder' }))
    fireEvent.click(screen.getByRole('option', { name: 'Vision Camera API' }))
  } else {
    expect(screen.queryByLabelText('Decoder')).not.toBeInTheDocument()
  }
  await screen.findByRole('table', { name: 'Observed zone counts' })
  expect(compare).toBeEnabled()
  expect(screen.queryByRole('table', { name: 'Template context' })).not.toBeInTheDocument()
  return client
}

it('includes the exact counts in a low-volume warning and in the counts table', async () => {
  const client = await openReview([], false, false, 651, 2, [], 'L', 167)
  const warning = screen.getByText(/low-volume unassigned movements/)
  expect(warning).toHaveTextContent(/minimum of 5 \(2 Right/)
  const finding = warning.closest('li')
  expect(finding).toHaveTextContent(/^Verify the lane permits Right before adding a detector/)
  expect(finding).toHaveTextContent('Device 7 reported 167 Through, 651 Left, and 2 Right across 96 returned bins.')
  expect(screen.getByRole('row', { name: '7 Lane Alpha 301 167 651 2 96' })).toBeVisible()
  expect(screen.queryByRole('button', { name: 'Show Lane Alpha counts' })).not.toBeInTheDocument()
  client.clear()
})

it('shows a movement addition as a review option above the evidence when a template has not confirmed it', async () => {
  const client = await openReview([], false, false, 651, 45, [], 'L', 0)
  expect(needsReview().getByText('Add a Right-turn detector to zone Lane Alpha')).toBeVisible()
  client.clear()
})

it('asks for the decoder only when more than one compatible decoder is configured', async () => {
  const client = await openReview([], false, false, 30, 0, [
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
  expect(resultFor('Recommended lane changes')).toHaveTextContent('No template selected')
  expect(needsReview().getByRole('button', { name: /Add Channel .*Lane Alpha Through/ })).toBeVisible()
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
  expect(resultFor('Recommended lane changes')).toHaveTextContent(recommended ? /1$/ : /None$/)
  expect(screen.queryByRole('table', { name: 'Template context' })).not.toBeInTheDocument()
  expect(screen.getByText(/channel 319.*lane 2.*Left/i)).toBeVisible()
  expect(configRequest).toHaveBeenCalledWith(expect.objectContaining({
    url: '/Location/2', method: 'GET',
    params: { expand: 'approaches($expand=Detectors($expand=DetectionTypes))' },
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
  fireEvent.click(screen.getByRole('button', { name: 'Compare' }))
  expect(await screen.findByText(/Get Zones failed: The built-in provider supports Econolite Vision/)).toBeVisible()
})

it.each([false, true])('uses the matched template channel unless it was edited (%s)', async edited => {
  const client = await openReview()
  ;(configRequest as jest.Mock).mockResolvedValueOnce({ id: 2, approaches: [{
    description: 'Northbound', directionTypeId: 'NB', protectedPhaseNumber: 1,
    detectors: [
      { detectorChannel: 301, dectectorIdentifier: 'Lane Alpha', movementType: 'L', laneType: 'V', laneNumber: 1 },
      { detectorChannel: 338, dectectorIdentifier: 'Lane Alpha', movementType: 'T', laneType: 'V', laneNumber: 1,
        distanceFromStopBar: 42, detectionHardware: 'Video', detectionTypes: [{ id: 4 }] },
    ],
  }] })
  fireEvent.change(screen.getByRole('combobox', { name: 'Reference template location' }), {
    target: { value: 'Standard' },
  })
  fireEvent.click(await screen.findByRole('option', { name: /Standard Intersection/ }))
  await screen.findByText(/supports these movements on the same lane/)
  fireEvent.click(screen.getByRole('button', { name: 'Add Channel 338 zone Lane Alpha Through' }))
  expect(detectorDraft().getByText('338', { exact: true })).toBeVisible()
  if (edited) changeDraftChannel(338, 411)
  fireEvent.click(detectorDraft().getByRole('button', { name: 'Add detector to editor' }))
  await screen.findByRole('table', { name: 'Observed zone counts' })
  expect(useLocationStore.getState().approaches[0].detectors[1]).toMatchObject({
    detectorChannel: edited ? 411 : 338, movementType: 'T', distanceFromStopBar: 42,
    detectionHardware: 'Video', detectionTypes: [{ id: 4 }],
  })
  client.clear()
})

it.each([false, true])('prefills Add Detector from the unique template zone and handles occupied channels (%s)', async occupied => {
  const client = await openReview()
  ;(configRequest as jest.Mock).mockResolvedValueOnce({ id: 2, approaches: [{
    description: 'Northbound', directionTypeId: 'NB', protectedPhaseNumber: 1,
    detectors: [{ id: 999, detectorChannel: occupied ? 301 : 319, dectectorIdentifier: 'Unused',
      movementType: 'R', laneType: 'V', laneNumber: 4, detectionHardware: 'Video', latencyCorrection: 7 }],
  }] })
  fireEvent.change(screen.getByRole('combobox', { name: 'Reference template location' }), {
    target: { value: 'Standard' },
  })
  fireEvent.click(await screen.findByRole('option', { name: /Standard Intersection/ }))
  const context = await screen.findByText(/Standard Intersection shows Northbound · channel .*lane 4 · Right/)
  fireEvent.click(within(context.closest('li')!).getByRole('button', { name: 'Add Detector' }))
  const dialog = within(screen.getByRole('dialog', { name: 'Add detector for zone Unused' }))
  expect(dialog.getByRole('combobox', { name: 'Approach' })).toHaveTextContent('(10)')
  expect(dialog.getByText(/Prefilled from Standard Intersection/)).toBeVisible()
  fireEvent.click(dialog.getByRole('button', { name: 'Add detector to editor' }))
  await screen.findByRole('table', { name: 'Observed zone counts' })
  const staged = useLocationStore.getState().approaches[0].detectors.find(d => d.dectectorIdentifier === 'Unused')
  expect(staged).toMatchObject({
    approachId: 10, detectorChannel: occupied ? 65 : 319, dectectorIdentifier: 'Unused',
    movementType: 'R', laneType: 'V', laneNumber: 4, detectionHardware: 'Video', latencyCorrection: 7,
  })
  expect(staged?.id).not.toBe(999)
  client.clear()
})

it('prefills template lane details and the observed movement when the template movement differs', async () => {
  const client = await openReview([], false, false, 651, 2, [], 'L', 167)
  ;(configRequest as jest.Mock).mockResolvedValueOnce({ id: 2, approaches: [{
    description: 'Northbound', directionTypeId: 'NB', protectedPhaseNumber: 1,
    detectors: [{ detectorChannel: 301, dectectorIdentifier: 'Lane Alpha',
      movementType: 'L', laneType: 'V', laneNumber: 2, detectionHardware: 'Video',
      detectionTypes: [{ id: 4 }] }],
  }] })
  fireEvent.change(screen.getByRole('combobox', { name: 'Reference template location' }), {
    target: { value: 'Standard' },
  })
  fireEvent.click(await screen.findByRole('option', { name: /Standard Intersection/ }))
  await screen.findByText('Standard Intersection shows Northbound · channel 301 · lane 2 · Left.')
  const warning = screen.getByText(/low-volume unassigned movements/).closest('li')!
  fireEvent.click(within(warning).getByRole('button', { name: 'Add Detector' }))
  const dialog = within(screen.getByRole('dialog', { name: 'Add detector for zone Lane Alpha' }))
  expect(dialog.getByText(/Prefilled lane details from Standard Intersection/)).toHaveTextContent(
    'The template lists Left on channel 301. This draft uses Right on an unused channel.'
  )
  fireEvent.click(dialog.getByRole('button', { name: 'Add detector to editor' }))
  await screen.findByRole('table', { name: 'Observed zone counts' })
  const newDetector = useLocationStore.getState().approaches[0].detectors.find(d => d.detectorChannel === 65)
  expect(newDetector).toMatchObject({
    approachId: 10, dectectorIdentifier: 'Lane Alpha', movementType: 'R', laneNumber: 2,
    detectionHardware: 'Video', detectionTypes: [],
  })
  client.clear()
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
      url: '/api/v1/LaneReconciliation/evidence',
      data: expect.objectContaining({
        locationId: 1,
        decoder: 'VisionCameraAPI',
        deviceIds: [7],
      }),
    })
  )
  expect(screen.getByText(/Unused zone Unused/)).toBeInTheDocument()
  expect(screen.getByText(/reported 80 Through \(72\.7%\).*minimum of 5/)).toBeVisible()
  fireEvent.click(
    screen.getByRole('button', {
      name: /Add Channel .* zone Lane Alpha Through/,
    })
  )
  expect(detectorDraft().getByText('65', { exact: true })).toBeVisible()
  changeDraftChannel(65, 302)
  fireEvent.click(detectorDraft().getByRole('button', { name: 'Add detector to editor' }))
  await screen.findByRole('table', { name: 'Observed zone counts' })
  expect(await screen.findByText(/Changes staged/)).toBeVisible()
  expect(useLocationStore.getState().approaches[0].detectors[1].detectorChannel).toBe(302)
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

it('blocks stale suggestions until changed inputs are rechecked against the same camera reading', async () => {
  const client = await openReview()
  const add = () => screen.queryByRole('button', { name: /Add Channel .* zone Lane Alpha Through/ })
  const minimum = screen.getByLabelText('Minimum observed count')
  fireEvent.change(minimum, { target: { value: '10' } })
  expect(add()).toBeDisabled()
  expect(useLocationStore.getState().approaches[0].detectors).toHaveLength(1)
  await waitFor(() => expect(add()).toBeEnabled())
  fireEvent.change(minimum, { target: { value: '100' } })
  await waitFor(() => expect(add()).not.toBeInTheDocument())
  expect(reportsRequest).toHaveBeenCalledTimes(1)
  expect(configRequest).toHaveBeenCalledTimes(1)
  client.clear()
})

it('rechecks while a phase is blank', async () => {
  const client = await openReview()
  act(() => useLocationStore.setState({
    approaches: useLocationStore.getState().approaches.map(a => ({ ...a, protectedPhaseNumber: '' as any })),
  }))
  const add = screen.getByRole('button', { name: /Add Channel .* zone Lane Alpha Through/ })
  expect(add).toBeDisabled()
  await waitFor(() => expect(add).toBeEnabled())
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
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

it.each([
  [43, 'Split into through and turn detectors', ['T', 'L']],
  [0, 'Change to turn-only', ['L']],
] as const)('shows the supported review action with %s through counts', async (through, label, expected) => {
  const client = await openReview([], false, false, 579, 0, [], 'TL', through)
  expect(screen.getByLabelText('Minimum observed count')).toHaveValue(5)
  expect(screen.getByText(/579 Left .*96 returned bins for zone Lane Alpha/)).toBeVisible()
  fireEvent.click(screen.getByRole('button', { name: label }))
  fireEvent.click(screen.getByRole('button', { name: 'Apply detector changes' }))
  await screen.findByRole('table', { name: 'Observed zone counts' })
  expect(useLocationStore.getState().approaches[0].detectors.map(detector => detector.movementType)).toEqual(expected)
  client.clear()
})

it('shows the two channels and stages a same-zone assignment for separate movements', async () => {
  const client = await openReview([], false, false, 579, 0, [], 'T', 43, true)
  expect(screen.getByText(/Channels 301 and 302 are separate movement entries on lane 1/)).toBeVisible()
  expect(screen.getByText(/Channel 302 zone changes from Old turn zone to Lane Alpha/)).toBeVisible()
  fireEvent.click(screen.getByRole('button', { name: 'Use the same zone for both detectors' }))
  fireEvent.click(screen.getByRole('button', { name: 'Apply detector changes' }))
  await screen.findByRole('table', { name: 'Observed zone counts' })
  expect(useLocationStore.getState().approaches[0].detectors).toEqual([
    expect.objectContaining({ detectorChannel: 301, movementType: 'T', dectectorIdentifier: 'Lane Alpha' }),
    expect.objectContaining({ detectorChannel: 302, movementType: 'L', dectectorIdentifier: 'Lane Alpha' }),
  ])
  client.clear()
})

it('lets the user narrow a combined lane instead of splitting it and stages the change', async () => {
  const client = await openReview([], false, false, 0, 0, [], 'TL')
  const remove = screen.getByRole('button', {
    name: 'Remove Channel 301 zone Lane Alpha Left',
  })
  const add = screen.getByRole('button', {
    name: /Add Channel .* zone Lane Alpha Left/,
  })
  expect(remove.closest('li')).toHaveTextContent('no L observed')
  expect(add.closest('li')).not.toHaveTextContent('no L observed')
  fireEvent.click(add)
  fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
  await waitFor(() => expect(add).toBeVisible())
  fireEvent.click(remove)
  fireEvent.click(screen.getByRole('button', { name: 'Apply detector changes' }))
  await screen.findByRole('table', { name: 'Observed zone counts' })
  expect(useLocationStore.getState().approaches[0].detectors[0].movementType).toBe('T')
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
  expect(detectorDraft().getByRole('button', { name: 'Add detector to editor' })).toBeEnabled()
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
  expect(detectorDraft().getByRole('button', { name: 'Add detector to editor' })).toBeEnabled()
  client.clear()
})

it('blocks staging an open draft after the location configuration changes', async () => {
  const client = await openReview()
  fireEvent.click(screen.getByRole('button', { name: /Add Channel .* zone Lane Alpha Through/ }))
  act(() =>
    useLocationStore.setState({
      approaches: useLocationStore.getState().approaches.map(a => ({
        ...a, detectors: a.detectors.map(d => ({ ...d, laneNumber: 2 })),
      })),
    })
  )
  expect(detectorDraft().getByRole('button', { name: 'Add detector to editor' })).toBeDisabled()
  client.clear()
})


it('lets users change the suggested detector channel and destination in its review form', async () => {
  const client = await openReview()
  const [source] = useLocationStore.getState().approaches
  act(() => useLocationStore.setState({ approaches: [
    source, { ...source, id: 20, description: 'Destination through', detectors: [] },
  ] }))
  const add = screen.getByRole('button', { name: /Add Channel .* zone Lane Alpha Through/ })
  await waitFor(() => expect(add).toBeEnabled())
  fireEvent.click(add)
  changeDraftChannel(65, 118)
  fireEvent.mouseDown(detectorDraft().getByRole('combobox', { name: 'Approach' }))
  fireEvent.click(screen.getByRole('option', { name: 'Destination through (20)' }))
  fireEvent.click(detectorDraft().getByRole('button', { name: 'Add detector to editor' }))
  await screen.findByRole('table', { name: 'Observed zone counts' })
  const [original, destination] = useLocationStore.getState().approaches
  expect(original.detectors).toHaveLength(1)
  expect(destination.detectors[0]).toMatchObject({ detectorChannel: 118, approachId: 20, movementType: 'T' })
  client.clear()
})


it('stages suggestions individually and refreshes the remaining findings from the same comparison', async () => {
  const client = await openReview([], false, false, 30, 30)
  expect(screen.queryByRole('button', { name: 'Apply selected to editor' })).not.toBeInTheDocument()
  fireEvent.click(screen.getByRole('button', { name: /Add Channel 65 zone Lane Alpha Through/ }))
  fireEvent.click(detectorDraft().getByRole('button', { name: 'Add detector to editor' }))
  await screen.findByRole('table', { name: 'Observed zone counts' })
  expect(useLocationStore.getState().approaches[0].detectors.map(d => d.movementType)).toEqual(['L', 'T'])
  fireEvent.click(await screen.findByRole('button', { name: /Add Channel 66 zone Lane Alpha Right/ }))
  fireEvent.click(detectorDraft().getByRole('button', { name: 'Add detector to editor' }))
  await screen.findByRole('table', { name: 'Observed zone counts' })
  expect(useLocationStore.getState().approaches[0].detectors.map(d => d.movementType)).toEqual(['L', 'T', 'R'])
  expect(useLocationStore.getState().savedApproaches[0].detectors).toHaveLength(1)
  expect(reportsRequest).toHaveBeenCalledTimes(1)
  client.clear()
})


it.each([
  { devices: [] },
  { devices: [{ id: 8, laneDecoders: [], canReadZones: false }] },
  { devices: [{ id: 8, laneDecoders: [], canReadZones: true }] },
])(
  'opens the approach dialog without a Lanes tab when no compatible decoder exists',
  ({ devices }) => {
    jest.clearAllMocks()
    const reconcile = jest.fn().mockResolvedValue(undefined)
    render(
      <ReconcileConfigurationButton
        date="2026-10-01"
        onDateChange={jest.fn()}
        devices={devices}
        onReconcileApproaches={reconcile}
        approachesBusy={false}
        approachReport={<div>Approach results</div>}
      />
    )
    fireEvent.click(
      screen.getByRole('button', { name: 'Reconcile Approaches' })
    )
    expect(reconcile).toHaveBeenCalledTimes(1)
    expect(screen.queryByRole('tab', { name: 'Lanes' })).not.toBeInTheDocument()
    const dialog = within(screen.getByRole('dialog', { name: 'Reconcile Approaches' }))
    expect(dialog.getByLabelText('Reconciliation date')).toBeVisible()
    expect(dialog.getByRole('button', { name: 'Compare' })).toBeVisible()
    expect(dialog.getByText('Approach results')).toBeVisible()
    expect(reportsRequest).not.toHaveBeenCalled()
  }
)

it('refreshes the approach report on every open even when a previous report exists', async () => {
  const reconcile = jest.fn().mockResolvedValue(undefined)
  render(
    <ReconcileConfigurationButton
      date="2026-10-01"
      onDateChange={jest.fn()}
      devices={[{ id: 7, laneDecoders: ['VisionCameraAPI'], canReadZones: true }]}
      onReconcileApproaches={reconcile}
      approachesBusy={false}
      approachReport={<div>Previous report</div>}
    />
  )
  const open = screen.getByRole('button', { name: 'Reconcile Approaches' })
  fireEvent.click(open)
  fireEvent.click(screen.getByRole('button', { name: 'Close' }))
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  fireEvent.click(open)
  expect(reconcile).toHaveBeenCalledTimes(2)
})

it('keeps lane findings across tab switches after a draft is canceled', async () => {
  const client = await openReview()
  fireEvent.click(screen.getByRole('button', { name: 'Add Channel 65 zone Lane Alpha Through' }))
  fireEvent.click(detectorDraft().getByRole('button', { name: 'Cancel' }))
  await screen.findByRole('tab', { name: 'Approaches' })
  fireEvent.click(screen.getByRole('tab', { name: 'Approaches' }))
  expect(screen.getByText('Mock approach results')).toBeVisible()
  fireEvent.click(screen.getByRole('tab', { name: 'Lanes' }))
  expect(screen.getByRole('button', { name: 'Add Channel 65 zone Lane Alpha Through' })).toBeEnabled()
  expect(reportsRequest).toHaveBeenCalledTimes(1)
  client.clear()
})


it('keeps the popup usable while lanes are compared and cancels when it closes', async () => {
  const client = await openReview()
  let finish!: (value: unknown) => void
  ;(reportsRequest as jest.Mock).mockImplementationOnce(
    () =>
      new Promise((resolve) => {
        finish = resolve
      })
  )
  fireEvent.click(screen.getByRole('button', { name: 'Compare' }))
  expect(screen.getByText('Reading zones and statistics…')).toBeVisible()
  expect(screen.getByRole('button', { name: 'Compare' })).toBeDisabled()
  fireEvent.click(screen.getByRole('tab', { name: 'Approaches' }))
  expect(screen.getByText('Mock approach results')).toBeVisible()
  expect(screen.getByRole('tab', { name: 'Lanes' })).toBeDisabled()
  expect(screen.getByRole('button', { name: 'Compare' })).toBeEnabled()

  const { signal } = (reportsRequest as jest.Mock).mock.calls[1][0]
  fireEvent.click(screen.getByRole('button', { name: 'Close' }))
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  expect(signal.aborted).toBe(true)
  await act(async () =>
    finish({ zoneEvidence: [], sourceDeviceIds: [7], warnings: [] })
  )
  expect(screen.queryByRole('table', { name: 'Observed zone counts', hidden: true })).not.toBeInTheDocument()
  client.clear()
})

it('shows the number of lane findings on the tab and warns when the comparison fails', async () => {
  const client = await openReview()
  const lanes = screen.getByRole('tab', { name: 'Lanes' })
  expect(lanes).toHaveAttribute('title', '2 items to check')
  expect(lanes).toHaveTextContent('2')
  ;(reportsRequest as jest.Mock).mockRejectedValueOnce(new Error('Report service unavailable'))
  fireEvent.click(screen.getByRole('button', { name: 'Compare' }))
  expect(await screen.findByRole('alert')).toHaveTextContent('Report service unavailable')
  expect(lanes).toHaveAttribute('title', 'The lane comparison failed. Open for details.')
  client.clear()
})

it('blocks Escape, backdrop and Close while approaches are compared', () => {
  const close = jest.fn()
  render(
    <ReconcileConfigurationButton
      date="2026-10-01"
      onDateChange={jest.fn()}
      devices={[]}
      onReconcileApproaches={jest.fn()}
      approachesBusy
      approachReport={null}
      wizardReviewOpen
      onCloseWizardReview={close}
    />
  )
  const dialog = screen.getByRole('dialog')
  fireEvent.keyDown(dialog, { key: 'Escape', code: 'Escape', keyCode: 27 })
  fireEvent.click(document.querySelector('.MuiDialog-container')!)
  expect(close).not.toHaveBeenCalled()
  expect(screen.getByRole('button', { name: 'Close' })).toBeDisabled()
})

it('does not repair a detector outside the selected source', async () => {
    const client = await openReview([], false, false, 30, 0, [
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
    fireEvent.click(screen.getByRole('button', { name: 'Compare' }))
    await screen.findByText(/another configured decoder may own/)
    expect(
      screen.queryByRole('button', { name: /Change Channel 302/ })
    ).not.toBeInTheDocument()
    client.clear()
})
