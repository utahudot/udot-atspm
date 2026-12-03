import {
  SettingKind,
  SettingRowState,
  SystemSetting,
} from '@/features/systemSettings/types'
import { format, isValid, parseISO } from 'date-fns'

const UPPERCASE_WORDS = new Set(['Am', 'Pm', 'Id', 'Ip'])

const splitWords = (name: string) =>
  name
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/([A-Z])([A-Z][a-z])/g, '$1 $2')
    .split(' ')
    .map((word) => (UPPERCASE_WORDS.has(word) ? word.toUpperCase() : word))
    .join(' ')

const formatSettingLabel = (name: string | null) =>
  name ? splitWords(name) : ''

export const formatSectionLabel = (section: string) =>
  splitWords(section.replace(/Configuration$/, ''))

/** The setting's name as people read it: the page's own name for it, or its property name split into words. */
export const getSettingLabel = (setting: SystemSetting) =>
  setting.displayName ?? formatSettingLabel(setting.name)

export const getSettingKind = (setting: SystemSetting): SettingKind => {
  if (setting.isPercent) return 'percent'
  switch (setting.valueType) {
    case 'Boolean':
      return 'boolean'
    case 'Byte':
    case 'Int16':
    case 'Int32':
    case 'Int64':
      return 'integer'
    case 'Single':
    case 'Double':
    case 'Decimal':
      return 'decimal'
    case 'DateTime':
      return 'date'
    default:
      return 'text'
  }
}

/**
 * A date in the fixed format, such as 1980-01-01. The server can also send
 * dates in its own regional format, which isn't guessed at: 1/1/0001 would
 * read as 2001, and 02/01/1980 as February 1 or January 2.
 */
export const parseSettingDate = (value: string | null | undefined) => {
  if (!value) return null
  const date = parseISO(value)
  return isValid(date) ? date : null
}

/** A number written out in digits, such as 90, -3 or 12.5: the only form accepted when typed. */
const isPlainNumber = (text: string) => /^-?(\d+\.?\d*|\.\d+)$/.test(text)

/** A number as the server may write it: plain, or with an exponent, such as 9E-05. */
const isNumberText = (text: string) =>
  /^-?(\d+\.?\d*|\.\d+)(e[-+]?\d+)?$/i.test(text)

/** A number as plain text: 90, not 90.00000000000001 from 0.9 × 100. */
const formatNumber = (number: number) => String(Number(number.toPrecision(12)))

/**
 * Puts a stored value into the form the inputs edit and compare: true/false,
 * plain numbers, percents from 0 to 100, yyyy-MM-dd dates.
 */
export const toDraftValue = (
  value: string | null | undefined,
  kind: SettingKind
): string => {
  const raw = value ?? ''
  switch (kind) {
    case 'boolean':
      return raw.trim().toLowerCase() === 'true' ? 'true' : 'false'
    case 'integer':
    case 'decimal': {
      const trimmed = raw.trim()
      return isNumberText(trimmed) ? String(Number(trimmed)) : trimmed
    }
    case 'percent': {
      const trimmed = raw.trim()
      return isNumberText(trimmed)
        ? formatNumber(Number(trimmed) * 100)
        : trimmed
    }
    case 'date': {
      const date = parseSettingDate(raw)
      return date ? format(date, 'yyyy-MM-dd') : raw
    }
    default:
      return raw
  }
}

/** Tidies an input value for comparing, without converting it: a percent stays from 0 to 100. */
const normalizeDraft = (draft: string, kind: SettingKind) =>
  toDraftValue(draft, kind === 'percent' ? 'decimal' : kind)

/** Whether an input value means the same as a stored value. */
export const isSameValue = (
  draft: string,
  stored: string | null | undefined,
  kind: SettingKind
) => normalizeDraft(draft, kind) === toDraftValue(stored, kind)

/** Puts an input value into the form the server stores: a percent of 90 is saved as 0.9. */
export const toStoredValue = (draft: string, kind: SettingKind) => {
  if (kind === 'text') return draft
  const trimmed = draft.trim()
  return kind === 'percent' && isPlainNumber(trimmed)
    ? formatNumber(Number(trimmed) / 100)
    : trimmed
}

/** A limit on a stored fraction as the percent people enter. */
const toPercentLimit = (limit: number | null) =>
  limit === null ? null : Number(formatNumber(limit * 100))

const describeRange = (minimum: number | null, maximum: number | null) => {
  if (minimum !== null && maximum !== null) {
    return ` from ${minimum} to ${maximum}`
  }
  if (minimum !== null) return ` of ${minimum} or more`
  if (maximum !== null) return ` of ${maximum} or less`
  return ''
}

/** How a choice from a setting's allowed values reads: its label when the page gives one, otherwise as stored. */
export const formatChoice = (setting: SystemSetting, value: string) =>
  setting.choiceLabels?.[value] ?? (value === '' ? 'Blank' : value)

/** A value in the form the inputs edit, as a sentence shows it: On, 90%, America/Denver, or Not set when it's blank. */
export const formatSettingValue = (
  draft: string,
  kind: SettingKind,
  setting: SystemSetting
) => {
  if (kind === 'boolean') return draft === 'true' ? 'On' : 'Off'
  if (draft.trim() === '') return 'Not set'
  switch (kind) {
    case 'percent':
      return `${draft}%`
    case 'date': {
      const date = parseSettingDate(draft)
      return date ? format(date, 'MMM d, yyyy') : draft
    }
    default:
      return setting.allowedValues ? formatChoice(setting, draft) : draft
  }
}

