import type { Detector } from '@/api/config'
import {
  Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle,
  MenuItem, Stack, TextField, Typography,
} from '@mui/material'
import { useState } from 'react'
import type { ConfigApproach, ConfigDetector } from '../editLocation/locationStore'
import { DetectorDraftGrid } from './DetectorReviewEditor'
import { applyLaneRecommendations, configuredMovements, movementLabels, type Recommendation } from './reconcileLanes'

export function LaneRecommendationEditor({
  recommendation, detector, approaches, channels, templateDetectors, label, disabled, onStage,
}: {
  recommendation: Recommendation
  detector: ConfigDetector
  approaches: ConfigApproach[]
  channels: string[]
  templateDetectors: (Detector | undefined)[]
  label: string
  disabled: boolean
  onStage: (approaches: ConfigApproach[]) => void
}) {
  const [drafts, setDrafts] = useState<ConfigDetector[] | null>(null)
  const [error, setError] = useState('')
  const adding = !!recommendation.movements?.slice(1).length
  const remove = !!recommendation.remove
  const addingOnly = adding && recommendation.independentAddition
  const existing = approaches.flatMap(approach => approach.detectors)
  const existingIds = new Set(existing.map(item => item.id))
  const draftIds = new Set(drafts?.map(draft => draft.id))
  const remaining = existing.filter(item => !draftIds.has(item.id) && !(remove && item.id === detector.id))
  const usedChannels = new Set(remaining.map(item => Number(item.detectorChannel)))
  const channelMap = new Map([...remaining, ...(drafts ?? [])].map(item => [item.id, Number(item.detectorChannel)]))
  const channelsEntered = (drafts ?? []).map(draft => Number(draft.detectorChannel))
  const invalidChannels = new Set(channelsEntered).size !== channelsEntered.length ||
    channelsEntered.some(channel => !Number.isInteger(channel) || channel <= 64 || usedChannels.has(channel))
  const invalid = invalidChannels || drafts?.some(draft => !draft.dectectorIdentifier?.trim() ||
    !approaches.some(approach => approach.id === draft.approachId))

  const open = () => {
    setError('')
    try {
      const planned = applyLaneRecommendations(
        approaches, [recommendation], { [recommendation.id]: channels.map(Number) },
        {}, { [recommendation.id]: templateDetectors }
      )
      setDrafts(planned.flatMap(approach => approach.detectors.flatMap(item =>
        !existingIds.has(item.id) ||
          item.id === detector.id && (item.dectectorIdentifier !== detector.dectectorIdentifier ||
            item.movementType !== detector.movementType)
          ? [{ ...item, approachId: approach.id }]
          : []
      )))
    } catch (issue) {
      setError((issue as Error).message)
    }
  }

  const update = (id: number, name: string, value: unknown) => {
    setDrafts(current => current?.map(item => item.id === id ? { ...item, [name]: value } : item) ?? null)
  }

  const stage = () => {
    if (!drafts || disabled || invalid) return
    const updated = new Map(drafts.map(item => [item.id, { ...item, detectorChannel: Number(item.detectorChannel) }]))
    const additions = [...updated.values()].filter(item => !existingIds.has(item.id))
    onStage(approaches.map(approach => ({
      ...approach,
      detectors: [
        ...approach.detectors.filter(item => !remove || item.id !== detector.id)
          .map(item => updated.get(item.id) ?? item),
        ...additions.filter(item => item.approachId === approach.id),
      ],
    })))
    setDrafts(null)
  }

  const zone = detector.dectectorIdentifier
  const title = addingOnly ? `Add detector for zone ${zone}`
    : remove ? `Remove detector Channel ${detector.detectorChannel}`
    : adding ? 'Review detector changes' : `Edit detector Channel ${detector.detectorChannel}`
  const action = addingOnly ? 'Add detector to editor'
    : remove ? `Remove Channel ${detector.detectorChannel} from draft` : 'Apply detector changes'
  return (
    <>
      <Button size="small" sx={{ alignSelf: 'flex-start' }} aria-label={label} disabled={disabled} onClick={open}>
        {addingOnly ? 'Add Detector' : label}
      </Button>
      {error && <Alert severity="error">{error}</Alert>}
      <Dialog open={drafts !== null} onClose={() => setDrafts(null)} fullWidth maxWidth="xl">
        <DialogTitle>{title}</DialogTitle>
        <DialogContent>
          <Stack spacing={2}>
            <Typography>This change will be staged in the editor. Save the approach to persist it.</Typography>
            {adding && templateDetectors.some(Boolean) && (
              <Typography variant="body2">Matching detector settings are prefilled from the reference template.</Typography>
            )}
            {invalidChannels && <Alert severity="error">Channels must be unique whole numbers above 64.</Alert>}
            {drafts?.map(draft => {
              const approach = approaches.find(item => item.id === draft.approachId)
              const movement = configuredMovements(draft.movementType).map(item => movementLabels[item]).join('/')
              return (
                <Stack key={draft.id} spacing={1}>
                  {drafts.length > 1 && <Typography variant="subtitle2">
                    {existingIds.has(draft.id) ? 'Existing detector' : 'New detector'} · {movement}
                  </Typography>}
                  <TextField
                    select fullWidth size="small"
                    label={drafts.length > 1 ? `Approach for ${movement || 'detector'}` : 'Approach'}
                    value={draft.approachId ?? ''}
                    disabled={existingIds.has(draft.id)}
                    onChange={event => update(draft.id, 'approachId', Number(event.target.value))}
                  >
                    {approaches.map(item => <MenuItem key={item.id} value={item.id}>
                      {item.description || 'Approach'} ({item.id})
                    </MenuItem>)}
                  </TextField>
                  {approach && <DetectorDraftGrid approach={approach} draft={draft} channelMap={channelMap}
                    onChange={(name, value) => update(draft.id, name, value)} />}
                </Stack>
              )
            })}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setDrafts(null)}>Cancel</Button>
          <Button variant="contained" color={remove ? 'error' : 'primary'} disabled={disabled || invalid} onClick={stage}>
            {action}
          </Button>
        </DialogActions>
      </Dialog>
    </>
  )
}
