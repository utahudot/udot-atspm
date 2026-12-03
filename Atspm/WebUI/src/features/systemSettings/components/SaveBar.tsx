import { alpha, Box, Button, Typography } from '@mui/material'

type SaveBarProps = {
  /** How many settings and windows have unsaved changes. */
  changeCount: number
  isSaving: boolean
  onCancel: () => void
  onSave: () => void
}

/** The bar at the foot of the panel while there are unsaved changes. It stays at the bottom of the window as the page scrolls. */
const SaveBar = ({ changeCount, isSaving, onCancel, onSave }: SaveBarProps) => {
  const isDisabled = changeCount === 0 || isSaving

  return (
    <Box
      sx={(theme) => {
        // The same light blue as the panel's header, with a line above to match the one under it.
        const tint = alpha(theme.palette.primary.main, 0.05)
        return {
          position: 'sticky',
          bottom: 0,
          zIndex: 1,
          display: 'flex',
          alignItems: 'center',
          flexWrap: 'wrap',
          gap: 1,
          px: 2,
          py: 1.25,
          // The tint over solid paper, so rows don't show through as they scroll under.
          bgcolor: 'background.paper',
          backgroundImage: `linear-gradient(${tint}, ${tint})`,
          borderTop: '1px solid',
          borderColor: 'divider',
        }
      }}
    >
      <Typography variant="body2" sx={{ mr: 'auto', fontWeight: 600 }}>
        {changeCount} unsaved {changeCount === 1 ? 'change' : 'changes'}
      </Typography>
      <Button variant="outlined" onClick={onCancel} disabled={isDisabled}>
        Cancel
      </Button>
      <Button variant="contained" onClick={onSave} disabled={isDisabled}>
        {isSaving ? 'Saving…' : 'Save'}
      </Button>
    </Box>
  )
}

export default SaveBar