/** Settings with more allowed values than this get a dropdown you can type in to search. */
export const SEARCHABLE_CHOICE_COUNT = 10

/** An hour of the day (0-23) as a 12-hour time, such as 5 PM. */
export const formatHour = (hour: number) => {
  const hourOfDay = ((hour % 24) + 24) % 24
  return `${hourOfDay % 12 || 12} ${hourOfDay < 12 ? 'AM' : 'PM'}`
}

/** An hour from an input value, kept within 0-23. */
export const toHour = (value: string | null) => {
  const hour = Math.round(Number(value))
  return Number.isFinite(hour) ? Math.min(Math.max(hour, 0), 23) : 0
}

/**
 * Why a window's hours are out of order: a window on one day must end after
 * it starts. Checked only when both hours are overridden, since an hour that
 * isn't may not be the one Watchdog uses.
 */
export const getWindowOrderError = (
  start: SettingRowState,
  end: SettingRowState,
  endsNextDay: boolean
) =>
  !endsNextDay &&
  start.isOverriding &&
  end.isOverriding &&
  toHour(start.draft) >= toHour(end.draft)
    ? 'End must be after start.'
    : null

/**
 * A scan window, such as "5 PM – 6 PM", or "7 AM day before → 8 AM scan date"
 * when it starts the day before the scan date.
 */
export const formatHourWindow = (
  start: number,
  end: number,
  endsNextDay: boolean
) =>
  endsNextDay
    ? `${formatHour(start)} day before → ${formatHour(end)} scan date`
    : `${formatHour(start)} – ${formatHour(end)}`

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

/** The smallest and largest whole numbers each type holds, so the server doesn't refuse one it can't store. */
const WHOLE_NUMBER_RANGE: Record<string, [number, number]> = {
  Byte: [0, 255],
  Int16: [-32768, 32767],
  Int32: [-2147483648, 2147483647],
  Int64: [-Number.MAX_SAFE_INTEGER, Number.MAX_SAFE_INTEGER],
}

/**
 * Whether a value outside the list is still valid for the setting: only the
 * value the server sent, and only when the setting accepts it. One that
 * matches a listed value except for case isn't, since time zones must match
 * exactly.
 */
const isAcceptedOtherValue = (
  value: string,
  allowedValues: string[],
  setting: SystemSetting
) => {
  if (!setting.acceptsOtherValue || value !== setting.value) return false
  const lower = value.toLowerCase()
  const isMiscased = allowedValues.some(
    (allowed) => allowed.toLowerCase() === lower
  )
  return !isMiscased && setting.acceptsOtherValue(value)
}

/** Checks an input value against the setting's type and the page's rules. The server checks only the type. */
export const getSettingError = (
  value: string,
  setting: SystemSetting,
  kind: SettingKind
): string | null => {
  const trimmed = value.trim()

  switch (kind) {
    case 'boolean':
      return null
    case 'date':
      return parseSettingDate(trimmed) ? null : 'Enter a date.'
    case 'integer':
    case 'decimal':
    case 'percent': {
      const number = Number(trimmed)
      const isNumber =
        kind === 'integer' ? /^-?\d+$/.test(trimmed) : isPlainNumber(trimmed)
      const [minimum, maximum] =
        kind === 'percent'
          ? [toPercentLimit(setting.minimum), toPercentLimit(setting.maximum)]
          : [setting.minimum, setting.maximum]
      const isInRange =
        (minimum === null || number >= minimum) &&
        (maximum === null || number <= maximum)
      const typeRange =
        kind === 'integer' ? WHOLE_NUMBER_RANGE[setting.valueType ?? ''] : null
      if (isNumber && isInRange && typeRange) {
        const [smallest, largest] = typeRange
        if (number < smallest) {
          return `Enter ${smallest.toLocaleString('en-US')} or more.`
        }
        if (number > largest) {
          return `Enter ${largest.toLocaleString('en-US')} or less.`
        }
      }
      if (isNumber && isInRange) return null
      const noun =
        kind === 'integer'
          ? 'a whole number'
          : kind === 'percent'
            ? 'a percent'
            : 'a number'
      return `Enter ${noun}${describeRange(minimum, maximum)}.`
    }
    default:
      // Short, so it fits on the one line kept under the input.
      if (
        setting.allowedValues &&
        !setting.allowedValues.includes(value) &&
        !isAcceptedOtherValue(value, setting.allowedValues, setting)
      ) {
        return 'Choose one from the list.'
      }
      if (setting.isRequired && trimmed === '') return 'Enter a value.'
      if (setting.isEmail && trimmed !== '' && !EMAIL_PATTERN.test(value)) {
        return 'Enter a valid email address.'
      }
      return null
  }
}

export const groupBySection = (settings: SystemSetting[]) => {
  const sections = new Map<string, SystemSetting[]>()
  settings.forEach((setting) => {
    const section = setting.section ?? 'Other'
    sections.set(section, [...(sections.get(section) ?? []), setting])
  })
  return Array.from(sections, ([section, items]) => ({ section, items }))
}
