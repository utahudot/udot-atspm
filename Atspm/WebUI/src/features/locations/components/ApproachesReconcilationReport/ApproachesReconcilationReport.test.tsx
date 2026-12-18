import '@testing-library/jest-dom'
import {
  act,
  fireEvent,
  render,
  renderHook,
  screen,
  waitFor,
  within,
} from '@testing-library/react'
import { useLocationWizardStore } from '../LocationSetupWizard/locationSetupWizardStore'
import { useLocationStore } from '../editLocation/locationStore'
import ApproachesReconcilationReport from './ApproachesReconcilationReport'
import useDiscrepancyStatuses from './useDiscrepancyStatuses'
import { configRequest } from '@/lib/axios'
import { hasUniqueDetectorChannels } from '../editApproach/utils/checkDetectors'
import matchTemplate from '@/pages/api/approach-template-matches'
import type { NextApiRequest, NextApiResponse } from 'next'
import type { Detector } from '@/api/config'

jest.mock('@/api/config', () => ({
  ...jest.requireActual('@/api/config'),
  useGetDetectionType: () => ({ data: { value: [] } }),
  useGetLocationType: () => ({ data: { value: [] } }),
}))

jest.mock('@/stores/notifications', () => ({
  useNotificationStore: () => ({ addNotification: jest.fn() }),
}))

jest.mock('@/lib/axios', () => ({ configRequest: jest.fn() }))
const categories = {
  foundPhaseNumbers: [3],
  foundOverlapNumbers: [3],
  foundDetectorChannels: [],
  notFoundApproaches: [],
  notFoundDetectorChannels: [],
}

const resultFor = (type: string) =>
  within(screen.getByRole('list', { name: 'Results by type' })).getByText(type).closest('li')

beforeEach(() => {
  jest.clearAllMocks()
  useLocationWizardStore.getState().resetStore()
  useLocationStore.getState().resetStore()
  useLocationStore.setState({ location: { id: 1 } as any })
})

it.each([
  { noControllerEvents: true },
  { warnings: ['No controller events were found for the selected date.'] },
])('distinguishes missing data from a successful comparison with no discrepancies', (emptyDay) => {
  const matched = { ...categories, foundPhaseNumbers: [], foundOverlapNumbers: [] }
  const { rerender } = render(<ApproachesReconcilationReport categories={matched} />)
  expect(screen.getByRole('heading', { name: 'Found' })).toBeVisible()
  rerender(<ApproachesReconcilationReport categories={{ ...matched, ...emptyDay }} />)
  expect(screen.getByRole('alert')).toHaveTextContent('No comparison was performed.')
  expect(screen.queryByRole('heading', { name: 'Found' })).not.toBeInTheDocument()
  expect(screen.queryByRole('heading', { name: 'Not Found' })).not.toBeInTheDocument()
  expect(screen.queryByTestId('CheckCircleIcon')).not.toBeInTheDocument()
})

it('distinguishes a phase match from categories without activity', () => {
  render(<ApproachesReconcilationReport categories={{
    ...categories,
    foundPhaseNumbers: [],
    foundOverlapNumbers: [],
    categoryStatus: {
      vehiclePhases: 'Matched',
      vehicleOverlaps: 'NoData',
      pedestrianPhases: 'Discrepancies',
      pedestrianOverlaps: 'NoData',
      detectorChannels: 'NoData',
    },
  }} />)
  expect(resultFor('Vehicle phases')).toHaveTextContent('Matched')
  expect(resultFor('Vehicle overlaps')).toHaveTextContent('No data')
  expect(resultFor('Pedestrian phases')).toHaveTextContent('Discrepancies')
  expect(resultFor('Detector channels')).toHaveTextContent('No data')
  expect(screen.queryByRole('heading', { name: /^(Needs Review|Found|Not Found)$/ })).not.toBeInTheDocument()
})

it('counts unassigned activity and inactive assignments together for each type', () => {
  useLocationStore.setState({ approaches: [mixedApproach()] as any })
  render(<ApproachesReconcilationReport categories={{
    ...categories,
    foundPedestrianPhases: [2, 6],
    foundPedestrianOverlaps: [9],
    foundDetectorChannels: [8],
    notFoundDetectorChannels: ['118', '119'],
    detectorActivationCounts: { '117': 12, '118': 0, '119': 0 },
    missingPhaseAssignments: [
      ...missing,
      { approachId: 11, role: 'pedestrian', phaseNumber: 5, isOverlap: false },
    ],
    categoryStatus: {
      vehiclePhases: 'Discrepancies',
      vehicleOverlaps: 'Discrepancies',
      pedestrianPhases: 'Discrepancies',
      pedestrianOverlaps: 'Discrepancies',
      detectorChannels: 'Discrepancies',
    },
  }} />)
  expect(resultFor('Vehicle phases')).toHaveTextContent('2 discrepancies')
  expect(resultFor('Vehicle overlaps')).toHaveTextContent('2 discrepancies')
  expect(resultFor('Pedestrian phases')).toHaveTextContent('3 discrepancies')
  expect(resultFor('Pedestrian overlaps')).toHaveTextContent('1 discrepancy')
  expect(resultFor('Detector channels')).toHaveTextContent('3 discrepancies')
})

it('uses exact template assignments for found vehicle phases, overlaps, and detector channels', () => {
  const response = { setHeader: jest.fn(), status: jest.fn().mockReturnThis(), json: jest.fn() }
  const through = { protectedPhaseNumber: 2, directionTypeId: 'SB' }
  matchTemplate({
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    body: {
      phases: [2, 4], overlaps: [2, 5], channels: [8, 16, 40, 209],
      approaches: [{ ...through, directionTypeId: 2, id: 42 }],
      template: [
        { ...through, permissivePhaseNumber: 5, isPermissivePhaseOverlap: true,
          detectors: [{ detectorChannel: 8 }, { detectorChannel: 16 }] },
        { protectedPhaseNumber: 2, isProtectedPhaseOverlap: true,
          detectors: [{ detectorChannel: 16 }, { detectorChannel: 40, dateDisabled: '2026-12-01' }] },
      ],
    },
  } as NextApiRequest, response as unknown as NextApiResponse)
  expect(response.status).toHaveBeenCalledWith(200)
  expect(response.json).toHaveBeenCalledWith({
    phases: { 2: { approachIndex: 0, permissive: false } },
    overlaps: {
      2: { approachIndex: 1, permissive: false },
      5: { approachIndex: 0, permissive: true, destinationId: 42 },
    },
    channels: { 8: { approachIndex: 0, detectorIndex: 0, destinationId: 42 } },
  })
})

