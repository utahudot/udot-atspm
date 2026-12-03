import type { SystemSettingDto } from '@/api/config'
import { SystemSetting } from '@/features/systemSettings/types'

type SettingInfo = {
  displayName?: string
  description?: string
  minimum?: number
  maximum?: number
  /** Stored as a fraction from 0 to 1, shown and entered as a percent from 0 to 100. */
  isPercent?: boolean
  /** The only values allowed; a function when the list comes from the browser. */
  allowedValues?: string[] | (() => string[] | null)
  /** Whether the value the server sent is still valid when it isn't an allowed value. Left out, only the allowed values are. */
  acceptsOtherValue?: (value: string) => boolean
  /** How each allowed value reads in the dropdown. Left out, values show as stored. */
  choiceLabels?: Record<string, string>
  isRequired?: boolean
  isEmail?: boolean
  /** True when Watchdog reads the value without regard to case, so a stored value is matched to its allowed spelling. */
  ignoresCase?: boolean
}

const hour = (displayName: string): SettingInfo => ({
  displayName,
  minimum: 0,
  maximum: 23,
})

const count = (displayName: string, description: string): SettingInfo => ({
  displayName,
  description,
  minimum: 0,
})

const scanDate = (displayName: string): SettingInfo => ({
  displayName,
  description:
    'Which day one run checks. Watchdog works it out each day from the time zone, so this is best left alone.',
})

let timeZones: string[] | null | undefined

/** The time zones this browser knows, or null when it can't list them, which leaves a text box. */
const getTimeZones = () => {
  if (timeZones === undefined) {
    const zones =
      typeof Intl.supportedValuesOf === 'function'
        ? Intl.supportedValuesOf('timeZone')
        : null
    timeZones = zones && !zones.includes('UTC') ? ['UTC', ...zones] : zones
  }
  return timeZones
}

/**
 * Whether this browser recognizes a time zone, including ones it lists under
 * an older name, such as Asia/Kolkata, which Chrome lists as Asia/Calcutta.
 */
const isKnownTimeZone = (value: string) => {
  try {
    new Intl.DateTimeFormat('en-US', { timeZone: value })
    return true
  } catch {
    return false
  }
}

/**
 * What the page knows about each setting it shows, by section and setting
 * name. The configuration service sends only names, values and developer
 * comments, so the names people read, the rules and the descriptions live
 * here. A setting not listed shows its name split into words and the
 * server's description.
 */
