import type { Detector } from '@/api/config'
import type {
  ConfigApproach,
  ConfigDetector,
} from '../editLocation/locationStore'

export const defaultMinimumObservedCount = 5

export type ZoneEvidence = {
  deviceId: number
  zoneName: string | null
  zoneId?: number | null
  through: number
  left: number
  right: number
  bins: number
}
export type ZoneInventory = {
  deviceId: number
  names: string[]
  monitoringNames?: string[]
  error?: string
}
export type Recommendation = {
  id: string
  detectorId: number
  description: string
  movements?: string[]
  movementEvidence?: { counts: Record<string, number>; minimum: number }
  remove?: boolean
  zoneChange?: { from: string; to: string }
  action?: 'shareZone' | 'splitThroughTurn' | 'turnOnly'
  sharedZoneDetectorId?: number
  independentAddition?: boolean
  /** Related verification warning; render this optional change alongside it. */
  warning?: string
}
export type LaneReview = {
  recommendations: Recommendation[]
  warnings: string[]
  warningActions: Record<string, string>
  manualActions: { warning: string; zone: string; detectorIds: number[]; add?: boolean; remove?: boolean; movements?: string[] }[]
  unusedZones: { name: string; deviceIds: number[]; warning: string }[]
  monitoringZones: { name: string; deviceId: number }[]
}
export const movements: Record<string, string[]> = {
  T: ['T'],
  L: ['L'],
  R: ['R'],
  TL: ['T', 'L'],
  TR: ['T', 'R'],
  LTR: ['L', 'T', 'R'],
}
export const movementName = (value: unknown) =>
  typeof value === 'number'
    ? ['NA', 'T', 'R', 'L', 'TR', 'TL', 'NW', 'LTR'][value]
    : String(value)
export const configuredMovements = (value: unknown) => movements[movementName(value)] ?? []
export const movementLabels: Record<string, string> = {
  T: 'Through',
  L: 'Left',
  R: 'Right',
}
export const active = (d: { dateDisabled?: string | null }) => !d.dateDisabled
export const eligible = (d: { dateDisabled?: string | null; detectorChannel?: number | string | null }) =>
  active(d) && Number(d.detectorChannel) > 64
export const isExitLane = (laneType: unknown) => ['E', '4'].includes(String(laneType))
const flatten = (approaches: ConfigApproach[]) =>
  approaches.flatMap((a) => a.detectors.map((d) => ({ a, d })))

export const zoneEvidenceLabel = (row: ZoneEvidence) =>
  row.zoneName?.trim()
    ? row.zoneName
    : `Unnamed zone ${row.zoneId ?? '(ID unavailable)'}`

export function templateDetectorSettings(detector: Detector | undefined): Partial<ConfigDetector> {
  if (!detector) return {}
  const { dectectorIdentifier, laneNumber, laneType, movementType, detectionHardware,
    detectionTypes, latencyCorrection, distanceFromStopBar, decisionPoint, minSpeedFilter,
    movementDelay } = detector
  return Object.fromEntries(Object.entries({
    dectectorIdentifier, laneNumber, laneType, movementType, detectionHardware,
    detectionTypes, latencyCorrection, distanceFromStopBar, decisionPoint, minSpeedFilter,
    movementDelay,
  }).filter(([, value]) => value !== undefined))
}