it('opens a matched detector with its template identifier and settings and stages it at the suggested approach', async () => {
  useLocationStore.setState({
    approaches: [{ id: 42, description: 'NBT PH2', protectedPhaseNumber: 2, detectors: [] }],
  })
  render(
    <ApproachesReconcilationReport
      categories={{ ...categories, foundDetectorChannels: [8, 209] }}
      reference={{
        approaches: [{ description: 'NBT PH2', detectors: [
          { detectorChannel: 8, dectectorIdentifier: 'SE', laneType: 'E',
            movementType: 'T', detectionHardware: 'Video', laneNumber: 1, latencyCorrection: 3 } as unknown as Detector,
        ] }],
        matches: { phases: {}, overlaps: {}, channels: { 8: { approachIndex: 0, detectorIndex: 0, destinationId: 42 } } },
      }}
    />
  )
  fireEvent.click(screen.getByRole('button', { name: /Review detector 8/ }))
  const dialog = within(screen.getByRole('dialog', { name: 'Configure detectors before adding' }))
  expect(dialog.getByRole('combobox', { name: 'Destination approach' })).toHaveTextContent('NBT PH2')
  expect(dialog.getByText('SE', { exact: true })).toBeVisible()
  fireEvent.click(dialog.getByRole('button', { name: 'Add detectors' }))
  expect(useLocationStore.getState().approaches[0].detectors).toEqual([
    expect.objectContaining({ detectorChannel: 8, dectectorIdentifier: 'SE', approachId: 42,
      laneType: 'E', movementType: 'T', detectionHardware: 'Video', laneNumber: 1, latencyCorrection: 3 }),
  ])
  expect(await screen.findByRole('button', { name: '209' })).toBeVisible()
})

it.each([['phase', false], ['overlap', true]])(
  'reviews a matched %s with the full approach settings',
  (kind, isOverlap) => {
    const templateApproach = {
      description: 'Template approach', protectedPhaseNumber: 3,
      isProtectedPhaseOverlap: isOverlap, permissivePhaseNumber: 7,
      pedestrianPhaseNumber: 2, pedestrianDetectors: '12', mph: 35,
      transitSignalPriorityNumber: 6,
    }
    const match = { 3: { approachIndex: 0, permissive: false } }
    render(
      <ApproachesReconcilationReport
        categories={categories}
        reference={{
          approaches: [templateApproach],
          matches: { phases: isOverlap ? {} : match, overlaps: isOverlap ? match : {}, channels: {} },
        }}
      />
    )
    fireEvent.click(screen.getByRole('button', { name: new RegExp(`Review ${kind} 3`) }))
    const dialog = within(screen.getByRole('dialog', { name: 'Configure approaches before adding' }))
    expect(dialog.getByText('Template approach', { exact: true })).toBeVisible()
    expect(dialog.getByText('35', { exact: true })).toBeVisible()
    fireEvent.click(dialog.getByRole('button', { name: 'Add approaches' }))
    expect(useLocationStore.getState().approaches).toEqual([
      expect.objectContaining(templateApproach),
    ])
  }
)

it('shows manual FYA warnings and stages regular phases and overlaps independently', async () => {
  render(
    <ApproachesReconcilationReport
      categories={{
        ...categories,
        warnings: [
          'FYA observed. Review the left-turn configuration manually.',
        ],
      }}
    />
  )
  expect(screen.getByRole('list', { name: 'Needs Review' })).toHaveTextContent(
    'Review the left-turn configuration manually'
  )
  const choices = screen.getAllByRole('button', { name: '3' })
  expect(choices).toHaveLength(2)
  fireEvent.click(choices[1])
  const addButtons = screen.getAllByRole('button', { name: /Add Selected/ })
  fireEvent.click(addButtons[1])
  fireEvent.click(screen.getByRole('button', { name: 'Add approaches' }))
  await screen.findByRole('button', { name: '3' })
  expect(useLocationStore.getState().approaches).toEqual([
    expect.objectContaining({
      protectedPhaseNumber: 3,
      isProtectedPhaseOverlap: true,
      isNew: true,
    }),
  ])
  // Adding an overlap does not mark the regular phase of the same number configured.
  fireEvent.click(screen.getByRole('button', { name: '3' }))
  fireEvent.click(screen.getAllByRole('button', { name: /Add Selected/ })[0])
  fireEvent.click(screen.getByRole('button', { name: 'Add approaches' }))
  expect(useLocationStore.getState().approaches).toHaveLength(2)
  expect(useLocationStore.getState().approaches[0]).toMatchObject({
    protectedPhaseNumber: 3,
    isProtectedPhaseOverlap: false,
  })
})

it('does not show a warning when none was returned', () => {
  render(<ApproachesReconcilationReport categories={categories} />)
  expect(screen.queryByRole('heading', { name: 'Needs Review' })).not.toBeInTheDocument()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
})

it('matches status by the individual protected/permissive overlap flags', () => {
  const approaches = [
    {
      id: 1,
      protectedPhaseNumber: 3,
      isProtectedPhaseOverlap: false,
      permissivePhaseNumber: 4,
      isPermissivePhaseOverlap: true,
      detectors: [],
    },
  ]
  const report = {
    ...categories,
    foundPhaseNumbers: [3, 4],
    foundOverlapNumbers: [3, 4],
  }
  const { result } = renderHook(() =>
    useDiscrepancyStatuses(report, approaches)
  )
  expect(result.current.itemStatuses).toMatchObject({
    'FOUND_PHASE:3': 'added',
    'FOUND_PHASE:4': 'pending',
    'FOUND_OVERLAP:3': 'pending',
    'FOUND_OVERLAP:4': 'added',
  })
})

