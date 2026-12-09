import type { LaneReview, ZoneEvidence, ZoneInventory } from './reconcileLanes'

export type LaneDetectorInput = {
  id?: number
  detectorChannel?: number | string | null
  dectectorIdentifier?: string | null
  dateDisabled?: string | null
  laneNumber?: number | string | null
  laneType?: number | string | null
  movementType?: number | string | null
}

export type LaneApproachInput = {
  description?: string | null
  directionTypeId?: number | string | null
  protectedPhaseNumber?: number | null
  permissivePhaseNumber?: number | null
  isProtectedPhaseOverlap?: boolean | null
  isPermissivePhaseOverlap?: boolean | null
}

export type LaneComparisonInput = {
  approaches: (LaneApproachInput & {
    id: number
    detectors: (LaneDetectorInput & { id: number })[]
  })[]
  inventory: ZoneInventory[]
  evidence: ZoneEvidence[]
  minimum: number
  allowZoneRepair: boolean
  sourceWarnings: string[]
}

export type LaneReviewRequest = LaneComparisonInput & {
  reference?: {
    name?: string | null
    approaches: (LaneApproachInput & { detectors?: LaneDetectorInput[] | null })[]
  }
}

export type LaneReviewResponse = {
  review: LaneReview
  findings: Record<string, { supported: boolean; context: string }>
  zoneContext: Record<string, string | null>
  channelDefaults: Record<string, string[]>
}
