import { useNotificationStore } from '@/stores/notifications'
import {
  Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle,
  FormControlLabel, MenuItem, Radio, RadioGroup, Stack, TextField, Typography,
} from '@mui/material'
import { useId, useState } from 'react'
import type { ConfigApproach } from '../editLocation/locationStore'
import type { PermissiveReview } from './useDiscrepancyStatuses'

type Props = {
  review: PermissiveReview
  observed: boolean
  approaches: ConfigApproach[]
  onApply: (approach: ConfigApproach) => void
}

/** The left turn and its possible permissive phases, or null once there is nothing left to review. */
export function findPermissiveReview(review: PermissiveReview, observed: boolean, approaches: ConfigApproach[]) {
  const { phaseNumber, permissiveConversion } = review
  const turn = approaches.find(a => a.id === review.approachId)
  if (!turn || turn.isNew || !turn.detectors.length || turn.isProtectedPhaseOverlap ||
      Number(turn.protectedPhaseNumber) !== phaseNumber ||
      (observed && Number(turn.permissivePhaseNumber) > 0)) return null

  const current = Number(turn.permissivePhaseNumber)
  const hasCurrent = current > 0
  const currentLabel = turn.isPermissivePhaseOverlap ? 'overlap' : 'phase'
  const options = permissiveConversion.options.filter(option =>
    (turn.isPermissivePhaseOverlap || option.phaseNumber !== current) &&
    approaches.some(a => a.id === option.approachId && !a.isNew &&
      !a.isProtectedPhaseOverlap && Number(a.protectedPhaseNumber) === option.phaseNumber)
  )
  return hasCurrent || options.length ? { turn, options, current, hasCurrent, currentLabel } : null
}

export default function PermissiveReviewButton({ review, observed, approaches, onApply }: Props) {
  const titleId = useId()
  const { addNotification } = useNotificationStore()
  const [open, setOpen] = useState(false)
  const [mode, setMode] = useState('')
  const [overrideId, setOverrideId] = useState<string>()
  const { phaseNumber, permissiveConversion } = review
  const found = findPermissiveReview(review, observed, approaches)
  if (!found) return null

  const { turn, options, current, hasCurrent, currentLabel } = found
  const useOpposing = mode === 'both' && permissiveConversion.fyaDetected
  const defaultId = useOpposing
    ? permissiveConversion.opposingApproachId
    : permissiveConversion.defaultApproachId
  const choice = overrideId ?? (hasCurrent ? 'current' : String(defaultId ?? ''))
  const keepCurrent = hasCurrent && choice === 'current'
  const selected = options.find(option => String(option.approachId) === choice)
  const canApply = !!mode && (keepCurrent || !!selected)
  const apply = () => {
    if (!canApply) return
    onApply({
      ...turn,
      protectedPhaseNumber: mode === 'both' ? phaseNumber : 0,
      isProtectedPhaseOverlap: false,
      ...(selected && {
        permissivePhaseNumber: selected.phaseNumber,
        isPermissivePhaseOverlap: false,
      }),
    })
    setOpen(false)
    addNotification({ title: 'Save the approach to apply the phase changes.', type: 'info' })
  }

  return (
    <>
      <Button
        size="small"
        variant="outlined"
        aria-label={observed ? `Review permissive operation for ${turn.description || turn.id}` : undefined}
        onClick={() => {
          setMode('')
          setOverrideId(undefined)
          setOpen(true)
        }}
      >
        Review permissive operation
      </Button>
      <Dialog open={open} onClose={() => setOpen(false)} aria-labelledby={titleId}>
        <DialogTitle id={titleId}>Review permissive operation</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ pt: 1 }}>
            <Typography>
              {turn.description || 'Left turn'} will keep all its detectors. The through approach will stay unchanged.
            </Typography>
            <Alert severity={observed ? 'info' : 'warning'}>
              Protected phase {phaseNumber} was {observed ? 'observed' : 'not observed'} on the selected date.
              {permissiveConversion.fyaDetected || observed
                ? ' Confirm that the flashing yellow arrow applies to this turn.'
                : ' Confirm the signal operation before choosing.'}
            </Alert>
            {hasCurrent && (
              <Typography>
                Current permissive assignment: {currentLabel} {current}. Selecting another phase will replace it.
              </Typography>
            )}
            <RadioGroup
              aria-label="Left-turn operation"
              value={mode}
              onChange={event => {
                setMode(event.target.value)
                setOverrideId(undefined)
              }}
            >
              <FormControlLabel value="both" control={<Radio />} label={`Protected/permissive (keep protected phase ${phaseNumber})`} />
              <FormControlLabel value="only" control={<Radio />} label="Permissive only (set protected phase to 0)" />
            </RadioGroup>
            <TextField
              select
              label="Permissive phase"
              disabled={!mode}
              helperText={mode && !canApply ? 'Choose a through phase to continue.' : undefined}
              value={canApply ? choice : ''}
              onChange={event => setOverrideId(event.target.value)}
            >
              {hasCurrent && <MenuItem value="current">Keep current {currentLabel} {current}</MenuItem>}
              {options.map(option => (
                <MenuItem key={option.approachId} value={String(option.approachId)}>
                  Phase {option.phaseNumber} · {option.description}
                </MenuItem>
              ))}
            </TextField>
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setOpen(false)}>Cancel</Button>
          <Button variant="contained" disabled={!canApply} onClick={apply}>Apply</Button>
        </DialogActions>
      </Dialog>
    </>
  )
}