it('keeps edited detector properties while assigning a new identity and approach', () => {
  useLocationStore.getState().addApproach(2)
  const approach = useLocationStore.getState().approaches[0]
  useLocationStore.getState().addDetector(approach.id, 119, {
    id: -1,
    approachId: -2,
    isNew: false,
    dectectorIdentifier: 'NB-18',
    laneNumber: 2,
    latencyCorrection: 0.5,
    distanceFromStopBar: 100,
  })
  const detector = useLocationStore.getState().approaches[0].detectors[0]
  expect(detector).toMatchObject({
    approachId: approach.id,
    detectorChannel: 119,
    isNew: true,
    dectectorIdentifier: 'NB-18',
    laneNumber: 2,
    latencyCorrection: 0.5,
    distanceFromStopBar: 100,
  })
  expect(detector.id).not.toBe(-1)
})

it('preserves approach draft properties without copying draft identity or detectors', () => {
  useLocationStore.getState().addApproach(3, true, {
    id: -1,
    locationId: -2,
    isNew: false,
    description: 'Northbound left',
    protectedPhaseNumber: 3,
    isProtectedPhaseOverlap: true,
    pedestrianPhaseNumber: 7,
    mph: 35,
    detectors: [{ id: -4 } as any],
  })
  const approach = useLocationStore.getState().approaches[0]
  expect(approach).toMatchObject({
    locationId: 1,
    isNew: true,
    detectors: [],
    description: 'Northbound left',
    protectedPhaseNumber: 3,
    isProtectedPhaseOverlap: true,
    pedestrianPhaseNumber: 7,
    mph: 35,
  })
  expect(approach.id).not.toBe(-1)
})

const mixedApproach = () => ({
  id: 11,
  description: 'Mixed approach',
  protectedPhaseNumber: 3,
  permissivePhaseNumber: 4,
  isPermissivePhaseOverlap: true,
  pedestrianPhaseNumber: 5,
  isPedestrianPhaseOverlap: false,
  detectors: [{ id: 99, detectorChannel: 118, dectectorIdentifier: 'NB-18' }],
})
const missing = [
  {
    approachId: 11,
    role: 'protected' as const,
    phaseNumber: 3,
    isOverlap: false,
  },
  {
    approachId: 11,
    role: 'permissive' as const,
    phaseNumber: 4,
    isOverlap: true,
  },
]

it('preserves pedestrian fields when attaching a protected overlap at a locked location', () => {
  const approach = {
    ...mixedApproach(), protectedPhaseNumber: 0, permissivePhaseNumber: 6,
    pedestrianPhaseNumber: 4, pedestrianDetectors: '17,18',
  }
  useLocationStore.getState().setLocation({ id: 1, pedsAre1to1: true, approaches: [approach] } as any)
  render(<ApproachesReconcilationReport
    categories={categories}
    reference={{
      approaches: [{ protectedPhaseNumber: 3, isProtectedPhaseOverlap: true }],
      matches: { phases: {}, overlaps: { 3: { approachIndex: 0, permissive: false, destinationId: 11 } }, channels: {} },
    }}
  />)
  fireEvent.click(screen.getByRole('button', { name: /Review overlap 3/ }))
  const dialog = within(screen.getByRole('dialog', { name: 'Configure approaches before adding' }))
  fireEvent.click(dialog.getByRole('button', { name: 'Apply approach changes' }))
  expect(useLocationStore.getState().approaches).toEqual([
    { ...approach, protectedPhaseNumber: 3, isProtectedPhaseOverlap: true },
  ])
})

it('preserves stored pedestrian fields when only attaching a permissive phase', () => {
  const approach = {
    ...mixedApproach(), permissivePhaseNumber: null, isPermissivePhaseOverlap: false,
    pedestrianPhaseNumber: 8, pedestrianDetectors: '17,18',
  }
  useLocationStore.getState().setLocation({ id: 1, pedsAre1to1: true, approaches: [approach] } as any)
  render(<ApproachesReconcilationReport
    categories={{ ...categories, foundPhaseNumbers: [6], foundOverlapNumbers: [] }}
    reference={{
      approaches: [{ protectedPhaseNumber: 3, permissivePhaseNumber: 6 }],
      matches: { phases: { 6: { approachIndex: 0, permissive: true, destinationId: 11 } }, overlaps: {}, channels: {} },
    }}
  />)
  fireEvent.click(screen.getByRole('button', { name: /Review phase 6/ }))
  const dialog = within(screen.getByRole('dialog', { name: 'Configure approaches before adding' }))
  expect(dialog.getByText('17,18')).toBeVisible()
  expect(useLocationStore.getState().approaches[0]).toEqual(approach)
  fireEvent.click(dialog.getByRole('button', { name: 'Apply approach changes' }))
  expect(useLocationStore.getState().approaches[0]).toMatchObject({
    permissivePhaseNumber: 6, pedestrianPhaseNumber: 8, pedestrianDetectors: '17,18',
  })
})

it.each(['0', null, '17,18'])('updates only the locked pedestrian phase when attaching a found phase (detectors %s)', (detectors) => {
  const approach = {
    ...mixedApproach(), protectedPhaseNumber: 0, permissivePhaseNumber: 4,
    pedestrianPhaseNumber: 0, pedestrianDetectors: detectors,
  }
  useLocationStore.getState().setLocation({ id: 1, pedsAre1to1: true, approaches: [approach] } as any)
  render(<ApproachesReconcilationReport
    categories={{ ...categories, foundPhaseNumbers: [6], foundOverlapNumbers: [] }}
    reference={{
      approaches: [{ protectedPhaseNumber: 6 }],
      matches: { phases: { 6: { approachIndex: 0, permissive: false, destinationId: 11 } }, overlaps: {}, channels: {} },
    }}
  />)
  fireEvent.click(screen.getByRole('button', { name: /Review phase 6/ }))
  fireEvent.click(screen.getByRole('button', { name: 'Apply approach changes' }))
  expect(useLocationStore.getState().approaches[0]).toMatchObject({
    protectedPhaseNumber: 6, pedestrianPhaseNumber: 6, pedestrianDetectors: detectors,
  })
})

it('mirrors a locked phase change without rewriting custom detectors or the overlap flag', () => {
  const approach = {
    ...mixedApproach(), protectedPhaseNumber: 2, pedestrianPhaseNumber: 2,
    pedestrianDetectors: '17,18', isPedestrianPhaseOverlap: true,
  }
  const { setLocation, updateApproach } = useLocationStore.getState()
  setLocation({ id: 1, pedsAre1to1: true, approaches: [approach] } as any)
  updateApproach({ ...approach, protectedPhaseNumber: 4 })
  expect(useLocationStore.getState().approaches[0]).toEqual({
    ...approach, protectedPhaseNumber: 4, pedestrianPhaseNumber: 4,
  })
})

