import type {
  LaneApproachInput,
  LaneComparisonInput,
  LaneDetectorInput,
  LaneReviewRequest,
  ManualDetectorTemplateMatch,
  TemplateDetectorMatch,
} from '@/features/locations/components/ReconcileLanes/laneReviewContract'
import {
  configuredMovements,
  isExitLane,
  movementLabels,
  type Recommendation,
} from '@/features/locations/components/ReconcileLanes/reconcileLanes'

type Assignment = { approach: LaneApproachInput; detector: LaneDetectorInput }
type TemplateAssignment = Assignment & TemplateDetectorMatch
type Finding = { supported: boolean; context: string }

const directions = ['NA', 'NB', 'SB', 'EB', 'WB', 'NE', 'NW', 'SE', 'SW']
const directionCode = (value: unknown) =>
  typeof value === 'number' ? directions[value] : value

function sameApproach(current: LaneApproachInput, reference: LaneApproachInput) {
  const currentDirection = directionCode(current.directionTypeId)
  const currentPhase = current.protectedPhaseNumber
  const phaseMatches = currentPhase
    ? currentPhase === reference.protectedPhaseNumber &&
      Boolean(current.isProtectedPhaseOverlap) === Boolean(reference.isProtectedPhaseOverlap)
    : !!current.permissivePhaseNumber &&
      !reference.protectedPhaseNumber &&
      current.permissivePhaseNumber === reference.permissivePhaseNumber &&
      Boolean(current.isPermissivePhaseOverlap) === Boolean(reference.isPermissivePhaseOverlap)
  return !!currentDirection && currentDirection !== 'NA' &&
    currentDirection === directionCode(reference.directionTypeId) && phaseMatches
}

function sameLane(current: Assignment, reference: Assignment) {
  return (
    sameApproach(current.approach, reference.approach) &&
    Number(current.detector.laneNumber) > 0 &&
    Number(current.detector.laneNumber) === Number(reference.detector.laneNumber) &&
    ['1', 'V'].includes(String(reference.detector.laneType))
  )
}

function describeAssignment({ approach, detector }: Assignment) {
  const exit = isExitLane(detector.laneType)
  const label = configuredMovements(detector.movementType)
    .map((movement) => movementLabels[movement])
    .join('/')
  return [
    approach.description,
    `channel ${detector.detectorChannel}`,
    detector.laneNumber && `lane ${detector.laneNumber}`,
    exit && 'Exit lane type',
    exit && label ? `configured movement ${label}` : label,
  ]
    .filter(Boolean)
    .join(' · ')
}

