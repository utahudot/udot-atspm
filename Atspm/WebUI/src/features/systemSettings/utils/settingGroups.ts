import { SettingRowState } from '@/features/systemSettings/types'
import {
  formatSectionLabel,
  getSettingLabel,
  getWindowOrderError,
} from '@/features/systemSettings/utils/systemSettingUtils'
import type { SvgIconComponent } from '@mui/icons-material'
import CalendarMonthOutlinedIcon from '@mui/icons-material/CalendarMonthOutlined'
import DownloadOutlinedIcon from '@mui/icons-material/DownloadOutlined'
import EmailOutlinedIcon from '@mui/icons-material/EmailOutlined'
import MergeTypeOutlinedIcon from '@mui/icons-material/MergeTypeOutlined'
import MoveToInboxOutlinedIcon from '@mui/icons-material/MoveToInboxOutlined'
import NightsStayOutlinedIcon from '@mui/icons-material/NightsStayOutlined'
import TuneOutlinedIcon from '@mui/icons-material/TuneOutlined'
import WbTwilightOutlinedIcon from '@mui/icons-material/WbTwilightOutlined'

/** A start and end hour shown together on one row. */
type RangeEntry = {
  label: string
  /** What the window is for, shown under the label. */
  description: string
  start: string
  end: string
  /** The start hour is on the day before the scan date and the end hour on the scan date. */
  endsNextDay?: boolean
}

/** A setting name, or a start and end hour shown together on one row. */
type GroupEntry = string | RangeEntry

type GroupDefinition = {
  title: string
  /** One line under the title saying what the group's settings control. */
  description: string
  icon: SvgIconComponent
  entries: GroupEntry[]
}

/**
 * How each section's settings are grouped on the page, by setting name, in
 * the order the rail lists the sections. Watchdog's are grouped by check:
 * each check's switch, its windows and its thresholds together. Settings not
 * listed show under Other, or under Settings in a section with no groups.
 */
const SECTION_GROUPS: Record<string, GroupDefinition[]> = {
  WatchdogConfiguration: [
    {
      title: 'Schedule',
      description: 'Which day Watchdog checks on each run.',
      icon: CalendarMonthOutlinedIcon,
      entries: [
        'TimeZoneId',
        'WeekdayOnly',
        'AmScanDate',
        'PmScanDate',
        'RampMissedDetectorHitsStartScanDate',
        'RampMissedDetectorHitsEndScanDate',
      ],
    },
    {
      title: 'AM Checks',
      description: 'Max-outs, force-offs, and stuck pedestrian buttons.',
      icon: WbTwilightOutlinedIcon,
      entries: [
        'EmailAmErrors',
        {
          label: 'AM Window',
          description:
            'Watchdog looks for max-outs, force-offs, and stuck pedestrian buttons in this window on the scan date.',
          start: 'AmStartHour',
          end: 'AmEndHour',
        },
        'MinPhaseTerminations',
        'PercentThreshold',
        'MaximumPedestrianEvents',
      ],
    },
    {
      title: 'PM Checks',
      description:
        "Low detector hits, missing data, phases and detectors that aren't set up, ramp mainline detectors with no data, and stuck queue detectors.",
      icon: NightsStayOutlinedIcon,
      entries: [
        'EmailPmErrors',
        {
          label: 'PM Peak Window',
          description:
            "Watchdog looks for low detector hits and for phases and detectors that aren't set up in this window on the scan date.",
          start: 'PmPeakStartHour',
          end: 'PmPeakEndHour',
        },
        {
          label: 'Ramp Mainline Window',
          description:
            'Watchdog looks for mainline detectors with no data in this window on the scan date.',
          start: 'RampMainlineStartHour',
          end: 'RampMainlineEndHour',
        },
        {
          label: 'Ramp Stuck Queue Window',
          description:
            'Watchdog looks for stuck queue detectors in this window on the scan date.',
          start: 'RampStuckQueueStartHour',
          end: 'RampStuckQueueEndHour',
        },
        'LowHitThreshold',
        'MinimumRecords',
      ],
    },
    {
      title: 'Ramp Checks',
      description: 'Ramp detectors with low hits or gaps in their hits.',
      icon: MergeTypeOutlinedIcon,
      entries: [
        'EmailRampErrors',
        {
          label: 'Ramp Detector Window',
          description:
            'Watchdog looks for ramp detectors with low hits in this window, which starts the day before the scan date.',
          start: 'RampDetectorStartHour',
          end: 'RampDetectorEndHour',
          endsNextDay: true,
        },
        'LowHitRampThreshold',
        {
          label: 'Ramp Missed Detector Hit Window',
          description:
            'Watchdog looks for gaps in ramp detector hits in this window, which starts the day before the scan date.',
          start: 'RampMissedDetectorHitStartHour',
          end: 'RampMissedDetectorHitEndHour',
          endsNextDay: true,
        },
        'RampMissedEventsThreshold',
      ],
    },
    {
      title: 'Emails',
      description:
        'Who the email comes from, how it orders errors, and whether it repeats errors from the day before.',
      icon: EmailOutlinedIcon,
      entries: ['EmailAllErrors', 'DefaultEmailAddress', 'Sort'],
    },
  ],
  DeviceDownloaderConfiguration: [
    {
      title: 'Downloads',
      description:
        'Where event logs are saved, and how devices are handled when downloading.',
      icon: DownloadOutlinedIcon,
      entries: ['BasePath', 'Ping', 'DeleteRemoteFile'],
    },
  ],
  EventLogImporterConfiguration: [
    {
      title: 'Imports',
      description:
        'Which events are imported, and what happens to files afterward.',
      icon: MoveToInboxOutlinedIcon,
      entries: ['EarliestAcceptableDate', 'DeleteSource'],
    },
  ],
}