it.each([true, false])('keeps pedestrian overlap editable with lock=%s', (locked) => {
  const approach = mixedApproach()
  useLocationStore.getState().setLocation({ id: 1, pedsAre1to1: locked, approaches: [approach] } as any)
  render(<ApproachesReconcilationReport categories={{ ...categories, missingPhaseAssignments: missing }} />)
  const card = screen.getByRole('region', { name: 'Current configuration: Mixed approach' })
  const cell = card.querySelector<HTMLElement>('[data-row="0"][data-col="9"]')!
  fireEvent.click(cell)
  expect(useLocationStore.getState().approaches[0].isPedestrianPhaseOverlap).toBe(true)
  fireEvent.keyDown(cell, { key: ' ' })
  expect(useLocationStore.getState().approaches[0].isPedestrianPhaseOverlap).toBe(false)
})

it.each([
  { locked: true, detectors: '3' },
  { locked: true, detectors: '17,18' },
  { locked: true, detectors: '1' },
  { locked: false, detectors: '17,18' },
])('preserves pedestrian detectors while typing through phase 1 with detectors $detectors and lock=$locked', ({ locked, detectors }) => {
  const approach = { ...mixedApproach(), pedestrianPhaseNumber: 8, pedestrianDetectors: detectors }
  useLocationStore.getState().setLocation({
    id: 1, pedsAre1to1: locked, approaches: [approach],
  } as any)
  render(<ApproachesReconcilationReport categories={{ ...categories, missingPhaseAssignments: missing }} />)
  const card = screen.getByRole('region', { name: 'Current configuration: Mixed approach' })
  if (detectors !== '3') expect(within(card).getByText(detectors)).toBeVisible()
  const cell = card.querySelector<HTMLElement>('[data-row="0"][data-col="2"]')!
  fireEvent.focusIn(cell)
  fireEvent.doubleClick(within(cell).getByText('3'))
  const input = within(card).getByDisplayValue('3')
  fireEvent.change(input, { target: { value: '1' } })
  fireEvent.change(input, { target: { value: '16' } })
  fireEvent.keyDown(input, { key: 'Enter' })

  const { approaches, savedApproaches } = useLocationStore.getState()
  expect(Number(approaches[0].protectedPhaseNumber)).toBe(16)
  expect(approaches[0].pedestrianPhaseNumber).toBe(locked ? 16 : 8)
  expect(approaches[0].pedestrianDetectors).toBe(detectors)
  expect(within(card).queryByText('8') !== null).toBe(!locked)
  expect(savedApproaches[0]).toEqual(approach)
})

it.each([
  { overlap: false, replace: false },
  { overlap: true, replace: false },
  { overlap: true, replace: true },
])('defaults to the existing permissive assignment (overlap=$overlap, replace=$replace)', ({ overlap, replace }) => {
  const left = {
    ...mixedApproach(), protectedPhaseNumber: 1, permissivePhaseNumber: 6,
    isPermissivePhaseOverlap: overlap,
  }
  const through = [
    { id: 12, description: 'SBT', protectedPhaseNumber: 6, detectors: [] },
    { id: 13, description: 'NBT', protectedPhaseNumber: 2, detectors: [] },
  ]
  useLocationStore.getState().setLocation({ id: 1, approaches: [left, ...through] } as any)
  render(<ApproachesReconcilationReport categories={{
    ...categories,
    missingPhaseAssignments: [{
      approachId: 11, role: 'protected', phaseNumber: 1, isOverlap: false,
      permissiveConversion: {
        options: through.map(a => ({ approachId: a.id, phaseNumber: a.protectedPhaseNumber, description: a.description })),
        defaultApproachId: 12, opposingApproachId: 13, fyaDetected: true,
      },
    }],
  }} />)
  fireEvent.click(screen.getByRole('button', { name: 'Review permissive operation' }))
  const dialog = within(screen.getByRole('dialog', { name: 'Review permissive operation' }))
  const assignment = overlap ? 'overlap 6' : 'phase 6'
  expect(dialog.getByText(/Current permissive assignment/)).toHaveTextContent(assignment)
  const phase = dialog.getByRole('combobox', { name: 'Permissive phase' })
  fireEvent.click(dialog.getByRole('radio', { name: /Permissive only/ }))
  expect(phase).toHaveTextContent('Keep current ' + assignment)
  fireEvent.click(dialog.getByRole('radio', { name: /Protected\/permissive/ }))
  expect(phase).toHaveTextContent('Keep current ' + assignment)
  if (replace) {
    fireEvent.mouseDown(phase)
    fireEvent.click(screen.getByRole('option', { name: 'Phase 2 · NBT' }))
  }
  fireEvent.click(dialog.getByRole('button', { name: 'Apply' }))
  expect(useLocationStore.getState().approaches[0]).toEqual({
    ...left, isProtectedPhaseOverlap: false,
    permissivePhaseNumber: replace ? 2 : 6, isPermissivePhaseOverlap: overlap && !replace,
  })
})

