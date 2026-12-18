import approachScenarios from './fixtures/approachMockScenarios.json'
import { expect, test, type Page } from '@playwright/test'
import {
  loadMockScenario,
  mockScenarios,
} from './fixtures/mockScenarios'

// Exercise the production location editor. Only its HTTP boundary is replaced;
// reconciliation, selection, staging and save serialization all run normally.
const locationId = 990001
test.use({ serviceWorkers: 'block' })
const enums = {
  DirectionTypes: ['NA', 'NB', 'SB', 'EB', 'WB'],
  MovementTypes: ['NA', 'T', 'R', 'L', 'TR', 'TL', 'NW', 'LTR'],
  LaneTypes: ['NA', 'V'],
  DetectionHardwareTypes: ['Unknown', 'Video'],
  DetectionTypes: ['Unknown', 'Basic', 'Advanced', 'Count', 'LaneByLaneCount'],
}
const metadata = `<Schema>${Object.entries(enums)
  .map(
    ([name, values]) =>
      `<EnumType Name="${name}">${values.map((name, value) => `<Member Name="${name}" Value="${value}"/>`).join('')}</EnumType>`
  )
  .join('')}</Schema>`

// One type's entry in the summary bar at the top of a report.
const summary = (page: Page, report: 'Results by type' | 'Lane results', type: string) =>
  page.getByRole('list', { name: report }).getByRole('listitem')
    .filter({ has: page.getByText(type, { exact: true }) })

