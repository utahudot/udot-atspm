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

export type TemplateDetectorMatch = {
  approachIndex: number
  detectorIndex: number
  destinationId?: number
}

export type ManualDetectorTemplateMatch = TemplateDetectorMatch & { zoneOnly?: true }

export type LaneReviewResponse = {
  review: LaneReview
  observedZoneCounts: (ZoneEvidence & { configuredChannels: number[] })[]
  findings: Record<string, { supported: boolean; context: string }>
  zoneContext: Record<string, string | null>
  channelDefaults: Record<string, string[]>
  manualAddTemplates: Record<string, TemplateDetectorMatch>
  manualAddZoneTemplates: Record<string, ManualDetectorTemplateMatch>
  recommendationTemplates: Record<string, (TemplateDetectorMatch | null)[]>
}
