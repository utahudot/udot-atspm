import { formatDecoderLabel } from '@/features/charts/turningMovementCounts/useTmcSources'
import { reportsRequest } from '@/lib/axios'
import {
  Alert,
  AlertTitle,
  Box,
  Button,
  DialogActions,
  DialogContent,
  MenuItem,
  Stack,
  TextField,
  Typography,
} from '@mui/material'
import { addDays, format, parseISO } from 'date-fns'
import { useEffect, useMemo, useState } from 'react'
import { useLocationStore, type ConfigApproach } from '../editLocation/locationStore'
import { DetectorReviewEditor } from './DetectorReviewEditor'
import { LaneRecommendationEditor } from './LaneRecommendationEditor'
import type { Approach } from '@/api/config'
import type { LaneComparisonInput, LaneReviewRequest, LaneReviewResponse, TemplateDetectorMatch } from './laneReviewContract'
import { LaneDeviceCapability, readDeviceZones } from './laneDecoders'
import {
  configuredMovements,
  defaultMinimumObservedCount,
  movementLabels,
  originalLaneChange,
  Recommendation,
  ZoneEvidence,
  zoneEvidenceLabel,
  ZoneInventory,
} from './reconcileLanes'

function reviewApproaches(approaches: ConfigApproach[]): LaneComparisonInput['approaches'] {
  return approaches.map(({
    id, description, directionTypeId, protectedPhaseNumber, permissivePhaseNumber,
    isProtectedPhaseOverlap, isPermissivePhaseOverlap, detectors,
  }) => ({
    id, description, directionTypeId, protectedPhaseNumber, permissivePhaseNumber,
    isProtectedPhaseOverlap, isPermissivePhaseOverlap,
    detectors: detectors.map(({
      id, detectorChannel, dectectorIdentifier, dateDisabled, laneNumber, laneType, movementType,
    }) => ({ id, detectorChannel, dectectorIdentifier, dateDisabled, laneNumber, laneType, movementType })),
  }))
}

