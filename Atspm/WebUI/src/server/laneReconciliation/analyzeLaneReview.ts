import type { LaneReviewRequest, LaneReviewResponse, ManualDetectorTemplateMatch, TemplateDetectorMatch } from '@/features/locations/components/ReconcileLanes/laneReviewContract'
import { eligible } from '@/features/locations/components/ReconcileLanes/reconcileLanes'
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
    const sourceIssue = 'Source warnings are present. Resolve them and rerun before applying recommendations.'
    review.warnings.unshift(...input.sourceWarnings, sourceIssue)
    for (const warning of [sourceIssue, ...input.sourceWarnings]) {
      review.warningActions[warning] = 'Resolve the camera data issue and rerun the comparison'
    }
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
  const manualAddTemplates: Record<string, TemplateDetectorMatch> = Object.create(null)
  const manualAddZoneTemplates: Record<string, ManualDetectorTemplateMatch> = Object.create(null)
  for (const action of review.manualActions) {
    if (!action.add) continue
    const match = template.matchDetector(action.zone, action.movements)
    if (match?.zoneOnly) manualAddZoneTemplates[action.warning] = match
    else if (match) manualAddTemplates[action.warning] = match
  }
  for (const zone of review.unusedZones) {
    const match = template.matchDetector(zone.name)
    if (match) manualAddTemplates[zone.warning] = match
  }
  const channelsByZone = new Map<string, Set<number>>()
  for (const approach of input.approaches) {
    for (const detector of approach.detectors) {
      const zone = detector.dectectorIdentifier
      if (!eligible(detector) || !zone?.trim()) continue
      const channels = channelsByZone.get(zone) ?? new Set<number>()
      channels.add(Number(detector.detectorChannel))
      channelsByZone.set(zone, channels)
    }
  }
  return {
    review,
    observedZoneCounts: input.evidence.map((row) => ({
      ...row,
      configuredChannels: [...(channelsByZone.get(row.zoneName ?? '') ?? [])].sort((a, b) => a - b),
    })),
    findings: Object.fromEntries(template.findings),
    zoneContext,
    manualAddTemplates,
    manualAddZoneTemplates,
    recommendationTemplates: Object.fromEntries(template.recommendationTemplates),
    channelDefaults: suggestLaneChannels(input.approaches, review.recommendations, template.preferredChannels),
  }
}
