import { formatDecoderLabel } from '@/features/charts/turningMovementCounts/useTmcSources'
import { reportsRequest } from '@/lib/axios'
import {
  Alert,
  Box,
  Button,
  DialogActions,
  DialogContent,
  MenuItem,
  Stack,
  TextField,
  Typography,
} from '@mui/material'
import { format, startOfDay, subDays } from 'date-fns'
import { useEffect, useMemo, useState } from 'react'
import DiscrepancyButton from '../ApproachesReconcilationReport/DiscrepancyButton'
import { useLocationStore } from '../editLocation/locationStore'
import { DetectorReviewEditor } from './DetectorReviewEditor'
import LaneTemplateComparison, { useLaneTemplateReference } from './LaneTemplateComparison'
import type { LaneComparisonInput, LaneReviewRequest, LaneReviewResponse } from './laneReviewContract'
import { LaneDeviceCapability, readDeviceZones } from './laneDecoders'
import {
  applyLaneRecommendations,
  configuredMovements,
  laneChangesConflict,
  movementLabels,
  originalLaneChange,
  Recommendation,
  ZoneEvidence,
  zoneEvidenceLabel,
  ZoneInventory,
} from './reconcileLanes'

export function LaneDialog({
  devices,
  onClose,
  onBusyChange,
}: {
  devices: LaneDeviceCapability[]
  onClose: () => void
  onBusyChange?: (busy: boolean) => void
}) {
  const location = useLocationStore((s) => s.location)!
  const approaches = useLocationStore((s) => s.approaches)
  const [selectedDecoder, setDecoder] = useState('')
  const [start, setStart] = useState(
    format(subDays(startOfDay(new Date()), 3), "yyyy-MM-dd'T'HH:mm")
  )
  const [end, setEnd] = useState(
    format(startOfDay(new Date()), "yyyy-MM-dd'T'HH:mm")
  )
  const [minimum, setMinimum] = useState(25)
  const [comparison, setComparison] = useState<LaneComparisonInput>()
  const [analysis, setAnalysis] = useState<LaneReviewResponse>()
  const [snapshot, setSnapshot] = useState('')
  const [selected, setSelected] = useState<string[]>([])
  const [channels, setChannels] = useState<Record<string, string[]>>({})
  const [loadingSources, setLoadingSources] = useState(false)
  const [analyzing, setAnalyzing] = useState(false)
  const [error, setError] = useState('')
  const [applied, setApplied] = useState(false)
  const templatePicker = useLaneTemplateReference(location.id)
  const busy = loadingSources || analyzing || !!(comparison && templatePicker.reference.isLoading)
  const review = analysis?.review
  const evidence = comparison?.evidence ?? []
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
  const inputs = useMemo(
    () =>
      JSON.stringify({
        location,
        decoder,
        start,
        end,
        minimum,
        approaches,
        devices,
      }),
    [location, decoder, start, end, minimum, approaches, devices]
  )
  const stale = snapshot !== inputs
  const referenceApproaches = templatePicker.reference.data
  const referenceName = templatePicker.template?.primaryName
  const referenceLoading = templatePicker.reference.isLoading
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
        setChannels((current) => Object.fromEntries(
          Object.entries(result.channelDefaults).map(([id, defaults]) => [id, current[id] ?? defaults])
        ))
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

  async function run() {
    setLoadingSources(true)
    setError('')
    setAnalysis(undefined)
    setComparison(undefined)
    setApplied(false)
    setSelected([])
    setChannels({})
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
          'Choose a decoder, valid date range and positive minimum count.'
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
        approaches: approaches.map(({
          id, description, directionTypeId, protectedPhaseNumber, permissivePhaseNumber,
          isProtectedPhaseOverlap, isPermissivePhaseOverlap, detectors,
        }) => ({
          id, description, directionTypeId, protectedPhaseNumber, permissivePhaseNumber,
          isProtectedPhaseOverlap, isPermissivePhaseOverlap,
          detectors: detectors.map(({
            id, detectorChannel, dectectorIdentifier, dateDisabled, laneNumber, laneType, movementType,
          }) => ({ id, detectorChannel, dectectorIdentifier, dateDisabled, laneNumber, laneType, movementType })),
        })),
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
  function apply() {
    try {
      if (stale)
        throw new Error(
          'Configuration or review inputs changed. Run reconciliation again.'
        )
      const next = applyLaneRecommendations(
        approaches,
        review!.recommendations.filter((r) => selected.includes(r.id)),
        Object.fromEntries(
          Object.entries(channels).map(([key, value]) => [
            key,
            value.map(Number),
          ])
        )
      )
      useLocationStore.setState({
        approaches: next,
        channelMap: new Map(
          next.flatMap((a) =>
            a.detectors.map(
              (d) => [d.id, Number(d.detectorChannel)] as [number, number]
            )
          )
        ),
      })
      setApplied(true)
      setSelected([])
      setAnalysis(undefined)
      setComparison(undefined)
      setError('')
    } catch (e) {
      setError((e as Error).message)
    }
  }
  function renderRecommendation(r: Recommendation) {
    const approach = approaches.find((a) => a.detectors.some((d) => d.id === r.detectorId))
    const detector = approach?.detectors.find((d) => d.id === r.detectorId)
    const zone = detector?.dectectorIdentifier
    const preview = originalLaneChange(approaches, r)
    const enteredChannels = channels[r.id] ?? []
    const addsChannels = !r.warning && !!r.movements
    const finding = analysis?.findings[r.id]
    const label =
      !r.warning && r.movements
        ? r.movements
            .slice(1)
            .map(
              (movement, i) =>
                `Add Channel ${enteredChannels[i] || '[enter channel]'} zone ${zone} ${movementLabels[movement] ?? movement}`
            )
            .join('; ')
        : r.description
    return (
      <Box
        key={r.id}
        sx={{
          display: 'grid',
          gridTemplateColumns:
            r.movements && r.movements.length > 1
              ? 'minmax(0, 1fr) 100px'
              : '1fr',
          alignItems: 'center',
          gap: 1,
        }}
      >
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
        {addsChannels && (
          <Typography variant="body2" sx={{ gridColumn: '1 / -1' }}>
            {r.description}
          </Typography>
        )}
        {finding && (
          <Typography variant="body2" sx={{ gridColumn: '1 / -1' }}>
            {finding.context}
          </Typography>
        )}
        <DiscrepancyButton
          item={{ id: r.id, label }}
          width="auto"
          selected={selected.includes(r.id)}
          onToggle={() =>
            setSelected(
              selected.includes(r.id)
                ? selected.filter((id) => id !== r.id)
                : [
                    ...selected.filter(
                      (id) =>
                        !review!.recommendations.some(
                          (other) =>
                            other.id === id && laneChangesConflict(other, r)
                        )
                    ),
                    r.id,
                  ]
            )
          }
        />
        <Stack spacing={1}>
          {r.movements?.slice(1).map((movement, i) => (
            <TextField
              key={`${r.id}-${movement}`}
              size="small"
              type="number"
              inputProps={{
                min: 65,
                step: 1,
                'aria-label': `Channel for ${zone} ${movementLabels[movement] ?? movement}`,
              }}
              value={enteredChannels[i] ?? ''}
              onChange={(e) =>
                setChannels((current) => ({
                  ...current,
                  [r.id]: (current[r.id] ?? []).map((value, index) =>
                    index === i ? e.target.value : value
                  ),
                }))
              }
            />
          ))}
        </Stack>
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
            date range in local time and reviews channels 65 and higher. Verify
            the lane’s permitted movements before applying changes.
          </Alert>
          <LaneTemplateComparison
            picker={templatePicker}
            onChange={(value) => {
              templatePicker.setTemplate(value)
              setAnalysis(undefined)
              setSelected([])
            }}
          />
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
              label="Start (location time)"
              type="datetime-local"
              value={start}
              onChange={(e) => setStart(e.target.value)}
              InputLabelProps={{ shrink: true }}
              disabled={busy}
            />
            <TextField
              label="End (exclusive)"
              type="datetime-local"
              value={end}
              onChange={(e) => setEnd(e.target.value)}
              InputLabelProps={{ shrink: true }}
              disabled={busy}
            />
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
              Changes staged in the location editor. Review and save the
              location to persist them.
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
                zone, lane, and movements. Added entries use available channels
                starting at 65. You can edit the proposed number before staging
                the change in the editor.
              </Typography>
              {recommended.length > 0 && (
                <Box>
                  <Typography
                    variant="body2"
                    sx={{ width: 100, ml: 'auto', mb: 0.5 }}
                  >
                    Channel
                  </Typography>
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
                  {warning}
                  {review.manualActions.filter((action) => action.warning === warning).map((action, index) => (
                    <Box key={index}>
                      {analysis?.zoneContext[action.zone] && <Typography variant="body2">{analysis?.zoneContext[action.zone]}</Typography>}
                      {action.detectorIds.map((id) => <DetectorReviewEditor key={id} zone={action.zone} detectorId={id} allowRemove={action.remove} disabled={busy || stale}
                        onAdded={() => { setAnalysis(undefined); setComparison(undefined); setSelected([]); setApplied(true) }} />)}
                      {action.add && <DetectorReviewEditor zone={action.zone} disabled={busy || stale}
                        onAdded={() => { setAnalysis(undefined); setComparison(undefined); setSelected([]); setApplied(true) }} />}
                    </Box>
                  ))}
                  {review.unusedZones.filter((zone) => zone.warning === warning).map((zone) => (
                    <Box key={zone.name}>
                      {analysis?.zoneContext[zone.name] && <Typography variant="body2">{analysis?.zoneContext[zone.name]}</Typography>}
                      <DetectorReviewEditor zone={zone.name} disabled={busy || stale}
                        onAdded={() => { setAnalysis(undefined); setComparison(undefined); setSelected([]); setApplied(true) }} />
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
                      <th>Through</th>
                      <th>Left</th>
                      <th>Right</th>
                      <th>Bins returned</th>
                    </tr>
                  </thead>
                  <tbody>
                    {evidence.map((e) => (
                      <tr key={`${e.deviceId}:${e.zoneId}:${e.zoneName}`}>
                        <td>{e.deviceId}</td>
                        <td>{zoneEvidenceLabel(e)}</td>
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
        <Button
          variant="contained"
          onClick={apply}
          disabled={busy || stale || selected.length === 0}
        >
          Apply selected to editor
        </Button>
      </DialogActions>
    </>
  )
  return content
}
