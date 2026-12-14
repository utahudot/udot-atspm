import DeleteModal from '@/components/AdminTable/DeleteModal'
import { useNotificationStore } from '@/stores/notifications'
import {
  Alert,
  Box,
  Button,
  Checkbox,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControlLabel,
  MenuItem,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material'
import { isAxiosError } from 'axios'
import React, { useMemo, useState } from 'react'
import { NavigationProvider } from '../Cell/CellNavigation'
import { ApproachEditorGrid } from '../editApproach/ApproachEditorGrid'
import type { ConfigApproach, ConfigDetector } from '../editLocation/locationStore'
import { useLocationWizardStore } from '../LocationSetupWizard/locationSetupWizardStore'
import { parseApproachIdFromKey } from './discrepancyKeys'
import DiscrepancyButton from './DiscrepancyButton'
import type { DiscrepancyItem } from './DiscrepancyRow'
import DiscrepancySectionCard from './DiscrepancySectionCard'
import {
  assignmentFields,
  assignmentKey,
  type ItemStatus,
  type MissingPhaseAssignment,
} from './useDiscrepancyStatuses'

type MissingDetectorRow = {
  item: DiscrepancyItem
  approach: ConfigApproach
  detector: ConfigDetector
}

export default function NotFoundSection({
  approaches,
  requireRemovalCandidate,
  hasDetectorEvidence,
  notFoundApproaches,
  notFoundDetectors,
  missingAssignments,
  itemStatuses,
  updateStatus,
  selected,
  setSelected,
  updateApproach,
  deleteApproach,
  deleteDetector,
  reassignDetector,
  transferPermissiveDetectors,
  detectorActivationCounts,
  onIgnore,
  pedsAre1to1 = false,
  errors,
}: {
  approaches: ConfigApproach[]
  requireRemovalCandidate: boolean
  hasDetectorEvidence: boolean
  notFoundApproaches: DiscrepancyItem[]
  notFoundDetectors: DiscrepancyItem[]
  missingAssignments: MissingPhaseAssignment[]
  itemStatuses: Record<string, ItemStatus>
  updateStatus: (id: string, status: ItemStatus) => void
  selected: Record<string, boolean>
  setSelected: React.Dispatch<React.SetStateAction<Record<string, boolean>>>
  updateApproach: (approach: ConfigApproach) => void
  deleteApproach: (approach: ConfigApproach) => void | Promise<boolean>
  deleteDetector: (id: number) => void | Promise<boolean>
  reassignDetector?: (id: number, sourceId: number, targetId: number) => Promise<void>
  transferPermissiveDetectors?: import('../editLocation/locationStore').LocationStore['transferPermissiveDetectors']
  detectorActivationCounts?: Record<string, number>
  errors?: import('../editLocation/locationStore').LocationStore['errors']
  pedsAre1to1?: boolean
  onIgnore?: () => void
}) {
  const { addNotification } = useNotificationStore()
  const { badApproaches, badDetectors, setBadApproaches, setBadDetectors } =
    useLocationWizardStore()
  const [confirmRemoval, setConfirmRemoval] = useState(false)
  const [deleteTarget, setDeleteTarget] = useState<ConfigApproach | null>(null)
  const [conversion, setConversion] = useState<MissingPhaseAssignment | null>(null)
  const [permissiveApproachId, setPermissiveApproachId] = useState('')
  const [conversionError, setConversionError] = useState('')
  const [deleteInactiveDetectors, setDeleteInactiveDetectors] = useState(false)
  const [detectorAction, setDetectorAction] = useState<{
    action: 'reassign' | 'delete'
    detectorId: number
    channel: number | undefined
    sourceId: number
  } | null>(null)
  const [destination, setDestination] = useState('')
  const [saving, setSaving] = useState(false)
  const [actionError, setActionError] = useState('')
  const [bulkDeleteRows, setBulkDeleteRows] = useState<MissingDetectorRow[] | null>(null)
  const conversionApproach = approaches.find(approach => approach.id === conversion?.approachId)
  const conversionDetectors = conversionApproach?.detectors ?? []
  const countFor = (detector: ConfigDetector) => detectorActivationCounts?.[String(detector.detectorChannel)]
  const inactiveDetectors = conversionDetectors.filter(detector => countFor(detector) === 0)
  const allEvaluated = conversionDetectors.every(detector => countFor(detector) !== undefined)
  const canDeleteInactive = allEvaluated && inactiveDetectors.length > 0 &&
    inactiveDetectors.length < conversionDetectors.length
  const availableDestinations = (assignment: MissingPhaseAssignment | null) =>
    assignment?.permissiveConversion?.options.filter(option =>
      approaches.some(target => target.id === option.approachId && !target.isNew &&
        !target.isProtectedPhaseOverlap && Number(target.protectedPhaseNumber) === option.phaseNumber)
    ) ?? []
  const conversionOptions = availableDestinations(conversion)
  const selectedPermissive = conversionOptions.find(option =>
    String(option.approachId) === permissiveApproachId
  )
  const opposingPhase = selectedPermissive?.opposingPhaseNumber
  const target = approaches.find(approach => approach.id === selectedPermissive?.approachId)
  const existingPhase = Number(target?.permissivePhaseNumber ?? 0)
  const keepPermissive = existingPhase > 0
    ? { number: existingPhase, isOverlap: !!target?.isPermissivePhaseOverlap }
    : null
  const assignment = keepPermissive
    ? { keepPermissive }
    : opposingPhase && opposingPhase !== selectedPermissive?.phaseNumber ? { opposingPhase } : null
  const canConvert = !!(conversion && conversionApproach && selectedPermissive && transferPermissiveDetectors &&
    assignment &&
    conversionApproach.detectors.length > 0 &&
    (!deleteInactiveDetectors || canDeleteInactive) &&
    Number(conversionApproach.protectedPhaseNumber) === conversion.phaseNumber &&
    !conversionApproach.isProtectedPhaseOverlap)
  const applyPermissiveConversion = async () => {
    if (!canConvert || !conversion || !selectedPermissive || !assignment || !transferPermissiveDetectors || saving) return

    setSaving(true)
    setConversionError('')
    try {
      await transferPermissiveDetectors(conversion.approachId, conversion.phaseNumber,
        selectedPermissive.approachId, selectedPermissive.phaseNumber, assignment,
        deleteInactiveDetectors ? inactiveDetectors.map(detector => detector.id) : [])
      setConversion(null)
      addNotification({ title: 'Detectors moved and the old approach was removed.', type: 'success' })
    } catch (error) {
      const message = isAxiosError(error) ? error.response?.data : error instanceof Error ? error.message : undefined
      setConversionError(typeof message === 'string' && message.trim()
        ? message : 'The transfer could not be saved. Refresh and try again.')
    } finally {
      setSaving(false)
    }
  }
  const closeDetectorAction = () => {
    setDetectorAction(null)
    setDestination('')
    setActionError('')
  }
  const destinations = detectorAction ? approaches.filter((approach) =>
    !approach.isNew && approach.id !== detectorAction.sourceId &&
    !approach.detectors.some((detector) => detector.detectorChannel === detectorAction.channel)
  ) : []

  const confirmDetectorAction = async () => {
    if (!detectorAction || saving) return
    setSaving(true)
    setActionError('')
    const { action, detectorId, sourceId, channel } = detectorAction
    try {
      if (action === 'reassign') {
        if (!reassignDetector || !destinations.some((approach) => approach.id === Number(destination))) return
        await reassignDetector(detectorId, sourceId, Number(destination))
      } else {
        if (await deleteDetector(detectorId) === false) {
          setActionError('The detector could not be deleted. Refresh the comparison and try again.')
          return
        }
        const stillAssigned = approaches.some((approach) => approach.detectors.some((detector) =>
          detector.id !== detectorId && detector.detectorChannel === channel
        ))
        if (!stillAssigned) {
          updateStatus(`NOT_FOUND_DET:${channel}`, 'deleted')
          setBadDetectors(badDetectors.filter((item) => String(item) !== String(channel)))
        }
      }
      closeDetectorAction()
    } catch (error) {
      const response = isAxiosError<string | { message?: string }>(error) ? error.response : undefined
      const message = typeof response?.data === 'string' ? response.data : response?.data?.message
      setActionError(
        response && [400, 403, 405, 409].includes(response.status) && message?.trim()
          ? message.trim()
          : 'The move could not be saved. Try again or refresh the comparison.'
      )
    } finally {
      setSaving(false)
    }
  }
  const assignments = useMemo(
    () =>
      missingAssignments
        .filter((a) => assignmentFields[a.role])
        .map((a) => ({
          id: assignmentKey(a),
          kind: 'NOT_FOUND_ASSIGNMENT',
          label: `${approaches.find((p) => p.id === a.approachId)?.description || `Approach ${a.approachId}`} - ${a.role} ${a.isOverlap ? 'overlap' : 'phase'} ${a.phaseNumber}`,
          assignment: a,
        })),
    [missingAssignments, approaches]
  )
  // A retained approach needs a vehicle phase or overlap. Pedestrian-only
  // assignments do not replace its protected/permissive vehicle configuration.
  const retainsVehicleAssignment = (
    approach: ConfigApproach,
    removedRoles: string[]
  ) =>
    (['protected', 'permissive'] as const).some(
      (role) =>
        !removedRoles.includes(role) &&
        Number(approach[assignmentFields[role][0]]) > 0
    )
  const canRemoveAssignment = (item: (typeof assignments)[number]) => {
    const approach = approaches.find((a) => a.id === item.assignment.approachId)
    return (
      !!approach && retainsVehicleAssignment(approach, [item.assignment.role])
    )
  }
  const allItems = [
    ...assignments.filter(canRemoveAssignment),
    ...notFoundDetectors,
  ]
  const pending = (item: DiscrepancyItem) =>
    ['pending', 'unsaved'].includes(
      itemStatuses[item.id.toString()] ?? 'pending'
    )
  const selectable = allItems.filter(pending)
  const selectedItems = selectable.filter((i) => selected[i.id.toString()])
  const validSelection = approaches.every((approach) => {
    const roles = assignments
      .filter((item) => selected[item.id] && pending(item))
      .filter((item) => item.assignment.approachId === approach.id)
      .map((item) => item.assignment.role)
    return !roles.length || retainsVehicleAssignment(approach, roles)
  })
  const clear = () => setSelected({})
  const toggle = (id: string) =>
    setSelected((previous) => ({ ...previous, [id]: !previous[id] }))
  const isRemovalCandidate = (id: number) =>
    notFoundApproaches.some((item) => parseApproachIdFromKey(String(item.id)) === id)
  const candidates = approaches.filter(
    (a) => missingAssignments.some((m) => m.approachId === a.id) || isRemovalCandidate(a.id)
  )

  const removeSelected = async () => {
    if (!validSelection || saving) return
    setSaving(true)
    // Build one update per approach so selecting multiple missing fields cannot
    // overwrite an earlier removal. Verify the evidence still matches the draft.
    const updates = new Map<number, ConfigApproach>()
    for (const item of assignments.filter(
      (i) => selected[i.id] && pending(i)
    )) {
      const a = item.assignment
      const target =
        updates.get(a.approachId) ??
        approaches.find((p) => p.id === a.approachId)
      const [numberField, overlapField] = assignmentFields[a.role]
      if (
        !target ||
        Number(target[numberField]) !== a.phaseNumber ||
        Boolean(target[overlapField]) !== a.isOverlap
      )
        continue
      updates.set(target.id, {
        ...target,
        // Protected phase is required by the existing editor/API; zero means unassigned.
        [numberField]: a.role === 'protected' ? 0 : null,
        [overlapField]: false,
      })
      updateStatus(item.id, 'deleted')
    }
    for (const updated of updates.values()) updateApproach(updated)
    const failed = await deleteRows(selectedDetectorRows)
    if (!failed) resolveSelectedWarnings()
    clear()
    setConfirmRemoval(false)
    setSaving(false)
    if (failed) {
      addNotification({ title: 'Some detectors could not be deleted', type: 'error' })
      return
    }
    addNotification({
      title: selectedItems.some((i) => i.kind === 'NOT_FOUND_DET')
        ? 'Detector deletions requested. Save any phase or overlap changes separately.'
        : 'Removed selected assignments from the draft. Save to persist changes.',
      type: 'success',
    })
  }

  const resolveSelectedWarnings = () => {
    if (onIgnore) onIgnore()
    else {
      const resolved = new Set(
        assignments
          .filter((i) => selected[i.id] || !pending(i))
          .map((i) => i.id)
      )
      setBadApproaches(
        badApproaches.filter(
          (id) =>
            !missingAssignments.some((a) => a.approachId === id) ||
            assignments.some(
              (i) => i.assignment.approachId === id && !resolved.has(i.id)
            )
        )
      )
      const ignoredChannels = new Set(
        selectedItems
          .filter((i) => i.kind === 'NOT_FOUND_DET')
          .map((i) => String(i.label))
      )
      setBadDetectors(
        badDetectors.filter((c) => !ignoredChannels.has(String(c)))
      )
    }
  }
  const ignoreSelected = () => {
    for (const item of selectedItems) updateStatus(String(item.id), 'ignored')
    resolveSelectedWarnings()
    clear()
  }
  const missingDetectorRows: MissingDetectorRow[] = notFoundDetectors.filter(pending)
    .sort((a, b) => Number(a.label) - Number(b.label))
    .flatMap((item) => approaches.flatMap((approach) => approach.detectors
      .filter((detector) => String(detector.detectorChannel) === String(item.label))
      .map((detector) => ({ item, approach, detector }))))
  const selectedDetectorRows = missingDetectorRows.filter(({ item }) => selected[String(item.id)])
  const hasSelectableAssignments = selectable.some(item => item.kind === 'NOT_FOUND_ASSIGNMENT')
  const hasSelectedAssignments = selectedItems.some(item => item.kind === 'NOT_FOUND_ASSIGNMENT')
  const detectorsOnly = !hasSelectedAssignments && selectedDetectorRows.length > 0
  const allDetectorsSelected = missingDetectorRows.length > 0 &&
    selectedDetectorRows.length === missingDetectorRows.length

  const toggleAllDetectors = () => {
    setSelected((previous) => ({
      ...previous,
      ...Object.fromEntries(missingDetectorRows.map(({ item }) => [String(item.id), !allDetectorsSelected])),
    }))
  }

  const deleteRows = async (rows: MissingDetectorRow[]) => {
    if (!rows.length) return 0
    const deletedIds = new Set<number>()
    for (const { detector } of rows) {
      try {
        if (await deleteDetector(detector.id) !== false) deletedIds.add(detector.id)
      } catch {
        // Keep failed selections available for retry and continue with the remaining rows.
      }
    }
    const deletedKeys = new Set(rows.filter(({ detector }) => deletedIds.has(detector.id))
      .map(({ item }) => String(item.id)))
    for (const { item, detector } of missingDetectorRows) {
      if (!deletedIds.has(detector.id)) deletedKeys.delete(String(item.id))
    }
    for (const key of deletedKeys) updateStatus(key, 'deleted')
    setBadDetectors(badDetectors.filter((channel) => !deletedKeys.has(`NOT_FOUND_DET:${channel}`)))
    setSelected((previous) => Object.fromEntries(Object.entries(previous).filter(([key]) => !deletedKeys.has(key))))
    return rows.length - deletedIds.size
  }

  const deleteSelectedDetectors = async () => {
    if (!bulkDeleteRows?.length || saving) return
    setSaving(true)
    const failed = await deleteRows(bulkDeleteRows)
    const deleted = bulkDeleteRows.length - failed
    addNotification({
      title: failed ? `Deleted ${deleted} of ${bulkDeleteRows.length} selected detectors` : `Deleted ${deleted} selected detectors`,
      type: failed ? 'error' : 'success',
    })
    setBulkDeleteRows(null)
    setSaving(false)
  }

  const detectorActions = (approach: ConfigApproach, detector: ConfigDetector) => {
    if (!hasDetectorEvidence) return null
    const channel = detector.detectorChannel
    return (
      <Stack direction="row" spacing={1}>
        {reassignDetector && !detector.isNew && (
          <Button size="small" aria-label={`Reassign channel ${channel}`}
            onClick={() => setDetectorAction({ action: 'reassign', detectorId: detector.id, channel, sourceId: approach.id })}>
            Reassign
          </Button>
        )}
        <Button color="error" size="small" aria-label={`Delete channel ${channel}`}
          onClick={() => setDetectorAction({ action: 'delete', detectorId: detector.id, channel, sourceId: approach.id })}>
          Delete
        </Button>
      </Stack>
    )
  }
  return (
    <>
      <Box sx={{ mb: 2 }}>
        <Typography variant="h4" fontWeight="bold" sx={{ mb: 1 }}>
          Not Found
        </Typography>
        <Typography variant="body2">
          Phase assignments and detector activity are checked separately. An
          approach can have detector activity even when its phase was not observed.
        </Typography>
      </Box>
      <Paper sx={{ p: 2, bgcolor: 'grey.50' }}>
        <Stack spacing={2}>
          <Stack direction="row" spacing={1} justifyContent="flex-end" useFlexGap flexWrap="wrap"
            role="group" aria-label="Not Found selection actions">
            {hasSelectableAssignments && <Button
              size="small"
              variant="outlined"
              disabled={!selectable.length}
              onClick={() =>
                selectedItems.length
                  ? clear()
                  : setSelected(
                      Object.fromEntries(
                        selectable.map((i) => [String(i.id), true])
                      )
                    )
              }
            >
              {selectedItems.length ? 'Clear All' : 'Select All'}
            </Button>}
            {missingDetectorRows.length > 0 && (
              <Button size="small" variant="outlined" disabled={saving}
                aria-label={allDetectorsSelected ? 'Clear detector channel selection' : 'Select all detector channels'}
                onClick={toggleAllDetectors}>
                {allDetectorsSelected ? 'Clear detector selection' : 'Select all detectors'}
              </Button>
            )}
            <Button
              size="small"
              variant="outlined"
              color="error"
              disabled={!selectedItems.length || !validSelection || saving}
              onClick={() => {
                if (detectorsOnly) setBulkDeleteRows(selectedDetectorRows)
                else setConfirmRemoval(true)
              }}
            >
              Remove selected
            </Button>
            <Button
              size="small"
              variant="outlined"
              disabled={!selectedItems.length}
              onClick={ignoreSelected}
            >
              Ignore Selected
            </Button>
          </Stack>
          {!validSelection && (
            <Alert severity="warning">
              This selection would leave an approach without a vehicle phase or
              overlap. Keep at least one vehicle assignment.
            </Alert>
          )}
          {candidates.map((approach) => (
            <Paper
              key={approach.id}
              component="section"
              aria-label={`Current configuration: ${approach.description || approach.id}`}
              variant="outlined"
              sx={{ p: 2 }}
            >
              <Typography variant="h6">
                {approach.description || `Approach ${approach.id}`}
              </Typography>
              <NavigationProvider>
                <ApproachEditorGrid
                  errors={errors}
                  approach={approach}
                  pedsAre1to1={pedsAre1to1}
                  updateApproach={updateApproach}
                />
              </NavigationProvider>
              <Stack spacing={1} sx={{ mt: 2 }}>
                {assignments
                  .filter((item) => {
                    const [numberField, overlapField] =
                      assignmentFields[item.assignment.role]
                    return (
                      item.assignment.approachId === approach.id &&
                      pending(item) &&
                      Number(approach[numberField]) ===
                        item.assignment.phaseNumber &&
                      Boolean(approach[overlapField]) ===
                        item.assignment.isOverlap
                    )
                  })
                  .map((missing) => {
                    const { role, isOverlap, phaseNumber } = missing.assignment
                    const label = `${role} ${isOverlap ? 'overlap' : 'phase'} ${phaseNumber}`
                    const canTransfer = transferPermissiveDetectors && !approach.isNew &&
                      approach.detectors.length > 0 && availableDestinations(missing.assignment).length > 0
                    return (
                      <Stack
                        key={missing.id}
                        direction="row"
                        spacing={1}
                        alignItems="center"
                        flexWrap="wrap"
                      >
                        {canRemoveAssignment(missing) && (
                          <Checkbox
                            size="small"
                            checked={!!selected[missing.id]}
                            onChange={() => toggle(missing.id)}
                            inputProps={{
                              'aria-label': `Select ${approach.description || approach.id} - ${label}`,
                            }}
                          />
                        )}
                        <Typography variant="body2">
                          Not observed: {label}.
                        </Typography>
                        {canRemoveAssignment(missing) ? (
                          <Button
                            size="small"
                            color="error"
                            variant="outlined"
                            onClick={() => {
                              setSelected({ [missing.id]: true })
                              setConfirmRemoval(true)
                            }}
                          >
                            Remove {label}
                          </Button>
                        ) : !canTransfer && (
                          <Typography variant="body2">
                            Set a different vehicle phase or overlap to keep this approach.
                          </Typography>
                        )}
                        {canTransfer && (
                          <Button
                            size="small"
                            variant="outlined"
                            onClick={() => {
                              setConversion(missing.assignment)
                              setConversionError('')
                              setDeleteInactiveDetectors(false)
                              setPermissiveApproachId(String(missing.assignment.permissiveConversion?.defaultApproachId ?? ''))
                            }}
                          >
                            Convert to permissive
                          </Button>
                        )}
                      </Stack>
                    )
                  })}
              </Stack>
              <Typography variant="subtitle2" sx={{ mt: 2 }}>
                Configured detectors
              </Typography>
              <Typography variant="body2" color="text.secondary">
                Counts show recorded activations during this comparison.
              </Typography>
              {approach.detectors.length ? (
                <Table size="small" aria-label="Current detector configuration">
                  <TableHead>
                    <TableRow>
                      <TableCell>Channel</TableCell>
                      <TableCell>Detector Identifier / Zone</TableCell>
                      <TableCell>Lane</TableCell>
                      <TableCell>Movement</TableCell>
                      <TableCell>Recorded activity</TableCell>
                      <TableCell>Actions</TableCell>
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {approach.detectors.map((detector) => {
                      const channel = detector.detectorChannel
                      const count = detectorActivationCounts?.[String(channel)]
                      return (
                      <TableRow key={detector.id}>
                        <TableCell>{detector.detectorChannel}</TableCell>
                        <TableCell>
                          {detector.dectectorIdentifier || 'Not configured'}
                        </TableCell>
                        <TableCell>
                          {detector.laneNumber ?? 'Not configured'}
                        </TableCell>
                        <TableCell>
                          {detector.movementType || 'Not configured'}
                        </TableCell>
                        <TableCell>
                          {count === undefined ? 'Not evaluated' : count > 0
                            ? `${count.toLocaleString()} activations found` : 'No activations found'}
                        </TableCell>
                        <TableCell>{detectorActions(approach, detector)}</TableCell>
                      </TableRow>
                      )
                    })}
                  </TableBody>
                </Table>
              ) : (
                <Typography variant="body2">
                  No detectors configured.
                </Typography>
              )}
              {(!requireRemovalCandidate || isRemovalCandidate(approach.id)) && (
                <Stack spacing={1} alignItems="flex-start" sx={{ mt: 2 }}>
                  <Typography variant="body2">
                    Removing a phase or overlap keeps this approach and its
                    detectors. Deleting the entire approach also deletes all
                    detectors shown above.
                  </Typography>
                  <Button
                    variant="outlined"
                    color="error"
                    onClick={() => setDeleteTarget(approach)}
                  >
                    Delete entire approach: {approach.description || approach.id}
                  </Button>
                </Stack>
              )}
            </Paper>
          ))}
          {hasDetectorEvidence && (
            <Box component="section" aria-label="Not Found detector channels">
              <DiscrepancySectionCard title="Detector Channels">
                {missingDetectorRows.length ? (
                  <Table size="small" aria-label="Detector channels with no recorded activations">
                    <caption>No activations were recorded for these channels during the comparison.</caption>
                    <TableHead>
                      <TableRow>
                        <TableCell>Channel</TableCell>
                        <TableCell>Current approach</TableCell>
                        <TableCell>Detector Identifier / Zone</TableCell>
                        <TableCell>Actions</TableCell>
                      </TableRow>
                    </TableHead>
                    <TableBody>
                      {missingDetectorRows.map(({ item, approach, detector }) => (
                        <TableRow key={detector.id}>
                          <TableCell>
                            <DiscrepancyButton item={item} selected={!!selected[String(item.id)]}
                              onToggle={() => toggle(String(item.id))} />
                          </TableCell>
                          <TableCell>{approach.description || approach.id}</TableCell>
                          <TableCell>{detector.dectectorIdentifier || 'Not configured'}</TableCell>
                          <TableCell>{detectorActions(approach, detector)}</TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                ) : <Typography variant="body2">No unobserved detector channels to review.</Typography>}
              </DiscrepancySectionCard>
            </Box>
          )}
        </Stack>
      </Paper>
      <Dialog open={!!conversion} onClose={() => { if (!saving) setConversion(null) }} aria-labelledby="permissive-conversion-title">
        <DialogTitle id="permissive-conversion-title">Convert left turn to permissive</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ pt: 1 }}>
            <Typography>
              Move detectors from {conversionApproach?.description || 'this left turn'} to the selected through approach.
            </Typography>
            <TextField
              select
              label="Destination through approach"
              value={selectedPermissive ? permissiveApproachId : ''}
              onChange={(event) => setPermissiveApproachId(event.target.value)}
              disabled={saving}
            >
              {conversionOptions.map(option => (
                <MenuItem key={option.approachId} value={String(option.approachId)}>
                  Phase {option.phaseNumber} · {option.description}
                </MenuItem>
              ))}
            </TextField>
            <Typography>
              {keepPermissive
                ? `Existing permissive ${keepPermissive.isOverlap ? 'overlap' : 'phase'} ${keepPermissive.number} will stay unchanged.`
                : assignment
                ? `Permissive phase to save: ${opposingPhase} (opposing through phase)`
                : selectedPermissive
                  ? 'The opposing through phase could not be determined for this destination.'
                  : 'Select a destination to see the permissive phase.'}
            </Typography>
            <FormControlLabel
              control={<Checkbox checked={deleteInactiveDetectors} disabled={saving || !canDeleteInactive}
                onChange={event => setDeleteInactiveDetectors(event.target.checked)} />}
              label="Move only detectors with activations and delete detectors with zero activations"
            />
            {deleteInactiveDetectors && canDeleteInactive ? (
              <Alert severity="warning">
                Move {conversionDetectors.length - inactiveDetectors.length} detector(s). Permanently delete
                channels {inactiveDetectors.map(detector => detector.detectorChannel).join(', ')} with zero activations on the selected date.
              </Alert>
            ) : (
              <Typography color="text.secondary" variant="body2">
                {canDeleteInactive ? 'All detectors will move by default.' : allEvaluated
                  ? 'Selective transfer requires both a detector with activations and a detector with zero activations.'
                  : 'Selective transfer requires activation counts for every detector on this approach.'}
              </Typography>
            )}
            <Typography color="text.secondary" variant="body2">
              This saves immediately and removes the original left-turn approach. Moved detectors keep their channels and settings.
            </Typography>
            {conversionError && <Alert severity="error">{conversionError}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button disabled={saving} onClick={() => setConversion(null)}>Cancel</Button>
          <Button variant="contained" disabled={!canConvert || saving} onClick={() => void applyPermissiveConversion()}>
            {keepPermissive ? 'Transfer detectors' : 'Convert to permissive'}
          </Button>
        </DialogActions>
      </Dialog>
      <Dialog open={confirmRemoval} onClose={() => { if (!saving) setConfirmRemoval(false) }}>
        <DialogTitle>Remove selected assignments and detectors?</DialogTitle>
        <DialogContent>
          <Alert severity="info">
            Phase and overlap removal clears only the selected assignment.
            Approaches and their detectors are retained only when a vehicle
            phase or overlap remains. Existing detector deletions are saved
            immediately when explicitly selected. Phase and overlap edits remain
            in the draft until saved.
          </Alert>
          <ul>
            {selectedItems.filter((i) => i.kind !== 'NOT_FOUND_DET').map((i) => (
              <li key={i.id}>{i.label}</li>
            ))}
            {selectedDetectorRows.map(({ approach, detector }) => (
              <li key={detector.id}>Channel {detector.detectorChannel} on {approach.description || approach.id}</li>
            ))}
          </ul>
        </DialogContent>
        <DialogActions>
          <Button disabled={saving} onClick={() => setConfirmRemoval(false)}>Cancel</Button>
          <Button
            color="error"
            variant="contained"
            disabled={!validSelection || saving}
            onClick={removeSelected}
          >
            Confirm removal
          </Button>
        </DialogActions>
      </Dialog>
      <Dialog open={!!bulkDeleteRows} onClose={() => { if (!saving) setBulkDeleteRows(null) }}>
        <DialogTitle>Delete {bulkDeleteRows?.length} selected {bulkDeleteRows?.length === 1 ? 'detector' : 'detectors'}?</DialogTitle>
        <DialogContent>
          <Typography sx={{ mb: 1 }}>This deletion takes effect immediately when confirmed.</Typography>
          <Typography variant="body2">
            Channels {bulkDeleteRows?.map(({ detector }) => detector.detectorChannel).join(', ')}
          </Typography>
        </DialogContent>
        <DialogActions>
          <Button disabled={saving} onClick={() => setBulkDeleteRows(null)}>Cancel</Button>
          <Button disabled={saving} color="error" variant="contained" onClick={deleteSelectedDetectors}>
            Confirm detector deletion
          </Button>
        </DialogActions>
      </Dialog>
      <Dialog open={!!detectorAction} onClose={() => { if (!saving) closeDetectorAction() }}>
        <DialogTitle>
          {detectorAction?.action === 'reassign' ? 'Reassign' : 'Delete'} detector channel {detectorAction?.channel}?
        </DialogTitle>
        <DialogContent>
          {detectorAction?.action === 'reassign' ? (
            <Stack spacing={2} sx={{ pt: 1, minWidth: 320 }}>
              <Typography>The detector keeps its channel and settings. Reassignment saves immediately.</Typography>
              {destinations.length ? (
                <TextField select label="Destination approach" value={destination} disabled={saving}
                  onChange={(event) => setDestination(event.target.value)}>
                  {destinations.map((approach) => (
                    <MenuItem key={approach.id} value={String(approach.id)}>{approach.description || approach.id}</MenuItem>
                  ))}
                </TextField>
              ) : <Alert severity="warning">No eligible saved approach is available.</Alert>}
            </Stack>
          ) : <Typography>Confirm to remove this detector from the approach.</Typography>}
          {actionError && <Alert severity="error" sx={{ mt: 2 }}>{actionError}</Alert>}
        </DialogContent>
        <DialogActions>
          <Button disabled={saving} onClick={closeDetectorAction}>Cancel</Button>
          <Button variant="contained" color={detectorAction?.action === 'delete' ? 'error' : 'primary'}
            disabled={saving || (detectorAction?.action === 'reassign' && !destination)}
            onClick={confirmDetectorAction}>
            {detectorAction?.action === 'reassign' ? 'Reassign detector' : 'Delete detector'}
          </Button>
        </DialogActions>
      </Dialog>
      <DeleteModal
        id={deleteTarget?.id ?? 0}
        name={`${deleteTarget?.description || 'this approach'} and all ${deleteTarget?.detectors.length ?? 0} of its detectors, including detectors with recorded activity`}
        objectType="entire approach"
        open={!!deleteTarget}
        onClose={() => setDeleteTarget(null)}
        onConfirm={async () => {
          const current = approaches.find((a) => a.id === deleteTarget?.id)
          if (!current) return
          if (await deleteApproach(current) === false)
            addNotification({ title: 'Approach could not be deleted', type: 'error' })
          else clear()
        }}
      />
    </>
  )
}

export const getPhaseNumberFromLabel = (label: string | number) => {
  const match = String(label).match(/ph\s*(\d+)/i)
  const value = match ? Number(match[1]) : Number(label)
  return Number.isFinite(value) ? value : Number.POSITIVE_INFINITY
}
