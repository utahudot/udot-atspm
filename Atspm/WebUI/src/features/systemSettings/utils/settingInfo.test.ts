import type { SystemSettingDto } from '@/features/systemSettings/types'
import { toSystemSetting } from './settingInfo'

const WATCHDOG = 'WatchdogConfiguration'

const makeDto = (
  section: string | null,
  name: string | null,
  overrides: Partial<SystemSettingDto> = {}
): SystemSettingDto => ({
  key: `${section}:${name}`,
  section,
  name,
  value: null,
  description: 'From the server.',
  valueType: 'String',
  isDefault: true,
  ...overrides,
})

type SettingInfoModule = typeof import('./settingInfo')

/** A fresh copy of the module, so its cached list of time zones is read again. */
const withFreshModule = (run: (module: SettingInfoModule) => void) =>
  jest.isolateModules(() => {
    run(jest.requireActual<SettingInfoModule>('./settingInfo'))
  })

const timeZoneDto = makeDto(WATCHDOG, 'TimeZoneId', {
  value: 'America/Denver',
})

describe('toSystemSetting', () => {
  afterEach(() => {
    jest.restoreAllMocks()
  })

  it('uses the page name, description and rules for a setting it knows', () => {
    const setting = toSystemSetting(
      makeDto(WATCHDOG, 'PercentThreshold', {
        key: 'WatchdogConfiguration:PercentThreshold',
        value: '0.9',
        valueType: 'Double',
      })
    )

    expect(setting).toMatchObject({
      key: 'WatchdogConfiguration:PercentThreshold',
      section: WATCHDOG,
      name: 'PercentThreshold',
      displayName: 'Max-Out and Force-Off Percent',
      isPercent: true,
      value: '0.9',
      valueType: 'Double',
      minimum: 0,
      maximum: 1,
      allowedValues: null,
      acceptsOtherValue: null,
    })
    expect(setting.description).toMatch(/^Report a phase when more than/)
  })

  it('keeps the server description when the page gives none', () => {
    const setting = toSystemSetting(
      makeDto(WATCHDOG, 'AmStartHour', { valueType: 'Int32' })
    )

    expect(setting).toMatchObject({
      displayName: 'AM Start Hour',
      description: 'From the server.',
      minimum: 0,
      maximum: 23,
    })
  })

  it('keeps the server name and description for a setting it does not know', () => {
    expect(
      toSystemSetting(
        makeDto('ReportCacheConfiguration', 'CacheMinutes', {
          value: '15',
          valueType: 'Int32',
          isDefault: false,
        })
      )
    ).toEqual({
      key: 'ReportCacheConfiguration:CacheMinutes',
      section: 'ReportCacheConfiguration',
      name: 'CacheMinutes',
      displayName: null,
      isPercent: false,
      value: '15',
      description: 'From the server.',
      valueType: 'Int32',
      isOverridden: true,
      minimum: null,
      maximum: null,
      allowedValues: null,
      acceptsOtherValue: null,
      choiceLabels: null,
      isRequired: false,
      isEmail: false,
    })
  })

  it('matches a setting by its section as well as its name', () => {
    const setting = toSystemSetting(makeDto('OtherConfiguration', 'BasePath'))

    expect(setting.isRequired).toBe(false)
    expect(setting.description).toBe('From the server.')
  })

  it('reads an override from isDefault', () => {
    expect(
      toSystemSetting(makeDto(WATCHDOG, 'Sort', { isDefault: true }))
        .isOverridden
    ).toBe(false)
    expect(
      toSystemSetting(makeDto(WATCHDOG, 'Sort', { isDefault: false }))
        .isOverridden
    ).toBe(true)
  })

  describe('Sort', () => {
    it('lists its choices with labels', () => {
      expect(toSystemSetting(makeDto(WATCHDOG, 'Sort'))).toMatchObject({
        displayName: 'Sort Errors By',
        allowedValues: ['timestamp', 'error', 'consecutive', 'location'],
        choiceLabels: {
          timestamp: 'Timestamp',
          error: 'Error',
          consecutive: 'Consecutive',
          location: 'Location',
        },
        acceptsOtherValue: null,
      })
    })

    it('matches a stored value to its listed spelling without regard to case', () => {
      const sortValue = (value: string | null) =>
        toSystemSetting(makeDto(WATCHDOG, 'Sort', { value })).value

      expect(sortValue('Timestamp')).toBe('timestamp')
      expect(sortValue('LOCATION')).toBe('location')
      expect(sortValue('newest')).toBe('newest')
      expect(sortValue(null)).toBeNull()
    })
  })

  describe('TimeZoneId', () => {
    it('lists the browser time zones with UTC', () => {
      const setting = toSystemSetting(timeZoneDto)

      expect(setting.displayName).toBe('Time Zone')
      expect(setting.allowedValues).toEqual(
        expect.arrayContaining(['UTC', 'America/Denver'])
      )
    })

    it('keeps a stored time zone in its own case', () => {
      expect(
        toSystemSetting({ ...timeZoneDto, value: 'america/denver' }).value
      ).toBe('america/denver')
    })

    it('accepts a time zone the browser knows but does not list', () => {
      const { acceptsOtherValue } = toSystemSetting(timeZoneDto)

      expect(acceptsOtherValue?.('Asia/Kolkata')).toBe(true)
      expect(acceptsOtherValue?.('Mars/Olympus')).toBe(false)
    })

    it('adds UTC to the start of the list when the browser leaves it out', () => {
      jest
        .spyOn(Intl, 'supportedValuesOf')
        .mockReturnValue(['America/Denver', 'Asia/Kolkata'])

      withFreshModule(({ toSystemSetting: freshToSystemSetting }) => {
        expect(freshToSystemSetting(timeZoneDto).allowedValues).toEqual([
          'UTC',
          'America/Denver',
          'Asia/Kolkata',
        ])
      })
    })

    it('does not add UTC twice', () => {
      jest
        .spyOn(Intl, 'supportedValuesOf')
        .mockReturnValue(['America/Denver', 'UTC'])

      withFreshModule(({ toSystemSetting: freshToSystemSetting }) => {
        expect(freshToSystemSetting(timeZoneDto).allowedValues).toEqual([
          'America/Denver',
          'UTC',
        ])
      })
    })

    it('reads the browser list once', () => {
      const supportedValuesOf = jest
        .spyOn(Intl, 'supportedValuesOf')
        .mockReturnValue(['America/Denver'])

      withFreshModule(({ toSystemSetting: freshToSystemSetting }) => {
        freshToSystemSetting(timeZoneDto)
        freshToSystemSetting(timeZoneDto)
      })

      expect(supportedValuesOf).toHaveBeenCalledTimes(1)
    })

    it('leaves a text box when the browser cannot list time zones', () => {
      const original = Object.getOwnPropertyDescriptor(
        Intl,
        'supportedValuesOf'
      )
      Object.defineProperty(Intl, 'supportedValuesOf', {
        value: undefined,
        configurable: true,
        writable: true,
      })

      try {
        withFreshModule(({ toSystemSetting: freshToSystemSetting }) => {
          const setting = freshToSystemSetting(timeZoneDto)

          expect(setting.allowedValues).toBeNull()
          expect(setting.acceptsOtherValue).toBeNull()
          expect(setting.value).toBe('America/Denver')
        })
      } finally {
        if (original) Object.defineProperty(Intl, 'supportedValuesOf', original)
      }
    })
  })

  it('requires a Base Path', () => {
    expect(
      toSystemSetting(makeDto('DeviceDownloaderConfiguration', 'BasePath'))
    ).toMatchObject({
      displayName: null,
      description: 'The folder downloaded event logs are saved in.',
      isRequired: true,
      isEmail: false,
    })
  })

  it('requires a valid sender email address', () => {
    expect(
      toSystemSetting(makeDto(WATCHDOG, 'DefaultEmailAddress'))
    ).toMatchObject({
      displayName: 'Sender Email Address',
      isRequired: true,
      isEmail: true,
    })
  })

  it('describes ConsecutiveCount as unused', () => {
    expect(
      toSystemSetting(makeDto(WATCHDOG, 'ConsecutiveCount')).description
    ).toBe("Watchdog doesn't use this setting.")
  })
})
