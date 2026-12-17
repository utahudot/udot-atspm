import { dk } from '@/features/locations/components/ApproachesReconcilationReport/discrepancyKeys'
import type { Approach } from '@/api/config'
import type { ApproachTemplateMatches } from '@/pages/api/approach-template-matches'
import { type ConfigApproach, type LocationStore } from '@/features/locations/components/editLocation/locationStore'
import { Alert, Paper, Stack, Typography } from '@mui/material'
import { useMemo, useState } from 'react'
import type { DiscrepancyItem } from './DiscrepancyRow'
import FoundDetectorChannelsSection from './FoundDetectorChannelsSection'
import FoundPhasesSection from './FoundPhasesSection'
import NotFoundSection from './NotFoundSection'
import PermissiveReviewButton, { findPermissiveReview } from './PermissiveReviewButton'
import ReportSectionHeader from './ReportSectionHeader'
import { ReviewList, ReviewRow } from './ReviewList'
import SummaryBar from './SummaryBar'
import useDiscrepancyStatuses, {
  LocationDiscrepancyReport,
} from './useDiscrepancyStatuses'

const categoryLabels = {
  vehiclePhases: 'Vehicle phases',
  vehicleOverlaps: 'Vehicle overlaps',
  pedestrianPhases: 'Pedestrian phases',
  pedestrianOverlaps: 'Pedestrian overlaps',
  detectorChannels: 'Detector channels',
} as const

interface ApproachesReconcilationReportProps {
  categories: LocationDiscrepancyReport
  reference?: FoundItemReference
}

export interface FoundItemReference {
  approaches: Approach[]
  matches: ApproachTemplateMatches
}