it.each([
  { defaultId: 12, selectedPhase: 6, keepProtected: false, fya: false, opposing: 13, locked: true },
  { defaultId: 12, selectedPhase: 6, keepProtected: false, fya: false, opposing: 13, locked: false },
  { defaultId: 12, selectedPhase: 6, keepProtected: true, fya: false, opposing: 13 },
  { defaultId: null, selectedPhase: 2, keepProtected: false, fya: false, opposing: 13 },
  { defaultId: 12, selectedPhase: 6, keepProtected: false, fya: true, opposing: 13 },
  { defaultId: 12, selectedPhase: 2, keepProtected: true, fya: true, opposing: 13 },
  { defaultId: 12, selectedPhase: 2, keepProtected: true, fya: true, opposing: null },
])('converts in place with FYA=$fya, protected=$keepProtected, same=$defaultId, opposing=$opposing, locked=$locked', ({
  defaultId, selectedPhase, keepProtected, fya, opposing, locked = false,
}) => {
  const left = {
    ...mixedApproach(), description: 'SBL PH1', protectedPhaseNumber: 1,
    permissivePhaseNumber: null, isPermissivePhaseOverlap: false,
    pedestrianPhaseNumber: locked ? 1 : 5, pedestrianDetectors: locked ? '1' : '17,18',
  }
  left.detectors.push({ id: 100, detectorChannel: 119, dectectorIdentifier: 'NB-19' })
  const through = [
    { id: 12, description: 'SBT PH6', protectedPhaseNumber: 6, permissivePhaseNumber: 4, detectors: [] },
    { id: 13, description: 'NBT PH2', protectedPhaseNumber: 2, detectors: [] },
  ]
  useLocationStore.getState().setLocation({ id: 1, pedsAre1to1: locked, approaches: [left, ...through] } as any)
  const before = JSON.parse(JSON.stringify(useLocationStore.getState().approaches))
  render(<ApproachesReconcilationReport categories={{
    ...categories,
    detectorActivationCounts: { '118': 252, '119': 0 },
    missingPhaseAssignments: [{
      approachId: 11, role: 'protected', phaseNumber: 1, isOverlap: false,
      permissiveConversion: {
        options: through.map(a => ({ approachId: a.id, phaseNumber: a.protectedPhaseNumber, description: a.description })),
        defaultApproachId: defaultId,
        fyaDetected: fya,
        opposingApproachId: opposing,
      },
    }],
  }} />)

  fireEvent.click(screen.getByRole('button', { name: 'Review permissive operation' }))
  const dialog = within(screen.getByRole('dialog', { name: 'Review permissive operation' }))
  const phase = dialog.getByRole('combobox', { name: 'Permissive phase' })
  const confirm = dialog.getByRole('button', { name: 'Apply' })
  expect(confirm).toBeDisabled()
  fireEvent.click(dialog.getByRole('radio', { name: keepProtected ? /Protected\/permissive/ : /Permissive only/ }))
  if (keepProtected && fya ? opposing : defaultId) {
    expect(phase).toHaveTextContent(`Phase ${selectedPhase} ·`)
  } else {
    expect(confirm).toBeDisabled()
    fireEvent.mouseDown(phase)
    fireEvent.click(screen.getByRole('option', { name: 'Phase 2 · NBT PH2' }))
  }
  fireEvent.click(confirm)
  const state = useLocationStore.getState()
  expect(state.approaches).toEqual([
    { ...before[0], protectedPhaseNumber: keepProtected ? 1 : 0, permissivePhaseNumber: selectedPhase,
      ...(locked && !keepProtected && { pedestrianPhaseNumber: 0 }),
      isProtectedPhaseOverlap: false, isPermissivePhaseOverlap: false },
    ...before.slice(1),
  ])
  expect(state.hasUnsavedChanges()).toBe(true)
  expect(configRequest).not.toHaveBeenCalled()
  expect(screen.queryByText('Not observed: protected phase 1.')).not.toBeInTheDocument()
})

it.each([false, true])('keeps a reviewed protected phase during bulk removal (pending pedestrian finding: %s)', async (pedestrian) => {
  const left = { ...mixedApproach(), description: 'SBL PH1', protectedPhaseNumber: 1,
    permissivePhaseNumber: null, isPermissivePhaseOverlap: false }
  const through = { id: 12, description: 'SBT PH6', protectedPhaseNumber: 6, permissivePhaseNumber: 4, detectors: [] }
  useLocationStore.setState({ approaches: [left, through] as any })
  useLocationWizardStore.getState().setBadApproaches([11, 12])
  render(<ApproachesReconcilationReport categories={{
    ...categories,
    missingPhaseAssignments: [
      {
        approachId: 11, role: 'protected', phaseNumber: 1, isOverlap: false,
        permissiveConversion: {
          defaultApproachId: 12,
          options: [{ approachId: 12, phaseNumber: 6, description: through.description }],
        },
      },
      { approachId: 12, role: 'permissive', phaseNumber: 4, isOverlap: false },
      ...(pedestrian ? [{ approachId: 11, role: 'pedestrian' as const, phaseNumber: 5, isOverlap: false }] : []),
    ],
  }} />)

  fireEvent.click(screen.getByRole('button', { name: 'Review permissive operation' }))
  fireEvent.click(screen.getByRole('radio', { name: /Protected\/permissive/ }))
  fireEvent.click(screen.getByRole('button', { name: 'Apply' }))
  expect(useLocationWizardStore.getState().badApproaches).toEqual(pedestrian ? [11, 12] : [12])
  fireEvent.click(await screen.findByRole('button', { name: 'Select All' }))
  fireEvent.click(screen.getByRole('button', { name: 'Remove selected' }))
  fireEvent.click(screen.getByRole('button', { name: 'Confirm removal' }))

  await waitFor(() => expect(useLocationStore.getState().approaches).toEqual([
    { ...left, permissivePhaseNumber: 6, isProtectedPhaseOverlap: false,
      pedestrianPhaseNumber: pedestrian ? null : left.pedestrianPhaseNumber },
    { ...through, permissivePhaseNumber: null, isPermissivePhaseOverlap: false },
  ]))
  expect(useLocationWizardStore.getState().badApproaches).toEqual([])
})

it('prefills Found detector identifiers and keeps a manual identifier when the channel changes', () => {
  useLocationStore.getState().setLocation({ id: 1, locationIdentifier: '1340', approaches: [mixedApproach()] } as any)
  render(<ApproachesReconcilationReport categories={{ ...categories, foundDetectorChannels: [209, 217] }} />)
  fireEvent.click(screen.getByRole('button', { name: '209' }))
  fireEvent.click(screen.getByRole('button', { name: '217' }))
  fireEvent.click(screen.getByRole('button', { name: /Add selected to/ }))
  fireEvent.click(screen.getByRole('menuitem', { name: 'Mixed approach' }))
  const dialog = within(screen.getByRole('dialog', { name: 'Configure detectors before adding' }))
  expect(dialog.getByRole('columnheader', { name: 'Detector Identifier / Zone' })).toBeVisible()
  expect(dialog.getByText('1340209', { exact: true })).toBeVisible()
  expect(dialog.getByText('1340217', { exact: true })).toBeVisible()
  const edit = (previous: string, next: string) => {
    const text = dialog.getByText(previous, { exact: true })
    fireEvent.focusIn(text.closest('[role="gridcell"]')!)
    fireEvent.doubleClick(text)
    const input = dialog.getByDisplayValue(previous)
    fireEvent.change(input, { target: { value: next } })
    fireEvent.keyDown(input, { key: 'Enter' })
  }
  edit('209', '210')
  expect(dialog.getByText('1340210', { exact: true })).toBeVisible()
  edit('1340210', 'Field zone')
  edit('210', '211')
  fireEvent.click(dialog.getByRole('button', { name: 'Add detectors' }))
  expect(useLocationStore.getState().approaches[0].detectors).toEqual(expect.arrayContaining([
    expect.objectContaining({ detectorChannel: 211, dectectorIdentifier: 'Field zone' }),
    expect.objectContaining({ detectorChannel: 217, dectectorIdentifier: '1340217' }),
  ]))
})

