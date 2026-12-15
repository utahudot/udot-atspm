import type { ConfigApproach } from '../../editLocation/locationStore'

type PedestrianSource = {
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
  const custom = detectors?.trim() &&
    (previous?.isProtectedPhaseOverlap || detectors.trim() !== String(previous?.protectedPhaseNumber))
  return {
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
    protectedPhaseNumber: previous.protectedPhaseNumber,
    isProtectedPhaseOverlap: previous.isProtectedPhaseOverlap,
    pedestrianDetectors: updated.pedestrianDetectors,
  })
  return { ...updated, ...fields }
}