export function LaneDialog({
  devices,
  date,
  onClose,
  onBusyChange,
  templateId,
  referenceApproaches,
  referenceName,
  referenceLoading = false,
}: {
  devices: LaneDeviceCapability[]
  date: string
  onClose: () => void
  onBusyChange?: (busy: boolean) => void
  templateId?: number
  referenceApproaches?: Approach[] | null
  referenceName?: string | null
  referenceLoading?: boolean
}) {
  const location = useLocationStore((s) => s.location)!
  const approaches = useLocationStore((s) => s.approaches)
  const [selectedDecoder, setDecoder] = useState('')
  const start = `${date}T00:00`
  const end = format(addDays(parseISO(date), 1), "yyyy-MM-dd'T'00:00'")
  const [minimum, setMinimum] = useState(defaultMinimumObservedCount)
  const [comparison, setComparison] = useState<LaneComparisonInput>()
  const [analysis, setAnalysis] = useState<LaneReviewResponse>()
  const [snapshot, setSnapshot] = useState('')
  const [loadingSources, setLoadingSources] = useState(false)
  const [analyzing, setAnalyzing] = useState(false)
  const [error, setError] = useState('')
  const [applied, setApplied] = useState(false)
  const busy = loadingSources || analyzing || !!(comparison && referenceLoading)
  const review = analysis?.review
  const evidence = analysis?.observedZoneCounts ?? []
  const templateDetector = (match?: TemplateDetectorMatch | null) =>
    match ? referenceApproaches?.[match.approachIndex]?.detectors?.[match.detectorIndex] : undefined
  const manualTemplateProps = (warning: string, movements?: string[]) => {
    const zoneMatch = analysis?.manualAddZoneTemplates?.[warning]
    const match = analysis?.manualAddTemplates[warning] ?? zoneMatch
    return {
      templateDetector: templateDetector(match),
      templateDestinationId: match?.destinationId,
      templateName: referenceName,
      templateZoneOnly: Boolean(zoneMatch),
      suggestedMovement: movements?.length === 1 ? movements[0] : undefined,
    }
  }
  const renderWarningCounts = (zone: string) =>
    evidence.filter((row) => row.zoneName === zone).map((row, index) => (
      <Typography key={`${row.deviceId}:${row.zoneId}:${index}`} variant="body2">
        Device {row.deviceId} reported {row.through} Through, {row.left} Left, and {row.right} Right
        across {row.bins} returned {row.bins === 1 ? 'bin' : 'bins'}.
      </Typography>
    ))
  const standalone = review?.recommendations.filter((r) => !r.warning) ?? []
  const recommended = standalone.filter((r) => analysis?.findings[r.id]?.supported)
  const needsReview = standalone.filter((r) => !analysis?.findings[r.id]?.supported)
  const sources = [...new Set(devices.flatMap((device) => device.laneDecoders))]
  const decoder =
    sources.length === 1
      ? sources[0]
      : sources.includes(selectedDecoder)
        ? selectedDecoder
        : ''
  const reviewInputs = useMemo(
    () => ({ location, decoder, start, end, minimum, approaches, devices }),
    [location, decoder, start, end, minimum, approaches, devices]
  )
  const inputs = JSON.stringify(reviewInputs)
  const stale = snapshot !== inputs
  useEffect(() => {
    setAnalysis(undefined)
  }, [templateId])
  useEffect(() => {
    if (!comparison || referenceLoading) {
      setAnalyzing(false)
      return
    }

    const controller = new AbortController()
    const input: LaneReviewRequest = {
      ...comparison,
      reference: referenceApproaches
        ? { name: referenceName, approaches: referenceApproaches }
        : undefined,
    }
    setAnalysis(undefined)
    setAnalyzing(true)
    setError('')
    async function analyze() {
      try {
        const response = await fetch('/api/lane-reconciliation', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(input),
          signal: controller.signal,
        })
        if (!response.ok) {
          const detail = await response.json().catch(() => undefined)
          throw new Error(detail?.message ?? 'Unable to analyze lane findings.')
        }
        const result: LaneReviewResponse = await response.json()
        if (controller.signal.aborted) return
        setAnalysis(result)
      } catch (error) {
        if (!controller.signal.aborted) setError((error as Error).message)
      } finally {
        if (!controller.signal.aborted) setAnalyzing(false)
      }
    }
    void analyze()
    return () => controller.abort()
  }, [comparison, referenceApproaches, referenceName, referenceLoading])

  useEffect(() => {
    onBusyChange?.(busy)
  }, [busy, onBusyChange])

  useEffect(() => {
    setComparison(undefined)
    setAnalysis(undefined)
    setError('')
    setApplied(false)
  }, [date])

  async function run() {
    setLoadingSources(true)
    setError('')
    setAnalysis(undefined)
    setComparison(undefined)
    setApplied(false)
    try {
      if (
        !decoder ||
        !start ||
        !end ||
        end <= start ||
        !Number.isInteger(minimum) ||
        minimum < 1
      )
        throw new Error(
          'Choose a decoder and a positive minimum count.'
        )
      const chosen = devices
        .filter((device) => device.laneDecoders.includes(decoder))
        .sort((a, b) => a.id - b.id)
      const result = await reportsRequest<{
        zoneEvidence: ZoneEvidence[]
        sourceDeviceIds: number[]
        warnings: string[]
      }>({
        url: '/api/v1/TurningMovementCounts/getReportData',
        method: 'POST',
        data: {
          locationIdentifier: location.locationIdentifier,
          reconciliationLocationId: location.id,
          source: 'devices',
          deviceIds: chosen.map((d) => d.id),
          decoder,
          start,
          end,
          binSize: 15,
          reconcileLanes: true,
        },
      })
      if (
        !Array.isArray(result.zoneEvidence) ||
        !Array.isArray(result.sourceDeviceIds) ||
        result.sourceDeviceIds.length === 0 ||
        result.sourceDeviceIds.some((id) => !chosen.some((d) => d.id === id))
      )
        throw new Error(
          'The report API must be updated to support zone evidence.'
        )
      // The decoder resolves index/serial aliases. Use its selection for inventory too,
      // including cameras with no returned bins; evidence alone is not an inventory.
      const inventory: ZoneInventory[] = await Promise.all(
        chosen
          .filter((d) => result.sourceDeviceIds.includes(d.id))
          .map(async (d) => {
            const source = { deviceId: d.id, monitoringNames: d.monitoringZoneNames }
            if (!d.canReadZones)
              return { ...source, names: [], error: 'No compatible zone provider is configured for this device.' }
            try {
              return { ...source, names: await readDeviceZones(d.id) }
            } catch (error) {
              const data = (error as { response?: { data?: string | { error?: { message?: string } } } }).response?.data
              const detail = typeof data === 'string' ? data : data?.error?.message
              return { ...source, names: [], error: detail ? `Get Zones failed: ${detail}` : 'Get Zones failed; verify the device connection and compatible zone provider.' }
            }
          })
      )
      setComparison({
        approaches: reviewApproaches(approaches),
        inventory,
        evidence: result.zoneEvidence,
        minimum,
        // A camera handled by another decoder can own the existing zone.
        allowZoneRepair: devices.every((device) => device.laneDecoders.includes(decoder)),
        sourceWarnings: result.warnings ?? [],
      })
      setSnapshot(inputs)
    } catch (e) {
      const response = (e as { response?: { data?: unknown } }).response?.data
      setError(
        typeof response === 'string'
          ? response
          : e instanceof Error
            ? e.message
            : 'Unable to reconcile lanes.'
      )
    } finally {
      setLoadingSources(false)
    }
  }
  function refreshAfterStage() {
    const currentApproaches = useLocationStore.getState().approaches
    setSnapshot(JSON.stringify({ ...reviewInputs, approaches: currentApproaches }))
    setAnalysis(undefined)
    setComparison(current => current && { ...current, approaches: reviewApproaches(currentApproaches) })
    setError('')
    setApplied(true)
  }

  function stageRecommendation(next: ConfigApproach[]) {
    if (busy || stale) return
    useLocationStore.setState({
      approaches: next,
      channelMap: new Map(next.flatMap(approach =>
        approach.detectors.map(detector => [detector.id, Number(detector.detectorChannel)] as const)
      )),
    })
    refreshAfterStage()
  }

  function renderRecommendation(r: Recommendation) {
    const approach = approaches.find((a) => a.detectors.some((d) => d.id === r.detectorId))
    const detector = approach?.detectors.find((d) => d.id === r.detectorId)
    const zone = detector?.dectectorIdentifier
    const preview = originalLaneChange(approaches, r)
    const enteredChannels = analysis?.channelDefaults[r.id] ?? []
    const newChannels = r.movements?.slice(1) ?? []
    const finding = analysis?.findings[r.id]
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
    const suggestedAction = !r.action && newChannels.length
      ? `Add ${newChannels.length === 1 ? 'a ' : ''}${addedMovements} detector${newChannels.length === 1 ? '' : 's'} to zone ${zone}`
      : label
    return (
      <Box
        key={r.id}
        sx={{
          display: 'grid',
          gridTemplateColumns: '1fr',
          alignItems: 'center',
          gap: 1,
        }}
      >
        {!r.warning && (
          <Typography variant="subtitle2" sx={{ gridColumn: '1 / -1' }}>
            {finding?.supported ? 'Suggested action' : 'Review option'} · {suggestedAction}
          </Typography>
        )}
        {approach && !r.warning && (
          <Box sx={{ gridColumn: '1 / -1' }}>
            <Typography variant="subtitle2">
              {[approach.description, detector && `Channel ${detector.detectorChannel}`, detector?.laneNumber && `Lane ${detector.laneNumber}`, zone].filter(Boolean).join(' · ')}
            </Typography>
            <Typography variant="body2">
              Configured movement: {configuredMovements(detector?.movementType).map((movement) => movementLabels[movement]).join('/') || 'Unspecified'}
            </Typography>
          </Box>
        )}
        {(r.action || (!r.warning && newChannels.length > 0)) && (
          <Typography variant="body2" sx={{ gridColumn: '1 / -1' }}>
            {r.description}
          </Typography>
        )}
        {r.action === 'shareZone' && r.zoneChange && (
          <Typography variant="body2" sx={{ gridColumn: '1 / -1' }}>
            Channel {detector?.detectorChannel} zone changes from {r.zoneChange.from || '(unassigned)'} to {r.zoneChange.to}.
            Both channels keep their movement types.
          </Typography>
        )}
        {r.action === 'splitThroughTurn' && (
          <Typography variant="body2" sx={{ gridColumn: '1 / -1' }}>{channelPreview}</Typography>
        )}
        {finding && (
          <Typography variant="body2" sx={{ gridColumn: '1 / -1' }}>
            {finding.context}
          </Typography>
        )}
        {detector && (
          <Box>
            <LaneRecommendationEditor
              recommendation={r}
              detector={detector}
              approaches={approaches}
              channels={enteredChannels}
              templateDetectors={(analysis?.recommendationTemplates[r.id] ?? []).map(templateDetector)}
              label={label}
              disabled={busy || stale}
              onStage={stageRecommendation}
            />
          </Box>
        )}
        {preview && (
          <Typography variant="body2" sx={{ gridColumn: '1 / -1' }}>
            {preview}
          </Typography>
        )}
      </Box>
    )
  }
  const content = (
    <>
      <DialogContent>
        <Stack spacing={2} sx={{ pt: 1 }}>
          <Alert severity="info">
            Compare the device’s turning-movement counts by zone with the
            movements configured for each lane. The comparison uses the selected
            date in local time and reviews channels 65 and higher. Verify
            the lane’s permitted movements before applying changes.
          </Alert>
          {sources.length > 1 && (
            <TextField
              select
              label="Decoder"
              value={decoder}
              onChange={(e) => setDecoder(e.target.value)}
              disabled={busy}
            >
              {sources.map((source) => (
                <MenuItem key={source} value={source}>
                  {formatDecoderLabel(source)}
                </MenuItem>
              ))}
            </TextField>
          )}
          {sources.length === 0 && (
            <Alert severity="warning">
              No configured decoder with lane reconciliation support was found.
            </Alert>
          )}
          <Box sx={{ display: 'flex', gap: 2 }}>
            <TextField
              label="Minimum observed count"
              type="number"
              value={minimum}
              onChange={(e) => setMinimum(Number(e.target.value))}
              disabled={busy}
              inputProps={{ min: 1 }}
            />
          </Box>
          {error && <Alert severity="error">{error}</Alert>}
          {applied && (
            <Alert severity="success">
              Changes staged in the location editor. Save the affected
              approaches to keep them.
            </Alert>
          )}
          <Button variant="contained" disabled={busy || !decoder} onClick={run}>
            {busy ? 'Reading zones and statistics…' : 'Compare lanes'}
          </Button>
          {review && (
            <>
              {stale && (
                <Alert severity="warning">
                  Inputs or configuration changed. Compare again before
                  applying.
                </Alert>
              )}
              <Typography variant="h6">
                Recommended lane changes ({recommended.length})
              </Typography>
              <Typography>
                Recommendations use a matching template assignment for the same
                zone, lane, and movements. New detectors use an available
                matching template channel where possible. You can edit the
                proposed channel before staging the change.
              </Typography>
              {recommended.length > 0 && (
                <Box>
                  <Stack spacing={1}>
                    {recommended.map(renderRecommendation)}
                  </Stack>
                </Box>
              )}
              {needsReview.length > 0 && (
                <Box component="section" aria-label="Review movements">
                  <Typography variant="h6">Review movements ({needsReview.length})</Typography>
                  <Typography>
                    Use the camera evidence and the saved lane configuration to
                    decide whether to stage a change. You can leave any finding as-is.
                  </Typography>
                  <Stack spacing={2} sx={{ mt: 1 }}>
                    {needsReview.map(renderRecommendation)}
                  </Stack>
                </Box>
              )}
              <Typography variant="h6">
                Warnings — verify manually ({review.warnings.length})
              </Typography>
              <Typography>
                Review uncertain matches, low counts, and camera or configuration
                issues before editing a detector. Optional removals affect the
                saved detector entry only.
              </Typography>
              {review.warnings.map((warning, i) => (
                <Alert key={i} severity="warning">
                  <AlertTitle>Suggested action · {review.warningActions[warning]}</AlertTitle>
                  {warning}
                  {review.manualActions.filter((action) => action.warning === warning).map((action, index) => (
                    <Box key={index}>
                      {analysis?.zoneContext[action.zone] && <Typography variant="body2">{analysis?.zoneContext[action.zone]}</Typography>}
                      {renderWarningCounts(action.zone)}
                      {action.detectorIds.map((id) => <DetectorReviewEditor key={id} zone={action.zone} detectorId={id} allowRemove={action.remove} disabled={busy || stale}
                        onAdded={refreshAfterStage} />)}
                      {action.add && <DetectorReviewEditor zone={action.zone} {...manualTemplateProps(warning, action.movements)} disabled={busy || stale}
                        onAdded={refreshAfterStage} />}
                    </Box>
                  ))}
                  {review.unusedZones.filter((zone) => zone.warning === warning).map((zone) => (
                    <Box key={zone.name}>
                      {analysis?.zoneContext[zone.name] && <Typography variant="body2">{analysis?.zoneContext[zone.name]}</Typography>}
                      {renderWarningCounts(zone.name)}
                      <DetectorReviewEditor zone={zone.name} {...manualTemplateProps(warning)} disabled={busy || stale}
                        onAdded={refreshAfterStage} />
                    </Box>
                  ))}
                  {review.recommendations
                    .filter((r) => r.warning === warning)
                    .map(renderRecommendation)}
                </Alert>
              ))}
              {review.monitoringZones.length > 0 && (
                <Box component="section" aria-label="Monitoring zones">
                  <Typography variant="h6">Monitoring zones</Typography>
                  <Typography>
                    These zones are configured for monitoring. Their counts
                    appear below for reference.
                  </Typography>
                  {review.monitoringZones.map(({ name, deviceId }) => {
                    const counts = evidence.filter((row) => row.deviceId === deviceId && row.zoneName === name)
                    return <Typography key={`${deviceId}-${name}`} variant="body2">
                      {name} · Device {deviceId} · {counts.length
                        ? `Through ${counts.reduce((sum, row) => sum + row.through, 0)}, Left ${counts.reduce((sum, row) => sum + row.left, 0)}, Right ${counts.reduce((sum, row) => sum + row.right, 0)}`
                        : 'No bins returned'}
                    </Typography>
                  })}
                </Box>
              )}
              <Typography variant="h6">Observed zone counts</Typography>
              <Typography>
                These are the device’s movement totals by zone for the selected
                date range. The comparison uses these counts as evidence.
              </Typography>
              <Box
                sx={{
                  overflowX: 'auto',
                  '& th, & td': { p: 1, textAlign: 'left' },
                }}
              >
                <table aria-label="Observed zone counts">
                  <thead>
                    <tr>
                      <th>Device</th>
                      <th>Zone</th>
                      <th>Configured channels with this zone name</th>
                      <th>Through</th>
                      <th>Left</th>
                      <th>Right</th>
                      <th>Bins returned</th>
                    </tr>
                  </thead>
                  <tbody>
                    {evidence.map((e, index) => (
                      <tr key={`${e.deviceId}:${e.zoneId}:${e.zoneName}:${index}`}>
                        <td>{e.deviceId}</td>
                        <td>{zoneEvidenceLabel(e)}</td>
                        <td>{e.configuredChannels.join(', ') || '—'}</td>
                        <td>{e.through}</td>
                        <td>{e.left}</td>
                        <td>{e.right}</td>
                        <td>{e.bins}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </Box>
              <Typography variant="caption">
                Counts cover returned bins only. Missing bins and zero counts do
                not prove that a movement is unavailable. Bin statistics cannot
                determine protected versus permissive operation.
              </Typography>
            </>
          )}
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={busy}>
          Close
        </Button>
      </DialogActions>
    </>
  )
  return content
}
