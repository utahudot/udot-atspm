import { Box, Typography } from '@mui/material'
import type { ReactNode } from 'react'

// Matches the height of one line of item checkboxes, so a row stays aligned
// with its title and actions when the items wrap.
const lineHeight = 39

/** One type of found item: its name, the items, and what to do with them. */
export default function FoundItemsRow({
  title,
  actions,
  children,
}: {
  title: string
  actions: ReactNode
  children: ReactNode
}) {
  return (
    <Box
      role="group"
      aria-label={title}
      sx={{ display: 'flex', flexWrap: 'wrap', columnGap: 2 }}
    >
      <Typography
        variant="subtitle1"
        sx={{ width: 160, lineHeight: `${lineHeight}px` }}
      >
        {title}
      </Typography>
      <Box
        sx={{
          flex: '1 1 240px',
          minHeight: lineHeight,
          display: 'flex',
          flexDirection: 'column',
          alignItems: 'flex-start',
          justifyContent: 'center',
        }}
      >
        {children}
      </Box>
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, height: lineHeight }}>
        {actions}
      </Box>
    </Box>
  )
}
