import type { ConfigApproach } from '@/features/locations/components/editLocation/locationStore'
import type { DetectionType } from '@/features/locations/types'
import { useNotificationStore } from '@/stores/notifications'
import KeyboardArrowDownIcon from '@mui/icons-material/KeyboardArrowDown'
import {
  Alert,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Menu,
  MenuItem,
  Paper,
  Stack,
  TextField,
  Typography,
  useTheme,
} from '@mui/material'
import { AdapterDateFns } from '@mui/x-date-pickers/AdapterDateFnsV3'
import { LocalizationProvider } from '@mui/x-date-pickers/LocalizationProvider'
import React, { useEffect, useMemo, useState } from 'react'
import { NavigationProvider } from '../Cell/CellNavigation'
import { DetectorEditor } from '../editDetector/DetectorEditor'
import type {
  ConfigDetector,
  LocationStore,
} from '../editLocation/locationStore'
import DiscrepancyRow, { DiscrepancyItem } from './DiscrepancyRow'
import DiscrepancySectionCard from './DiscrepancySectionCard'
import type { ItemStatus } from './useDiscrepancyStatuses'
import type { FoundItemReference } from './ApproachesReconciliationView'

const defaultDetectorIdentifier = (
  locationIdentifier: string | null | undefined,
  channel: number | string | null | undefined
) => `${locationIdentifier ?? ''}${channel ?? ''}`

