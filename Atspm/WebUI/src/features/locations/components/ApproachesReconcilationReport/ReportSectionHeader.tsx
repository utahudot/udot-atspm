import { Box, Typography } from '@mui/material'
import type { ReactNode } from 'react'

/** The heading every report section starts with, with actions for the whole section. */
export default function ReportSectionHeader({
  title,
  description,
  actions,
}: {
  title: string
  description: string
  actions?: ReactNode
}) {
  return (
    <Box
      sx={{
        display: 'flex',
        flexWrap: 'wrap',
        alignItems: 'flex-start',
        justifyContent: 'space-between',
        gap: 1,
        mt: 3,
        mb: 1.5,
      }}
    >
      <Box>
        <Typography variant="h4" fontWeight="bold" sx={{ mb: 0.5 }}>
          {title}
        </Typography>
        <Typography variant="body2" color="text.secondary">
          {description}
        </Typography>
      </Box>
      {actions}
    </Box>
  )
}
