import DiscrepancySectionCard from '@/features/locations/components/ApproachesReconcilationReport/DiscrepancySectionCard'
import { useNotificationStore } from '@/stores/notifications'
import {
  Alert,
  Box,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  MenuItem,
  Paper,
  Stack,
  TextField,
  Typography,
  useTheme,
} from '@mui/material'
import React, { useEffect, useMemo, useState } from 'react'
import { NavigationProvider } from '../Cell/CellNavigation'
import { ApproachEditorGrid } from '../editApproach/ApproachEditorGrid'
import type { ConfigApproach } from '../editLocation/locationStore'
import type { FoundItemReference } from './ApproachesReconciliationView'
import DiscrepancyRow, { DiscrepancyItem } from './DiscrepancyRow'
import type { ItemStatus } from './useDiscrepancyStatuses'

export default function FoundPhasesSection({
  items,
  itemStatuses,
  updateStatus,
  selected,
  setSelected,
  addApproach,
  title = 'Phases',
  isOverlap = false,
  pedsAre1to1 = false,
  approaches = [],
  updateApproach,
  reference,
}: {
  items: DiscrepancyItem[]
  itemStatuses: Record<string, ItemStatus>
  updateStatus: (id: string, status: ItemStatus) => void
  selected: Record<string, boolean>
  setSelected: React.Dispatch<React.SetStateAction<Record<string, boolean>>>
  addApproach: (phase?: number, properties?: Partial<ConfigApproach>) => void
  isOverlap?: boolean
  pedsAre1to1?: boolean
  approaches?: ConfigApproach[]
  updateApproach?: (approach: ConfigApproach) => void
  title?: string
  reference?: FoundItemReference
}) {
  const [drafts, setDrafts] = useState<ConfigApproach[]>([])
  const [reviewedItems, setReviewedItems] = useState<DiscrepancyItem[]>([])
  const [targets, setTargets] = useState<Record<number, number>>({})
  const normalizePhase = (value: unknown) =>
    value === '' || value == null ? null : Number(value)
  const validDraft = (draft: ConfigApproach, phase: number) => {
    const protectedPhase = normalizePhase(draft.protectedPhaseNumber)
    const permissivePhase = normalizePhase(draft.permissivePhaseNumber)
    const pedestrianPhase = normalizePhase(draft.pedestrianPhaseNumber)
    return (
      protectedPhase !== null &&
      [protectedPhase, permissivePhase, pedestrianPhase].every(
        (v) => v === null || (Number.isInteger(v) && v >= 0)
      ) &&
      ((protectedPhase === phase &&
        Boolean(draft.isProtectedPhaseOverlap) === isOverlap) ||
        (permissivePhase === phase &&
          Boolean(draft.isPermissivePhaseOverlap) === isOverlap))
    )
  }
  const theme = useTheme()
  const { addNotification } = useNotificationStore()

  const [availableItems, setAvailableItems] = useState<DiscrepancyItem[]>(items)

  useEffect(() => {
    setAvailableItems(items)
  }, [items])

  const toggle = (key: string) => setSelected((p) => ({ ...p, [key]: !p[key] }))
  const clear = () => setSelected({})

  const selectedItems = useMemo(
    () => availableItems.filter((it) => !!selected[it.id.toString()]),
    [availableItems, selected]
  )
  const matches = isOverlap ? reference?.matches.overlaps : reference?.matches.phases
  const matchedItems = availableItems.flatMap((item) => {
    const phase = Number(item.label)
    if (approaches.some((approach) => validDraft(approach, phase))) return []
    const match = matches?.[phase]
    const approach = match && reference?.approaches[match.approachIndex]
    return approach ? [{ item, approach }] : []
  })

  const newDraft = (phase: number, index: number): ConfigApproach => {
    const match = matches?.[phase]
    const approach = match && reference?.approaches[match.approachIndex]
    const protectedPhaseNumber = approach?.protectedPhaseNumber ?? (match?.permissive ? 0 : phase)
    const isProtectedPhaseOverlap = approach?.isProtectedPhaseOverlap ??
      (!match?.permissive && isOverlap)
    const lockPeds = pedsAre1to1 && !isProtectedPhaseOverlap && protectedPhaseNumber > 0
    return {
      id: index + 1,
      description: approach?.description || 'New Approach',
      isNew: true,
      detectors: [],
      protectedPhaseNumber,
      isProtectedPhaseOverlap,
      permissivePhaseNumber: approach?.permissivePhaseNumber ?? (match?.permissive ? phase : null),
      isPermissivePhaseOverlap: approach?.isPermissivePhaseOverlap ?? Boolean(match?.permissive && isOverlap),
      pedestrianPhaseNumber: lockPeds ? protectedPhaseNumber : approach?.pedestrianPhaseNumber ?? null,
      pedestrianDetectors: lockPeds ? String(protectedPhaseNumber) : approach?.pedestrianDetectors ?? '',
      isPedestrianPhaseOverlap: lockPeds ? false : approach?.isPedestrianPhaseOverlap ?? false,
      directionTypeId: approach?.directionTypeId ?? ('NA' as unknown as ConfigApproach['directionTypeId']),
      mph: approach?.mph ?? null,
      transitSignalPriorityNumber: approach?.transitSignalPriorityNumber ?? null,
    }
  }

  const attachPhase = (existing: ConfigApproach, phase: number) => {
    if (!existing.protectedPhaseNumber && matches?.[phase]?.permissive === false)
      return { ...existing, protectedPhaseNumber: phase, isProtectedPhaseOverlap: isOverlap }
    if (!existing.permissivePhaseNumber)
      return { ...existing, permissivePhaseNumber: phase, isPermissivePhaseOverlap: isOverlap }
    if (!existing.protectedPhaseNumber)
      return { ...existing, protectedPhaseNumber: phase, isProtectedPhaseOverlap: isOverlap }
    return existing
  }

  const reviewPhases = (itemsToReview: DiscrepancyItem[]) => {
    if (!itemsToReview.length) return
    const reviewedTemplates = new Set<number>()
    const uniqueItems = itemsToReview.filter(({ label }) => {
      const match = matches?.[Number(label)]
      if (!match) return true
      if (reviewedTemplates.has(match.approachIndex)) return false
      reviewedTemplates.add(match.approachIndex)
      return true
    })
    const nextTargets: Record<number, number> = {}
    setReviewedItems(uniqueItems)
    setDrafts(uniqueItems.map((item, index) => {
      const phase = Number(item.label)
      const destinationId = matches?.[phase]?.destinationId
      const existing = updateApproach && approaches.find((a) => a.id === destinationId)
      if (existing && !Object.values(nextTargets).includes(existing.id)) {
        nextTargets[index] = existing.id
        return attachPhase(existing, phase)
      }
      return newDraft(phase, index)
    }))
    setTargets(nextTargets)
  }

  const applyDrafts = () => {
    if (
      !drafts.length ||
      drafts.some(
        (draft, index) => !validDraft(draft, Number(reviewedItems[index]?.label))
      )
    )
      return
    try {
      const phasesAdded: number[] = []

      for (const [index, it] of reviewedItems.entries()) {
        const phase = Number(it.label)
        if (!Number.isFinite(phase)) continue

        const draft = drafts[index]
        const properties = {
          ...draft,
          protectedPhaseNumber: normalizePhase(draft.protectedPhaseNumber),
          permissivePhaseNumber: normalizePhase(draft.permissivePhaseNumber),
          pedestrianPhaseNumber:
            pedsAre1to1 &&
            !draft.isProtectedPhaseOverlap &&
            Number(draft.protectedPhaseNumber) > 0
              ? normalizePhase(draft.protectedPhaseNumber)
              : normalizePhase(draft.pedestrianPhaseNumber),
          pedestrianDetectors:
            pedsAre1to1 &&
            !draft.isProtectedPhaseOverlap &&
            Number(draft.protectedPhaseNumber) > 0
              ? String(draft.protectedPhaseNumber)
              : draft.pedestrianDetectors,
        }
        if (targets[index] && updateApproach) {
          const current = approaches.find((a) => a.id === targets[index])
          if (!current) return
          updateApproach({
            ...properties,
            id: current.id,
            detectors: current.detectors,
          })
        } else addApproach(phase, properties)
        phasesAdded.push(phase)
        updateStatus(it.id.toString(), 'added')
      }

      if (phasesAdded.length) {
        setAvailableItems((prev) =>
          prev.filter((it) => !phasesAdded.includes(Number(it.label)))
        )
      }

      addNotification({
        title: `Staged ${reviewedItems.length} approach change(s)`,
        type: 'success',
      })
      clear()
      setDrafts([])
    } catch (err) {
      console.error(err)
      addNotification({ title: 'Error adding approaches', type: 'error' })
    }
  }

  return (
    <>
      <Paper
        variant="outlined"
        sx={{ p: 2, mb: 2, backgroundColor: theme.palette.grey[50] }}
      >
        <DiscrepancySectionCard
          title={title}
          actions={
            <>
              <Button
                size="small"
                variant="outlined"
                disabled={selectedItems.length === 0}
                onClick={() => reviewPhases(selectedItems)}
                sx={{ height: 28 }}
              >
                Add Selected ({selectedItems.length})
              </Button>
              <Button
                size="small"
                variant="text"
                disabled={selectedItems.length === 0}
                onClick={clear}
                sx={{ height: 28 }}
              >
                Clear
              </Button>
            </>
          }
        >
          {matchedItems.length > 0 && (
            <Stack spacing={0.5} sx={{ mb: 1 }}>
              {matchedItems.map(({ item, approach }) => (
                <Button
                  key={item.id}
                  sx={{ alignSelf: 'flex-start', textAlign: 'left' }}
                  onClick={() => reviewPhases([item])}
                >
                  Review {isOverlap ? 'overlap' : 'phase'} {item.label} · {approach.description || 'Template approach'}
                </Button>
              ))}
            </Stack>
          )}
          {reference && availableItems.length > 0 && matchedItems.length === 0 && (
            <Typography variant="body2" color="text.secondary">
              No unique phase assignments in the selected template.
            </Typography>
          )}
          <DiscrepancyRow
            items={availableItems}
            itemStatuses={itemStatuses}
            isSelected={(it) => !!selected[it.id.toString()]}
            onToggleSelected={(it) => toggle(it.id.toString())}
          />
        </DiscrepancySectionCard>
      </Paper>
      <Dialog
        open={drafts.length > 0}
        onClose={() => setDrafts([])}
        maxWidth="xl"
        fullWidth
      >
        <DialogTitle>Configure approaches before adding</DialogTitle>
        <DialogContent>
          <Typography sx={{ mb: 2 }}>
            Review each approach before adding it to the configuration.
          </Typography>
          <NavigationProvider>
            <Stack spacing={2}>
              {drafts.map((draft, index) => (
                <Box key={index}>
                  <Typography variant="subtitle1">
                    {isOverlap ? 'Overlap' : 'Phase'}{' '}
                    {reviewedItems[index]?.label}
                  </Typography>
                  {(isOverlap || matches?.[Number(reviewedItems[index]?.label)]) && updateApproach && (
                    <TextField
                      select
                      label={isOverlap ? 'Add overlap to' : 'Add phase to'}
                      fullWidth
                      sx={{ my: 1 }}
                      value={targets[index] ?? 0}
                      onChange={(event) => {
                        const id = Number(event.target.value)
                        if (!id) {
                          setTargets((current) => ({ ...current, [index]: 0 }))
                          setDrafts((current) =>
                            current.map((a, i) =>
                              i === index ? newDraft(Number(reviewedItems[index].label), index) : a
                            )
                          )
                          return
                        }
                        const existing = approaches.find((a) => a.id === id)
                        if (!existing) return
                        const next = attachPhase(existing, Number(reviewedItems[index].label))
                        setTargets((current) => ({ ...current, [index]: id }))
                        setDrafts((current) =>
                          current.map((a, i) => (i === index ? next : a))
                        )
                      }}
                    >
                      <MenuItem value={0}>New approach</MenuItem>
                      {approaches.map((a) => (
                        <MenuItem
                          key={a.id}
                          value={a.id}
                          disabled={Object.entries(targets).some(
                            ([i, id]) => Number(i) !== index && id === a.id
                          )}
                        >
                          {a.description || `Approach ${a.id}`}
                        </MenuItem>
                      ))}
                    </TextField>
                  )}
                  {!validDraft(draft, Number(reviewedItems[index]?.label)) && (
                    <Alert severity="error">
                      Enter a protected phase number (zero is allowed) and
                      retain the observed {isOverlap ? 'overlap' : 'phase'} as
                      protected or permissive. Phase numbers must be nonnegative
                      whole numbers.
                    </Alert>
                  )}
                  <ApproachEditorGrid
                    approach={draft}
                    pedsAre1to1={
                      pedsAre1to1 &&
                      !draft.isProtectedPhaseOverlap &&
                      Number(draft.protectedPhaseNumber) > 0
                    }
                    updateApproach={(updated) =>
                      setDrafts((current) =>
                        current.map((a, i) => (i === index ? updated : a))
                      )
                    }
                  />
                </Box>
              ))}
            </Stack>
          </NavigationProvider>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setDrafts([])}>Cancel</Button>
          <Button
            variant="contained"
            disabled={drafts.some(
              (draft, index) =>
                !validDraft(draft, Number(reviewedItems[index]?.label))
            )}
            onClick={applyDrafts}
          >
            {Object.values(targets).some(Boolean)
              ? 'Apply approach changes'
              : 'Add approaches'}
          </Button>
        </DialogActions>
      </Dialog>
    </>
  )
}
