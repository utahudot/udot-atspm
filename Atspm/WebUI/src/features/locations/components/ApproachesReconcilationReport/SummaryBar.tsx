import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline'
import RemoveCircleOutlineIcon from '@mui/icons-material/RemoveCircleOutline'
import WarningAmberIcon from '@mui/icons-material/WarningAmber'
import { Box, Typography } from '@mui/material'

const icons = {
  Matched: <CheckCircleOutlineIcon fontSize="small" color="success" />,
  NoData: <RemoveCircleOutlineIcon fontSize="small" color="disabled" />,
  Discrepancies: <WarningAmberIcon fontSize="small" color="warning" />,
} as const

export interface SummaryItem {
  label: string
  status: keyof typeof icons
  text: string
}

/** One line of totals at the top of a reconciliation report. */
export default function SummaryBar({
  label,
  items,
}: {
  label: string
  items: SummaryItem[]
}) {
  return (
    <Box
      component="ul"
      aria-label={label}
      sx={{
        display: 'flex',
        flexWrap: 'wrap',
        justifyContent: 'space-around',
        columnGap: 2,
        m: 0,
        px: 2,
        py: 0.5,
        listStyle: 'none',
        bgcolor: '#eceef2',
        borderRadius: 1,
      }}
    >
      {items.map((item) => (
        <Box
          component="li"
          key={item.label}
          sx={{ display: 'flex', alignItems: 'center', gap: 1, py: 0.5 }}
        >
          {icons[item.status]}
          <Typography component="span" variant="body2" fontWeight={500}>
            {item.label}
          </Typography>
          <Typography component="span" variant="body2" color="text.secondary">
            {item.text}
          </Typography>
        </Box>
      ))}
    </Box>
  )
}