async function openScenario(page: Page, index: number, lanes = true, approachScenario?: typeof approachScenarios[number], decoder = 'VisionCameraAPI', unusedZone = false, configure?: (fixture: ReturnType<typeof loadMockScenario>) => void, guided = false) {
  // Leaflet's pending zoom transition can outlive the General tab on unmount.
  await page.addInitScript('window.L_DISABLE_3D = true')
  await page.clock.setFixedTime(new Date(2026, 9, 1, 12))

  const fixture = loadMockScenario(index)
  if (approachScenario) fixture.approaches = approachScenario.location.approaches.map(a => ({
    ...a,
    directionTypeId: 'directionTypeId' in a ? (a.directionTypeId === 2 ? 'SB' : 'NB') : 'NA',
    detectors: a.detectors.map(d => ({
      ...d, detectionTypes: [], laneType: 'V', detectionHardware: 'Video',
      movementType: 'movementType' in d && d.movementType === 3 ? 'L' : 'T',
    })),
  })) as any
  if (unusedZone) {
    fixture.inventory[0].names.push('SB-36')
    fixture.evidence.push({ deviceId: 1, zoneName: 'SB-36', through: 1, left: 0, right: 0, bins: 1 })
  }
  configure?.(fixture)
  const device = {
    id: 1,
    deviceStatus: 'Active',
    deviceType: 'FIRCamera',
    deviceIdentifier: 'mock-camera',
    ipaddress: '192.0.2.1',
    deviceConfiguration: {
      port: 80,
      decoders: ['JsonToVisionCameraStatisticEventDecoder', ...(lanes ? [decoder] : [])],
    },
  }
  const location = {
    id: locationId,
    locationIdentifier: 'MOCK',
    pedsAre1to1: approachScenario?.location.pedsAre1to1 ?? false,
    primaryName: 'Mock',
    secondaryName: 'Intersection',
    latitude: 40,
    longitude: -111,
    start: '2026-01-01T00:00:00',
    areas: [],
    devices: [device],
    approaches: fixture.approaches.map((a) => ({
      ...a,
      locationId,
      detectors: a.detectors.map((d) => ({
        ...d,
        dateAdded: '2026-01-01T00:00:00',
        detectionTypes: [{ id: 4, abbreviation: 'LaneByLaneCount' }],
      })),
    })),
  }
  const secondLocation = {
    ...location, id: locationId + 1, locationIdentifier: 'SECOND',
    devices: [{ ...device, id: 2 }], approaches: [],
  }
  const writes: any[] = []
  const deletions: { kind: string; id: number }[] = []
  const reports: any[] = []
  const zoneRequests: unknown[] = []
  const unexpected: string[] = []
  page.on('pageerror', (error) => unexpected.push(error.message))
  let syncs = 0
  const approachDates: (string | null)[] = []
  const origin = new URL(test.info().project.use.baseURL as string).origin
  await page.context().addCookies([
    { name: 'loggedIn', value: 'true', url: origin },
    { name: 'claims', value: 'Admin', url: origin },
  ])
  // Deny all API fallthrough, including writes and camera access. Test data
  // cannot reach a real service even if a new endpoint is introduced.
  await page.route('**/*', async (route) => {
    const request = route.request()
    const url = new URL(request.url())
    const path = url.pathname
    const json = (body: unknown) => route.fulfill({ json: body })
    if (path === '/api/get-env')
      return json({
        CONFIG_URL: `${origin}/mock/config`,
        REPORTS_URL: `${origin}/mock/reports`,
        IDENTITY_URL: `${origin}/mock/identity`,
        DATA_URL: `${origin}/mock/data`,
        MAP_DEFAULT_LATITUDE: '40',
        MAP_DEFAULT_LONGITUDE: '-111',
        MAP_DEFAULT_ZOOM: '12',
        MAP_TILE_LAYER: '',
        MAP_TILE_ATTRIBUTION: 'Mock',
      })
    if (path === '/api/google/tiles/session')
      return route.fulfill({
        status: 503,
        json: { error: 'Map tiles disabled in reconciliation tests' },
      })
    if (path === '/api/feature-flags')
      return json({ speedManagementTool: false })
    if (path === '/api/lane-reconciliation' && request.method() === 'POST')
      return route.continue()
    if (path.endsWith('/Profile'))
      return json({ firstName: 'Mock', lastName: 'Admin' })
    if (path.endsWith('/$metadata'))
      return route.fulfill({ contentType: 'application/xml', body: metadata })
    if (path.endsWith('/testDownloadEnabled')) return json(guided)
    if (guided && path.endsWith('/SaveTemplatedLocation')) {
      return json({ ...location, ...request.postDataJSON(), id: locationId })
    }
    if (path.endsWith(`/Location/${locationId}`))
      return json(guided ? { value: [location] } : location)
    if (path.endsWith(`/Location/${secondLocation.id}`))
      return json(secondLocation)
    if (
      path.endsWith('/GetLatestVersionOfAllLocations') ||
      path.endsWith('/GetLocationsForSearch')
    )
      return json({ value: [location, secondLocation] })
    if (path.endsWith('/SyncLocation')) {
      syncs++
      approachDates.push(url.searchParams.get('date'))
      return json(approachScenario?.expected ?? {})
    }
    if (path.includes('/Device/GetActiveDevicesByLocation'))
      return json([device])
    if (path.endsWith('/Detector/retrieveDetectionData')) {
      zoneRequests.push(request.postDataJSON())
      return json(request.postDataJSON().configurationDeviceId === 2 ? ['Second camera zone'] : fixture.inventory[0].names)
    }
    if (path.endsWith('/TurningMovementCounts/decoders'))
      return json([{ name: decoder, supportsLaneReconciliation: true }])
    if (path.endsWith(`/LaneReconciliation/capabilities/${locationId}`))
      return json([{ id: device.id, deviceIdentifier: device.deviceIdentifier, laneDecoders: lanes ? [decoder] : [], canReadZones: true }])
    if (path.endsWith(`/LaneReconciliation/capabilities/${secondLocation.id}`))
      return json([{ id: 2, laneDecoders: [], canReadZones: true }])
    if (path.endsWith('/LaneReconciliation/evidence')) {
      reports.push(request.postDataJSON())
      return json({
        zoneEvidence: fixture.evidence,
        sourceDeviceIds: [1],
        warnings: unusedZone ? ['Another camera returned incomplete data'] : [],
      })
    }
    const deletion = path.match(/\/(Approach|Detector)\/(\d+)$/)
    if (deletion && request.method() === 'DELETE') {
      deletions.push({ kind: deletion[1], id: Number(deletion[2]) })
      return route.fulfill({ status: 204 })
    }
    if (path.endsWith('/UpsertApproach')) {
      const body = request.postDataJSON()
      writes.push(body)
      return json({ ...body, id: body.id || 10000 + writes.length })
    }
    if (path.startsWith('/mock/') && request.method() === 'GET')
      return json({ value: [] })
    if (
      path.startsWith('/api/') ||
      path.startsWith('/mock/') ||
      request.method() !== 'GET' ||
      url.origin !== origin
    ) {
      unexpected.push(`${request.method()} ${path}`)
      return route.abort()
    }
    return route.continue()
  })
  await page.goto(guided ? '/admin/locations' : `/admin/locations/${locationId}`)
  await expect(page.locator('.leaflet-container').first()).toBeVisible()
  if (guided) {
    await page.getByRole('button', { name: 'New Location' }).click()
    const form = page.getByRole('dialog')
    await form.getByLabel('Location Identifier').fill('GUIDED')
    await form.getByRole('checkbox', { name: 'Copy existing Location' }).check()
    await form.getByRole('combobox', { name: 'Location' }).fill('MOCK')
    await page.getByRole('option', { name: 'MOCK - Mock @ Intersection' }).click()
    await form.getByLabel('Latitude').fill('40')
    await form.getByLabel('Longitude').fill('-111')
    await form.getByLabel('Device IP Address - FIRCamera').fill('192.0.2.1')
    await form.getByRole('button', { name: 'Create Location' }).click()
    await expect(page.getByRole('tab', { name: 'General' })).toHaveAttribute('aria-selected', 'true')
    await page.getByRole('button', { name: 'Next', exact: true }).click()
    await page.getByRole('button', { name: 'Run Reconciliation' }).click()
  } else {
    await page.getByRole('tab', { name: 'Approaches', exact: true }).click()
    await page
      .getByRole('button', { name: 'Reconcile Approaches', exact: true })
      .click()
  }
  await expect.poll(() => syncs).toBe(1)
  expect(approachDates).toEqual(['2026-09-30'])
  if (lanes && !guided) {
    // Lanes are compared with the approaches. The tab opens once that finishes.
    await page.getByRole('tab', { name: 'Lanes', exact: true }).click()
    const minimum = page.getByLabel('Minimum observed count')
    await expect(minimum).toHaveValue('5')
    const serverReview = page.waitForResponse(
      (response) => new URL(response.url()).pathname === '/api/lane-reconciliation'
    )
    await minimum.fill('25')
    expect((await serverReview).ok()).toBe(true)
    await expect(
      page.getByRole('table', { name: 'Observed zone counts' })
    ).toBeVisible()
    expect(reports).toHaveLength(1)
    expect(reports[0]).toMatchObject({
      locationIdentifier: 'MOCK',
      locationId,
      decoder,
      deviceIds: [1],
      start: '2026-09-30T00:00',
      end: '2026-10-01T00:00',
    })
  }
  return {
    fixture, writes, deletions, reports, unexpected, zoneRequests, approachDates,
    get approachComparisons() { return syncs },
  }
}

test('changing the shared reconciliation date invalidates both reports and queries the new day', async ({ page }) => {
  const state = await openScenario(page, 0)
  const dialog = page.getByRole('dialog', { name: /^Reconcile Approaches/ })
  const date = dialog.getByLabel('Reconciliation date')
  await date.fill('2026-09-29')
  await expect(dialog.getByRole('table', { name: 'Observed zone counts' })).toBeHidden()
  await dialog.getByRole('tab', { name: 'Approaches' }).click()
  await expect(dialog.getByRole('heading', { name: 'Found', exact: true })).toBeHidden()
  await dialog.getByRole('button', { name: 'Compare', exact: true }).click()
  await expect(dialog.getByRole('heading', { name: 'Found', exact: true })).toBeVisible()
  await dialog.getByRole('tab', { name: 'Lanes' }).click()
  await expect(dialog.getByRole('table', { name: 'Observed zone counts' })).toBeVisible()

  expect(state.approachDates).toEqual(['2026-09-30', '2026-09-29'])
  expect(state.reports[1]).toMatchObject({
    start: '2026-09-29T00:00',
    end: '2026-09-30T00:00',
    locationId,
  })
})

