import type { Approach, Detector } from '@/api/config'
import type { ConfigApproach } from '../editLocation/locationStore'
import {
  configuredMovements,
  movementLabels,
  type Recommendation,
} from './reconcileLanes'

type LaneApproach = Pick<
  Approach,
  | 'description'
  | 'detectors'
  | 'directionTypeId'
  | 'isProtectedPhaseOverlap'
  | 'permissivePhaseNumber'
  | 'isPermissivePhaseOverlap'
> & { protectedPhaseNumber?: number | null }

type Assignment = { approach: LaneApproach; detector: Detector }
type Finding = { supported: boolean; context: string }

const directions = ['NA', 'NB', 'SB', 'EB', 'WB', 'NE', 'NW', 'SE', 'SW']
const directionCode = (value: unknown) =>
  typeof value === 'number' ? directions[value] : value

function sameLane(current: Assignment, reference: Assignment) {
  const currentDirection = directionCode(current.approach.directionTypeId)
  const currentPhase = current.approach.protectedPhaseNumber
  const phaseMatches = currentPhase
    ? currentPhase === reference.approach.protectedPhaseNumber &&
      Boolean(current.approach.isProtectedPhaseOverlap) ===
        Boolean(reference.approach.isProtectedPhaseOverlap)
    : !!current.approach.permissivePhaseNumber &&
      !reference.approach.protectedPhaseNumber &&
      current.approach.permissivePhaseNumber ===
        reference.approach.permissivePhaseNumber &&
      Boolean(current.approach.isPermissivePhaseOverlap) ===
        Boolean(reference.approach.isPermissivePhaseOverlap)
  return (
    !!currentDirection &&
    currentDirection !== 'NA' &&
    currentDirection === directionCode(reference.approach.directionTypeId) &&
    phaseMatches &&
    Number(current.detector.laneNumber) > 0 &&
    Number(current.detector.laneNumber) ===
      Number(reference.detector.laneNumber) &&
    ['1', 'V'].includes(String(reference.detector.laneType))
  )
}

function describeAssignment({ approach, detector }: Assignment) {
  const label = configuredMovements(detector.movementType)
    .map((movement) => movementLabels[movement])
    .join('/')
  return [
    approach.description,
    `channel ${detector.detectorChannel}`,
    detector.laneNumber && `lane ${detector.laneNumber}`,
    label,
  ]
    .filter(Boolean)
    .join(' · ')
}

export function laneTemplateFindings(
  approaches: ConfigApproach[],
  reference: Approach[] | undefined,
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
  const assignments: Assignment[] = (reference ?? []).flatMap((approach) =>
    (approach.detectors ?? [])
      .filter(
        (detector) =>
          !detector.dateDisabled &&
          Number(detector.detectorChannel) > 64 &&
          detector.dectectorIdentifier?.trim()
      )
      .map((detector) => ({ approach, detector }))
  )
  const byZone = new Map<string, Assignment[]>()
  const byChannel = new Map<number, Assignment[]>()
  for (const entry of assignments) {
    const zone = entry.detector.dectectorIdentifier!
    const channel = Number(entry.detector.detectorChannel)
    byZone.set(zone, [...(byZone.get(zone) ?? []), entry])
    byChannel.set(channel, [...(byChannel.get(channel) ?? []), entry])
  }

  const findings = new Map<string, Finding>()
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
    const observedMovements =
      recommendation.movements ??
      configuredMovements(current.detector.movementType)
    const templateMovements = new Set(
      exact.flatMap(({ detector }) =>
        configuredMovements(detector.movementType)
      )
    )
    const newMovements = recommendation.zoneChange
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
    describeZone: (zone: string) => {
      const entries = byZone.get(zone)
      return entries?.length
        ? `${template} shows ${entries.map(describeAssignment).join(' / ')}.`
        : undefined
    },
  }
}