export default function FoundDetectorChannelsSection({
  items,
  itemStatuses,
  updateStatus,
  selected,
  setSelected,
  approaches,
  addDetector,
  detectionTypes,
  locationTypeName,
  locationIdentifier,
  reference,
}: {
  items: DiscrepancyItem[]
  itemStatuses: Record<string, ItemStatus>
  updateStatus: (id: string, status: ItemStatus) => void
  selected: Record<string, boolean>
  setSelected: React.Dispatch<React.SetStateAction<Record<string, boolean>>>
  approaches: ConfigApproach[]
  addDetector: LocationStore['addDetector']
  detectionTypes: DetectionType[]
  locationTypeName?: string
  locationIdentifier?: string | null
  reference?: FoundItemReference
}) {
  const [draft, setDraft] = useState<ConfigApproach | null>(null)
  const [originalChannels, setOriginalChannels] = useState<number[]>([])
  const [errors, setErrors] = useState<LocationStore['errors']>(null)
  const draftChannels =
    draft?.detectors.map((d) => Number(d.detectorChannel)) ?? []
  const usedChannels = new Set(
    approaches.flatMap((a) => a.detectors.map((d) => Number(d.detectorChannel)))
  )
  const invalidChannels =
    draftChannels.some(
      (c) => !Number.isInteger(c) || c < 1 || usedChannels.has(c)
    ) || new Set(draftChannels).size !== draftChannels.length
  const theme = useTheme()
  const { addNotification } = useNotificationStore()

  const [availableItems, setAvailableItems] = useState<DiscrepancyItem[]>(items)

  useEffect(() => {
    setAvailableItems(items)
  }, [items])

  const [anchorEl, setAnchorEl] = useState<HTMLElement | null>(null)
  const open = Boolean(anchorEl)

  const toggle = (key: string) => setSelected((p) => ({ ...p, [key]: !p[key] }))
  const clear = () => setSelected({})

  const selectedItems = useMemo(
    () => availableItems.filter((it) => !!selected[it.id.toString()]),
    [availableItems, selected]
  )

  const selectedCount = selectedItems.length
  const matchFor = (channel: number) => {
    const match = reference?.matches.channels[channel]
    const templateApproach = match && reference?.approaches[match.approachIndex]
    const detector = match && templateApproach?.detectors?.[match.detectorIndex]
    return detector && { detector, description: templateApproach?.description, destinationId: match.destinationId }
  }
  const matchedChannels = availableItems.flatMap((item) => {
    if (usedChannels.has(Number(item.label))) return []
    const match = matchFor(Number(item.label))
    return match ? [{ item, match }] : []
  })
  const firstDestination = matchFor(Number(selectedItems[0]?.label))?.destinationId
  const recommendedDestination = firstDestination != null &&
    selectedItems.every(({ label }) => matchFor(Number(label))?.destinationId === firstDestination)
    ? firstDestination : undefined

  const onOpenMenu = (e: React.MouseEvent<HTMLButtonElement>) =>
    setAnchorEl(e.currentTarget)
  const onCloseMenu = () => setAnchorEl(null)

  const reviewDetectors = (itemsToReview: DiscrepancyItem[], approachId: number) => {
    if (!itemsToReview.length) return
    const approach = approaches.find((a) => a.id === approachId)
    const channels = itemsToReview.map((it) => Number(it.label))
    setOriginalChannels(channels)
    setErrors(null)
    setDraft({
      ...(approach ?? { id: 0, protectedPhaseNumber: null }),
      detectors: channels.map((channel, index) => {
        const detector = matchFor(channel)?.detector
        return {
          id: -(index + 1),
          approachId,
          isNew: true,
          detectorChannel: channel,
          dectectorIdentifier: detector?.dectectorIdentifier?.trim()
            || defaultDetectorIdentifier(locationIdentifier, channel),
          detectionTypes: detector?.detectionTypes ?? [],
          detectionHardware: detector?.detectionHardware ?? 'NA',
          laneNumber: detector?.laneNumber ?? null,
          movementType: detector?.movementType ?? 'NA',
          laneType: detector?.laneType ?? 'NA',
          latencyCorrection: detector?.latencyCorrection ?? 0,
          distanceFromStopBar: detector?.distanceFromStopBar ?? null,
          decisionPoint: detector?.decisionPoint ?? null,
          minSpeedFilter: detector?.minSpeedFilter ?? null,
          movementDelay: detector?.movementDelay ?? null,
          dateAdded: new Date().toISOString(),
          detectorComments: [],
        } as unknown as ConfigDetector
      }),
    })
    onCloseMenu()
  }

  const updateDraftDetector = (id: number, name: string, value: unknown) => {
    setDraft((current) => current && {
      ...current,
      detectors: current.detectors.map((detector) => {
        if (detector.id !== id) return detector
        const next = { ...detector, [name]: value === '' ? null : value }
        const usesDefault = !detector.dectectorIdentifier?.trim() ||
          detector.dectectorIdentifier === defaultDetectorIdentifier(locationIdentifier, detector.detectorChannel)
        if (name === 'detectorChannel' && usesDefault)
          next.dectectorIdentifier = defaultDetectorIdentifier(locationIdentifier, next.detectorChannel)
        return next
      }),
    })
  }

  const applyDraft = () => {
    if (!draft || invalidChannels || !approaches.some((a) => a.id === draft.id))
      return
    try {
      const channelsAdded: number[] = []

      for (const detector of draft.detectors) {
        addDetector(draft.id, Number(detector.detectorChannel), detector)
      }
      channelsAdded.push(
        ...originalChannels.filter((channel) => draftChannels.includes(channel))
      )
      if (channelsAdded.length) {
        setAvailableItems((prev) =>
          prev.filter((it) => !channelsAdded.includes(Number(it.label)))
        )
        for (const it of availableItems) {
          if (channelsAdded.includes(Number(it.label)))
            updateStatus(it.id.toString(), 'added')
        }
      }

      addNotification({
        title: `Added ${draft.detectors.length} detector(s)`,
        type: 'success',
      })
      clear()
      setDraft(null)
    } catch (err) {
      console.error(err)
      addNotification({ title: 'Error adding detectors', type: 'error' })
    } finally {
      onCloseMenu()
    }
  }

  return (
    <>
      <Paper
        variant="outlined"
        sx={{ p: 2, backgroundColor: theme.palette.grey[50] }}
      >
        <DiscrepancySectionCard
          title="Detector Channels"
          actions={
            <>
              {selectedCount > 0 ? (
                <Typography
                  variant="body2"
                  sx={{
                    mr: 1,
                    color: theme.palette.text.secondary,
                    whiteSpace: 'nowrap',
                  }}
                >
                  {selectedCount} selected
                </Typography>
              ) : null}

              <Button
                size="small"
                variant="outlined"
                disabled={selectedCount === 0 || approaches.length === 0}
                onClick={onOpenMenu}
                endIcon={<KeyboardArrowDownIcon />}
                sx={{ height: 28 }}
              >
                Add selected to...
              </Button>

              <Menu anchorEl={anchorEl} open={open} onClose={onCloseMenu}>
                {approaches.map((a) => (
                  <MenuItem
                    key={a.id}
                    onClick={() => reviewDetectors(selectedItems, a.id)}
                  >
                    {a.description || a.id}
                    {a.id === recommendedDestination && ' (template match)'}
                  </MenuItem>
                ))}
              </Menu>

              <Button
                size="small"
                variant="text"
                disabled={selectedCount === 0}
                onClick={clear}
                sx={{ height: 28 }}
              >
                Clear
              </Button>
            </>
          }
        >
          {matchedChannels.length > 0 && (
            <Stack spacing={0.5} sx={{ mb: 1 }}>
              {matchedChannels.map(({ item, match }) => (
                <Button
                  key={item.id}
                  sx={{ alignSelf: 'flex-start', textAlign: 'left' }}
                  onClick={() => reviewDetectors([item], match.destinationId ?? 0)}
                >
                  Review detector {item.label} · {match.detector.dectectorIdentifier || 'Template detector'}
                  {match.description && ` · ${match.description}`}
                </Button>
              ))}
            </Stack>
          )}
          {reference && availableItems.length > 0 && matchedChannels.length === 0 && (
            <Typography variant="body2" color="text.secondary">
              No unique channel matches in the selected template.
            </Typography>
          )}
          <DiscrepancyRow
            items={availableItems}
            itemStatuses={itemStatuses}
            isSelected={(it) => !!selected[it.id.toString()]}
            onToggleSelected={(it) => toggle(it.id.toString())}
            buttonWidth={60}
          />
        </DiscrepancySectionCard>
      </Paper>
      <Dialog
        open={Boolean(draft)}
        onClose={() => setDraft(null)}
        maxWidth="xl"
        fullWidth
      >
        <DialogTitle>Configure detectors before adding</DialogTitle>
        <DialogContent>
          <Typography sx={{ mb: 2 }}>
            Review the destination and detector properties before adding them to
            the configuration.
          </Typography>
          {draft && (
            <TextField
              select
              label="Destination approach"
              size="small"
              fullWidth
              sx={{ mb: 2 }}
              value={approaches.some((a) => a.id === draft.id) ? draft.id : 0}
              onChange={(event) => {
                const approach = approaches.find((a) => a.id === Number(event.target.value))
                if (approach) setDraft({
                  ...approach,
                  detectors: draft.detectors.map((detector) => ({ ...detector, approachId: approach.id })),
                })
              }}
            >
              <MenuItem value={0} disabled>Select an approach</MenuItem>
              {approaches.map((a) => (
                <MenuItem key={a.id} value={a.id}>{a.description || a.id}</MenuItem>
              ))}
            </TextField>
          )}
          {invalidChannels && (
            <Alert severity="error">
              Channels must be positive whole numbers and unique across the
              location.
            </Alert>
          )}
          {draft && (
            <LocalizationProvider dateAdapter={AdapterDateFns}>
              <NavigationProvider>
                <DetectorEditor
                  approach={draft}
                  identifierLabel="Detector Identifier / Zone"
                  deleteMode={false}
                  detectionTypes={detectionTypes}
                  locationTypeName={locationTypeName}
                  errors={errors}
                  setErrors={setErrors}
                  warnings={null}
                  channelMap={
                    new Map(
                      [
                        ...approaches.flatMap((a) => a.detectors),
                        ...draft.detectors,
                      ].map((d) => [d.id, Number(d.detectorChannel)])
                    )
                  }
                  updateDetector={updateDraftDetector}
                />
              </NavigationProvider>
            </LocalizationProvider>
          )}
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setDraft(null)}>Cancel</Button>
          <Button
            variant="contained"
            disabled={invalidChannels || !approaches.some((a) => a.id === draft?.id)}
            onClick={applyDraft}
          >
            Add detectors
          </Button>
        </DialogActions>
      </Dialog>
    </>
  )
}