export function laneTemplateFindings(
  approaches: LaneComparisonInput['approaches'],
  reference: NonNullable<LaneReviewRequest['reference']>['approaches'] | undefined,
  recommendations: Recommendation[],
  templateName?: string | null
) {
  const template = templateName || 'The reference template'
  const saved = new Map(
    approaches.flatMap((approach) =>
      approach.detectors.map(
        (detector) => [detector.id, { approach, detector }] as const
      )
    )
  )
  const assignments: TemplateAssignment[] = (reference ?? []).flatMap((approach, approachIndex) =>
    (approach.detectors ?? []).flatMap((detector, detectorIndex) =>
      !detector.dateDisabled && Number(detector.detectorChannel) > 64 && detector.dectectorIdentifier?.trim()
        ? [{ approach, detector, approachIndex, detectorIndex }]
        : []
    )
  )
  const byZone = new Map<string, TemplateAssignment[]>()
  const byChannel = new Map<number, Assignment[]>()
  for (const entry of assignments) {
    const zone = entry.detector.dectectorIdentifier!
    const channel = Number(entry.detector.detectorChannel)
    byZone.set(zone, [...(byZone.get(zone) ?? []), entry])
    byChannel.set(channel, [...(byChannel.get(channel) ?? []), entry])
  }

  const findings = new Map<string, Finding>()
  const preferredChannels = new Map<string, (number | undefined)[]>()
  const recommendationTemplates = new Map<string, (TemplateDetectorMatch | null)[]>()
  for (const recommendation of recommendations) {
    const current = saved.get(recommendation.detectorId)
    const zone =
      recommendation.zoneChange?.to ?? current?.detector.dectectorIdentifier
    const exact = zone ? (byZone.get(zone) ?? []) : []
    if (!reference || !current) {
      findings.set(recommendation.id, {
        supported: false,
        context:
          'Verify the observed movements against the current lane before choosing a change.',
      })
      continue
    }
    if (!exact.length) {
      const atChannel =
        byChannel.get(Number(current.detector.detectorChannel)) ?? []
      const matchingChannel = atChannel
        .map(({ detector }) => detector.dectectorIdentifier)
        .join(', ')
      findings.set(recommendation.id, {
        supported: false,
        context: matchingChannel
          ? `${template} uses ${matchingChannel} at the same channel. Verify which zone serves this lane.`
          : `${template} has no matching lane assignment for ${zone ?? 'this zone'}. Verify the observed movement before choosing a change.`,
      })
      continue
    }
    if (recommendation.movements && recommendation.movements.length > 1) {
      const matchesByMovement = recommendation.movements.slice(1).map(movement => {
        const matches = exact.filter(entry => {
          const channel = Number(entry.detector.detectorChannel)
          const movements = configuredMovements(entry.detector.movementType)
          return sameLane(current, entry) && Number.isInteger(channel) &&
            movements.length === 1 && movements[0] === movement
        })
        return matches.length === 1 ? matches[0] : undefined
      })
      preferredChannels.set(recommendation.id, matchesByMovement.map(entry =>
        entry && Number(entry.detector.detectorChannel)
      ))
      recommendationTemplates.set(recommendation.id, matchesByMovement.map(entry =>
        entry ? { approachIndex: entry.approachIndex, detectorIndex: entry.detectorIndex } : null
      ))
    }
    const shared = recommendation.sharedZoneDetectorId === undefined
      ? undefined
      : saved.get(recommendation.sharedZoneDetectorId)
    const observedMovements =
      recommendation.movements ??
      [...configuredMovements(current.detector.movementType),
        ...configuredMovements(shared?.detector.movementType)]
    const templateMovements = new Set(
      exact.flatMap(({ detector }) =>
        configuredMovements(detector.movementType)
      )
    )
    const newMovements = recommendation.zoneChange || recommendation.action === 'splitThroughTurn'
      ? observedMovements
      : observedMovements.slice(1)
    const movementEvidence = recommendation.movementEvidence
    const meetsMinimum =
      movementEvidence &&
      newMovements.length > 0 &&
      newMovements.every(
        (movement) =>
          movementEvidence.counts[movement] >= movementEvidence.minimum
      )
    const supported =
      !recommendation.warning &&
      !recommendation.remove &&
      !!meetsMinimum &&
      new Set(exact.map(({ approach }) => approach)).size === 1 &&
      exact.every((entry) => sameLane(current, entry)) &&
      observedMovements.every((movement) => templateMovements.has(movement))
    const details = exact.map(describeAssignment).join(' / ')
    findings.set(recommendation.id, {
      supported,
      context: supported
        ? `${template} supports these movements on the same lane. ${details}.`
        : `${template} shows ${details}. Verify the observed movements and lane assignment before choosing a change.`,
    })
  }

  return {
    findings,
    preferredChannels,
    recommendationTemplates,
    matchDetector: (zone: string, requestedMovements?: string[]): ManualDetectorTemplateMatch | undefined => {
      const zoneEntries = byZone.get(zone) ?? []
      const entries = zoneEntries.filter(({ detector }) => {
        if (!requestedMovements?.length) return true
        const assigned = configuredMovements(detector.movementType)
        return assigned.length === 1 && requestedMovements.includes(assigned[0])
      })
      const zoneOnly = entries.length === 0 && zoneEntries.length === 1 &&
        ['V', '1'].includes(String(zoneEntries[0].detector.laneType))
      const match = entries.length === 1 ? entries[0] : zoneOnly ? zoneEntries[0] : undefined
      if (!match) return undefined
      const { approach, approachIndex, detectorIndex } = match
      const destinations = approaches.filter(current => sameApproach(current, approach))
      return {
        approachIndex, detectorIndex,
        destinationId: destinations.length === 1 ? destinations[0].id : undefined,
        zoneOnly: zoneOnly ? true : undefined,
      }
    },
    describeZone: (zone: string) => {
      const entries = byZone.get(zone)
      return entries?.length
        ? `${template} shows ${entries.map(describeAssignment).join(' / ')}.`
        : undefined
    },
  }
}
