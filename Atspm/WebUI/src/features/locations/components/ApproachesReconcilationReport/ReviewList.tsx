import WarningAmberIcon from '@mui/icons-material/WarningAmber'
import { Box, Paper } from '@mui/material'
import type { ReactNode } from 'react'

// Centers the first line of text on a small button beside it.
const firstLine = '5.5px'

/** A section's findings in one outline. */
export function ReviewList({ label, children }: { label: string; children: ReactNode }) {
  return (
    <Paper
      variant="outlined"
      component="ul"
      aria-label={label}
      sx={{ m: 0, px: 2, py: 1, listStyle: 'none', bgcolor: 'grey.50' }}
    >
      {children}
    </Paper>
  )
}

/** One finding, with its buttons on the right. */
export function ReviewRow({
  warning = false,
  actions,
  children,
}: {
  warning?: boolean
  actions?: ReactNode
  children: ReactNode
}) {
  return (
    <Box
      component="li"
      sx={{ display: 'flex', alignItems: 'flex-start', gap: 1.5, py: 0.5 }}
    >
      {warning && (
        <WarningAmberIcon fontSize="small" color="warning" sx={{ mt: firstLine }} />
      )}
      <Box sx={{ flex: 1, minWidth: 0, py: firstLine }}>{children}</Box>
      {actions && (
        <Box sx={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-end', flexShrink: 0, maxWidth: '45%', gap: 1 }}>
          {actions}
        </Box>
      )}
    </Box>
  )
}