/** Stages changes only. Existing IDs/settings remain intact; new entries require explicit unique channels. */
export function applyLaneRecommendations(
  approaches: ConfigApproach[],
  selected: Recommendation[],
  channels: Record<string, number[]>,
  destinations: Record<string, Record<number, number>> = {},
  templates: Record<string, (Detector | undefined)[]> = {}
): ConfigApproach[] {
  const result = structuredClone(approaches)
  if (
    selected.some((r, index) =>
      selected.slice(index + 1).some((other) => laneChangesConflict(r, other))
    )
  )
    throw new Error(
      'Choose only one change per lane entry, except distinct movement additions.'
    )
  const used = new Set(
    flatten(result).map(({ d }) => Number(d.detectorChannel))
  )
  let nextId = Math.max(0, ...flatten(result).map(({ d }) => d.id)) + 1
  for (const change of selected) {
    const match = flatten(result).find(({ d }) => d.id === change.detectorId)
    if (!match || !eligible(match.d))
      throw new Error('Configuration changed. Run reconciliation again.')
    const { a, d } = match
    if (change.zoneChange) {
      if (
        (d.dectectorIdentifier ?? '') !== change.zoneChange.from ||
        !change.zoneChange.to.trim()
      )
        throw new Error('Configuration changed. Run reconciliation again.')
      if (change.sharedZoneDetectorId !== undefined) {
        const source = a.detectors.find(detector => detector.id === change.sharedZoneDetectorId)
        if (!source || !eligible(source) || source.dectectorIdentifier !== change.zoneChange.to ||
            Number(source.laneNumber) !== Number(d.laneNumber))
          throw new Error('The shared lane assignment changed. Run reconciliation again.')
      }
      d.dectectorIdentifier = change.zoneChange.to
      continue
    }
    if (change.remove) {
      a.detectors = a.detectors.filter((entry) => entry.id !== d.id)
      continue
    }
    if (change.movements) {
      const [first, ...rest] = change.movements
      const additions = channels[change.id] ?? []
      if (additions.length !== rest.length)
        throw new Error(
          'Provide one unused channel above 64 for each new movement.'
        )
      const original = { ...d }
      d.movementType = first as unknown as ConfigDetector['movementType']
      rest.forEach((movement, i) => {
        const channel = additions[i]
        if (!Number.isInteger(channel) || channel <= 64 || used.has(channel))
          throw new Error(`Channel ${channel} must be unused and above 64.`)
        const destinationId = destinations[change.id]?.[i]
        const destination = destinationId === undefined
          ? a
          : result.find(approach => approach.id === destinationId)
        if (!destination)
          throw new Error('The destination approach changed. Run reconciliation again.')
        used.add(channel)
        destination.detectors.push({
          ...original,
          ...templateDetectorSettings(templates[change.id]?.[i]),
          id: nextId++,
          isNew: true,
          approachId: destination.id,
          approach: undefined,
          detectorChannel: channel,
          movementType: movement as unknown as ConfigDetector['movementType'],
          dateAdded: new Date().toISOString(),
          detectorComments: [],
        })
      })
    }
  }
  return result
}

/** Preview the existing entry's movement change without mutating configuration. */
export function originalLaneChange(
  approaches: ConfigApproach[],
  recommendation: Recommendation
): string | undefined {
  const detector = flatten(approaches).find(
    ({ d }) => d.id === recommendation.detectorId
  )?.d
  const after = recommendation.movements?.[0]
  if (!detector || recommendation.remove || !after) return undefined
  const before = movementName(detector.movementType)
  if (before === after) return undefined
  const beforeLabel = (movements[before] ?? [before])
    .map((m) => movementLabels[m] ?? m)
    .join('/')
  const afterLabel = (movements[after] ?? [after])
    .map((m) => movementLabels[m] ?? m)
    .join('/')
  return `When applied, Channel ${detector.detectorChannel} zone ${detector.dectectorIdentifier} will change from ${beforeLabel} to ${afterLabel}.`
}

/** Separate additions can coexist; removals and rewrites remain exclusive. */
export function laneChangesConflict(
  a: Recommendation,
  b: Recommendation
): boolean {
  if (a.detectorId !== b.detectorId)
    return a.sharedZoneDetectorId === b.detectorId || b.sharedZoneDetectorId === a.detectorId
  return !(
    a.independentAddition &&
    b.independentAddition &&
    a.movements?.[0] === b.movements?.[0] &&
    a.movements?.[1] !== b.movements?.[1]
  )
}