it('blocks bulk removal of all vehicle assignments even when a pedestrian phase remains', () => {
  const approach = mixedApproach()
  useLocationStore.setState({ approaches: [approach] as any })
  render(
    <ApproachesReconcilationReport
      categories={{ ...categories, missingPhaseAssignments: missing }}
    />
  )
  const card = screen.getByRole('region', {
    name: 'Current configuration: Mixed approach',
  })
  expect(
    screen.getAllByRole('region', {
      name: 'Current configuration: Mixed approach',
    })
  ).toHaveLength(1)
  expect(
    within(card).getByRole('table', { name: 'edit approach table' })
  ).toBeVisible()
  expect(card).toHaveTextContent('118')
  expect(card).toHaveTextContent('NB-18')
  expect(
    within(card).getByRole('button', { name: 'Remove protected phase 3' })
  ).toBeVisible()
  expect(
    within(card).getByRole('button', { name: 'Remove permissive overlap 4' })
  ).toBeVisible()
  fireEvent.click(screen.getByRole('button', { name: 'Select All' }))
  expect(screen.getByRole('button', { name: 'Remove selected' })).toBeDisabled()
  expect(useLocationStore.getState().approaches[0]).toEqual(approach)
})
it('keeps phase findings visible without offering deletion when detector data is missing', () => {
  useLocationStore.setState({ approaches: [mixedApproach()] as any })
  render(<ApproachesReconcilationReport categories={{
    ...categories,
    foundPhaseNumbers: [],
    foundOverlapNumbers: [],
    missingPhaseAssignments: missing.filter(a => a.role === 'protected'),
    categoryStatus: {
      vehiclePhases: 'Discrepancies',
      vehicleOverlaps: 'NoData',
      detectorChannels: 'NoData',
    },
  }} />)
  expect(screen.getByText('Not observed: protected phase 3.')).toBeVisible()
  expect(screen.getByText('Not evaluated')).toBeVisible()
  expect(screen.queryByRole('button', { name: /^Delete/ })).not.toBeInTheDocument()
})

it('only deletes an entire approach through the separate confirmed action', async () => {
  useLocationStore.setState({ approaches: [mixedApproach()] as any })
  render(
    <ApproachesReconcilationReport
      categories={{ ...categories, missingPhaseAssignments: missing }}
    />
  )
  fireEvent.click(
    screen.getByRole('button', {
      name: 'Delete entire approach: Mixed approach',
    })
  )
  expect(useLocationStore.getState().approaches).toHaveLength(1)
  expect(screen.getByRole('dialog')).toHaveTextContent('all 1 of its detectors, including detectors with recorded activity')
  fireEvent.click(
    screen.getByRole('button', { name: 'Delete entire approach' })
  )
  await waitFor(() => expect(useLocationStore.getState().approaches).toHaveLength(0))
})

it('displays server activity and moves a detector only after a successful save', async () => {
  const source = { ...mixedApproach(), detectors: [
    ...mixedApproach().detectors,
    { id: 100, detectorChannel: 119, dectectorIdentifier: 'NB-19' },
  ] }
  const destination = { ...mixedApproach(), id: 12, description: 'Destination through', detectors: [] }
  useLocationStore.getState().setLocation({ id: 1, approaches: [source, destination] } as any)
  ;(configRequest as jest.Mock)
    .mockRejectedValueOnce({ isAxiosError: true, response: { status: 405, data: { message: 'The Gilbert archive is read-only.' } } })
    .mockResolvedValue(undefined)
  render(<ApproachesReconcilationReport categories={{
    ...categories, missingPhaseAssignments: missing, detectorActivationCounts: { '118': 27, '119': 0 },
  }} />)
  const first = screen.getByRole('row', { name: /118 .*NB-18/ })
  expect(within(first).getByText('27 activations found')).toBeVisible()
  expect(screen.getByRole('row', { name: /119 .*NB-19/ })).toHaveTextContent('No activations found')
  fireEvent.click(within(first).getByRole('button', { name: 'Reassign channel 118' }))
  fireEvent.mouseDown(screen.getByRole('combobox', { name: 'Destination approach' }))
  fireEvent.click(screen.getByRole('option', { name: 'Destination through' }))
  fireEvent.click(screen.getByRole('button', { name: 'Reassign detector' }))
  expect(await screen.findByText('The Gilbert archive is read-only.')).toBeVisible()
  expect(useLocationStore.getState().approaches[0].detectors[0].id).toBe(99)
  fireEvent.click(screen.getByRole('button', { name: 'Reassign detector' }))
  await waitFor(() => expect(useLocationStore.getState().approaches[1].detectors[0]).toMatchObject({ id: 99, approachId: 12, detectorChannel: 118 }))
  expect(configRequest).toHaveBeenCalledWith({ method: 'POST', url: '/Detector/99/Reassign', data: { sourceApproachId: 11, targetApproachId: 12 } })
  expect(useLocationStore.getState().savedApproaches[1].detectors[0].id).toBe(99)

  fireEvent.click(await screen.findByRole('button', { name: 'Delete channel 119' }))
  fireEvent.click(screen.getByRole('button', { name: 'Delete detector' }))
  await waitFor(() => expect(useLocationStore.getState().approaches[0].detectors).toHaveLength(0))
})