/** Where a section sits in the rail: the ones above in that order, then any others by name. */
export const compareSections = (a: string, b: string) => {
  const order = Object.keys(SECTION_GROUPS)
  const rank = (section: string) => {
    const index = order.indexOf(section)
    return index === -1 ? order.length : index
  }
  return (
    rank(a) - rank(b) ||
    formatSectionLabel(a).localeCompare(formatSectionLabel(b))
  )
}

export type SettingGroupItem =
  | { type: 'single'; row: SettingRowState }
  | {
      type: 'range'
      label: string
      description: string
      start: SettingRowState
      end: SettingRowState
      endsNextDay: boolean
    }

export type SettingGroup = {
  title: string
  description: string
  icon: SvgIconComponent
  items: SettingGroupItem[]
}

/** The settings an item stands for: one, or a window's start and end. */
export const itemRows = (item: SettingGroupItem) =>
  item.type === 'range' ? [item.start, item.end] : [item.row]

export const itemLabel = (item: SettingGroupItem) =>
  item.type === 'range' ? item.label : getSettingLabel(item.row.setting)

/** The error an item shows, on its row and as the rail's red dot. */
export const getShownError = (item: SettingGroupItem) =>
  item.type === 'single'
    ? item.row.error
    : (item.start.error ??
      item.end.error ??
      getWindowOrderError(item.start, item.end, item.endsNextDay))

/**
 * Why an item's unsaved change can't be sent: a value that breaks its rules,
 * or a window that ends before it starts. Revealed or not, it stops the save;
 * a refused save doesn't stop the next one.
 */
export const getBlockingError = (item: SettingGroupItem) => {
  const rows = itemRows(item)
  if (!rows.some((row) => row.isDirty && row.isOverriding)) return null
  if (item.type === 'single') return item.row.inputError
  return (
    item.start.inputError ??
    item.end.inputError ??
    getWindowOrderError(item.start, item.end, item.endsNextDay)
  )
}

const single = (row: SettingRowState): SettingGroupItem => ({
  type: 'single',
  row,
})

export const groupSettingRows = (
  section: string,
  rows: SettingRowState[]
): SettingGroup[] => {
  const sectionLabel = formatSectionLabel(section)
  const definitions = SECTION_GROUPS[section] ?? []
  const rowsByName = new Map(rows.map((row) => [row.setting.name ?? '', row]))
  const placed = new Set<SettingRowState>()
  const take = (name: string) => {
    const row = rowsByName.get(name)
    if (row) placed.add(row)
    return row
  }

  const groups: SettingGroup[] = definitions.map(
    ({ title, description, icon, entries }) => ({
      title,
      description,
      icon,
      items: entries.flatMap((entry): SettingGroupItem[] => {
        if (typeof entry === 'string') {
          const row = take(entry)
          return row ? [single(row)] : []
        }
        const start = take(entry.start)
        const end = take(entry.end)
        if (start && end) {
          return [
            {
              type: 'range',
              label: entry.label,
              description: entry.description,
              start,
              end,
              endsNextDay: entry.endsNextDay ?? false,
            },
          ]
        }
        return [start, end]
          .filter((row): row is SettingRowState => row !== undefined)
          .map(single)
      }),
    })
  )

  const others = rows.filter((row) => !placed.has(row))
  if (others.length > 0) {
    // A section the page has no groups for shows all its settings in one.
    const hasGroups = definitions.length > 0
    groups.push({
      title: hasGroups ? 'Other' : 'Settings',
      description: `${hasGroups ? 'More' : 'All'} ${sectionLabel} settings.`,
      icon: TuneOutlinedIcon,
      items: others.map(single),
    })
  }

  return groups.filter((group) => group.items.length > 0)
}
