// Text cells supply strings while editing. Zero is a valid permissive-only phase.
export function lockedPedestrianFields(protectedPhase: number | string | null | undefined) {
  const phase = protectedPhase == null || protectedPhase === '' ? null : Number(protectedPhase)
  return {
    pedestrianPhaseNumber: phase,
    pedestrianDetectors: phase?.toString() ?? null,
  }
}