/** Shared report UI; the mock editor supplies local actions instead of persistence. */
export function ApproachesReconciliationView({
  categories,
  approaches,
  deleteApproach,
  updateApproach,
  deleteDetector,
  reassignDetector,
  addApproach,
  addDetector,
  onIgnore,
  detectionTypes = [],
  locationTypeName,
  locationIdentifier,
  pedsAre1to1 = false,
  errors,
  reference,
}: ApproachesReconcilationReportProps &
  Pick<
    LocationStore,
    | 'approaches'
    | 'updateApproach'
    | 'addApproach'
    | 'addDetector'
  > & {
    deleteApproach: (approach: ConfigApproach) => void | Promise<boolean>
    deleteDetector: (id: number) => void | Promise<boolean>
    reassignDetector?: LocationStore['reassignDetector']
    errors?: LocationStore['errors']
    onIgnore?: () => void
    detectionTypes?: import('@/features/locations/types').DetectionType[]
    locationTypeName?: string
    locationIdentifier?: string | null
    pedsAre1to1?: boolean
  }) {
  const { itemStatuses, updateStatus } = useDiscrepancyStatuses(
    categories,
    approaches
  )

  const [selectedNotFound, setSelectedNotFound] = useState<
    Record<string, boolean>
  >({})
  const [selectedFoundPhases, setSelectedFoundPhases] = useState<
    Record<string, boolean>
  >({})
  const [selectedFoundOverlaps, setSelectedFoundOverlaps] = useState<
    Record<string, boolean>
  >({})
  const [selectedFoundDetectors, setSelectedFoundDetectors] = useState<
    Record<string, boolean>
  >({})

  const foundPhases: DiscrepancyItem[] = useMemo(
    () =>
      (categories.foundPhaseNumbers ?? []).map((phase) => ({
        kind: 'FOUND_PHASE',
        id: dk('FOUND_PHASE', phase),
        label: phase,
      })),
    [categories.foundPhaseNumbers]
  )

  const foundOverlaps: DiscrepancyItem[] = useMemo(
    () =>
      (categories.foundOverlapNumbers ?? []).map((phase) => ({
        kind: 'FOUND_OVERLAP',
        id: `FOUND_OVERLAP:${phase}`,
        label: phase,
      })),
    [categories.foundOverlapNumbers]
  )

  const foundDetectors: DiscrepancyItem[] = useMemo(
    () =>
      (categories.foundDetectorChannels ?? []).map((det) => ({
        kind: 'FOUND_DET',
        id: dk('FOUND_DET', det),
        label: det,
      })),
    [categories.foundDetectorChannels]
  )

  const notFoundApproaches: DiscrepancyItem[] = useMemo(
    () =>
      (categories.notFoundApproaches ?? []).map((a) => ({
        kind: 'NOT_FOUND_APP',
        id: dk('NOT_FOUND_APP', a.id),
        label: a.description || `${a.id}`,
      })),
    [categories.notFoundApproaches]
  )

  const notFoundDetectors: DiscrepancyItem[] = useMemo(
    () =>
      (categories.notFoundDetectorChannels ?? []).map((det) => ({
        kind: 'NOT_FOUND_DET',
        id: dk('NOT_FOUND_DET', det),
        label: det,
      })),
    [categories.notFoundDetectorChannels]
  )

  // Older Config API images return only the warning for an empty day.
  const noEvents = 'No controller events were found for the selected date.'
  if (categories.noControllerEvents || categories.warnings?.includes(noEvents)) {
    return (
      <Alert severity="warning" sx={{ my: 2 }}>
        {noEvents} No comparison was performed. Choose another date and try again.
      </Alert>
    )
  }

  const status = categories.categoryStatus
  const countMissing = (isOverlap: boolean, isPedestrian: boolean) =>
    (categories.missingPhaseAssignments ?? []).filter(
      (a) => a.isOverlap === isOverlap && (a.role === 'pedestrian') === isPedestrian
    ).length
  const discrepancyCounts = {
    vehiclePhases: foundPhases.length + countMissing(false, false),
    vehicleOverlaps: foundOverlaps.length + countMissing(true, false),
    pedestrianPhases:
      (categories.foundPedestrianPhases?.length ?? 0) + countMissing(false, true),
    pedestrianOverlaps:
      (categories.foundPedestrianOverlaps?.length ?? 0) + countMissing(true, true),
    detectorChannels:
      foundDetectors.length +
      Object.values(categories.detectorActivationCounts ?? {}).filter((count) => count === 0).length,
  }
  const statusText = (key: keyof typeof categoryLabels) => {
    if (status?.[key] === 'Matched') return 'Matched'
    if (status?.[key] === 'NoData') return 'No data'
    const count = discrepancyCounts[key]
    // Older Config API images do not list every discrepancy they report.
    if (!count) return 'Discrepancies'
    return `${count} ${count === 1 ? 'discrepancy' : 'discrepancies'}`
  }
  const warnings = categories.warnings ?? []
  const turnReviews = (categories.permissiveReviews ?? []).flatMap((review) => {
    const turn = findPermissiveReview(review, true, approaches)?.turn
    return turn ? [{ review, name: turn.description || turn.id }] : []
  })
  const hasFound = foundPhases.length + foundOverlaps.length + foundDetectors.length > 0
  const hasMissing = notFoundApproaches.length + notFoundDetectors.length +
    (categories.missingPhaseAssignments?.length ?? 0) > 0

  return (
    <>
      {status && (
        <SummaryBar
          label="Results by type"
          items={(Object.keys(categoryLabels) as Array<keyof typeof categoryLabels>).flatMap((key) => {
            const result = status[key]
            return result ? [{ label: categoryLabels[key], status: result, text: statusText(key) }] : []
          })}
        />
      )}

      {warnings.length + turnReviews.length > 0 && (
        <>
          <ReportSectionHeader
            title="Needs Review"
            description="Check these by hand. The events alone can't settle them."
          />
          <ReviewList label="Needs Review">
            {turnReviews.map(({ review, name }) => (
              <ReviewRow
                key={review.approachId}
                warning
                actions={
                  <PermissiveReviewButton
                    review={review}
                    observed
                    approaches={approaches}
                    onApply={updateApproach}
                  />
                }
              >
                <Typography variant="body2">{name} may also run permissive.</Typography>
              </ReviewRow>
            ))}
            {warnings.map((warning) => (
              <ReviewRow key={warning} warning>
                <Typography variant="body2">{warning}</Typography>
              </ReviewRow>
            ))}
          </ReviewList>
        </>
      )}

      {(!status || hasFound) && (
        <>
          <ReportSectionHeader
            title="Found"
            description="The event log contains activity for items without a matching assignment."
          />
          <Paper variant="outlined" sx={{ px: 2, py: 1, bgcolor: 'grey.50' }}>
            <Stack spacing={1}>
              {(!status || foundPhases.length > 0) && (
                <FoundPhasesSection
                  approaches={approaches}
                  updateApproach={updateApproach}
                  items={foundPhases}
                  itemStatuses={itemStatuses}
                  updateStatus={updateStatus}
                  selected={selectedFoundPhases}
                  setSelected={setSelectedFoundPhases}
                  pedsAre1to1={pedsAre1to1}
                  reference={reference}
                  addApproach={(phase, properties) =>
                    addApproach(phase, false, properties)
                  }
                />
              )}
              {(!status || foundOverlaps.length > 0) && (
                <FoundPhasesSection
                  title="Overlaps"
                  approaches={approaches}
                  updateApproach={updateApproach}
                  items={foundOverlaps}
                  itemStatuses={itemStatuses}
                  updateStatus={updateStatus}
                  selected={selectedFoundOverlaps}
                  setSelected={setSelectedFoundOverlaps}
                  isOverlap
                  pedsAre1to1={pedsAre1to1}
                  reference={reference}
                  addApproach={(phase, properties) =>
                    addApproach(phase, true, properties)
                  }
                />
              )}
              {(!status || foundDetectors.length > 0) && (
                <FoundDetectorChannelsSection
                  key={foundDetectors.map((d) => d.id).join('-')}
                  items={foundDetectors}
                  itemStatuses={itemStatuses}
                  updateStatus={updateStatus}
                  selected={selectedFoundDetectors}
                  setSelected={setSelectedFoundDetectors}
                  approaches={approaches}
                  addDetector={addDetector}
                  detectionTypes={detectionTypes}
                  locationTypeName={locationTypeName}
                  locationIdentifier={locationIdentifier}
                  reference={reference}
                />
              )}
            </Stack>
          </Paper>
        </>
      )}

      {(!status || hasMissing) && (
        <NotFoundSection
          requireRemovalCandidate={!!status}
          hasDetectorEvidence={status?.detectorChannels !== 'NoData'}
          errors={errors}
          pedsAre1to1={pedsAre1to1}
          approaches={approaches}
          notFoundApproaches={notFoundApproaches}
          missingAssignments={categories.missingPhaseAssignments ?? []}
          updateApproach={updateApproach}
          notFoundDetectors={notFoundDetectors}
          itemStatuses={itemStatuses}
          updateStatus={updateStatus}
          selected={selectedNotFound}
          setSelected={setSelectedNotFound}
          deleteApproach={deleteApproach}
          deleteDetector={deleteDetector}
          reassignDetector={reassignDetector}
          detectorActivationCounts={categories.detectorActivationCounts}
          onIgnore={onIgnore}
        />
      )}
    </>
  )
}