for (const lanes of [false, true]) {
  test(`guided setup opens the approach report ${lanes ? 'with' : 'without'} a lane decoder`, async ({ page }) => {
    const scenario = await openScenario(
      page, 0, lanes, approachScenarios[0], undefined, false, undefined, true
    )
    const dialog = page.getByRole('dialog', { name: /^Reconcile Approaches/ })
    await expect(dialog.getByRole('list', { name: 'Results by type' })).toBeVisible()
    await expect(dialog.getByRole('tab', { name: 'Lanes' })).toHaveCount(lanes ? 1 : 0)
    if (lanes) {
      await dialog.getByRole('tab', { name: 'Lanes' }).click()
      await expect(dialog.getByRole('table', { name: 'Observed zone counts' })).toBeVisible()
    }

    await dialog.getByRole('button', { name: 'Close', exact: true }).click()
    await expect(dialog).toBeHidden()
    await expect(page.getByRole('button', { name: 'Run Reconciliation' })).toBeEnabled()
    expect(scenario.approachComparisons).toBe(1)
  })
}

const expected = [
  [
    [118, 'T'],
    [65, 'R'],
  ],
  [
    [118, 'T'],
    [65, 'L'],
  ],
  [
    [118, 'L'],
    [65, 'T'],
  ],
  [
    [118, 'T'],
    [65, 'L'],
    [66, 'R'],
  ],
  [
    [118, 'L'],
    [119, 'R'],
    [65, 'T'],
  ],
  [[118, 'T']],
  [
    [118, 'T'],
    [119, 'L'],
    [120, 'R'],
  ],
  [
    [118, 'TL'],
    [119, 'TR'],
  ],
  [[118, 'T']],
  [
    [118, 'T'],
    [119, 'T'],
  ],
  [[118, 'T'], [119, 'R']],
]
const additions = [1, 1, 1, 2, 1, 0, 0, 0, 0, 0, 1]
for (const [index, scenario] of mockScenarios.entries()) {
  test(scenario.name, async ({ page }) => {
    const state = await openScenario(page, index)
    const dialog = page.getByRole('dialog')
    await expect(summary(page, 'Lane results', 'Recommended lane changes')).toContainText('No template selected')
    const hasWarnings = [5, 7, 8, 10].includes(index)
    await expect(summary(page, 'Lane results', 'Needs review')).toContainText(
      hasWarnings ? /[1-9]$/ : additions[index] ? new RegExp(`${additions[index]}$`) : /None$/
    )
    if (index === 5)
      await expect(
        dialog.getByText(/Zero counts do not establish a turn-only lane/)
      ).toBeVisible()
    if (index === 7)
      await expect(
        dialog.getByText(/overlapping movement assignments can double-count/)
      ).toBeVisible()
    if (index === 8)
      await expect(
        dialog.getByText(/low-volume unassigned movements/)
      ).toBeVisible()
    if (index < 2)
      await expect(
        dialog.getByText(
          new RegExp(
            'Channel 118 zone NB-18 will change from Through/.* to Through'
          )
        )
      ).toBeVisible()
    if (index === 9) {
      const rows = dialog.getByRole('table').getByRole('row')
      await expect(rows).toHaveCount(3)
      await expect(rows.nth(1)).toContainText('NB-18')
      await expect(rows.nth(1)).toContainText('120')
      await expect(rows.nth(2)).toContainText('NB-19')
      await expect(rows.nth(2)).toContainText('85')
    }
    const choices = dialog.getByRole('button', {
      name: /^(Add|Remove|Change) Channel|^Split into through and turn detectors$|^Use the same zone for both detectors$/,
    })
    await expect(choices).toHaveCount(additions[index] + (index === 5 ? 1 : 0))
    await expect(dialog.getByRole('button', { name: 'Apply selected to editor' })).toHaveCount(0)
    const count = await choices.count()
    for (let step = 0; step < count; step++) {
      await choices.first().click()
      const editor = page.getByRole('dialog', { name: /^(Add detector for|Edit detector Channel|Remove detector Channel|Review detector changes)/ })
      expect(state.writes).toHaveLength(0)
      await editor.getByRole('button', { name: /^(Add detector to editor|Apply detector changes|Remove Channel \d+ from draft)$/ }).click()
      await expect(
        dialog.getByText(/Changes staged in the location editor/)
      ).toBeVisible()
      await expect(dialog.getByRole('table', { name: 'Observed zone counts' })).toBeVisible()
    }
    expect(state.writes).toHaveLength(0)
    await dialog.getByRole('button', { name: 'Close', exact: true }).click()
    await page
      .getByRole('button', { name: 'save approach', exact: true })
      .click()
    await expect.poll(() => state.writes.length).toBe(1)
    const detectors = state.writes[0].detectors
    const actual = detectors
      .map((d: any) => [d.detectorChannel, enums.MovementTypes[d.movementType]])
      .sort((a: any, b: any) => a[0] - b[0])
    expect(actual).toEqual(
      [...expected[index]].sort((a, b) => Number(a[0]) - Number(b[0]))
    )
    for (const d of detectors) {
      expect(d.dectectorIdentifier).toBe(
        index === 9 && d.detectorChannel === 119 ? 'NB-19' : 'NB-18'
      )
      expect(d.laneNumber).toBe(
        [7, 9].includes(index) && d.detectorChannel === 119 ? 2 : 1
      )
    }
    expect(state.unexpected).toEqual([])
  })
}

