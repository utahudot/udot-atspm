import { OVERRIDES_APPLY_NOTE } from '@/features/systemSettings/utils/saveMessage'
import {
  itemLabel,
  itemRows,
  SettingGroupItem,
} from '@/features/systemSettings/utils/settingGroups'
import {
  formatHourWindow,
  formatSettingValue,
  toHour,
} from '@/features/systemSettings/utils/systemSettingUtils'
import {
  Box,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Typography,
} from '@mui/material'
import { Fragment } from 'react'

/** What saving will do to an item, as the confirmation lists it. */
const describeChange = (item: SettingGroupItem) => {
  const rows = itemRows(item)
  if (!rows.some((row) => row.isOverriding)) return 'Remove override'
  if (item.type === 'single') {
    const { draft, kind, setting } = item.row
    return `Override: ${formatSettingValue(draft, kind, setting)}`
  }
  return `Override: ${formatHourWindow(
    toHour(item.start.draft),
    toHour(item.end.draft),
    item.endsNextDay
  )}`
}

type ConfirmSaveDialogProps = {
  open: boolean
  /** The settings and windows with unsaved changes. */
  items: SettingGroupItem[]
  onClose: () => void
  onSave: () => void
}

/**
 * Lists every change before it is saved. Every save comes through here, since
 * an override starts at a value the server lists, which may not be the value
 * the job runs on, so nothing is stored without a look at it.
 */
const ConfirmSaveDialog = ({
  open,
  items,
  onClose,
  onSave,
}: ConfirmSaveDialogProps) => (
  <Dialog
    open={open}
    onClose={onClose}
    aria-labelledby="system-settings-confirm-title"
    maxWidth="sm"
    fullWidth
  >
    <DialogTitle id="system-settings-confirm-title">
      Save these changes?
    </DialogTitle>
    <DialogContent>
      <Box
        sx={{
          display: 'grid',
          gridTemplateColumns: 'minmax(0, max-content) minmax(0, 1fr)',
          columnGap: 3,
          rowGap: 1,
        }}
      >
        {items.map((item) => (
          <Fragment key={itemRows(item)[0].setting.key}>
            <Typography variant="body2" fontWeight={600}>
              {itemLabel(item)}
            </Typography>
            <Typography variant="body2" sx={{ overflowWrap: 'anywhere' }}>
              {describeChange(item)}
            </Typography>
          </Fragment>
        ))}
      </Box>
      <Typography variant="body2" color="text.secondary" sx={{ mt: 2 }}>
        {OVERRIDES_APPLY_NOTE}
      </Typography>
    </DialogContent>
    <DialogActions>
      <Button onClick={onClose}>Cancel</Button>
      <Button variant="contained" onClick={onSave}>
        Save
      </Button>
    </DialogActions>
  </Dialog>
)

export default ConfirmSaveDialog