it('offers reassign and delete directly on an unobserved detector outside a flagged approach', async () => {
  const source = mixedApproach()
  const destination = { ...mixedApproach(), id: 12, description: 'Destination through', detectors: [] }
  useLocationStore.getState().setLocation({ id: 1, approaches: [source, destination] } as any)
  ;(configRequest as jest.Mock).mockResolvedValue(undefined)
  render(<ApproachesReconcilationReport categories={{ ...categories, notFoundDetectorChannels: ['118'] }} />)
  const list = screen.getByRole('region', { name: 'Not Found detector channels' })
  expect(within(list).getByText('Mixed approach')).toBeVisible()
  fireEvent.click(within(list).getByRole('button', { name: 'Reassign channel 118' }))
  fireEvent.mouseDown(screen.getByRole('combobox', { name: 'Destination approach' }))
  fireEvent.click(screen.getByRole('option', { name: 'Destination through' }))
  fireEvent.click(screen.getByRole('button', { name: 'Reassign detector' }))
  expect(await within(list).findByText('Destination through')).toBeVisible()
  fireEvent.click(await within(list).findByRole('button', { name: 'Delete channel 118' }))
  fireEvent.click(screen.getByRole('button', { name: 'Delete detector' }))
  await waitFor(() => expect(useLocationStore.getState().approaches[1].detectors).toHaveLength(0))
  expect(await within(list).findByText('No unobserved detector channels to review.')).toBeVisible()
})

it.each([false, true])('bulk deletes from the top toolbar and retains failed selections (%s)', async (failed) => {
  const source = { ...mixedApproach(), detectors: [
    ...mixedApproach().detectors,
    { id: 100, detectorChannel: 119 },
    { id: 101, detectorChannel: 120 },
  ] }
  useLocationStore.getState().setLocation({ id: 1, approaches: [source] } as any)
  ;(configRequest as jest.Mock).mockImplementation(async ({ url }) => {
    if (failed && url === '/Detector/100') throw new Error('Test deletion error')
  })
  render(<ApproachesReconcilationReport categories={{
    ...categories, notFoundDetectorChannels: ['118', '119'], missingPhaseAssignments: [missing[0]],
  }} />)
  const phase = screen.getByRole('checkbox', { name: 'Select Mixed approach - protected phase 3' })
  const toolbar = within(screen.getByRole('group', { name: 'Not Found selection actions' }))
  const list = within(screen.getByRole('region', { name: 'Not Found detector channels' }))
  expect(list.queryByRole('button', { name: 'Select all detector channels' })).not.toBeInTheDocument()
  expect(list.queryByRole('button', { name: 'Delete selected detectors' })).not.toBeInTheDocument()
  expect(toolbar.getByRole('button', { name: 'Remove selected' })).toBeDisabled()
  fireEvent.click(toolbar.getByRole('button', { name: 'Select all detector channels' }))
  expect(list.getByRole('button', { name: '118' })).toHaveAttribute('aria-pressed', 'true')
  expect(list.getByRole('button', { name: '119' })).toHaveAttribute('aria-pressed', 'true')
  fireEvent.click(toolbar.getByRole('button', { name: 'Remove selected' }))
  expect(screen.getByRole('dialog')).toHaveTextContent('Delete 2 selected detectors?')
  expect(configRequest).not.toHaveBeenCalled()
  fireEvent.click(screen.getByRole('button', { name: 'Confirm detector deletion' }))
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  expect(phase).not.toBeChecked()
  expect(configRequest).toHaveBeenCalledTimes(2)
  expect(useLocationStore.getState().approaches[0].detectors.map((d) => d.detectorChannel))
    .toEqual(failed ? [119, 120] : [120])
  if (failed) expect(list.getByRole('button', { name: '119' })).toHaveAttribute('aria-pressed', 'true')
})

it('does not offer removal for a stale assignment whose number changed', () => {
  useLocationStore.setState({
    approaches: [{ ...mixedApproach(), protectedPhaseNumber: 7 }] as any,
  })
  render(
    <ApproachesReconcilationReport
      categories={{ ...categories, missingPhaseAssignments: [missing[0]] }}
    />
  )
  expect(
    screen.queryByRole('button', { name: /protected phase 3/ })
  ).not.toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Remove selected' })).toBeDisabled()
})
it('legacy whole-approach results never imply permission to clear individual fields', () => {
  useLocationStore.setState({ approaches: [mixedApproach()] as any })
  render(
    <ApproachesReconcilationReport
      categories={{
        ...categories,
        notFoundApproaches: [{ id: 11, description: 'Mixed approach' }],
      }}
    />
  )
  expect(screen.getByRole('button', { name: 'Remove selected' })).toBeDisabled()
  expect(
    screen.getByRole('button', {
      name: 'Delete entire approach: Mixed approach',
    })
  ).toBeVisible()
})

it('removes only the selected overlap, preserving unselected missing fields and other approaches', () => {
  const first = mixedApproach()
  const second = {
    ...mixedApproach(),
    id: 12,
    description: 'Other approach',
    detectors: [],
  }
  useLocationStore.setState({ approaches: [first, second] as any })
  render(
    <ApproachesReconcilationReport
      categories={{ ...categories, missingPhaseAssignments: missing }}
    />
  )
  fireEvent.click(screen.getByRole('button', { name: 'Select All' }))
  fireEvent.click(
    screen.getByRole('button', {
      name: 'Remove permissive overlap 4',
    })
  )
  fireEvent.click(screen.getByRole('button', { name: 'Confirm removal' }))
  expect(useLocationStore.getState().approaches[0]).toMatchObject({
    protectedPhaseNumber: 3,
    permissivePhaseNumber: null,
    pedestrianPhaseNumber: 5,
    detectors: first.detectors,
  })
  expect(useLocationStore.getState().approaches[1]).toEqual(second)
})