test('Get Zones remains available without a lane decoder', async ({
  page,
}) => {
  const state = await openScenario(page, 0, false)
  const dialog = page.getByRole('dialog', { name: 'Reconcile Approaches', exact: true })
  await expect(dialog.getByLabel('Reconciliation date')).toBeVisible()
  await expect(dialog.getByRole('button', { name: 'Compare', exact: true })).toBeVisible()
  await expect(
    page.getByRole('tab', { name: 'Lanes', exact: true })
  ).toHaveCount(0)
  await dialog.getByRole('button', { name: 'Close', exact: true }).click()
  await page.getByRole('button', { name: 'Get Zones', exact: true }).click()
  await expect(page.getByText('Found Zones', { exact: true })).toBeVisible()
  expect(state.reports).toEqual([])
  expect(state.zoneRequests).toEqual([{ configurationDeviceId: 1 }])
  await page.evaluate(() => {
    window.dispatchEvent(new Event('blur'))
    window.dispatchEvent(new Event('focus'))
    window.dispatchEvent(new Event('offline'))
    window.dispatchEvent(new Event('online'))
  })
  const refresh = page.getByRole('button', { name: 'Get Zones', exact: true })
  await expect(refresh).toBeEnabled()
  await refresh.click()
  await expect.poll(() => state.zoneRequests.length).toBe(2)
  await expect(refresh).toBeEnabled()
  expect(state.zoneRequests).toHaveLength(2)
  expect(state.writes).toEqual([])
  expect(state.unexpected).toEqual([])
})

test('Get Zones refreshes the open panel when switching locations', async ({ page }) => {
  const state = await openScenario(page, 0)
  await page.getByRole('button', { name: 'Close', exact: true }).click()
  await page.getByRole('button', { name: 'Get Zones', exact: true }).click()
  const firstZone = page.getByText(state.fixture.inventory[0].names[0], { exact: true })
  await expect(firstZone.first()).toBeVisible()
  await page.getByRole('combobox', { name: 'Location', exact: true }).fill('SECOND')
  await page.getByRole('option', { name: /SECOND -/ }).click()
  await expect(page.getByText('Second camera zone', { exact: true })).toBeVisible()
  await expect(firstZone).toHaveCount(0)
  expect(state.zoneRequests.at(-1)).toEqual({ configurationDeviceId: 2 })
  expect(state.unexpected).toEqual([])
})

for (const movement of ['Left', 'Right']) {
  test(`both turns missing: select only ${movement} and edit its channel`, async ({
    page,
  }) => {
    const state = await openScenario(page, 3)
    const dialog = page.getByRole('dialog')
    await dialog
      .getByRole('button', {
        name: new RegExp(`^Add Channel \\d+ zone NB-18 ${movement}$`),
      })
      .click()
    const editor = page.getByRole('dialog', { name: 'Add detector for zone NB-18' })
    const row = editor.getByRole('table', { name: 'detector table' }).getByRole('row').last()
    await row.locator('td').nth(1).dblclick()
    await row.getByRole('textbox').first().fill('130')
    await row.getByRole('textbox').first().press('Enter')
    await editor.getByRole('button', { name: 'Add detector to editor' }).click()
    await expect(
      dialog.getByText(/Changes staged in the location editor/)
    ).toBeVisible()
    expect(state.writes).toHaveLength(0)
    await dialog.getByRole('button', { name: 'Close', exact: true }).click()
    await page
      .getByRole('button', { name: 'save approach', exact: true })
      .click()
    await expect.poll(() => state.writes.length).toBe(1)
    expect(
      state.writes[0].detectors.map((d: any) => ({
        channel: d.detectorChannel,
        movement: d.movementType,
        zone: d.dectectorIdentifier,
        lane: d.laneNumber,
      }))
    ).toEqual([
      { channel: 118, movement: 1, zone: 'NB-18', lane: 1 },
      {
        channel: 130,
        movement: movement === 'Left' ? 3 : 2,
        zone: 'NB-18',
        lane: 1,
      },
    ])
    expect(state.unexpected).toEqual([])
  })
}

test('reopening the popup compares again and leaves out a canceled draft', async ({
  page,
}) => {
  const state = await openScenario(page, 0)
  const dialog = page.getByRole('dialog')
  await dialog
    .getByRole('button', {
      name: 'Split into through and turn detectors',
      exact: true,
    })
    .click()
  await page.getByRole('dialog', { name: 'Review detector changes' }).getByRole('button', { name: 'Cancel' }).click()
  await dialog.getByRole('button', { name: 'Close', exact: true }).click()
  expect(state.writes).toHaveLength(0)
  await page.getByRole('button', { name: 'Reconcile Approaches', exact: true }).click()
  await expect.poll(() => state.approachComparisons).toBe(2)
  await dialog.getByRole('tab', { name: 'Lanes', exact: true }).click()
  await expect(dialog.getByRole('table', { name: 'Observed zone counts' })).toBeVisible()
  await expect(dialog.getByRole('button', { name: 'Split into through and turn detectors', exact: true })).toBeEnabled()
  expect(state.approachComparisons).toBe(2)
  await dialog.getByRole('button', { name: 'Close', exact: true }).click()
  await page.getByRole('button', { name: 'save approach', exact: true }).click()
  await expect.poll(() => state.writes.length).toBe(1)
  expect(state.writes[0].detectors).toHaveLength(1)
  expect(state.writes[0].detectors[0]).toMatchObject({
    detectorChannel: 118,
    movementType: 4,
    dectectorIdentifier: 'NB-18',
    laneNumber: 1,
  })
  expect(state.unexpected).toEqual([])
})


test('locking one-to-one phases copies the phase and detector without patching the overlap flag', async ({ page }) => {
  const scenario = structuredClone(approachScenarios.find(s => s.name === 'Convert SBL PH1 to permissive')!)
  scenario.location.pedsAre1to1 = false
  const through = scenario.location.approaches.find(a => a.description === 'SBT PH6')!
  Object.assign(through, { pedestrianPhaseNumber: 4, isPedestrianPhaseOverlap: true })
  await openScenario(page, 0, false, scenario)
  await page.getByRole('dialog', { name: 'Reconcile Approaches', exact: true })
    .getByRole('button', { name: 'Close', exact: true }).click()
  const patches = new Map<string, unknown>()
  await page.route('**/Approach/*', async route => {
    if (route.request().method() !== 'PATCH') return route.fallback()
    const id = new URL(route.request().url()).pathname.split('/').pop()!
    patches.set(id, route.request().postDataJSON())
    await route.fulfill({ status: 204 })
  })
  await page.getByRole('checkbox', { name: 'Pedestrian Phases 1:1' }).click()
  await page.getByRole('button', { name: 'Lock', exact: true }).click()
  await expect.poll(() => patches.get(String(through.id))).toEqual({
    pedestrianPhaseNumber: 6, pedestrianDetectors: '6',
  })
})

