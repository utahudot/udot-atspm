import { usePatchApproachFromKey, usePatchLocationFromKey } from '@/api/config'
import { AddButton } from '@/components/addButton'
import ApproachesInfo from '@/features/locations/components/ApproachesInfo/approachesInfo'
import ApproachesReconcilationReport from '@/features/locations/components/ApproachesReconcilationReport/ApproachesReconcilationReport'
import { LocationDiscrepancyReport } from '@/features/locations/components/ApproachesReconcilationReport/useDiscrepancyStatuses'
import { NavigationProvider } from '@/features/locations/components/Cell/CellNavigation'
import DetectorsInfo from '@/features/locations/components/DetectorsInfo/detectorsInfo'
import EditApproach from '@/features/locations/components/editApproach/EditApproach'
import { useLocationStore } from '@/features/locations/components/editLocation/locationStore'
import { useLocationWizardStore } from '@/features/locations/components/LocationSetupWizard/locationSetupWizardStore'
import type { LocationExpanded } from '@/features/locations/types'
import { configAxios } from '@/lib/axios'
import { useNotificationStore } from '@/stores/notifications'
import type { ApproachTemplateMatches } from '@/pages/api/approach-template-matches'
import ExpandLessIcon from '@mui/icons-material/ExpandLess'
import ExpandMoreIcon from '@mui/icons-material/ExpandMore'
import {
  Alert,
  Box,
  Button,
  Checkbox,
  Collapse,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Divider,
  FormControlLabel,
  Grid,
  IconButton,
  Paper,
  Typography,
} from '@mui/material'
import { useCallback, useEffect, useMemo, useState } from 'react'
import { format, subDays } from 'date-fns'
import { useMutation, useQuery } from 'react-query'
import ReconcileConfigurationButton from '../ReconcileLanes/ReconcileConfigurationButton'
import { useReconciliationTemplate } from '../ReconcileLanes/ReconciliationTemplatePicker'
import { readDeviceZones, useLaneCapabilities, type LaneDeviceCapability } from '../ReconcileLanes/laneDecoders'

const noLaneDevices: LaneDeviceCapability[] = []

type SyncLocationResponse = {
  categoryStatus?: LocationDiscrepancyReport['categoryStatus']
  noControllerEvents?: boolean
  detectorActivationCounts?: LocationDiscrepancyReport['detectorActivationCounts']
  loggedButUnusedProtectedOrPermissivePhases?: number[] | null
  reconciliationWarnings?: string[]
  loggedButUnusedOverlapPhases?: number[] | null
  loggedButUnusedPedestrianPhases?: number[] | null
  loggedButUnusedPedestrianOverlaps?: number[] | null
  loggedButUnusedDetectorChannels?: number[] | null
  permissiveReviews?: LocationDiscrepancyReport['permissiveReviews']
  missingPhaseAssignments?: LocationDiscrepancyReport['missingPhaseAssignments']
  removedApproachIds?: number[] | null
  removedDetectors?: Array<string | number> | null
}

type ZoneResult = {
  zones: string[]
  error?: string
}

function useSyncLocation() {
  return useMutation(({ locationId, date }: { locationId: number; date: string }) =>
    configAxios.post<SyncLocationResponse, SyncLocationResponse>(
      `/Location/${locationId}/SyncLocation`, undefined, { params: { date } }
    )
  )
}

const getExternalServiceErrorMessage = (error: unknown) => {
  if (typeof error === 'object' && error !== null) {
    if ('response' in error) {
      const response = error.response

      if (
        typeof response === 'object' &&
        response !== null &&
        'data' in response
      ) {
        const data = response.data

        if (typeof data === 'string' && data.length > 0) {
          return data
        }
      }
    }

    if ('message' in error && typeof error.message === 'string') {
      return error.message
    }
  }

  return 'Failed to retrieve data from the external service.'
}

