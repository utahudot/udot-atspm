import { formatDecoderLabel } from '@/features/charts/turningMovementCounts/useTmcSources'
import {
  Alert,
  Button,
  DialogActions,
  DialogContent,
  MenuItem,
  Paper,
  Portal,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material'
import { useEffect, useMemo, useState } from 'react'
import ReportSectionHeader from '../ApproachesReconcilationReport/ReportSectionHeader'
import { ReviewList, ReviewRow } from '../ApproachesReconcilationReport/ReviewList'
import SummaryBar from '../ApproachesReconcilationReport/SummaryBar'
import { useLocationStore, type ConfigApproach } from '../editLocation/locationStore'
import { DetectorReviewEditor } from './DetectorReviewEditor'
import { LaneRecommendationEditor } from './LaneRecommendationEditor'
import type { Approach } from '@/api/config'
import type { LaneComparisonInput, LaneReviewRequest, LaneReviewResponse, TemplateDetectorMatch } from './laneReviewContract'
import type { LaneDeviceCapability } from './laneDecoders'
import { readLanes, type LaneReading } from './readLanes'
import {
  configuredMovements,
  defaultMinimumObservedCount,
  movementLabels,
  originalLaneChange,
  Recommendation,
  zoneEvidenceLabel,
} from './reconcileLanes'

export interface LaneStatus {
  running: boolean
  failed: boolean
  /** Changes and warnings to look at, once a comparison has finished. */
  findings?: number
}

type LaneAnalysis = {
  request: string
  approaches: ConfigApproach[]
  reference?: Approach[] | null
  response: LaneReviewResponse
}

// Phase cells hold whatever was typed until the approach is saved.
const phaseNumber = (value: unknown) =>
  value !== '' && value != null && Number.isInteger(Number(value)) ? Number(value) : null

function reviewApproaches(approaches: ConfigApproach[]): LaneComparisonInput['approaches'] {
  return approaches.map(({
    id, description, directionTypeId, protectedPhaseNumber, permissivePhaseNumber,
    isProtectedPhaseOverlap, isPermissivePhaseOverlap, detectors,
  }) => ({
    id, description, directionTypeId,
    protectedPhaseNumber: phaseNumber(protectedPhaseNumber),
    permissivePhaseNumber: phaseNumber(permissivePhaseNumber),
    isProtectedPhaseOverlap, isPermissivePhaseOverlap,
    detectors: detectors.map(({
      id, detectorChannel, dectectorIdentifier, dateDisabled, laneNumber, laneType, movementType,
    }) => ({ id, detectorChannel, dectectorIdentifier, dateDisabled, laneNumber, laneType, movementType })),
  }))
}

function errorMessage(issue: unknown) {
  const response = (issue as { response?: { data?: unknown } }).response?.data
  if (typeof response === 'string') return response
  return issue instanceof Error ? issue.message : 'Unable to reconcile lanes.'
}

export function LaneDialog({
  devices,
  date,
  run,
  onClose,
  closeDisabled = false,
  onStatusChange,
  referenceApproaches,
  referenceName,
  referenceLoading = false,
  controlsContainer,
}: {
  devices: LaneDeviceCapability[]
  date: string
  /** Each new number reads the cameras again. Zero cancels the read and clears the results. */
  run: number
  onClose: () => void
  closeDisabled?: boolean
  onStatusChange?: (status: LaneStatus) => void
  referenceApproaches?: Approach[] | null
  referenceName?: string | null
  referenceLoading?: boolean
  /** Place in the popup's top row for this tab's inputs. */
  controlsContainer?: HTMLElement | null
}) {
  const locationId = useLocationStore((s) => s.location?.id)
  const locationIdentifier = useLocationStore((s) => s.location?.locationIdentifier)
  const savedApproaches = useLocationStore((s) => s.approaches)
  const [selectedDecoder, setDecoder] = useState('')
  const [minimum, setMinimum] = useState(defaultMinimumObservedCount)
  const [reading, setReading] = useState<LaneReading>()
  const [analysis, setAnalysis] = useState<LaneAnalysis>()
  const [error, setError] = useState('')
  const [applied, setApplied] = useState(false)

  const sources = [...new Set(devices.flatMap((device) => device.laneDecoders))]
  const decoder =
    sources.length === 1
      ? sources[0]
      : sources.includes(selectedDecoder)
        ? selectedDecoder
        : ''
  const validMinimum = Number.isInteger(minimum) && minimum >= 1

  useEffect(() => {
    setReading(undefined)
    setAnalysis(undefined)
    setError('')
    setApplied(false)
    if (!run || !decoder || locationId == null) return

    const controller = new AbortController()
    readLanes({ locationId, locationIdentifier, devices, decoder, date }, controller.signal).then(
      (result) => {
        if (!controller.signal.aborted) setReading(result)
      },
      (issue) => {
        if (!controller.signal.aborted) setError(errorMessage(issue))
      }
    )
    return () => controller.abort()
  }, [run, date, decoder, devices, locationId, locationIdentifier])

  // Everything the findings depend on. Edits on either tab, the minimum, and the
  // template recheck the same camera reading.
  const inputs = useMemo(() => {
    if (!reading || !validMinimum || referenceLoading) return undefined
    const request: LaneReviewRequest = {
      ...reading,
      approaches: reviewApproaches(savedApproaches),
      minimum,
      reference: referenceApproaches
        ? { name: referenceName, approaches: referenceApproaches }
        : undefined,
    }
    return { request: JSON.stringify(request), approaches: savedApproaches, reference: referenceApproaches }
  }, [reading, validMinimum, referenceLoading, savedApproaches, minimum, referenceApproaches, referenceName])

  useEffect(() => {
    if (!inputs) return

    const controller = new AbortController()
    async function analyze({ request, approaches, reference }: NonNullable<typeof inputs>) {
      setError('')
      try {
        const response = await fetch('/api/lane-reconciliation', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: request,
          signal: controller.signal,
        })
        if (!response.ok) {
          const detail = await response.json().catch(() => undefined)
          throw new Error(detail?.message ?? 'Unable to analyze lane findings.')
        }
        const result: LaneReviewResponse = await response.json()
        if (!controller.signal.aborted)
          setAnalysis({ request, approaches, reference, response: result })
      } catch (issue) {
        if (controller.signal.aborted) return
        setAnalysis(undefined)
        setError(errorMessage(issue))
      }
    }
    // Wait for a pause in typing.
    const timer = setTimeout(() => void analyze(inputs), 200)
    return () => {
      clearTimeout(timer)
      controller.abort()
    }
  }, [inputs])

  // Until a recheck finishes, keep showing the last findings with the
  // configuration they describe, and don't let them be applied.
  const current = !!analysis && analysis.request === inputs?.request
  const approaches = current || !analysis ? savedApproaches : analysis.approaches
  const reference = analysis ? analysis.reference : referenceApproaches
  const running = run > 0 && !!decoder && validMinimum && !error && !analysis
  const result = analysis?.response
  const review = result?.review
  const evidence = result?.observedZoneCounts ?? []
  const templateDetector = (match?: TemplateDetectorMatch | null) =>
    match ? reference?.[match.approachIndex]?.detectors?.[match.detectorIndex] : undefined
  const manualTemplateProps = (warning: string, movements?: string[]) => {
    const zoneMatch = result?.manualAddZoneTemplates?.[warning]
    const match = result?.manualAddTemplates[warning] ?? zoneMatch
    return {
      templateDetector: templateDetector(match),
      templateDestinationId: match?.destinationId,
      templateName: referenceName,
      templateZoneOnly: Boolean(zoneMatch),
      suggestedMovement: movements?.length === 1 ? movements[0] : undefined,
    }
  }
  const warningCounts = (zone: string) =>
    evidence.filter((row) => row.zoneName === zone).map((row) =>
      `Device ${row.deviceId} reported ${row.through} Through, ${row.left} Left, and ${row.right} Right across ${row.bins} returned ${row.bins === 1 ? 'bin' : 'bins'}.`
    )
  const standalone = review?.recommendations.filter((r) => !r.warning) ?? []
  const recommended = standalone.filter((r) => result?.findings[r.id]?.supported)
  const needsReview = standalone.filter((r) => !result?.findings[r.id]?.supported)
  const reviewCount = needsReview.length + (review?.warnings.length ?? 0)
  const countedZones = evidence.filter((row) => row.bins > 0).length
  const findings = review && recommended.length + reviewCount
  const failed = !!error

  useEffect(() => {
    onStatusChange?.({ running, failed, findings })
  }, [running, failed, findings, onStatusChange])

  function stageRecommendation(next: ConfigApproach[]) {
    if (!current) return
    useLocationStore.setState({
      approaches: next,
      channelMap: new Map(next.flatMap(approach =>
        approach.detectors.map(detector => [detector.id, Number(detector.detectorChannel)] as const)
      )),
    })
    setApplied(true)
  }

  function describeRecommendation(r: Recommendation) {
    const approach = approaches.find((a) => a.detectors.some((d) => d.id === r.detectorId))
    const detector = approach?.detectors.find((d) => d.id === r.detectorId)
    const zone = detector?.dectectorIdentifier
    const enteredChannels = result?.channelDefaults[r.id] ?? []
    const newChannels = r.movements?.slice(1) ?? []
    const channelPreview = newChannels.map((movement, index) =>
      `Add Channel ${enteredChannels[index] || '[enter channel]'} zone ${zone} ${movementLabels[movement] ?? movement}`
    ).join('. ')
    const actionLabels = {
      shareZone: 'Use the same zone for both detectors',
      splitThroughTurn: 'Split into through and turn detectors',
      turnOnly: 'Change to turn-only',
    }
    const label = r.action ? actionLabels[r.action] : channelPreview || r.description
    const addedMovements = newChannels.map((movement) =>
      movement === 'L' || movement === 'R' ? `${movementLabels[movement]}-turn` : movementLabels[movement] ?? movement
    ).join(' and ')
    const title = !r.action && newChannels.length
      ? `Add ${newChannels.length === 1 ? 'a ' : ''}${addedMovements} detector${newChannels.length === 1 ? '' : 's'} to zone ${zone}`
      : label
    const configured = configuredMovements(detector?.movementType)
      .map((movement) => movementLabels[movement]).join('/') || 'Unspecified'
    const lines = [
      approach && !r.warning && [
        approach.description,
        detector && `Channel ${detector.detectorChannel}`,
        detector?.laneNumber && `Lane ${detector.laneNumber}`,
        zone,
        `Configured movement: ${configured}`,
      ].filter(Boolean).join(' · '),
      (r.action || (!r.warning && newChannels.length > 0)) && r.description,
      r.action === 'shareZone' && r.zoneChange &&
        `Channel ${detector?.detectorChannel} zone changes from ${r.zoneChange.from || '(unassigned)'} to ${r.zoneChange.to}. Both channels keep their movement types.`,
      r.action === 'splitThroughTurn' && channelPreview,
      // Without a template this only repeats the section's own advice.
      reference && result?.findings[r.id]?.context,
      originalLaneChange(approaches, r),
    ].filter((line): line is string => !!line)
    const button = detector && (
      <LaneRecommendationEditor
        key={r.id}
        recommendation={r}
        detector={detector}
        approaches={approaches}
        channels={enteredChannels}
        templateDetectors={(result?.recommendationTemplates[r.id] ?? []).map(templateDetector)}
        label={label}
        disabled={!current}
        onStage={stageRecommendation}
      />
    )
    return { title, lines, button }
  }

  function renderRecommendation(r: Recommendation, warning: boolean) {
    const { title, lines, button } = describeRecommendation(r)
    return (
      <ReviewRow key={r.id} warning={warning} actions={button}>
        <FindingText title={title} lines={lines} />
      </ReviewRow>
    )
  }

  function renderWarning(warning: string, { manualActions, unusedZones, recommendations, warningActions }: LaneReviewResponse['review']) {
    const manual = manualActions.filter((action) => action.warning === warning)
    const unused = unusedZones.filter((zone) => zone.warning === warning)
    const related = recommendations.filter((r) => r.warning === warning).map(describeRecommendation)
    const zones = [...new Set([...manual.map(({ zone }) => zone), ...unused.map(({ name }) => name)])]
    const buttons = [
      ...manual.flatMap((action) => [
        ...action.detectorIds.filter((id) => savedApproaches.some((a) => a.detectors.some((d) => d.id === id))).map((id) => (
          <DetectorReviewEditor key={id} zone={action.zone} detectorId={id} allowRemove={action.remove}
            disabled={!current} onAdded={() => setApplied(true)} />
        )),
        ...(action.add ? [
          <DetectorReviewEditor key={`add-${action.zone}`} zone={action.zone} {...manualTemplateProps(warning, action.movements)}
            disabled={!current} onAdded={() => setApplied(true)} />,
        ] : []),
      ]),
      ...unused.map((zone) => (
        <DetectorReviewEditor key={zone.name} zone={zone.name} {...manualTemplateProps(warning)}
          disabled={!current} onAdded={() => setApplied(true)} />
      )),
      ...related.map(({ button }) => button),
    ].filter(Boolean)
    return (
      <ReviewRow key={warning} warning actions={buttons.length > 0 && buttons}>
        <FindingText
          title={warningActions[warning]}
          lines={[
            warning,
            ...zones.flatMap((zone) => [result?.zoneContext[zone] ?? '', ...warningCounts(zone)]).filter(Boolean),
            ...related.flatMap(({ lines }) => lines),
          ]}
        />
      </ReviewRow>
    )
  }

  return (
    <>
      <Portal container={controlsContainer} disablePortal={!controlsContainer}>
        {sources.length > 1 && (
          <TextField
            select
            size="small"
            label="Decoder"
            value={decoder}
            onChange={(e) => setDecoder(e.target.value)}
            sx={{ minWidth: 200 }}
          >
            {sources.map((source) => (
              <MenuItem key={source} value={source}>
                {formatDecoderLabel(source)}
              </MenuItem>
            ))}
          </TextField>
        )}
        <TextField
          label="Minimum observed count"
          type="number"
          size="small"
          value={minimum}
          onChange={(e) => setMinimum(Number(e.target.value))}
          error={!validMinimum}
          helperText={validMinimum ? undefined : 'Enter 1 or more.'}
          inputProps={{ min: 1 }}
          sx={{ width: 200 }}
        />
      </Portal>
      <DialogContent>
        <Stack spacing={2} sx={{ '&:not(:empty)': { mb: 2 } }}>
          {error && <Alert severity="error">{error}</Alert>}
          {applied && (
            <Alert severity="success">
              Changes staged in the location editor. Save the affected
              approaches to keep them.
            </Alert>
          )}
        </Stack>
        {!review && !error && (
          <Typography variant="body2" color="text.secondary">
            {running
              ? 'Reading zones and statistics…'
              : !decoder
                ? 'Choose a Decoder to check the lanes.'
                : 'Click Compare to check the camera’s counts for this day against the movements saved for each lane. Only channels 65 and higher are checked.'}
          </Typography>
        )}
        {review && (
          <>
            <SummaryBar
              label="Lane results"
              items={[
                {
                  label: 'Recommended lane changes',
                  ...(recommended.length
                    ? { status: 'Discrepancies', text: String(recommended.length) }
                    : reference
                      ? { status: 'Matched', text: 'None' }
                      : { status: 'NoData', text: 'No template selected' }),
                },
                {
                  label: 'Needs review',
                  status: reviewCount ? 'Discrepancies' : 'Matched',
                  text: reviewCount ? String(reviewCount) : 'None',
                },
                {
                  label: 'Zones with counts',
                  status: countedZones ? 'Matched' : 'NoData',
                  text: countedZones ? String(countedZones) : 'No data',
                },
              ]}
            />
            {recommended.length > 0 && (
              <>
                <ReportSectionHeader
                  title="Recommended Lane Changes"
                  description="The camera counts and the reference template agree on these. You can edit each one before adding it."
                />
                <ReviewList label="Recommended Lane Changes">
                  {recommended.map((r) => renderRecommendation(r, false))}
                </ReviewList>
              </>
            )}
            {reviewCount > 0 && (
              <>
                <ReportSectionHeader
                  title="Needs Review"
                  description="Check these by hand. Confirm the lane allows the movement before you change it."
                />
                <ReviewList label="Lanes that need review">
                  {needsReview.map((r) => renderRecommendation(r, true))}
                  {review.warnings.map((warning) => renderWarning(warning, review))}
                </ReviewList>
              </>
            )}
            {review.monitoringZones.length > 0 && (
              <>
                <ReportSectionHeader
                  title="Monitoring Zones"
                  description="The camera uses these zones for monitoring, so they aren't compared."
                />
                <ReviewList label="Monitoring Zones">
                  {review.monitoringZones.map(({ name, deviceId }) => {
                    const counts = evidence.filter((row) => row.deviceId === deviceId && row.zoneName === name)
                    return (
                      <ReviewRow key={`${deviceId}-${name}`}>
                        <Typography variant="body2">
                          {name} · Device {deviceId} · {counts.length
                            ? `Through ${counts.reduce((sum, row) => sum + row.through, 0)}, Left ${counts.reduce((sum, row) => sum + row.left, 0)}, Right ${counts.reduce((sum, row) => sum + row.right, 0)}`
                            : 'No bins returned'}
                        </Typography>
                      </ReviewRow>
                    )
                  })}
                </ReviewList>
              </>
            )}
            <ReportSectionHeader
              title="Observed Zone Counts"
              description="What the camera counted in each zone on this day. Only channels 65 and higher are compared."
            />
            <Paper variant="outlined" sx={{ px: 2, py: 1, overflowX: 'auto', bgcolor: 'grey.50' }}>
              <Table size="small" aria-label="Observed zone counts">
                <caption>
                  Counts cover returned bins only. Missing bins and zero counts do
                  not prove that a movement is unavailable. Bin statistics cannot
                  determine protected versus permissive operation.
                </caption>
                <TableHead>
                  <TableRow>
                    <TableCell>Device</TableCell>
                    <TableCell>Zone</TableCell>
                    <TableCell>Configured channels with this zone name</TableCell>
                    <TableCell>Through</TableCell>
                    <TableCell>Left</TableCell>
                    <TableCell>Right</TableCell>
                    <TableCell>Bins returned</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {evidence.map((e, index) => (
                    <TableRow key={`${e.deviceId}:${e.zoneId}:${e.zoneName}:${index}`}>
                      <TableCell>{e.deviceId}</TableCell>
                      <TableCell>{zoneEvidenceLabel(e)}</TableCell>
                      <TableCell>{e.configuredChannels.join(', ') || '—'}</TableCell>
                      <TableCell>{e.through}</TableCell>
                      <TableCell>{e.left}</TableCell>
                      <TableCell>{e.right}</TableCell>
                      <TableCell>{e.bins}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </Paper>
          </>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={closeDisabled}>
          Close
        </Button>
      </DialogActions>
    </>
  )
}

function FindingText({ title, lines }: { title: string; lines: string[] }) {
  return (
    <>
      <Typography variant="body2" fontWeight={500}>{title}</Typography>
      {lines.map((line, index) => (
        <Typography key={index} variant="body2" color="text.secondary">{line}</Typography>
      ))}
    </>
  )
}