test('one-to-one saves the displayed phase and preserves custom pedestrian detectors', async ({ page }) => {
  const scenario = structuredClone(approachScenarios.find(s => s.name === 'Convert SBL PH1 to permissive')!)
  const through = scenario.location.approaches.find(a => a.description === 'SBT PH6')!
  Object.assign(through, { pedestrianDetectors: '1', isPedestrianPhaseOverlap: true })
  const state = await openScenario(page, 0, false, scenario)
  await page.getByRole('dialog', { name: 'Reconcile Approaches', exact: true })
    .getByRole('button', { name: 'Close', exact: true }).click()
  const card = page.getByRole('heading', { name: through.description, exact: true, level: 3 }).locator('../../..')
  await card.getByRole('heading', { name: through.description }).click()
  const cell = page.getByRole('table', { name: 'edit approach table' }).locator('[data-row="0"][data-col="2"]')
  await cell.click()
  await cell.press('Enter')
  const input = cell.getByRole('textbox')
  await input.fill('')
  await input.pressSequentially('16')
  await input.press('Enter')
  await expect(page.getByRole('table', { name: 'edit approach table' }).getByText('16', { exact: true })).toHaveCount(2)
  await card.getByRole('button', { name: 'save approach', exact: true }).click()
  await expect.poll(() => state.writes[0]).toMatchObject({
    id: through.id, protectedPhaseNumber: 16, pedestrianPhaseNumber: 16, pedestrianDetectors: '1',
    isPedestrianPhaseOverlap: true,
  })
})

for (const overlap of [false, true]) {
  const assignment = overlap ? 'overlap 6' : 'phase 6'
  test(`FYA review keeps the configured permissive ${assignment} on save`, async ({ page }) => {
    const scenario = structuredClone(approachScenarios.find(s => s.name === 'Convert SBL PH1 to permissive')!)
    const left = scenario.location.approaches.find(a => a.id === 11)!
    Object.assign(left, { permissivePhaseNumber: 6, isPermissivePhaseOverlap: overlap })
    scenario.expected.missingPhaseAssignments[0].permissiveConversion!.fyaDetected = true
    const state = await openScenario(page, 0, false, scenario)
    await page.getByRole('button', { name: 'Review permissive operation' }).click()
    const review = page.getByRole('dialog', { name: 'Review permissive operation' })
    await review.getByRole('radio', { name: /Protected\/permissive/ }).check()
    await expect(review.getByRole('combobox')).toContainText('Keep current ' + assignment)
    await review.getByRole('button', { name: 'Apply' }).click()
    await page.getByRole('dialog', { name: 'Reconcile Approaches', exact: true })
      .getByRole('button', { name: 'Close', exact: true }).click()
    await page.getByRole('heading', { name: left.description, exact: true, level: 3 })
      .locator('../../..').getByRole('button', { name: 'save approach', exact: true }).click()
    await expect.poll(() => state.writes[0]).toMatchObject({
      id: 11, protectedPhaseNumber: 1, permissivePhaseNumber: 6, isPermissivePhaseOverlap: overlap,
    })
  })
}

