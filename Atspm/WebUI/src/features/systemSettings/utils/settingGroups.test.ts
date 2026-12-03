import type {
  SettingRowState,
  SystemSetting,
} from '@/features/systemSettings/types'
import {
  compareSections,
  getBlockingError,
  getShownError,
  groupSettingRows,
  itemLabel,
  itemRows,
  type SettingGroupItem,
} from './settingGroups'

const WATCHDOG = 'WatchdogConfiguration'

const makeSetting = (
  section: string,
  name: string,
  overrides: Partial<SystemSetting> = {}
): SystemSetting => ({
  key: `${section}:${name}`,
  section,
  name,
  displayName: null,
  isPercent: false,
  value: null,
  description: null,
  valueType: 'String',
  isOverridden: false,
  minimum: null,
  maximum: null,
  allowedValues: null,
  acceptsOtherValue: null,
  choiceLabels: null,
  isRequired: false,
  isEmail: false,
  ...overrides,
})

const makeRow = (
  name: string,
  overrides: Partial<SettingRowState> = {},
  section = WATCHDOG
): SettingRowState => ({
  setting: makeSetting(section, name),
  kind: 'text',
  draft: '',
  isDirty: false,
  isOverriding: false,
  inputError: null,
  error: null,
  ...overrides,
})

const makeHourRow = (
  name: string,
  draft: string,
  overrides: Partial<SettingRowState> = {}
): SettingRowState =>
  makeRow(name, {
    setting: makeSetting(WATCHDOG, name, {
      valueType: 'Int32',
      minimum: 0,
      maximum: 23,
    }),
    kind: 'integer',
    draft,
    isOverriding: true,
    ...overrides,
  })

const singleItem = (row: SettingRowState): SettingGroupItem => ({
  type: 'single',
  row,
})

const rangeItem = (
  start: SettingRowState,
  end: SettingRowState,
  endsNextDay = false
): SettingGroupItem => ({
  type: 'range',
  label: 'AM Window',
  description: 'The AM window.',
  start,
  end,
  endsNextDay,
})

const itemRowsOf = (items: SettingGroupItem[]) => items.flatMap(itemRows)

const titles = (section: string, rows: SettingRowState[]) =>
  groupSettingRows(section, rows).map(({ title }) => title)

describe('groupSettingRows', () => {
  it('shows a window when both of its hours are listed', () => {
    const start = makeRow('AmStartHour')
    const end = makeRow('AmEndHour')

    const [group] = groupSettingRows(WATCHDOG, [end, start])

    expect(group.title).toBe('AM Checks')
    expect(group.items).toEqual([
      {
        type: 'range',
        label: 'AM Window',
        description: expect.any(String),
        start,
        end,
        endsNextDay: false,
      },
    ])
  })

  it('marks a window that starts the day before the scan date', () => {
    const [group] = groupSettingRows(WATCHDOG, [
      makeRow('RampDetectorStartHour'),
      makeRow('RampDetectorEndHour'),
    ])

    expect(group.title).toBe('Ramp Checks')
    expect(group.items[0]).toMatchObject({
      type: 'range',
      label: 'Ramp Detector Window',
      endsNextDay: true,
    })
  })

  it('shows a window hour on its own when the other hour is not listed', () => {
    const start = makeRow('AmStartHour')

    const [group] = groupSettingRows(WATCHDOG, [start])

    expect(group.title).toBe('AM Checks')
    expect(group.items).toEqual([{ type: 'single', row: start }])
  })

  it('lists items in the order the group defines', () => {
    const percent = makeRow('PercentThreshold')
    const email = makeRow('EmailAmErrors')
    const start = makeRow('AmStartHour')
    const end = makeRow('AmEndHour')

    const [group] = groupSettingRows(WATCHDOG, [percent, end, email, start])

    expect(group.items.map(itemLabel)).toEqual([
      'Email AM Errors',
      'AM Window',
      'Percent Threshold',
    ])
  })

  it('puts the four scan dates in Schedule', () => {
    const scanDates = [
      'AmScanDate',
      'PmScanDate',
      'RampMissedDetectorHitsStartScanDate',
      'RampMissedDetectorHitsEndScanDate',
    ].map((name) => makeRow(name))

    const groups = groupSettingRows(WATCHDOG, scanDates)

    expect(groups).toHaveLength(1)
    expect(groups[0].title).toBe('Schedule')
    expect(itemRowsOf(groups[0].items)).toEqual(scanDates)
  })

  it('puts settings the groups do not list under Other', () => {
    const consecutive = makeRow('ConsecutiveCount')
    const sort = makeRow('Sort')

    const groups = groupSettingRows(WATCHDOG, [consecutive, sort])

    expect(groups.map(({ title }) => title)).toEqual(['Emails', 'Other'])
    expect(groups[1]).toMatchObject({
      description: 'More Watchdog settings.',
      items: [{ type: 'single', row: consecutive }],
    })
  })

  it('puts every setting under Settings in a section with no groups', () => {
    const section = 'ReportCacheConfiguration'
    const first = makeRow('CacheMinutes', {}, section)
    const second = makeRow('MaxEntries', {}, section)

    const groups = groupSettingRows(section, [first, second])

    expect(groups).toHaveLength(1)
    expect(groups[0]).toMatchObject({
      title: 'Settings',
      description: 'All Report Cache settings.',
      items: [
        { type: 'single', row: first },
        { type: 'single', row: second },
      ],
    })
  })

  it('drops groups with no settings', () => {
    expect(titles(WATCHDOG, [makeRow('Sort')])).toEqual(['Emails'])
    expect(titles(WATCHDOG, [])).toEqual([])
  })

  it('groups the Device Downloader and Event Log Importer settings', () => {
    expect(
      titles('DeviceDownloaderConfiguration', [
        makeRow('BasePath', {}, 'DeviceDownloaderConfiguration'),
      ])
    ).toEqual(['Downloads'])
    expect(
      titles('EventLogImporterConfiguration', [
        makeRow('DeleteSource', {}, 'EventLogImporterConfiguration'),
      ])
    ).toEqual(['Imports'])
  })
})

