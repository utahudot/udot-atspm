import type { Detector } from '@/api/config'
import {
  Alert,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  MenuItem,
  TextField,
  Typography,
} from '@mui/material'
import { AdapterDateFns } from '@mui/x-date-pickers/AdapterDateFnsV3'
import { LocalizationProvider } from '@mui/x-date-pickers/LocalizationProvider'
import { ComponentProps, useState } from 'react'
import { NavigationProvider } from '../Cell/CellNavigation'
import { DetectorEditor } from '../editDetector/DetectorEditor'
import {
  ConfigApproach,
  ConfigDetector,
  LocationStore,
  useLocationStore,
} from '../editLocation/locationStore'
import { useLocationEditorOptions } from '../editLocation/useLocationEditorOptions'
import { configuredMovements, movementLabels, templateDetectorSettings } from './reconcileLanes'

/** Shared detector editor for explicit manual review actions; changes remain drafts. */
export function DetectorReviewEditor({
  zone,
  disabled,
  onAdded,
  detectorId,
  allowRemove = false,
  templateDetector,
  templateDestinationId,
  templateName,
  templateZoneOnly = false,
  suggestedMovement,
}: {
  zone: string
  detectorId?: number
  allowRemove?: boolean
  templateDetector?: Detector
  templateDestinationId?: number
  templateName?: string | null
  templateZoneOnly?: boolean
  suggestedMovement?: string
  disabled: boolean
  onAdded: () => void
}) {
  const { approaches, addDetector } = useLocationStore()
  const [draft, setDraft] = useState<ConfigDetector | null>(null)
  const [approachId, setApproachId] = useState<number | ''>('')
  const approach = approaches.find((a) => a.id === approachId)
  const existing = approaches.flatMap((a) => a.detectors)
  const original = existing.find((d) => d.id === detectorId)
  const editing = detectorId != null
  const preferredChannel = Number(templateDetector?.detectorChannel)
  const templateChannelAvailable = !templateZoneOnly && Number.isInteger(preferredChannel) && preferredChannel > 64 &&
    !existing.some((d) => Number(d.detectorChannel) === preferredChannel)
  const templateMovements = configuredMovements(templateDetector?.movementType).map((movement) => movementLabels[movement]).join('/')
  const channel = Number(draft?.detectorChannel)
  const invalid =
    !Number.isInteger(channel) ||
    channel < 65 ||
    existing.some(
      (d) => d.id !== detectorId && Number(d.detectorChannel) === channel
    )
  function open() {
    let next = 65
    while (existing.some((d) => Number(d.detectorChannel) === next)) next++
    let id = -1
    while (existing.some((d) => d.id === id)) id--
    if (editing) {
      const owner = approaches.find((a) =>
        a.detectors.some((d) => d.id === detectorId)
      )
      if (!owner || !original) return
      setApproachId(owner.id)
      setDraft(structuredClone(original))
      return
    }
    setApproachId(approaches.find((a) => a.id === templateDestinationId)?.id ?? '')
    const settings = templateZoneOnly && templateDetector
      ? {
          laneNumber: templateDetector.laneNumber ?? null,
          laneType: templateDetector.laneType ?? 'V',
          detectionHardware: templateDetector.detectionHardware ?? 'NA',
        }
      : templateDetectorSettings(templateDetector)
    setDraft({
      id,
      isNew: true,
      detectorChannel: next,
      dectectorIdentifier: zone,
      detectionTypes: [],
      detectionHardware: 'NA',
      movementType: suggestedMovement ?? 'NA',
      laneType: 'V',
      laneNumber: null,
      latencyCorrection: 0,
      dateAdded: new Date().toISOString(),
      dateDisabled: null,
      decisionPoint: null,
      distanceFromStopBar: null,
      movementDelay: null,
      detectorComments: [],
      ...settings,
      detectorChannel: templateChannelAvailable ? preferredChannel : next,
    } as unknown as ConfigDetector)
  }
  return (
    <>
      <Button size="small" onClick={open} disabled={disabled}>
        {editing ? `Edit Channel ${original?.detectorChannel}` : 'Add Detector'}
      </Button>
      <Dialog
        open={Boolean(draft)}
        onClose={() => setDraft(null)}
        maxWidth="xl"
        fullWidth
      >
        <DialogTitle>
          {editing
            ? `Edit detector Channel ${original?.detectorChannel}`
            : `Add detector for zone ${zone}`}
        </DialogTitle>
        <DialogContent>
          <Typography sx={{ mb: 2 }}>
            Verify the zone purpose, choose an approach and configure the
            detector. Changes and removals are staged; save the approach to
            persist them.
          </Typography>
          {!editing && templateDetector && templateZoneOnly && (
            <Typography variant="body2" sx={{ mb: 2 }}>
              Prefilled lane details from {templateName || 'the reference template'}.
              {' '}The template lists {templateMovements || 'an unspecified movement'} on channel {preferredChannel}.
              {suggestedMovement
                ? ` This draft uses ${movementLabels[suggestedMovement] ?? suggestedMovement} on an unused channel.`
                : ' Choose the movement for the unused channel.'}
            </Typography>
          )}
          {!editing && templateDetector && !templateZoneOnly && (
            <Typography variant="body2" sx={{ mb: 2 }}>
              Prefilled from {templateName || 'the reference template'}.
              {!templateChannelAvailable && ` Template channel ${preferredChannel} is unavailable here. Review the suggested unused channel.`}
            </Typography>
          )}
          {!editing && templateName && !templateDetector && (
            <Typography variant="body2" sx={{ mb: 2 }}>
              {templateName} has no unique detector match for this finding.
            </Typography>
          )}
          <TextField
            select
            fullWidth
            label="Approach"
            disabled={editing}
            value={approachId}
            onChange={(e) => setApproachId(Number(e.target.value))}
            sx={{ mb: 2 }}
          >
            {approaches.map((a) => (
              <MenuItem key={a.id} value={a.id}>
                {a.description || 'Approach'} ({a.id})
              </MenuItem>
            ))}
          </TextField>
          {!approaches.length && (
            <Alert severity="info">
              Create an approach before adding a detector.
            </Alert>
          )}
          {draft && approach && (
            <>
              {invalid && (
                <Alert severity="error">
                  Channel must be a unique whole number above 64.
                </Alert>
              )}
              <DetectorDraftGrid
                approach={approach}
                draft={draft}
                channelMap={new Map([...existing, draft].map(d => [d.id, Number(d.detectorChannel)]))}
                onChange={(name, value) => setDraft(current => current && { ...current, [name]: value })}
              />
            </>
          )}
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setDraft(null)}>Cancel</Button>
          {editing && allowRemove && (
            <Button
              color="error"
              disabled={disabled || !original}
              onClick={() => {
                // Stage removal like lane recommendations; Save persists it and Reset restores it.
                const next = approaches.map((a) => ({
                  ...a,
                  detectors: a.detectors.filter((d) => d.id !== detectorId),
                }))
                useLocationStore.setState({
                  approaches: next,
                  channelMap: new Map(
                    next.flatMap((a) =>
                      a.detectors.map(
                        (d) =>
                          [d.id, Number(d.detectorChannel)] as [number, number]
                      )
                    )
                  ),
                })
                setDraft(null)
                onAdded()
              }}
            >
              Remove Channel {original?.detectorChannel} from draft
            </Button>
          )}
          <Button
            variant="contained"
            disabled={
              !approach ||
              invalid ||
              disabled ||
              !draft?.dectectorIdentifier?.trim()
            }
            onClick={() => {
              if (!draft || !approach || invalid) return
              if (editing) {
                const next = approaches.map((a) => ({
                  ...a,
                  detectors: a.detectors.map((d) =>
                    d.id === detectorId
                      ? { ...draft, approachId: a.id, detectorChannel: channel }
                      : d
                  ),
                }))
                useLocationStore.setState({
                  approaches: next,
                  channelMap: new Map(
                    next.flatMap((a) =>
                      a.detectors.map(
                        (d) =>
                          [d.id, Number(d.detectorChannel)] as [number, number]
                      )
                    )
                  ),
                })
              } else addDetector(approach.id, channel, draft)
              setDraft(null)
              onAdded()
            }}
          >
            {editing ? 'Apply detector changes' : 'Add detector to editor'}
          </Button>
        </DialogActions>
      </Dialog>
    </>
  )
}