// Use every shared approach fixture on the production location page. Expected
// responses are also checked against the real backend by ApproachScenarioFixtureTests.
// These assertions test UI decisions and save payloads, not a mocked save implementation.
for (const scenario of approachScenarios) {
  test(`approach scenario: ${scenario.name}`, async ({ page }) => {
    const state = await openScenario(page, 0, false, scenario)
    const expectedApproaches: any[] = structuredClone(state.fixture.approaches)
    const expectedDeletes: { kind: string; id: number }[] = []
    const result = scenario.expected
    if (result.noControllerEvents) {
      const dialog = page.getByRole('dialog', { name: 'Reconcile Approaches', exact: true })
      await expect(dialog.getByRole('alert')).toContainText('No comparison was performed.')
      await expect(dialog.getByRole('heading', { name: /^(Found|Not Found)$/ })).toHaveCount(0)
      await expect(dialog.getByTestId('CheckCircleIcon')).toHaveCount(0)
      await expect(dialog.getByRole('button', { name: 'Compare', exact: true })).toBeEnabled()
      expect(state.writes).toEqual([])
      expect(state.deletions).toEqual([])
      return
    }
    const status = result.categoryStatus!
    for (const [category, value] of [
      ['Vehicle phases', status.vehiclePhases],
      ['Vehicle overlaps', status.vehicleOverlaps],
      ['Pedestrian phases', status.pedestrianPhases],
      ['Pedestrian overlaps', status.pedestrianOverlaps],
      ['Detector channels', status.detectorChannels],
    ]) {
      if (value) await expect(summary(page, 'Results by type', category!)).toContainText(
        { Matched: 'Matched', NoData: 'No data', Discrepancies: /[1-9]\d* discrepanc(y|ies)$/ }[value]!
      )
    }
    for (const warning of result.reconciliationWarnings)
      await expect(page.getByText(warning, { exact: true })).toBeVisible()
    expect(state.writes).toEqual([])
    expect(state.deletions).toEqual([])

    // Scope identical phase/overlap numbers to their separate Found rows.
    const foundRow = (title: string) => page.getByRole('group', { name: title, exact: true })
    for (const [title, numbers, overlap] of [
      ['Phases', result.loggedButUnusedProtectedOrPermissivePhases, false],
      ['Overlaps', result.loggedButUnusedOverlapPhases, true],
    ] as const) {
      if (!numbers.length) continue
      const row = foundRow(title)
      await expect(row.getByRole('button', { name: /^Add Selected/ })).toBeDisabled()
      for (const number of numbers)
        await row.getByRole('button', { name: String(number), exact: true }).click()
      await row.getByRole('button', { name: /^Add Selected/ }).click()
      const draftDialog = page.getByRole('dialog', { name: 'Configure approaches before adding' })
      for (const [index, number] of numbers.entries()) {
        const cell = draftDialog.locator('[data-row="0"][data-col="1"]').nth(index)
        await cell.click()
        await cell.press('Enter')
        await cell.getByRole('textbox').fill(`Added ${title} ${number}`)
        await cell.getByRole('textbox').press('Enter')
      }
      await page.getByRole('button', { name: 'Add approaches', exact: true }).click()
      expectedApproaches.push(...numbers.map(number => ({
        description: `Added ${title} ${number}`, protectedPhaseNumber: number,
        isProtectedPhaseOverlap: overlap, permissivePhaseNumber: null,
        pedestrianPhaseNumber: null, detectors: [],
      })))
    }
    expect(state.writes).toEqual([]) // additions are staged, never saved implicitly

    for (const channel of result.loggedButUnusedDetectorChannels) {
      await page.getByRole('button', { name: String(channel), exact: true }).click()
      await page.getByRole('button', { name: /Add selected to/ }).click()
      const target = expectedApproaches[0]
      await page.getByRole('menuitem', { name: target.description, exact: true }).click()
      await page.getByRole('button', { name: 'Add detectors', exact: true }).click()
      target.detectors.push({ detectorChannel: channel })
    }
    expect(state.writes).toEqual([])

    // Delete only explicitly selected missing detectors. The production store
    // immediately persists these deletes, unlike assignment edits.
    for (const channel of result.removedDetectors) {
      const owner = expectedApproaches.find(a => a.detectors.some((d: any) => String(d.detectorChannel) === channel))
      const detector = owner.detectors.find((d: any) => String(d.detectorChannel) === channel)
      await page.getByRole('region', { name: 'Not Found detector channels' })
        .getByRole('button', { name: channel, exact: true }).click()
      await page.getByRole('button', { name: 'Remove selected', exact: true }).click()
      await page.getByRole('button', { name: 'Confirm detector deletion', exact: true }).click()
      expectedDeletes.push({ kind: 'Detector', id: detector.id })
      owner.detectors = owner.detectors.filter((d: any) => d.id !== detector.id)
    }

    for (const before of scenario.location.approaches) {
      const missing = result.missingPhaseAssignments.filter(a => a.approachId === before.id)
      const observedReview = result.permissiveReviews?.some(r => r.approachId === before.id)
      if (!missing.length && !observedReview) continue
      const target = expectedApproaches.find(a => a.id === before.id)
      const card = page.getByRole('region', { name: `Current configuration: ${before.description}` })
      if (observedReview || missing.some(a => a.permissiveConversion)) {
        const review = observedReview
          ? page.getByRole('button', { name: 'Review permissive operation for SBL PH1' })
          : card.getByRole('button', { name: 'Review permissive operation' })
        if (observedReview) await expect(card).toHaveCount(0)
        await review.click()
        const dialog = page.getByRole('dialog', { name: 'Review permissive operation', exact: true })
        const phase = dialog.getByRole('combobox', { name: 'Permissive phase' })
        const apply = dialog.getByRole('button', { name: 'Apply' })
        await expect(apply).toBeDisabled()
        await dialog.getByRole('radio', { name: /Permissive only/ }).check()
        await expect(phase).toContainText('Phase 6 · SBT PH6')
        await dialog.getByRole('radio', { name: /Protected\/permissive/ }).check()
        await expect(phase).toContainText(observedReview ? 'Phase 2 · NBT PH2' : 'Phase 6 · SBT PH6')
        if (observedReview) {
          await phase.click()
          await page.getByRole('option', { name: 'Phase 6 · SBT PH6' }).click()
          await expect(phase).toContainText('Phase 6 · SBT PH6')
        }
        await dialog.getByRole('radio', { name: /Permissive only/ }).check()
        await expect(phase).toContainText('Phase 6 · SBT PH6')
        await dialog.getByRole('button', { name: 'Cancel' }).click()
        await review.click()
        await expect(apply).toBeDisabled()
        await dialog.getByRole('radio', { name: observedReview ? /Protected\/permissive/ : /Permissive only/ }).check()
        await apply.click()
        await expect(review).toHaveCount(0)
        target.protectedPhaseNumber = observedReview ? 1 : 0
        if (scenario.location.pedsAre1to1) target.pedestrianPhaseNumber = target.protectedPhaseNumber
        target.permissivePhaseNumber = observedReview ? 2 : 6
        continue
      }
      const retainedVehicle = ['protected', 'permissive'].some(role =>
        Number((before as any)[`${role}PhaseNumber`]) > 0 && !missing.some(a => a.role === role))
      if (!retainedVehicle) {
        // Clearing the last vehicle assignment is invalid. Explicit whole-approach
        // deletion is a different action, including its owned detectors.
        if (missing.filter(a => a.role !== 'pedestrian').length === 1)
          await expect(card.getByRole('button', { name: /^Remove (protected|permissive)/ })).toHaveCount(0)
        const deleteApproach = card.getByRole('button', { name: /^Delete entire approach:/ })
        if (!result.removedApproachIds.some(id => id === before.id)) {
          await expect(deleteApproach).toHaveCount(0)
          continue
        }
        await deleteApproach.click()
        await page.getByRole('button', { name: 'Delete entire approach', exact: true }).click()
        expectedDeletes.push({ kind: 'Approach', id: before.id })
        expectedApproaches.splice(expectedApproaches.indexOf(target), 1)
      } else {
        for (const assignment of missing) {
          await card.getByRole('button', { name: `Remove ${assignment.role} ${assignment.isOverlap ? 'overlap' : 'phase'} ${assignment.phaseNumber}`, exact: true }).click()
          await page.getByRole('button', { name: 'Confirm removal', exact: true }).click()
          target[`${assignment.role}PhaseNumber`] = assignment.role === 'protected' ? 0 : null
          target[`is${assignment.role[0].toUpperCase()}${assignment.role.slice(1)}PhaseOverlap`] = false
        }
      }
    }
    await expect.poll(() => state.deletions).toEqual(expectedDeletes)
    expect(state.writes).toEqual([])
    await page.getByRole('dialog', { name: 'Reconcile Approaches', exact: true })
      .getByRole('button', { name: 'Close', exact: true }).click()
    // Saving all retained/new approaches also checks that warnings and inactive
    // events did not silently change unaffected assignments or detector ownership.
    const saves = page.getByRole('button', { name: 'save approach', exact: true })
    await expect(saves).toHaveCount(expectedApproaches.length)
    for (let index = 0; index < expectedApproaches.length; index++) {
      await page.getByRole('heading', { name: expectedApproaches[index].description, exact: true, level: 3 })
        .locator('../../..').getByRole('button', { name: 'save approach', exact: true }).click()
      await expect.poll(() => state.writes.length).toBe(index + 1)
      await expect(page.getByText('Approach saved successfully', { exact: true }).first()).toBeVisible()
    }
    if (scenario.name.includes('SBL PH1')) {
      expect(state.writes.find(a => a.id === 11)).toMatchObject({
        protectedPhaseNumber: result.permissiveReviews?.length ? 1 : 0,
        permissivePhaseNumber: result.permissiveReviews?.length ? 2 : 6,
        pedestrianPhaseNumber: result.permissiveReviews?.length ? 1 : 0,
        pedestrianDetectors: '1',
        detectors: [
          { id: 1038, approachId: 11, detectorChannel: 38 },
          { id: 1338, approachId: 11, detectorChannel: 338 },
        ],
      })
    }
    const configuration = (a: any) => ({
      description: a.description,
      protected: a.protectedPhaseNumber == null ? null : Number(a.protectedPhaseNumber),
      permissive: a.permissivePhaseNumber == null ? null : Number(a.permissivePhaseNumber),
      pedestrian: a.pedestrianPhaseNumber == null ? null : Number(a.pedestrianPhaseNumber),
      protectedOverlap: Boolean(a.isProtectedPhaseOverlap),
      permissiveOverlap: Boolean(a.isPermissivePhaseOverlap),
      pedestrianOverlap: Boolean(a.isPedestrianPhaseOverlap),
      channels: a.detectors.map((d: any) => d.detectorChannel).sort((a: number, b: number) => a - b),
    })
    const sorted = (rows: any[]) => rows.map(configuration).sort((a, b) => JSON.stringify(a).localeCompare(JSON.stringify(b)))
    expect(sorted(state.writes)).toEqual(sorted(expectedApproaches))
    expect(state.reports).toEqual([])
    expect(state.unexpected).toEqual([])
  })
}

