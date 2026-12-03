import type {
  SettingRowState,
  SystemSetting,
} from '@/features/systemSettings/types'
import {
  formatChoice,
  formatHour,
  formatHourWindow,
  formatSectionLabel,
  formatSettingValue,
  getSettingError,
  getSettingKind,
  getSettingLabel,
  getWindowOrderError,
  groupBySection,
  isSameValue,
  parseSettingDate,
  toDraftValue,
  toHour,
  toStoredValue,
} from './systemSettingUtils'

const makeSetting = (
  overrides: Partial<SystemSetting> = {}
): SystemSetting => ({
  key: 'WatchdogConfiguration:Example',
  section: 'WatchdogConfiguration',
  name: 'Example',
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

const hourSetting = makeSetting({ valueType: 'Int32', minimum: 0, maximum: 23 })
const percentSetting = makeSetting({
  valueType: 'Double',
  isPercent: true,
  minimum: 0,
  maximum: 1,
})

const makeHourRow = (draft: string, isOverriding = true): SettingRowState => ({
  setting: hourSetting,
  kind: 'integer',
  draft,
  isDirty: true,
  isOverriding,
  inputError: null,
  error: null,
})

describe('toDraftValue', () => {
  it('shows a stored fraction as a percent', () => {
    expect(toDraftValue('0.9', 'percent')).toBe('90')
    expect(toDraftValue('0.07', 'percent')).toBe('7')
    expect(toDraftValue(' 0.5 ', 'percent')).toBe('50')
  })

  it('reads a number the server wrote with an exponent', () => {
    expect(toDraftValue('9E-05', 'percent')).toBe('0.009')
    expect(toDraftValue('1E+2', 'decimal')).toBe('100')
  })

  it('leaves a percent that is not a number as typed', () => {
    expect(toDraftValue('abc', 'percent')).toBe('abc')
    expect(toDraftValue('0x10', 'percent')).toBe('0x10')
    expect(toDraftValue(null, 'percent')).toBe('')
  })

  it('reads booleans without regard to case', () => {
    expect(toDraftValue('True', 'boolean')).toBe('true')
    expect(toDraftValue(' TRUE ', 'boolean')).toBe('true')
    expect(toDraftValue('False', 'boolean')).toBe('false')
    expect(toDraftValue(null, 'boolean')).toBe('false')
  })

  it('tidies numbers', () => {
    expect(toDraftValue(' 007 ', 'integer')).toBe('7')
    expect(toDraftValue('1.50', 'decimal')).toBe('1.5')
    expect(toDraftValue('abc', 'integer')).toBe('abc')
    expect(toDraftValue(undefined, 'decimal')).toBe('')
  })

  it('shows ISO dates as yyyy-MM-dd', () => {
    expect(toDraftValue('1980-01-01T00:00:00', 'date')).toBe('1980-01-01')
    expect(toDraftValue('2024-03-05', 'date')).toBe('2024-03-05')
  })

  it('leaves a date in the server regional format as sent', () => {
    expect(toDraftValue('02/01/1980', 'date')).toBe('02/01/1980')
  })

  it('leaves text as sent', () => {
    expect(toDraftValue(' America/Denver ', 'text')).toBe(' America/Denver ')
    expect(toDraftValue(null, 'text')).toBe('')
  })
})

describe('toStoredValue', () => {
  it('saves a percent as a fraction', () => {
    expect(toStoredValue('90', 'percent')).toBe('0.9')
    expect(toStoredValue('7', 'percent')).toBe('0.07')
    expect(toStoredValue(' 50 ', 'percent')).toBe('0.5')
  })

  it('trims values other than text', () => {
    expect(toStoredValue(' 12 ', 'integer')).toBe('12')
    expect(toStoredValue(' 2024-03-05 ', 'date')).toBe('2024-03-05')
    expect(toStoredValue('abc ', 'percent')).toBe('abc')
    expect(toStoredValue('0x10', 'percent')).toBe('0x10')
  })

  it('keeps text exactly as typed', () => {
    expect(toStoredValue(' C:\\Logs ', 'text')).toBe(' C:\\Logs ')
  })

  it('round trips a percent', () => {
    expect(toDraftValue(toStoredValue('90', 'percent'), 'percent')).toBe('90')
    expect(toStoredValue(toDraftValue('0.07', 'percent'), 'percent')).toBe(
      '0.07'
    )
  })
})

describe('isSameValue', () => {
  it('compares a percent with its stored fraction', () => {
    expect(isSameValue('90', '0.9', 'percent')).toBe(true)
    expect(isSameValue('90.0', '0.9', 'percent')).toBe(true)
    expect(isSameValue('91', '0.9', 'percent')).toBe(false)
  })

  it('ignores case in booleans', () => {
    expect(isSameValue('true', 'True', 'boolean')).toBe(true)
    expect(isSameValue('false', 'True', 'boolean')).toBe(false)
  })

  it('ignores number formatting', () => {
    expect(isSameValue('07', '7', 'integer')).toBe(true)
    expect(isSameValue('1.50', '1.5', 'decimal')).toBe(true)
  })

  it('compares a date with its stored ISO value', () => {
    expect(isSameValue('1980-01-01', '1980-01-01T00:00:00', 'date')).toBe(true)
  })

  it('compares text exactly', () => {
    expect(isSameValue('UTC', 'UTC', 'text')).toBe(true)
    expect(isSameValue('utc', 'UTC', 'text')).toBe(false)
  })
})

describe('parseSettingDate', () => {
  it('parses ISO dates', () => {
    const date = parseSettingDate('1980-01-02T00:00:00')
    expect(date).not.toBeNull()
    expect(date?.getFullYear()).toBe(1980)
    expect(date?.getMonth()).toBe(0)
    expect(date?.getDate()).toBe(2)
  })

  it('does not guess at dates in the server regional format', () => {
    expect(parseSettingDate('1/1/0001 12:00:00 AM')).toBeNull()
    expect(parseSettingDate('02/01/1980')).toBeNull()
  })

  it('returns null for a blank value', () => {
    expect(parseSettingDate('')).toBeNull()
    expect(parseSettingDate(null)).toBeNull()
    expect(parseSettingDate(undefined)).toBeNull()
  })
})

describe('getSettingError', () => {
  describe('whole numbers', () => {
    it('accepts an hour from 0 to 23', () => {
      expect(getSettingError('0', hourSetting, 'integer')).toBeNull()
      expect(getSettingError('23', hourSetting, 'integer')).toBeNull()
      expect(getSettingError(' 12 ', hourSetting, 'integer')).toBeNull()
    })

    it('refuses an hour outside 0 to 23', () => {
      expect(getSettingError('24', hourSetting, 'integer')).toBe(
        'Enter a whole number from 0 to 23.'
      )
      expect(getSettingError('-1', hourSetting, 'integer')).toBe(
        'Enter a whole number from 0 to 23.'
      )
    })

    it('refuses a fraction, text or a blank', () => {
      expect(getSettingError('5.5', hourSetting, 'integer')).toBe(
        'Enter a whole number from 0 to 23.'
      )
      expect(getSettingError('abc', hourSetting, 'integer')).toBe(
        'Enter a whole number from 0 to 23.'
      )
      expect(getSettingError('', hourSetting, 'integer')).toBe(
        'Enter a whole number from 0 to 23.'
      )
    })

    it('describes a lower limit alone', () => {
      const setting = makeSetting({ valueType: 'Int32', minimum: 0 })
      expect(getSettingError('-1', setting, 'integer')).toBe(
        'Enter a whole number of 0 or more.'
      )
    })

    it('describes an upper limit alone', () => {
      const setting = makeSetting({ valueType: 'Int32', maximum: 10 })
      expect(getSettingError('11', setting, 'integer')).toBe(
        'Enter a whole number of 10 or less.'
      )
    })

    it('keeps a value within what the type can store', () => {
      const byteSetting = makeSetting({ valueType: 'Byte' })
      expect(getSettingError('255', byteSetting, 'integer')).toBeNull()
      expect(getSettingError('256', byteSetting, 'integer')).toBe(
        'Enter 255 or less.'
      )
      expect(getSettingError('-1', byteSetting, 'integer')).toBe(
        'Enter 0 or more.'
      )
      expect(
        getSettingError(
          '3000000000',
          makeSetting({ valueType: 'Int32', minimum: 0 }),
          'integer'
        )
      ).toBe('Enter 2,147,483,647 or less.')
      expect(
        getSettingError(
          '-40000',
          makeSetting({ valueType: 'Int16' }),
          'integer'
        )
      ).toBe('Enter -32,768 or more.')
    })
  })

  describe('decimals', () => {
    it('accepts any number when there are no limits', () => {
      const setting = makeSetting({ valueType: 'Double' })
      expect(getSettingError('1.25', setting, 'decimal')).toBeNull()
      expect(getSettingError('-3', setting, 'decimal')).toBeNull()
    })

    it('refuses text or a blank', () => {
      const setting = makeSetting({ valueType: 'Double' })
      expect(getSettingError('abc', setting, 'decimal')).toBe('Enter a number.')
      expect(getSettingError(' ', setting, 'decimal')).toBe('Enter a number.')
    })

    it('refuses a number not written out in digits', () => {
      const setting = makeSetting({ valueType: 'Double' })
      for (const typed of ['0x10', '1e1', '0b11', 'Infinity', '1,5', '+5']) {
        expect(getSettingError(typed, setting, 'decimal')).toBe(
          'Enter a number.'
        )
      }
      expect(getSettingError('.5', setting, 'decimal')).toBeNull()
    })

    it('describes the range', () => {
      const setting = makeSetting({
        valueType: 'Double',
        minimum: 0.5,
        maximum: 2,
      })
      expect(getSettingError('2.5', setting, 'decimal')).toBe(
        'Enter a number from 0.5 to 2.'
      )
    })
  })

  describe('percents', () => {
    it('accepts a percent from 0 to 100', () => {
      expect(getSettingError('0', percentSetting, 'percent')).toBeNull()
      expect(getSettingError('100', percentSetting, 'percent')).toBeNull()
      expect(getSettingError('12.5', percentSetting, 'percent')).toBeNull()
    })

    it('refuses a percent over 100', () => {
      expect(getSettingError('101', percentSetting, 'percent')).toBe(
        'Enter a percent from 0 to 100.'
      )
    })

    it('refuses a number not written out in digits', () => {
      for (const typed of ['0x10', '1e1']) {
        expect(getSettingError(typed, percentSetting, 'percent')).toBe(
          'Enter a percent from 0 to 100.'
        )
      }
    })

    it('refuses text or a blank', () => {
      expect(getSettingError('abc', percentSetting, 'percent')).toBe(
        'Enter a percent from 0 to 100.'
      )
      expect(getSettingError('', percentSetting, 'percent')).toBe(
        'Enter a percent from 0 to 100.'
      )
    })
  })

  it('accepts any boolean', () => {
    const setting = makeSetting({ valueType: 'Boolean' })
    expect(getSettingError('true', setting, 'boolean')).toBeNull()
    expect(getSettingError('', setting, 'boolean')).toBeNull()
  })

  it('accepts an ISO date and refuses anything else', () => {
    const setting = makeSetting({ valueType: 'DateTime' })
    expect(getSettingError('1980-01-01', setting, 'date')).toBeNull()
    expect(getSettingError('02/01/1980', setting, 'date')).toBe('Enter a date.')
    expect(getSettingError('', setting, 'date')).toBe('Enter a date.')
  })

  describe('text', () => {
    it('asks for a value when a required setting is blank', () => {
      const setting = makeSetting({ isRequired: true })
      expect(getSettingError('', setting, 'text')).toBe('Enter a value.')
      expect(getSettingError('   ', setting, 'text')).toBe('Enter a value.')
      expect(getSettingError('C:\\Logs', setting, 'text')).toBeNull()
    })

    it('allows a blank when the setting is not required', () => {
      expect(getSettingError('', makeSetting(), 'text')).toBeNull()
    })

    it('checks email addresses', () => {
      const setting = makeSetting({ isEmail: true })
      expect(
        getSettingError('watchdog@example.com', setting, 'text')
      ).toBeNull()
      expect(getSettingError('not-an-email', setting, 'text')).toBe(
        'Enter a valid email address.'
      )
      expect(getSettingError('a@b', setting, 'text')).toBe(
        'Enter a valid email address.'
      )
      expect(getSettingError('', setting, 'text')).toBeNull()
    })

    it('asks for a value before checking a required email', () => {
      const setting = makeSetting({ isEmail: true, isRequired: true })
      expect(getSettingError('', setting, 'text')).toBe('Enter a value.')
    })

    it('accepts only the allowed values', () => {
      const setting = makeSetting({ allowedValues: ['timestamp', 'error'] })
      expect(getSettingError('error', setting, 'text')).toBeNull()
      expect(getSettingError('location', setting, 'text')).toBe(
        'Choose one from the list.'
      )
      expect(getSettingError('Error', setting, 'text')).toBe(
        'Choose one from the list.'
      )
      expect(getSettingError('', setting, 'text')).toBe(
        'Choose one from the list.'
      )
    })
  })

  describe('a value outside the list', () => {
    const acceptsOtherValue = jest.fn(() => true)
    const timeZoneSetting = (overrides: Partial<SystemSetting> = {}) =>
      makeSetting({
        allowedValues: ['UTC', 'Asia/Kolkata', 'America/Denver'],
        value: 'Asia/Calcutta',
        acceptsOtherValue,
        ...overrides,
      })

    beforeEach(() => {
      acceptsOtherValue.mockClear()
      acceptsOtherValue.mockReturnValue(true)
    })

    it('passes when it is the value the server sent and the setting accepts it', () => {
      expect(
        getSettingError('Asia/Calcutta', timeZoneSetting(), 'text')
      ).toBeNull()
      expect(acceptsOtherValue).toHaveBeenCalledWith('Asia/Calcutta')
    })

    it('fails when the setting accepts no other value', () => {
      expect(
        getSettingError(
          'Asia/Calcutta',
          timeZoneSetting({ acceptsOtherValue: null }),
          'text'
        )
      ).toBe('Choose one from the list.')
    })

    it('fails when it is not the value the server sent', () => {
      expect(getSettingError('Europe/Kiev', timeZoneSetting(), 'text')).toBe(
        'Choose one from the list.'
      )
      expect(acceptsOtherValue).not.toHaveBeenCalled()
    })

    it('fails when it matches a listed value except for case', () => {
      const setting = timeZoneSetting({ value: 'america/denver' })
      expect(getSettingError('america/denver', setting, 'text')).toBe(
        'Choose one from the list.'
      )
    })

    it('fails when the setting does not accept it', () => {
      acceptsOtherValue.mockReturnValue(false)
      expect(getSettingError('Asia/Calcutta', timeZoneSetting(), 'text')).toBe(
        'Choose one from the list.'
      )
    })
  })
})

describe('getSettingKind', () => {
  it('reads a percent before the value type', () => {
    expect(getSettingKind(percentSetting)).toBe('percent')
  })

  it.each([
    ['Boolean', 'boolean'],
    ['Byte', 'integer'],
    ['Int16', 'integer'],
    ['Int32', 'integer'],
    ['Int64', 'integer'],
    ['Single', 'decimal'],
    ['Double', 'decimal'],
    ['Decimal', 'decimal'],
    ['DateTime', 'date'],
    ['String', 'text'],
    [null, 'text'],
  ])('reads %s as %s', (valueType, kind) => {
    expect(getSettingKind(makeSetting({ valueType }))).toBe(kind)
  })
})

describe('formatSettingValue', () => {
  it('shows booleans as On and Off', () => {
    const setting = makeSetting({ valueType: 'Boolean' })
    expect(formatSettingValue('true', 'boolean', setting)).toBe('On')
    expect(formatSettingValue('false', 'boolean', setting)).toBe('Off')
  })

  it('shows a blank value as Not set', () => {
    expect(formatSettingValue('', 'text', makeSetting())).toBe('Not set')
    expect(formatSettingValue('  ', 'integer', hourSetting)).toBe('Not set')
    expect(formatSettingValue('', 'percent', percentSetting)).toBe('Not set')
  })

  it('shows a percent with its sign', () => {
    expect(formatSettingValue('90', 'percent', percentSetting)).toBe('90%')
  })

  it('shows a date in words', () => {
    const setting = makeSetting({ valueType: 'DateTime' })
    expect(formatSettingValue('1980-01-01', 'date', setting)).toBe(
      'Jan 1, 1980'
    )
    expect(formatSettingValue('02/01/1980', 'date', setting)).toBe('02/01/1980')
  })

  it('shows a choice by its label', () => {
    const setting = makeSetting({
      allowedValues: ['timestamp', 'error'],
      choiceLabels: { timestamp: 'Timestamp' },
    })
    expect(formatSettingValue('timestamp', 'text', setting)).toBe('Timestamp')
    expect(formatSettingValue('error', 'text', setting)).toBe('error')
  })

  it('shows other values as they are', () => {
    expect(formatSettingValue('5', 'integer', hourSetting)).toBe('5')
    expect(formatSettingValue('C:\\Logs', 'text', makeSetting())).toBe(
      'C:\\Logs'
    )
  })
})

describe('formatChoice', () => {
  it('shows a blank choice as Blank', () => {
    expect(formatChoice(makeSetting({ allowedValues: ['', 'a'] }), '')).toBe(
      'Blank'
    )
  })
})

describe('formatHour', () => {
  it.each([
    [0, '12 AM'],
    [5, '5 AM'],
    [12, '12 PM'],
    [17, '5 PM'],
    [23, '11 PM'],
    [24, '12 AM'],
    [-1, '11 PM'],
  ])('shows %i as %s', (hour, text) => {
    expect(formatHour(hour)).toBe(text)
  })
})

describe('toHour', () => {
  it('reads a whole hour', () => {
    expect(toHour('5')).toBe(5)
  })

  it('rounds and keeps the hour within 0 to 23', () => {
    expect(toHour('5.6')).toBe(6)
    expect(toHour('30')).toBe(23)
    expect(toHour('-3')).toBe(0)
  })

  it('reads anything else as 0', () => {
    expect(toHour('abc')).toBe(0)
    expect(toHour('')).toBe(0)
    expect(toHour(null)).toBe(0)
  })
})

describe('formatHourWindow', () => {
  it('shows a window on one day', () => {
    expect(formatHourWindow(17, 18, false)).toBe('5 PM – 6 PM')
  })

  it('shows a window that starts the day before the scan date', () => {
    expect(formatHourWindow(7, 8, true)).toBe(
      '7 AM day before → 8 AM scan date'
    )
  })
})

describe('getWindowOrderError', () => {
  it('reports a window that ends before or when it starts', () => {
    expect(
      getWindowOrderError(makeHourRow('18'), makeHourRow('17'), false)
    ).toBe('End must be after start.')
    expect(getWindowOrderError(makeHourRow('5'), makeHourRow('5'), false)).toBe(
      'End must be after start.'
    )
  })

  it('accepts a window that ends after it starts', () => {
    expect(
      getWindowOrderError(makeHourRow('5'), makeHourRow('6'), false)
    ).toBeNull()
  })

  it('accepts any order for a window that starts the day before', () => {
    expect(
      getWindowOrderError(makeHourRow('18'), makeHourRow('6'), true)
    ).toBeNull()
  })

  it('checks only when both hours are overriding', () => {
    expect(
      getWindowOrderError(makeHourRow('18', false), makeHourRow('17'), false)
    ).toBeNull()
    expect(
      getWindowOrderError(makeHourRow('18'), makeHourRow('17', false), false)
    ).toBeNull()
  })
})

describe('groupBySection', () => {
  it('groups settings by section in the order they first appear', () => {
    const amStart = makeSetting({ key: 'a', section: 'WatchdogConfiguration' })
    const basePath = makeSetting({
      key: 'b',
      section: 'DeviceDownloaderConfiguration',
    })
    const amEnd = makeSetting({ key: 'c', section: 'WatchdogConfiguration' })
    const loose = makeSetting({ key: 'd', section: null })

    expect(groupBySection([amStart, basePath, amEnd, loose])).toEqual([
      { section: 'WatchdogConfiguration', items: [amStart, amEnd] },
      { section: 'DeviceDownloaderConfiguration', items: [basePath] },
      { section: 'Other', items: [loose] },
    ])
  })
})

describe('getSettingLabel', () => {
  it('uses the page name when there is one', () => {
    expect(
      getSettingLabel(
        makeSetting({ name: 'PercentThreshold', displayName: 'Percent' })
      )
    ).toBe('Percent')
  })

  it('splits the property name into words', () => {
    expect(getSettingLabel(makeSetting({ name: 'BasePath' }))).toBe('Base Path')
    expect(getSettingLabel(makeSetting({ name: 'AmStartHour' }))).toBe(
      'AM Start Hour'
    )
    expect(getSettingLabel(makeSetting({ name: 'TimeZoneId' }))).toBe(
      'Time Zone ID'
    )
    expect(getSettingLabel(makeSetting({ name: 'IPAddress' }))).toBe(
      'IP Address'
    )
  })

  it('is blank when the setting has no name', () => {
    expect(getSettingLabel(makeSetting({ name: null }))).toBe('')
  })
})

describe('formatSectionLabel', () => {
  it('drops Configuration and splits the name into words', () => {
    expect(formatSectionLabel('WatchdogConfiguration')).toBe('Watchdog')
    expect(formatSectionLabel('DeviceDownloaderConfiguration')).toBe(
      'Device Downloader'
    )
    expect(formatSectionLabel('EventLogImporterConfiguration')).toBe(
      'Event Log Importer'
    )
  })
})