export function DetectorDraftGrid({
  approach, draft, channelMap, onChange,
}: {
  approach: ConfigApproach
  draft: ConfigDetector
  channelMap: Map<number, number>
  onChange: (name: string, value: unknown) => void
}) {
  const locationTypeId = useLocationStore(state => state.location?.locationTypeId)
  const [errors, setErrors] = useState<LocationStore['errors']>(null)
  return (
    <LocalizationProvider dateAdapter={AdapterDateFns}>
      <NavigationProvider>
        <DraftDetectorEditor
          locationTypeId={locationTypeId}
          approach={{ ...approach, detectors: [draft] }}
          deleteMode={false}
          errors={errors}
          setErrors={setErrors}
          warnings={null}
          channelMap={channelMap}
          updateDetector={(_id, name, value) => onChange(name, value === '' ? null : value)}
        />
      </NavigationProvider>
    </LocalizationProvider>
  )
}

function DraftDetectorEditor({
  locationTypeId,
  ...props
}: Omit<
  ComponentProps<typeof DetectorEditor>,
  'detectionTypes' | 'locationTypeName'
> & { locationTypeId?: number }) {
  const options = useLocationEditorOptions(locationTypeId)
  return (
    <DetectorEditor
      {...props}
      {...options}
      identifierLabel="Detector Identifier / Zone"
    />
  )
}