test('staged detector changes survive switching reconciliation tabs', async ({ page }) => {
  const state = await openScenario(page, 3)
  await page.getByRole('button', { name: 'Add Channel 66 zone NB-18 Right', exact: true }).click()
  const editor = page.getByRole('dialog', { name: 'Add detector for zone NB-18' })
  const row = editor.getByRole('table', { name: 'detector table' }).getByRole('row').last()
  await row.locator('td').nth(1).dblclick()
  await row.getByRole('textbox').first().fill('121')
  await row.getByRole('textbox').first().press('Enter')
  await editor.getByRole('button', { name: 'Add detector to editor' }).click()
  await page.getByRole('tab', { name: 'Approaches', exact: true }).click()
  await page.getByRole('tab', { name: 'Lanes', exact: true }).click()
  await expect(page.getByText(/Changes staged in the location editor/)).toBeVisible()
  await expect(page.getByRole('button', { name: /Add Channel .* zone NB-18 Right/ })).toHaveCount(0)
  await expect(page.getByRole('row', { name: /NB-18 118, 121/ })).toBeVisible()
  expect(state.reports).toHaveLength(1)
  expect(state.writes).toHaveLength(0)
})


test('a new decoder can reconcile on the regular location page without a frontend adapter', async ({ page }) => {
  const state = await openScenario(page, 0, true, undefined, 'FutureRadar')
  await expect(page.getByLabel('Decoder', { exact: true })).toHaveCount(0)
  await page.getByRole('button', { name: 'Split into through and turn detectors', exact: true }).click()
  await page.getByRole('dialog', { name: 'Review detector changes' }).getByRole('button', { name: 'Apply detector changes' }).click()
  await expect(page.getByText(/Changes staged/)).toBeVisible()
  expect(state.reports[0].decoder).toBe('FutureRadar')
  expect(state.writes).toHaveLength(0)
})


test('unused zone permits manual detector addition despite low counts and source warnings', async ({ page }) => {
  const state = await openScenario(page, 7, true, undefined, 'VisionCameraAPI', true)
  await expect(page.getByText(/overlapping movement assignments/)).toBeVisible()
  const warning = page.getByRole('listitem').filter({ hasText: 'Unused zone SB-36' })
  await warning.getByRole('button', { name: 'Add Detector', exact: true }).click()
  const editor = page.getByRole('dialog', { name: 'Add detector for zone SB-36' })
  await expect(editor.getByRole('button', { name: 'Add detector to editor' })).toBeDisabled()
  await editor.getByLabel('Approach', { exact: true }).click()
  await page.getByRole('option').first().click()
  const row = editor.getByRole('table', { name: 'detector table' }).getByRole('row').last()
  await expect(row.locator('td').nth(0)).toHaveText('SB-36')
  await expect(row.locator('td').nth(1)).toHaveText('65')
  await row.locator('td').nth(1).dblclick()
  await row.getByRole('textbox').first().fill('118')
  await row.getByRole('textbox').first().press('Enter')
  await expect(editor.getByRole('button', { name: 'Add detector to editor' })).toBeDisabled()
  await row.locator('td').nth(1).dblclick()
  await row.getByRole('textbox').first().fill('65')
  await row.getByRole('textbox').first().press('Enter')
  await row.locator('td').nth(6).click()
  await page.getByRole('option', { name: 'Thru', exact: true }).click()
  await editor.getByRole('button', { name: 'Add detector to editor' }).click()
  expect(state.writes).toHaveLength(0)
  await page.getByRole('button', { name: 'Close', exact: true }).click()
  await page.getByRole('button', { name: 'save approach', exact: true }).click()
  await expect.poll(() => state.writes.length).toBe(1)
  expect(state.writes[0].detectors.find((d: any) => d.detectorChannel === 65)).toMatchObject({ dectectorIdentifier: 'SB-36', movementType: 1 })
  expect(state.unexpected).toEqual([])
})

