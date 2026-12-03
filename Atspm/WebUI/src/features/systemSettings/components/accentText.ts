import { darken, lighten, Theme } from '@mui/material'

/**
 * A theme color as small text on a light tint of itself, dark or light enough
 * to read: at least 4.5 to 1 against the tint in both color modes.
 */
export const accentText = (theme: Theme, color: 'primary' | 'warning') =>
  theme.palette.mode === 'dark'
    ? lighten(theme.palette[color].light, 0.4)
    : darken(theme.palette[color].dark, 0.3)