const SETTING_INFO: Record<string, Record<string, SettingInfo>> = {
  WatchdogConfiguration: {
    TimeZoneId: {
      displayName: 'Time Zone',
      description:
        "The time zone Watchdog uses to work out today's date, which sets the scan dates.",
      allowedValues: getTimeZones,
      acceptsOtherValue: isKnownTimeZone,
    },
    WeekdayOnly: {
      displayName: 'Weekdays Only',
      description:
        "Don't send the email for Saturday and Sunday scan dates, and compare Monday's errors with Friday's instead of Sunday's.",
    },
    AmStartHour: hour('AM Start Hour'),
    AmEndHour: hour('AM End Hour'),
    PmPeakStartHour: hour('PM Peak Start Hour'),
    PmPeakEndHour: hour('PM Peak End Hour'),
    RampDetectorStartHour: hour('Ramp Detector Start Hour'),
    RampDetectorEndHour: hour('Ramp Detector End Hour'),
    RampMissedDetectorHitStartHour: hour('Ramp Missed Detector Hit Start Hour'),
    RampMissedDetectorHitEndHour: hour('Ramp Missed Detector Hit End Hour'),
    RampMainlineStartHour: hour('Ramp Mainline Start Hour'),
    RampMainlineEndHour: hour('Ramp Mainline End Hour'),
    RampStuckQueueStartHour: hour('Ramp Stuck Queue Start Hour'),
    RampStuckQueueEndHour: hour('Ramp Stuck Queue End Hour'),
    MinPhaseTerminations: count(
      'Minimum Phase Terminations',
      'Watchdog checks a phase for max-outs and force-offs only when the phase ends more than this many times in the AM window.'
    ),
    PercentThreshold: {
      displayName: 'Max-Out and Force-Off Percent',
      description:
        'Report a phase when more than this share of its terminations in the AM window are max-outs, or more than this share are force-offs.',
      isPercent: true,
      minimum: 0,
      maximum: 1,
    },
    MinimumRecords: count(
      'Minimum Records',
      "Report a location as missing data when it logs this many events or fewer across the PM peak, ramp mainline, and ramp stuck queue windows. Watchdog then skips the location's other PM checks."
    ),
    LowHitThreshold: count(
      'Low Detector Hits',
      'Report a detector when it has fewer hits than this in the PM peak window.'
    ),
    LowHitRampThreshold: count(
      'Low Ramp Detector Hits',
      'Report a ramp detector when it has fewer hits than this in the ramp detector window.'
    ),
    MaximumPedestrianEvents: count(
      'Maximum Pedestrian Events',
      "Report a phase's pedestrian button as stuck when it logs more pedestrian events than this in the AM window."
    ),
    RampMissedEventsThreshold: count(
      'Missed Ramp Intervals',
      'Report a ramp when more than this many 20-second intervals have no detector hits in the ramp missed detector hit window.'
    ),
    EmailAllErrors: {
      displayName: 'Email All Errors',
      description:
        'Include errors that Watchdog also found the day before. When off, the email lists only errors that are new since the day before. When on, the email also includes AM and PM errors even if Email AM Errors or Email PM Errors is off.',
    },
    EmailPmErrors: {
      displayName: 'Email PM Errors',
      description:
        'Include errors from the PM peak, ramp mainline, and ramp stuck queue windows in the email.',
    },
    EmailAmErrors: {
      displayName: 'Email AM Errors',
      description: 'Include errors from the AM window in the email.',
    },
    EmailRampErrors: {
      displayName: 'Email Ramp Errors',
      description:
        'Send the ramp email with errors from the ramp detector and ramp missed detector hit windows.',
    },
    DefaultEmailAddress: {
      displayName: 'Sender Email Address',
      description: 'The address Watchdog emails come from.',
      isRequired: true,
      isEmail: true,
    },
    Sort: {
      displayName: 'Sort Errors By',
      description: 'How errors are ordered in the email.',
      allowedValues: ['timestamp', 'error', 'consecutive', 'location'],
      choiceLabels: {
        timestamp: 'Timestamp',
        error: 'Error',
        consecutive: 'Consecutive',
        location: 'Location',
      },
      ignoresCase: true,
    },
    PmScanDate: scanDate('PM Scan Date'),
    AmScanDate: scanDate('AM Scan Date'),
    RampMissedDetectorHitsStartScanDate: scanDate(
      'Ramp Missed Detector Hits Start Scan Date'
    ),
    RampMissedDetectorHitsEndScanDate: scanDate(
      'Ramp Missed Detector Hits End Scan Date'
    ),
    ConsecutiveCount: {
      displayName: 'Consecutive Count',
      description: "Watchdog doesn't use this setting.",
    },
  },
  DeviceDownloaderConfiguration: {
    BasePath: {
      description: 'The folder downloaded event logs are saved in.',
      isRequired: true,
    },
    DeleteRemoteFile: {
      description: 'Delete each file from the device after downloading it.',
    },
    Ping: {
      description:
        "Ping each device before downloading, and skip it if it doesn't answer.",
    },
  },
  EventLogImporterConfiguration: {
    EarliestAcceptableDate: {
      description: "Events dated before this date aren't imported.",
    },
    DeleteSource: {
      description: 'Delete each file after importing its events.',
    },
  },
}

const getInfo = (section: string | null, name: string | null) =>
  SETTING_INFO[section ?? '']?.[name ?? '']

/**
 * A stored value in its allowed spelling when they differ only in case, for
 * settings Watchdog reads without regard to case. Others, such as time zones,
 * must match exactly, so a wrong case shows as an error.
 */
const matchAllowedValue = (
  value: string | null,
  allowedValues: string[] | null,
  ignoresCase: boolean
) => {
  if (value === null || !allowedValues || !ignoresCase) return value
  const lower = value.toLowerCase()
  return (
    allowedValues.find((allowed) => allowed.toLowerCase() === lower) ?? value
  )
}

/** A setting in the form the shared inputs and checks read, with the page's own names and rules. */
export const toSystemSetting = (dto: SystemSettingDto): SystemSetting => {
  const info = getInfo(dto.section ?? null, dto.name ?? null)
  const allowedValues =
    typeof info?.allowedValues === 'function'
      ? info.allowedValues()
      : (info?.allowedValues ?? null)
  return {
    // The page leaves out a setting with no key before it gets here.
    key: dto.key ?? '',
    section: dto.section ?? null,
    name: dto.name ?? null,
    displayName: info?.displayName ?? null,
    isPercent: info?.isPercent ?? false,
    value: matchAllowedValue(
      dto.value ?? null,
      allowedValues,
      info?.ignoresCase ?? false
    ),
    description: info?.description ?? dto.description ?? null,
    valueType: dto.valueType ?? null,
    isOverridden: !dto.isDefault,
    minimum: info?.minimum ?? null,
    maximum: info?.maximum ?? null,
    allowedValues,
    acceptsOtherValue: allowedValues ? (info?.acceptsOtherValue ?? null) : null,
    choiceLabels: info?.choiceLabels ?? null,
    isRequired: info?.isRequired ?? false,
    isEmail: info?.isEmail ?? false,
  }
}