test('cancel unused-zone detector leaves configuration unchanged', async ({ page }) => {
  const state = await openScenario(page, 0, true, undefined, 'VisionCameraAPI', true)
  await page.getByRole('listitem').filter({ hasText: 'Unused zone SB-36' }).getByRole('button', { name: 'Add Detector', exact: true }).click()
  await page.getByRole('dialog', { name: 'Add detector for zone SB-36' }).getByRole('button', { name: 'Cancel' }).click()
  await expect(page.getByRole('listitem').filter({ hasText: 'Unused zone SB-36' })).toBeVisible()
  expect(state.writes).toHaveLength(0)
  expect(state.unexpected).toEqual([])
})


for (const kind of ['overlap', 'missing zone', 'missing lane number', 'unknown movement', 'unknown lane type'] as const) {
  test(`manual detector edit: ${kind}`, async ({ page }) => {
    const state = await openScenario(page, kind === 'overlap' ? 7 : 0, true, undefined, 'VisionCameraAPI', false, (fixture) => {
      const detector = fixture.approaches[0].detectors[0]
      if (kind === 'missing zone') detector.dectectorIdentifier = 'Old zone'
      if (kind === 'missing lane number') { detector.laneNumber = null as any; detector.movementType = 'T' as any }
      if (kind === 'unknown movement') detector.movementType = 'NA' as any
      if (kind === 'unknown lane type') detector.laneType = 'NA' as any
    })
    await page.getByRole('button', { name: 'Edit Channel 118', exact: true }).click()
    const editor = page.getByRole('dialog', { name: 'Edit detector Channel 118' })
    await expect(editor.getByRole('columnheader', { name: 'Detector Identifier / Zone' })).toBeVisible()
    const row = editor.getByRole('table', { name: 'detector table' }).getByRole('row').last()
    await row.locator('td').nth(0).dblclick()
    await row.getByRole('textbox').first().fill('Corrected zone')
    await row.getByRole('textbox').first().press('Enter')
    await editor.getByRole('button', { name: 'Apply detector changes' }).click()
    expect(state.writes).toHaveLength(0)
    await page.getByRole('button', { name: 'Close', exact: true }).click()
    await page.getByRole('button', { name: 'save approach', exact: true }).click()
    await expect.poll(() => state.writes.length).toBe(1)
    expect(state.writes[0].detectors.find((d: any) => d.detectorChannel === 118).dectectorIdentifier).toBe('Corrected zone')
    expect(state.deletions).toEqual([])
    expect(state.unexpected).toEqual([])
  })
}

for (const kind of ['overlap', 'missing zone'] as const) {
  test(`manual detector removal: ${kind}`, async ({ page }) => {
    const state = await openScenario(page, kind === 'overlap' ? 7 : 0, true, undefined, 'VisionCameraAPI', false, (fixture) => {
      if (kind === 'missing zone') fixture.approaches[0].detectors[0].dectectorIdentifier = 'Old zone'
    })
    await page.getByRole('button', { name: 'Edit Channel 118', exact: true }).click()
    await page.getByRole('button', { name: 'Remove Channel 118 from draft' }).click()
    expect(state.deletions).toEqual([])
    expect(state.writes).toEqual([])
    await page.getByRole('button', { name: 'Close', exact: true }).click()
    await page.getByRole('button', { name: 'save approach', exact: true }).click()
    await expect.poll(() => state.writes.length).toBe(1)
    expect(state.writes[0].detectors.some((d: any) => d.detectorChannel === 118)).toBe(false)
    expect(state.unexpected).toEqual([])
  })
}

for (const kind of ['low volume', 'multiple lanes'] as const) {
  test(`manual movement addition: ${kind}`, async ({ page }) => {
    const state = await openScenario(page, 0, true, undefined, 'VisionCameraAPI', false, (fixture) => {
      fixture.approaches[0].detectors[0].movementType = 'T' as any
      if (kind === 'low volume') fixture.evidence[0].right = 1
      else fixture.approaches[0].detectors.push({ ...fixture.approaches[0].detectors[0], id: 999, detectorChannel: 119, laneNumber: 2, movementType: 'L' as any })
    })
    await page.getByRole('button', { name: 'Add Detector', exact: true }).click()
    const editor = page.getByRole('dialog', { name: 'Add detector for zone NB-18' })
    await editor.getByLabel('Approach', { exact: true }).click()
    await page.getByRole('option').first().click()
    await editor.getByRole('button', { name: 'Add detector to editor' }).click()
    await page.getByRole('button', { name: 'Close', exact: true }).click()
    await page.getByRole('button', { name: 'save approach', exact: true }).click()
    await expect.poll(() => state.writes.length).toBe(1)
    expect(state.writes[0].detectors.find((d: any) => d.detectorChannel === 65).dectectorIdentifier).toBe('NB-18')
    expect(state.unexpected).toEqual([])
  })
}

test('cancel manual detector edit preserves existing configuration', async ({ page }) => {
  const state = await openScenario(page, 7)
  await page.getByRole('button', { name: 'Edit Channel 118', exact: true }).click()
  await page.getByRole('dialog', { name: 'Edit detector Channel 118' }).getByRole('button', { name: 'Cancel' }).click()
  await expect(page.getByText(/overlapping movement assignments/)).toBeVisible()
  expect(state.writes).toEqual([])
  expect(state.deletions).toEqual([])
})
