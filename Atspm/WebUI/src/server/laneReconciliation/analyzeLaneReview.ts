import type { LaneReviewRequest, LaneReviewResponse } from '@/features/locations/components/ReconcileLanes/laneReviewContract'
import { laneTemplateFindings } from './laneTemplateFindings'
import { reconcileLanes, suggestLaneChannels } from './reconcileLanes'

export function analyzeLaneReview(input: LaneReviewRequest): LaneReviewResponse {
  const review = reconcileLanes(
    input.approaches,
    input.inventory,
    input.evidence,
    input.minimum,
    input.allowZoneRepair
  )
  if (input.sourceWarnings.length) {
    review.warnings.unshift(
      ...input.sourceWarnings,
      'Source warnings are present. Resolve them and rerun before applying recommendations.'
    )
    review.recommendations = []
  }

  const template = laneTemplateFindings(
    input.approaches,
    input.reference?.approaches,
    review.recommendations,
    input.reference?.name
  )
  const zoneContext = Object.fromEntries(
    [...new Set([
      ...review.manualActions.map(({ zone }) => zone),
      ...review.unusedZones.map(({ name }) => name),
    ])].map((zone) => [zone, template.describeZone(zone) ?? null])
  )
  return {
    review,
    findings: Object.fromEntries(template.findings),
    zoneContext,
    channelDefaults: suggestLaneChannels(input.approaches, review.recommendations),
  }
}