describe('compareSections', () => {
  it('lists Watchdog, Device Downloader and Event Log Importer first, then the rest by name', () => {
    expect(
      [
        'ZetaConfiguration',
        'EventLogImporterConfiguration',
        'AlphaConfiguration',
        'DeviceDownloaderConfiguration',
        'WatchdogConfiguration',
      ].sort(compareSections)
    ).toEqual([
      'WatchdogConfiguration',
      'DeviceDownloaderConfiguration',
      'EventLogImporterConfiguration',
      'AlphaConfiguration',
      'ZetaConfiguration',
    ])
  })
})

describe('itemRows', () => {
  it('returns the one setting of a single item', () => {
    const row = makeRow('Sort')
    expect(itemRows(singleItem(row))).toEqual([row])
  })

  it('returns the start and end of a window', () => {
    const start = makeHourRow('AmStartHour', '5')
    const end = makeHourRow('AmEndHour', '9')
    expect(itemRows(rangeItem(start, end))).toEqual([start, end])
  })
})

describe('itemLabel', () => {
  it('uses the setting label for a single item', () => {
    expect(itemLabel(singleItem(makeRow('DeleteRemoteFile')))).toBe(
      'Delete Remote File'
    )
  })

  it('uses the window label for a window', () => {
    expect(
      itemLabel(
        rangeItem(
          makeHourRow('AmStartHour', '5'),
          makeHourRow('AmEndHour', '9')
        )
      )
    ).toBe('AM Window')
  })
})

describe('getShownError', () => {
  it('shows the error of a single item', () => {
    expect(
      getShownError(singleItem(makeRow('Sort', { error: 'Not saved.' })))
    ).toBe('Not saved.')
    expect(getShownError(singleItem(makeRow('Sort')))).toBeNull()
  })

  it('shows the start error, then the end error, of a window', () => {
    const start = makeHourRow('AmStartHour', '30', { error: 'Start error.' })
    const end = makeHourRow('AmEndHour', '40', { error: 'End error.' })
    expect(getShownError(rangeItem(start, end))).toBe('Start error.')
    expect(getShownError(rangeItem(makeHourRow('AmStartHour', '5'), end))).toBe(
      'End error.'
    )
  })

  it('shows a window that ends before it starts', () => {
    expect(
      getShownError(
        rangeItem(
          makeHourRow('AmStartHour', '9'),
          makeHourRow('AmEndHour', '5')
        )
      )
    ).toBe('End must be after start.')
    expect(
      getShownError(
        rangeItem(
          makeHourRow('AmStartHour', '5'),
          makeHourRow('AmEndHour', '9')
        )
      )
    ).toBeNull()
  })
})

describe('getBlockingError', () => {
  it('ignores an item with no unsaved override', () => {
    const notDirty = makeRow('Sort', {
      isOverriding: true,
      inputError: 'Choose one from the list.',
    })
    const removal = makeRow('Sort', {
      isDirty: true,
      inputError: 'Choose one from the list.',
    })
    expect(getBlockingError(singleItem(notDirty))).toBeNull()
    expect(getBlockingError(singleItem(removal))).toBeNull()
    expect(
      getBlockingError(
        rangeItem(
          makeHourRow('AmStartHour', '9'),
          makeHourRow('AmEndHour', '5')
        )
      )
    ).toBeNull()
  })

  it('stops a single item with an input error, revealed or not', () => {
    const row = makeRow('Sort', {
      isDirty: true,
      isOverriding: true,
      inputError: 'Choose one from the list.',
      error: null,
    })
    expect(getBlockingError(singleItem(row))).toBe('Choose one from the list.')
  })

  it('does not stop an item the server refused', () => {
    const row = makeRow('Sort', {
      isDirty: true,
      isOverriding: true,
      error: 'Not saved. Try again.',
    })
    expect(getBlockingError(singleItem(row))).toBeNull()
  })

  it('stops a window with an input error on either hour', () => {
    const start = makeHourRow('AmStartHour', '30', {
      isDirty: true,
      inputError: 'Enter a whole number from 0 to 23.',
    })
    const end = makeHourRow('AmEndHour', '9')
    expect(getBlockingError(rangeItem(start, end))).toBe(
      'Enter a whole number from 0 to 23.'
    )
  })

  it('stops a window that ends before it starts', () => {
    const start = makeHourRow('AmStartHour', '9')
    const end = makeHourRow('AmEndHour', '5', { isDirty: true })
    expect(getBlockingError(rangeItem(start, end))).toBe(
      'End must be after start.'
    )
    expect(getBlockingError(rangeItem(start, end, true))).toBeNull()
  })
})
