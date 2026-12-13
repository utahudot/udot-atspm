import SyncIcon from '@mui/icons-material/Sync'
import { LoadingButton } from '@mui/lab'
import {
  Box,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Tab,
  Tabs,
  TextField,
} from '@mui/material'
import { ReactNode, useEffect, useState } from 'react'
import { LaneDialog } from './LaneDialog'
import { LaneDeviceCapability } from './laneDecoders'
import ReconciliationTemplatePicker, { type useReconciliationTemplate } from './ReconciliationTemplatePicker'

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
  const lanesEnabled = devices.some((device) => device.laneDecoders.length > 0)
  const [open, setOpen] = useState(false)
  const [tab, setTab] = useState('approaches')
  const [lanesVisited, setLanesVisited] = useState(false)
  const [lanesBusy, setLanesBusy] = useState(false)
  const busy = approachesBusy || lanesBusy
  useEffect(() => {
    if (wizardReviewOpen) setTab('approaches')
  }, [wizardReviewOpen])

  const close = () => {
    if (busy) return
    setOpen(false)
    onCloseWizardReview?.()
  }
  const dateField = (
    <TextField
      label="Reconciliation date"
      type="date"
      size="small"
      value={date}
      onChange={(event) => onDateChange(event.target.value)}
      InputLabelProps={{ shrink: true }}
      disabled={busy}
      helperText="Uses the full day in the location’s time."
    />
  )
  const reconciliationInputs = (
    <Box sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'flex-start', gap: 2 }}>
      {dateField}
      {templatePicker && <ReconciliationTemplatePicker picker={templatePicker} disabled={busy} />}
    </Box>
  )
  return (
    <>
      {!lanesEnabled && !wizardReviewOpen && reconciliationInputs}
      <LoadingButton
        startIcon={<SyncIcon />}
        loading={approachesBusy || capabilitiesLoading}
        loadingPosition="start"
        variant="outlined"
        onClick={() => {
          if (lanesEnabled) {
            setOpen(true)
            if (approachReport != null) return
          }
          void onReconcileApproaches()
        }}
      >
        Reconcile Approaches
      </LoadingButton>
      {(lanesEnabled || wizardReviewOpen) && (
        <Dialog
          open={open || wizardReviewOpen}
          keepMounted
          disableEscapeKeyDown={busy}
          onClose={close}
          fullWidth
          maxWidth="xl"
          aria-labelledby="reconcile-dialog-title"
        >
          <DialogTitle id="reconcile-dialog-title">
            {lanesEnabled
              ? 'Reconcile Approaches and Lanes'
              : 'Reconcile Approaches'}
          </DialogTitle>
          <Box sx={{ px: 3, pt: 1, pb: 1 }}>{reconciliationInputs}</Box>
          {lanesEnabled && (
            <Tabs
              value={tab}
              onChange={(_, value) => {
                setTab(value)
                if (value === 'lanes') setLanesVisited(true)
              }}
              aria-label="Reconciliation"
            >
              <Tab
                label="Approaches"
                value="approaches"
                id="reconcile-approaches-tab"
                aria-controls="reconcile-approaches-panel"
              />
              <Tab
                label="Lanes"
                value="lanes"
                id="reconcile-lanes-tab"
                aria-controls="reconcile-lanes-panel"
              />
            </Tabs>
          )}
          <Box
            role={lanesEnabled ? 'tabpanel' : undefined}
            hidden={lanesEnabled && tab !== 'approaches'}
            id="reconcile-approaches-panel"
            aria-labelledby={
              lanesEnabled ? 'reconcile-approaches-tab' : undefined
            }
          >
            <DialogContent>
              <LoadingButton
                loading={approachesBusy}
                disabled={busy}
                onClick={() => void onReconcileApproaches()}
              >
                Compare approaches
              </LoadingButton>
              {approachReport}
            </DialogContent>
            <DialogActions>
              <Button disabled={busy} onClick={close}>
                Close
              </Button>
            </DialogActions>
          </Box>
          {lanesEnabled && lanesVisited && (
            <Box
              role="tabpanel"
              hidden={tab !== 'lanes'}
              id="reconcile-lanes-panel"
              aria-labelledby="reconcile-lanes-tab"
            >
              <LaneDialog
                devices={devices}
                date={date}
                templateId={templatePicker?.template?.id}
                referenceApproaches={templatePicker?.reference.data}
                referenceName={templatePicker?.template?.primaryName}
                referenceLoading={templatePicker?.reference.isLoading}
                onClose={close}
                onBusyChange={setLanesBusy}
              />
            </Box>
          )}
        </Dialog>
      )}
    </>
  )
}