async function getZones(devices: LaneDeviceCapability[]) {
  const grouped: Record<string, ZoneResult> = {}

  for (const device of devices) {
    const label = device.deviceIdentifier
      ? `${device.deviceIdentifier} (Device ${device.id})`
      : `Device ${device.id}`

    try {
      grouped[label] = { zones: await readDeviceZones(device.id) }
    } catch (error: unknown) {
      grouped[label] = {
        zones: [],
        error: getExternalServiceErrorMessage(error),
      }
    }
  }
  return grouped
}

const ApproachOptions = () => {
  const {
    approachVerificationStatus,
    setApproachVerificationStatus,
    setBadApproaches,
    setBadDetectors,
  } = useLocationWizardStore()
  const addNotification = useNotificationStore((state) => state.addNotification)

  const location = useLocationStore((state) => state.location)
  const templatePicker = useReconciliationTemplate(location?.id)
  const setLocation = useLocationStore((state) => state.setLocation)
  const approaches = useLocationStore((state) => state.approaches)
  const addApproach = useLocationStore((state) => state.addApproach)
  const updateSavedApproaches = useLocationStore(
    (state) => state.updateSavedApproaches
  )
  const updateApproachesInStore = useLocationStore(
    (state) => state.updateApproaches
  )

  const { mutateAsync: syncLocation, isLoading: isSyncingApproaches } =
    useSyncLocation()
  const { mutateAsync: updateLocation } = usePatchLocationFromKey()
  const { mutateAsync: updateApproach } = usePatchApproachFromKey()
  const { data: laneDevices = noLaneDevices, isLoading: capabilitiesLoading } = useLaneCapabilities(location?.id)
  const zoneDevices = useMemo(() => laneDevices.filter((device) => device.canReadZones), [laneDevices])
  const [showSummary, setShowSummary] = useState(false)
  const [showZones, setShowZones] = useState(false)
  const [showPedsAre1To1Dialog, setShowPedsAre1To1Dialog] = useState(false)
  const { data: zones = {}, isFetching: loadingZones, refetch: refreshZones } = useQuery(
    ['device-zones', location?.id, zoneDevices.map(device => device.id)],
    () => getZones(zoneDevices),
    {
      enabled: showZones && zoneDevices.length > 0,
      cacheTime: 0,
      refetchOnWindowFocus: false,
      refetchOnReconnect: false,
    }
  )
  const [wizardReviewLocationId, setWizardReviewLocationId] = useState<number>()
  const [reconciliationDate, setReconciliationDate] = useState(() =>
    format(subDays(new Date(), 1), 'yyyy-MM-dd')
  )
  const wizardReviewOpen =
    wizardReviewLocationId !== undefined && wizardReviewLocationId === location?.id
  const [approachResult, setApproachResult] = useState<{
    locationId: number
    date: string
    categories: LocationDiscrepancyReport
  }>()
  const categories = approachResult?.locationId === location?.id &&
    approachResult?.date === reconciliationDate ? approachResult?.categories : undefined
  const templateApproaches = templatePicker.reference.data
  const phases = categories?.foundPhaseNumbers ?? []
  const overlaps = categories?.foundOverlapNumbers ?? []
  const channels = categories?.foundDetectorChannels ?? []
  const assignments = approaches.map(({
    id, directionTypeId, protectedPhaseNumber, isProtectedPhaseOverlap,
    permissivePhaseNumber, isPermissivePhaseOverlap,
  }) => ({ id, directionTypeId, protectedPhaseNumber, isProtectedPhaseOverlap,
    permissivePhaseNumber, isPermissivePhaseOverlap }))
  const templateMatches = useQuery(
    ['approach-template-matches', templatePicker.template?.id, templatePicker.reference.dataUpdatedAt,
      phases, overlaps, channels, assignments],
    async ({ signal }): Promise<ApproachTemplateMatches> => {
      const response = await fetch('/api/approach-template-matches', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ phases, overlaps, channels, approaches: assignments, template: templateApproaches }),
        signal,
      })
      if (!response.ok) throw new Error('Unable to compare found items with the template.')
      return response.json()
    },
    { enabled: Boolean(templateApproaches && (phases.length || overlaps.length || channels.length)), retry: false }
  )

  const clearApproachReport = useCallback(() => {
    setApproachResult(undefined)
    setBadApproaches([])
    setBadDetectors([])
  }, [setBadApproaches, setBadDetectors])

  const changeReconciliationDate = (date: string) => {
    if (!date || date === reconciliationDate) return
    setReconciliationDate(date)
    clearApproachReport()
  }

  const combinedLocation = useMemo(
    () => (location ? { ...location, approaches } : undefined),
    [location, approaches]
  )

  const summaryLocation = combinedLocation as unknown as
    | LocationExpanded
    | undefined

  const detectorCount = useMemo(
    () =>
      approaches.reduce(
        (acc, approach) => acc + (approach.detectors?.length || 0),
        0
      ),
    [approaches]
  )

  const handleSyncLocation = useCallback(async () => {
    if (!location?.id) return

    clearApproachReport()
    try {
      const response = await syncLocation({ locationId: location.id, date: reconciliationDate })
      const removedApproachIds = response.removedApproachIds ?? []
      const removedDetectors = (response.removedDetectors ?? []).map(String)

      setBadApproaches([
        ...new Set([
          ...removedApproachIds,
          ...(response.missingPhaseAssignments ?? []).map((a) => a.approachId),
        ]),
      ])
      setBadDetectors(removedDetectors)

      const notFoundApproaches = removedApproachIds.map((id) => {
        const approach = approaches.find((a) => a.id === id)
        return {
          id,
          description: approach?.description ?? `Unknown Approach (ID: ${id})`,
        }
      })

      const foundPhaseNumbers =
        response.loggedButUnusedProtectedOrPermissivePhases ?? []

      setApproachResult({
        locationId: location.id,
        date: reconciliationDate,
        categories: {
          categoryStatus: response.categoryStatus,
          noControllerEvents: response.noControllerEvents,
          detectorActivationCounts: response.detectorActivationCounts,
          foundPhaseNumbers,
          foundOverlapNumbers: response.loggedButUnusedOverlapPhases ?? [],
          foundPedestrianPhases: response.loggedButUnusedPedestrianPhases ?? [],
          foundPedestrianOverlaps: response.loggedButUnusedPedestrianOverlaps ?? [],
          warnings: response.reconciliationWarnings ?? [],
          notFoundApproaches,
          permissiveReviews: response.permissiveReviews,
          missingPhaseAssignments: response.missingPhaseAssignments,
          foundDetectorChannels: response.loggedButUnusedDetectorChannels ?? [],
          notFoundDetectorChannels: removedDetectors,
        },
      })
    } catch (error) {
      console.error(error)
      addNotification({
        title: 'Error reconciling approaches',
        type: 'error',
      })
    }
  }, [
    addNotification,
    approaches,
    clearApproachReport,
    location?.id,
    reconciliationDate,
    setBadApproaches,
    setBadDetectors,
    syncLocation,
  ])

  useEffect(() => {
    if (
      !location?.id ||
      isSyncingApproaches ||
      approachVerificationStatus !== 'READY_TO_RUN' ||
      useLocationWizardStore.getState().approachVerificationStatus !== 'READY_TO_RUN'
    ) return

    setApproachVerificationStatus('RUNNING')
    setWizardReviewLocationId(location.id)
    void handleSyncLocation().finally(() => setApproachVerificationStatus('DONE'))
  }, [
    approachVerificationStatus,
    handleSyncLocation,
    isSyncingApproaches,
    location?.id,
    setApproachVerificationStatus,
  ])

  const applyPedestrianPhaseModeChange = useCallback(async () => {
    if (!combinedLocation) return

    const nextPedsAre1to1 = !combinedLocation.pedsAre1to1

    setLocation({
      ...combinedLocation,
      pedsAre1to1: nextPedsAre1to1,
    })

    const updatedApproaches = combinedLocation.approaches.map((approach) => ({
      ...approach,
      pedestrianDetectors: nextPedsAre1to1
        ? approach.protectedPhaseNumber?.toString()
        : null,
      pedestrianPhaseNumber: nextPedsAre1to1
        ? approach.protectedPhaseNumber
        : null,
    }))

    updateApproachesInStore(updatedApproaches)
    updateSavedApproaches(updatedApproaches)
    setShowPedsAre1To1Dialog(false)

    try {
      await updateLocation({
        key: combinedLocation.id,
        data: { pedsAre1to1: nextPedsAre1to1 },
      })

      await Promise.all(
        updatedApproaches.map((approach) =>
          updateApproach({
            key: approach.id,
            data: {
              pedestrianDetectors: approach.pedestrianDetectors,
              pedestrianPhaseNumber: approach.pedestrianPhaseNumber,
            },
          })
        )
      )

      addNotification({
        title: 'Location updated',
        type: 'success',
      })
    } catch (error) {
      addNotification({
        title: 'Error updating location',
        type: 'error',
      })
    }
  }, [
    addNotification,
    combinedLocation,
    setLocation,
    updateApproach,
    updateApproachesInStore,
    updateLocation,
    updateSavedApproaches,
  ])

  if (!combinedLocation) return null
  const approachReport = categories ? (
    <>
      {templateMatches.isError && <Alert severity="warning">Found items could not be compared with the template.</Alert>}
      <ApproachesReconcilationReport
        categories={categories}
        reference={templateApproaches && templateMatches.data
          ? { approaches: templateApproaches, matches: templateMatches.data }
          : undefined}
      />
    </>
  ) : null

  return (
    <Box sx={{ minHeight: '400px', mt: 2 }}>
      <Paper
        variant="outlined"
        sx={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
          flexWrap: 'wrap',
          gap: 2,
          mb: 1,
          px: 2,
          py: 1,
        }}
      >
        <Box sx={{ display: 'flex', flexDirection: 'column' }}>
          <FormControlLabel
            control={
              <Checkbox onChange={() => setShowPedsAre1To1Dialog(true)} />
            }
            name="pedsAre1to1"
            label="Pedestrian Phases 1:1"
            checked={combinedLocation.pedsAre1to1}
            sx={{ height: '30px' }}
          />
          <Typography variant="caption" color="text.secondary">
            {combinedLocation.pedsAre1to1
              ? 'Pedestrian phases are locked to their protected phases.'
              : 'Pedestrian phases can be edited individually.'}
          </Typography>
        </Box>

        <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap' }}>
          <AddButton label="New Approach" onClick={() => addApproach()} />

          <Button
            variant="outlined"
            onClick={() => setShowSummary((prev) => !prev)}
          >
            {showSummary ? 'Hide Summary' : 'Summary'}
          </Button>

          <ReconcileConfigurationButton
            key={location?.id}
            date={reconciliationDate}
            onDateChange={changeReconciliationDate}
            devices={laneDevices}
            capabilitiesLoading={capabilitiesLoading}
            onReconcileApproaches={handleSyncLocation}
            approachesBusy={isSyncingApproaches}
            wizardReviewOpen={wizardReviewOpen}
            onCloseWizardReview={() => setWizardReviewLocationId(undefined)}
            templatePicker={templatePicker}
            approachReport={approachReport}
          />

          {zoneDevices.length > 0 && (
            <Button
              variant="outlined"
              disabled={loadingZones}
              onClick={() => showZones ? void refreshZones() : setShowZones(true)}
            >
              Get Zones
            </Button>
          )}
        </Box>
      </Paper>

      {showZones && zoneDevices.length > 0 && (
        <Paper sx={{ mb: 2 }}>
          <Box
            sx={{
              display: 'flex',
              justifyContent: 'space-between',
              alignItems: 'center',
              p: 2,
            }}
          >
            <Typography variant="h6" sx={{ fontWeight: 'bold' }}>
              Found Zones
            </Typography>
            <IconButton
              size="small"
              onClick={() => setShowZones((prev) => !prev)}
            >
              {showZones ? <ExpandLessIcon /> : <ExpandMoreIcon />}
            </IconButton>
          </Box>
          <Collapse in={showZones}>
            <Divider sx={{ mx: 1 }} />
            <Box sx={{ p: 2 }}>
              {loadingZones ? (
                <Typography role="status">Loading zones…</Typography>
              ) : Object.keys(zones).length > 0 ? (
                <Grid container spacing={2}>
                  {Object.entries(zones).map(([label, result]) => (
                    <Grid item xs={12} sm={6} md={4} key={label}>
                      <Paper variant="outlined" sx={{ p: 2, height: '100%' }}>
                        <Typography
                          variant="subtitle1"
                          sx={{ fontWeight: 'bold', mb: 1 }}
                        >
                          {label}
                        </Typography>
                        <Divider sx={{ mb: 1 }} />

                        {result.zones.length > 0 && (
                          <Box
                            sx={{
                              columnCount: 1,
                              '& p': { breakInside: 'avoid' },
                            }}
                          >
                            {result.zones.map((zone, index) => (
                              <Typography key={index} variant="body2">
                                {zone}
                              </Typography>
                            ))}
                          </Box>
                        )}

                        {result.zones.length === 0 && !result.error && (
                          <Typography variant="body2" color="text.secondary">
                            No zones
                          </Typography>
                        )}

                        {result.error && (
                          <Typography variant="body2" color="error">
                            {result.error}
                          </Typography>
                        )}
                      </Paper>
                    </Grid>
                  ))}
                </Grid>
              ) : (
                <Typography variant="body1" color="text.secondary">
                  No zones found
                </Typography>
              )}
            </Box>
          </Collapse>
        </Paper>
      )}


      {showSummary && (
        <Paper sx={{ mb: 2 }}>
          <Typography variant="h6" sx={{ p: 2, fontWeight: 'bold' }}>
            Approaches
          </Typography>
          <Divider sx={{ m: 1 }} />
          <ApproachesInfo location={summaryLocation} />
          <Typography variant="h6" sx={{ p: 2, fontWeight: 'bold' }}>
            Detectors
          </Typography>
          <Divider sx={{ m: 1 }} />
          <DetectorsInfo location={summaryLocation} />
        </Paper>
      )}

      <Box sx={{ display: 'flex', justifyContent: 'space-between', py: 1 }}>
        <Typography variant="h6">Approaches</Typography>
        <Typography variant="caption" color="text.secondary">
          {approaches.length}{' '}
          {approaches.length === 1 ? 'Approach' : 'Approaches'}
          {' | '}
          {detectorCount} {detectorCount === 1 ? 'Detector' : 'Detectors'}
        </Typography>
      </Box>

      {approaches.length > 0 ? (
        <NavigationProvider>
          {approaches.map((approach) => (
            <EditApproach key={approach.id} approach={approach} />
          ))}
        </NavigationProvider>
      ) : (
        <Box sx={{ p: 2, mt: 2, textAlign: 'center' }}>
          <Typography variant="caption" fontStyle="italic">
            No approaches found
          </Typography>
        </Box>
      )}

      <Dialog
        open={showPedsAre1To1Dialog}
        onClose={() => setShowPedsAre1To1Dialog(false)}
        sx={{ '& .MuiDialog-paper': { width: '400px' } }}
      >
        <DialogTitle variant="h4">
          {combinedLocation.pedsAre1to1
            ? 'Unlock individual pedestrian phase control?'
            : 'Lock all pedestrian phases to protected phases?'}
        </DialogTitle>

        <DialogContent sx={{ fontSize: '0.9rem', color: 'text.secondary' }}>
          {combinedLocation.pedsAre1to1
            ? 'This will allow you to edit each pedestrian phase individually for every approach.'
            : 'This will force every pedestrian phase to mirror its protected phase and disable individual edits.'}
        </DialogContent>

        <DialogActions>
          <Button onClick={() => setShowPedsAre1To1Dialog(false)}>
            Cancel
          </Button>
          <Button
            onClick={applyPedestrianPhaseModeChange}
            color="primary"
            variant="contained"
          >
            {combinedLocation.pedsAre1to1 ? 'Unlock' : 'Lock'}
          </Button>
        </DialogActions>
      </Dialog>
    </Box>
  )
}

export default ApproachOptions
