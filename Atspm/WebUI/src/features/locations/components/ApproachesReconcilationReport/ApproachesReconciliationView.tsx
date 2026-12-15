import { dk } from '@/features/locations/components/ApproachesReconcilationReport/discrepancyKeys'
import type { Approach } from '@/api/config'
import type { ApproachTemplateMatches } from '@/pages/api/approach-template-matches'
import { type ConfigApproach, type LocationStore } from '@/features/locations/components/editLocation/locationStore'
import ExpandLessIcon from '@mui/icons-material/ExpandLess'
import ExpandMoreIcon from '@mui/icons-material/ExpandMore'
import {
  Alert,
  Box,
  ButtonBase,
  Chip,
  Collapse,
  Divider,
  Paper,
  Typography,
} from '@mui/material'
import { useMemo, useState } from 'react'
import type { DiscrepancyItem } from './DiscrepancyRow'
import FoundDetectorChannelsSection from './FoundDetectorChannelsSection'
import FoundPhasesSection from './FoundPhasesSection'
import NotFoundSection from './NotFoundSection'
import PermissiveReviewButton from './PermissiveReviewButton'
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

const statusColors = {
  Matched: 'success',
  NoData: 'default',
  Discrepancies: 'warning',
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

  const [open, setOpen] = useState(true)
  const toggle = () => setOpen(!open)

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
  const hasFound = foundPhases.length + foundOverlaps.length + foundDetectors.length > 0
  const hasMissing = notFoundApproaches.length + notFoundDetectors.length +
    (categories.missingPhaseAssignments?.length ?? 0) > 0

  return (
    <Paper sx={{ p: 2, my: 2 }}>
      <ButtonBase
        aria-expanded={open}
        sx={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
          width: '100%',
          textAlign: 'left',
        }}
        onClick={toggle}
      >
        <Typography variant="h4">Approaches Reconciliation Report</Typography>
        {open ? <ExpandLessIcon /> : <ExpandMoreIcon />}
      </ButtonBase>

      <Collapse in={open}>
        <Divider sx={{ my: 2 }} />
        <Typography variant="body2" color="textSecondary" sx={{ mb: 2 }}>
          Compare recorded phase, overlap, and detector-channel events with the
          saved approach configuration.
        </Typography>
        {status && (
          <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 1, mb: 2 }}>
            {(Object.keys(categoryLabels) as Array<keyof typeof categoryLabels>).map((key) => {
              const result = status[key]
              return result && (
                <Chip
                  key={key}
                  variant="outlined"
                  color={statusColors[result]}
                  label={`${categoryLabels[key]} — ${result === 'NoData' ? 'No data' : result}`}
                />
              )
            })}
          </Box>
        )}
        {categories.warnings?.map((warning) => (
          <Alert severity="warning" key={warning} sx={{ mb: 2 }}>
            {warning}
          </Alert>
        ))}

        {!!categories.permissiveReviews?.length && (
          <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap', mb: 2 }}>
            {categories.permissiveReviews.map(review => (
              <PermissiveReviewButton
                key={review.approachId}
                review={review}
                observed
                approaches={approaches}
                onApply={updateApproach}
              />
            ))}
          </Box>
        )}

        {(!status || hasFound) && (
          <Box sx={{ mb: 2 }}>
            <Typography variant="h4" fontWeight="bold" sx={{ mb: 1 }}>
              Found
            </Typography>
            <Typography variant="body2" color="textSecondary">
              The event log contains activity for items without a matching assignment.
            </Typography>
          </Box>
        )}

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
      </Collapse>
    </Paper>
  )
}
