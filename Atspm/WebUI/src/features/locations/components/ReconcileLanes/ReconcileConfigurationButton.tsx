import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline'
import PlayArrowIcon from '@mui/icons-material/PlayArrow'
import SyncIcon from '@mui/icons-material/Sync'
import WarningAmberIcon from '@mui/icons-material/WarningAmber'
import { LoadingButton } from '@mui/lab'
import {
  Box,
  Button,
  Chip,
  CircularProgress,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Tab,
  Tabs,
  TextField,
} from '@mui/material'
import { ReactNode, useEffect, useState } from 'react'
import { LaneDialog, type LaneStatus } from './LaneDialog'
import { hasLaneDecoder, type LaneDeviceCapability } from './laneDecoders'
import ReconciliationTemplatePicker, { type useReconciliationTemplate } from './ReconciliationTemplatePicker'

// Fills the popup below the tabs, so only the report scrolls and Close stays at the bottom.
const tabPanel = {
  display: 'flex',
  flexDirection: 'column',
  flex: '1 1 0',
  minHeight: 320,
  '&[hidden]': { display: 'none' },
}

export default function ReconcileConfigurationButton({
  onReconcileApproaches,
  date,
  onDateChange,
  approachesBusy,
  approachReport,
  devices,
  capabilitiesLoading = false,
  wizardReviewOpen = false,
  onCloseWizardReview,
  templatePicker,
}: {
  onReconcileApproaches: () => Promise<void>
  date: string
  onDateChange: (date: string) => void
  approachesBusy: boolean
  approachReport: ReactNode
  devices: LaneDeviceCapability[]
  capabilitiesLoading?: boolean
  wizardReviewOpen?: boolean
  onCloseWizardReview?: () => void
  templatePicker?: ReturnType<typeof useReconciliationTemplate>
}) {
  const lanesEnabled = devices.some(hasLaneDecoder)
  const [open, setOpen] = useState(false)
  const [tab, setTab] = useState('approaches')
  const [laneRun, setLaneRun] = useState(0)
  const [laneStatus, setLaneStatus] = useState<LaneStatus>({ running: false, failed: false })
  const [laneControls, setLaneControls] = useState<HTMLElement | null>(null)
  const runLanes = () => setLaneRun((previous) => previous + 1)
  // Reading the cameras can be slow, so it only holds up the Lanes tab.
  const comparing = approachesBusy || (tab === 'lanes' && laneStatus.running)

  useEffect(() => {
    if (!wizardReviewOpen) return
    setTab('approaches')
    runLanes()
  }, [wizardReviewOpen])

  const compare = () => {
    void onReconcileApproaches()
    runLanes()
  }
  const changeDate = (next: string) => {
    if (!next || next === date) return
    setLaneRun(0)
    onDateChange(next)
  }
  const close = () => {
    if (approachesBusy) return
    setOpen(false)
    onCloseWizardReview?.()
  }
  return (
    <>
      <LoadingButton
        startIcon={<SyncIcon />}
        loading={approachesBusy || capabilitiesLoading}
        loadingPosition="start"
        variant="outlined"
        onClick={() => {
          setOpen(true)
          setTab('approaches')
          compare()
        }}
      >
        Reconcile Approaches
      </LoadingButton>
      <Dialog
        open={open || wizardReviewOpen}
        keepMounted
        disableEscapeKeyDown={approachesBusy}
        onClose={close}
        TransitionProps={{ onExited: () => setLaneRun(0) }}
        fullWidth
        maxWidth="xl"
        // A fixed height keeps the popup from shrinking and growing each time it compares.
        PaperProps={{ sx: { height: '100%' } }}
        aria-labelledby="reconcile-dialog-title"
      >
        <DialogTitle id="reconcile-dialog-title">
          {lanesEnabled
            ? 'Reconcile Approaches and Lanes'
            : 'Reconcile Approaches'}
        </DialogTitle>
        <Box sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'flex-start', gap: 2, px: 3, py: 1 }}>
          <TextField
            label="Reconciliation date"
            type="date"
            size="small"
            value={date}
            onChange={(event) => changeDate(event.target.value)}
            InputLabelProps={{ shrink: true }}
            disabled={approachesBusy}
            helperText="Uses the full day in the location’s time."
          />
          {templatePicker && <ReconciliationTemplatePicker picker={templatePicker} disabled={approachesBusy} />}
          {/* The Lanes tab adds its own inputs here, so both tabs share one top row. */}
          <Box ref={setLaneControls} sx={{ display: lanesEnabled && tab === 'lanes' ? 'contents' : 'none' }} />
          <LoadingButton
            variant="contained"
            startIcon={<PlayArrowIcon />}
            loading={comparing}
            loadingPosition="start"
            disabled={comparing}
            onClick={compare}
            sx={{ height: 40, ml: 'auto' }}
          >
            Compare
          </LoadingButton>
        </Box>
        {lanesEnabled && (
          <Tabs
            value={tab}
            onChange={(_, value) => setTab(value)}
            aria-label="Reconciliation"
            sx={{ mx: 3, borderBottom: 1, borderColor: 'divider' }}
          >
            <Tab
              label="Approaches"
              value="approaches"
              id="reconcile-approaches-tab"
              aria-controls="reconcile-approaches-panel"
            />
            <Tab
              label={<LanesTabLabel status={laneStatus} />}
              aria-label="Lanes"
              title={laneStatusText(laneStatus)}
              value="lanes"
              disabled={laneStatus.running && tab !== 'lanes'}
              id="reconcile-lanes-tab"
              aria-controls="reconcile-lanes-panel"
            />
          </Tabs>
        )}
        <Box
          role={lanesEnabled ? 'tabpanel' : undefined}
          hidden={lanesEnabled && tab !== 'approaches'}
          sx={tabPanel}
          id="reconcile-approaches-panel"
          aria-labelledby={
            lanesEnabled ? 'reconcile-approaches-tab' : undefined
          }
        >
          <DialogContent>
            {approachReport}
          </DialogContent>
          <DialogActions>
            <Button disabled={approachesBusy} onClick={close}>
              Close
            </Button>
          </DialogActions>
        </Box>
        {lanesEnabled && (
          <Box
            role="tabpanel"
            hidden={tab !== 'lanes'}
            sx={tabPanel}
            id="reconcile-lanes-panel"
            aria-labelledby="reconcile-lanes-tab"
          >
            <LaneDialog
              devices={devices}
              date={date}
              run={laneRun}
              referenceApproaches={templatePicker?.reference.data}
              referenceName={templatePicker?.template?.primaryName}
              referenceLoading={templatePicker?.reference.isLoading}
              onClose={close}
              closeDisabled={approachesBusy}
              onStatusChange={setLaneStatus}
              controlsContainer={laneControls}
            />
          </Box>
        )}
      </Dialog>
    </>
  )
}

function laneStatusText({ running, failed, findings }: LaneStatus) {
  if (running) return 'Comparing lanes…'
  if (failed) return 'The lane comparison failed. Open for details.'
  if (findings === undefined) return undefined
  if (findings === 0) return 'Nothing to check'
  return `${findings} ${findings === 1 ? 'item' : 'items'} to check`
}

function LanesTabLabel({ status: { running, failed, findings } }: { status: LaneStatus }) {
  return (
    <Box component="span" sx={{ display: 'flex', alignItems: 'center', gap: 1, height: 20 }}>
      Lanes
      {running ? (
        <CircularProgress size={14} color="inherit" aria-hidden />
      ) : failed ? (
        <WarningAmberIcon fontSize="small" color="warning" />
      ) : findings === 0 ? (
        <CheckCircleOutlineIcon fontSize="small" color="success" />
      ) : findings ? (
        <Chip component="span" size="small" variant="outlined" color="warning" label={findings} sx={{ height: 20 }} />
      ) : null}
    </Box>
  )
}
