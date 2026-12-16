import type { ConfigApproach } from '../../editLocation/locationStore'

// Object spreads keep this draft-only value across keystrokes. JSON saves omit it.
const customDetector = Symbol('customPedestrianDetector')

type PedestrianSource = {
  [customDetector]?: string
  protectedPhaseNumber?: number | string | null
  pedestrianDetectors?: string | null
  isProtectedPhaseOverlap?: boolean
}

// Only detector numbers that mirrored the previous phase should follow a phase edit.
export function lockedPedestrianFields(
  protectedPhase: number | string | null | undefined,
  previous?: PedestrianSource
) {
  const phase = protectedPhase == null || protectedPhase === '' ? null : Number(protectedPhase)
  const detectors = previous?.pedestrianDetectors
  const trimmed = detectors?.trim()
  const custom = trimmed && (
    previous?.[customDetector] === detectors ||
    previous?.isProtectedPhaseOverlap ||
    trimmed !== String(previous?.protectedPhaseNumber)
  )
  return {
    ...(custom && trimmed === String(phase) && { [customDetector]: detectors }),
    pedestrianPhaseNumber: phase,
    pedestrianDetectors: custom ? detectors : phase?.toString() ?? null,
  }
}

export function syncPedestrianFields(
  previous: ConfigApproach,
  updated: ConfigApproach,
  pedsAre1to1?: boolean
) {
  const phase = updated.protectedPhaseNumber
  if (!pedsAre1to1 || updated.isProtectedPhaseOverlap) return updated
  if (!previous.isProtectedPhaseOverlap && phase === previous.protectedPhaseNumber) return updated

  const fields = lockedPedestrianFields(phase, {
    ...previous,
    pedestrianDetectors: updated.pedestrianDetectors,
  })
  return { ...updated, ...fields }
}