it('offers only whole approach deletion for the last vehicle assignment', () => {
  const approach = { ...mixedApproach(), permissivePhaseNumber: null }
  useLocationStore.setState({ approaches: [approach] as any })
  render(
    <ApproachesReconcilationReport
      categories={{ ...categories, missingPhaseAssignments: [missing[0]] }}
    />
  )
  expect(
    screen.queryByRole('button', { name: 'Remove protected phase 3' })
  ).not.toBeInTheDocument()
  expect(
    screen.queryByRole('checkbox', { name: /Select Mixed approach/ })
  ).not.toBeInTheDocument()
  expect(
    screen.getByRole('button', {
      name: 'Delete entire approach: Mixed approach',
    })
  ).toBeVisible()
})
it('sets protected phase to zero while retaining a permissive overlap and detectors', () => {
  const approach = mixedApproach()
  useLocationStore.setState({ approaches: [approach] as any })
  render(
    <ApproachesReconcilationReport
      categories={{ ...categories, missingPhaseAssignments: missing }}
    />
  )
  fireEvent.click(
    screen.getByRole('button', { name: 'Remove protected phase 3' })
  )
  fireEvent.click(screen.getByRole('button', { name: 'Confirm removal' }))
  expect(useLocationStore.getState().approaches[0]).toMatchObject({
    protectedPhaseNumber: 0,
    permissivePhaseNumber: 4,
    detectors: approach.detectors,
  })
  expect(
    screen.queryByRole('button', { name: 'Remove permissive overlap 4' })
  ).not.toBeInTheDocument()
})

it('removes overlap 3 without removing regular phase 3 on the same approach', () => {
  const approach = { ...mixedApproach(), permissivePhaseNumber: 3 }
  useLocationStore.setState({ approaches: [approach] as any })
  render(
    <ApproachesReconcilationReport
      categories={{
        ...categories,
        missingPhaseAssignments: [{ ...missing[1], phaseNumber: 3 }],
      }}
    />
  )
  fireEvent.click(
    screen.getByRole('button', { name: 'Remove permissive overlap 3' })
  )
  fireEvent.click(screen.getByRole('button', { name: 'Confirm removal' }))
  expect(useLocationStore.getState().approaches[0]).toMatchObject({
    protectedPhaseNumber: 3,
    permissivePhaseNumber: null,
    detectors: approach.detectors,
  })
})


it('mixed removal preserves unsaved assignments and resets only unpersisted edits', async () => {
  ;(configRequest as jest.Mock).mockResolvedValue(undefined)
  const first = mixedApproach()
  const other = { ...mixedApproach(), id: 12, description: 'Other', detectors: [
    { id: 100, detectorChannel: 118 },
  ] }
  useLocationStore.getState().setLocation({ id: 1, approaches: [first, other] } as any)
  useLocationStore.getState().updateApproach({ ...other, description: 'Unsaved other' } as any)
  render(<ApproachesReconcilationReport categories={{
    ...categories, foundPhaseNumbers: [], foundOverlapNumbers: [],
    missingPhaseAssignments: [{ approachId: first.id, role: 'protected', phaseNumber: 3, isOverlap: false }],
    notFoundDetectorChannels: ['118'],
  }} />)
  fireEvent.click(screen.getByRole('button', { name: 'Select All' }))
  fireEvent.click(screen.getByRole('button', { name: 'Remove selected' }))
  expect(screen.getByRole('dialog')).toHaveTextContent('Channel 118 on Unsaved other')
  fireEvent.click(screen.getByRole('button', { name: 'Confirm removal' }))
  await act(async () => {})
  expect(configRequest).toHaveBeenCalledWith(expect.objectContaining({ url: '/Detector/100', method: 'DELETE' }))
  expect(configRequest).toHaveBeenCalledWith(expect.objectContaining({ url: '/Detector/99', method: 'DELETE' }))
  expect(useLocationStore.getState().approaches[0]).toMatchObject({ protectedPhaseNumber: 0, detectors: [] })
  expect(useLocationStore.getState().hasUnsavedChanges()).toBe(true)
  act(() => useLocationStore.getState().resetApproaches())
  expect(useLocationStore.getState().approaches[0]).toMatchObject({ protectedPhaseNumber: 3, detectors: [] })
  expect(useLocationStore.getState().approaches[1].description).toBe('Other')
  expect(useLocationStore.getState().hasUnsavedChanges()).toBe(false)
})

it('reconciliation draft channels participate in subsequent duplicate checks', () => {
  const approach = mixedApproach()
  useLocationStore.getState().setLocation({ id: 1, approaches: [approach] } as any)
  render(<ApproachesReconcilationReport categories={{
    ...categories, foundPhaseNumbers: [], foundOverlapNumbers: [], foundDetectorChannels: [119],
  }} />)
  fireEvent.click(screen.getByRole('button', { name: '119' }))
  fireEvent.click(screen.getByRole('button', { name: /Add selected to/ }))
  fireEvent.click(screen.getByRole('menuitem', { name: approach.description }))
  fireEvent.click(screen.getByRole('button', { name: 'Add detectors' }))
  const added = useLocationStore.getState().approaches[0].detectors.find(d => d.detectorChannel === 119)!
  expect(added.approachId).toBe(approach.id)
  expect(hasUniqueDetectorChannels(useLocationStore.getState().channelMap).isValid).toBe(true)
  act(() => useLocationStore.getState().updateDetector(99, 'detectorChannel', 119))
  const duplicate = hasUniqueDetectorChannels(useLocationStore.getState().channelMap)
  expect(duplicate.isValid).toBe(false)
  expect(Object.keys(duplicate.errors).sort()).toEqual(['99', String(added.id)].sort())
  act(() => useLocationStore.getState().updateDetector(99, 'detectorChannel', 118))
  act(() => useLocationStore.getState().updateDetector(added.id, 'detectorChannel', 118))
  expect(hasUniqueDetectorChannels(useLocationStore.getState().channelMap).isValid).toBe(false)
  act(() => useLocationStore.getState().resetApproaches())
  expect([...useLocationStore.getState().channelMap.entries()]).toEqual([[99, 118]])
})


it('discarding an added detector removes its validation entry without saving other drafts', () => {
  const approach = mixedApproach()
  useLocationStore.getState().setLocation({ id: 1, approaches: [approach] } as any)
  useLocationStore.getState().updateApproach({ ...approach, protectedPhaseNumber: 0 } as any)
  useLocationStore.getState().addDetector(approach.id, 119, { dectectorIdentifier: 'NB-19', laneNumber: 2 })
  const added = useLocationStore.getState().approaches[0].detectors[0]
  useLocationStore.getState().deleteDetector(added.id)
  expect(configRequest).not.toHaveBeenCalled()
  expect(useLocationStore.getState().channelMap.has(added.id)).toBe(false)
  expect(useLocationStore.getState().hasUnsavedChanges()).toBe(true)
  useLocationStore.getState().resetApproaches()
  expect(useLocationStore.getState().approaches[0]).toEqual(approach)
})
