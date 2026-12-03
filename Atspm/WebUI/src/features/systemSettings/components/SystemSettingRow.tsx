import { accentText } from '@/features/systemSettings/components/accentText'
import { HourWindowInput } from '@/features/systemSettings/components/HourWindowInput'
import {
  getInputWidth,
  HELPER_TEXT_GAP,
  inputIdFor,
  SettingInput,
} from '@/features/systemSettings/components/SettingInput'
import { SettingRowState } from '@/features/systemSettings/types'
import { getSettingLabel } from '@/features/systemSettings/utils/systemSettingUtils'
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutline'
import {
  alpha,
  Box,
  Button,
  IconButton,
  Theme,
  Tooltip,
  Typography,
} from '@mui/material'
import { ReactNode } from 'react'

/** The small trash can button with a little room on each side. */
const TRASH_COLUMN_WIDTH = 46

/** The name the settings panel goes by in container queries, so rows can follow its width. */
export const SETTINGS_PANEL_CONTAINER = 'system-settings-panel'

/**
 * Below this panel width a row stacks: the text takes the full width and the
 * input goes under it. The text would otherwise squeeze into a narrow column
 * beside a 260px input.
 */
const STACK_BELOW_WIDTH = 720

/** Styles for a row while the panel is narrow enough to stack it. */
const STACKED = `@container ${SETTINGS_PANEL_CONTAINER} (max-width: ${STACK_BELOW_WIDTH}px)`

/** The room a message needs under its input: the gap above it and one line of caption text. */
const messageLineHeight = (theme: Theme) => {
  const { fontSize, lineHeight } = theme.typography.caption
  // A theme can give the size as a number of pixels; CSS needs the unit.
  const size = typeof fontSize === 'number' ? `${fontSize}px` : fontSize
  // A plain number scales the font size; a length is the line's height already.
  const line =
    typeof lineHeight === 'number' || /^[\d.]+$/.test(String(lineHeight))
      ? `${size} * ${lineHeight}`
      : String(lineHeight)
  return `calc(${HELPER_TEXT_GAP} + ${line})`
}

/** The id of a setting's row, so the page can scroll to it. */
export const rowIdFor = (key: string) => `${inputIdFor(key)}-row`

type RowActions = {
  disabled: boolean
  onOverride: (rows: SettingRowState[]) => void
  onRemove: (rows: SettingRowState[]) => void
}

/** A small rounded label beside a setting's name. */
const StatusBadge = ({
  label,
  color,
}: {
  label: string
  color: 'primary' | 'warning'
}) => (
  <Box
    component="span"
    sx={(theme) => ({
      display: 'inline-flex',
      alignItems: 'center',
      height: 20,
      px: 1,
      borderRadius: '10px',
      fontSize: '0.75rem',
      fontWeight: 600,
      whiteSpace: 'nowrap',
      color: accentText(theme, color),
      backgroundColor: alpha(theme.palette[color].main, 0.12),
    })}
  >
    {label}
  </Box>
)

type RowLayoutProps = RowActions & {
  label: string
  description: string | null
  descriptionId: string | null
  rows: SettingRowState[]
  input: ReactNode
  /** How wide the input is; no wider than the row on narrow screens. */
  inputWidth: number
  /** More space above and below, for rows with taller inputs such as sliders. */
  spacious?: boolean
  /** The input's message hangs below it, so the row keeps room for one. */
  hasMessageLine?: boolean
}

/**
 * One setting: its name and what it does on the left. Then an Override
 * button, or the input while it is overridden. Last, in a column of its own,
 * a trash can that removes the override.
 */
const RowLayout = ({
  label,
  description,
  descriptionId,
  rows,
  input,
  inputWidth,
  spacious = false,
  hasMessageLine = false,
  disabled,
  onOverride,
  onRemove,
}: RowLayoutProps) => {
  const isOverriding = rows.some((row) => row.isOverriding)
  const isDirty = rows.some((row) => row.isDirty)
  // While not overridden there is no input to show an error under, so a refused removal shows here.
  const removalError = isOverriding
    ? null
    : (rows.find((row) => row.error)?.error ?? null)

  const rowPadding = spacious && isOverriding ? 2.5 : 2
  const keepsMessageLine = hasMessageLine && isOverriding
  const removalErrorId = `${rowIdFor(rows[0].setting.key)}-removal-error`

  return (
    <Box
      id={rowIdFor(rows[0].setting.key)}
      sx={{
        // The name and description, then the input or Override button, then a column of its own for the trash can.
        display: 'grid',
        gridTemplateColumns: `minmax(0, 1fr) auto ${TRASH_COLUMN_WIDTH}px`,
        alignItems: 'start',
        columnGap: 2,
        rowGap: 1.5,
        py: rowPadding,
        // Nothing on the right, so the trash can's cell meets the panel's edge.
        pl: 2,
        scrollMarginTop: 96,
        [STACKED]: {
          gridTemplateColumns: `minmax(0, 1fr) ${TRASH_COLUMN_WIDTH}px`,
        },
      }}
    >
      <Box
        sx={{
          minWidth: 0,
          // Stacked, the text spans the whole row, so it keeps a margin from the edge.
          [STACKED]: { gridColumn: '1 / -1', pr: 2 },
        }}
      >
        <Box
          sx={{
            display: 'flex',
            alignItems: 'center',
            flexWrap: 'wrap',
            columnGap: 1,
            rowGap: 0.5,
          }}
        >
          <Typography fontWeight={600}>{label}</Typography>
          {isOverriding && <StatusBadge label="Overridden" color="primary" />}
          {isDirty && <StatusBadge label="Unsaved" color="warning" />}
        </Box>
        {description && (
          <Typography
            id={descriptionId ?? undefined}
            variant="body2"
            color="text.secondary"
            // Short lines are easier to read than ones running across the panel.
            sx={{ mt: 0.25, fontSize: '0.8125rem', maxWidth: 600 }}
          >
            {description}
          </Typography>
        )}
      </Box>

      <Box
        sx={(theme) => ({
          display: 'flex',
          flexDirection: 'column',
          alignItems: 'flex-end',
          // The Override button or input sits in the middle of the row's height.
          alignSelf: 'center',
          gap: 0.5,
          minWidth: 0,
          // Room under the input for its message, and the same above so the input stays in the middle.
          py: keepsMessageLine
            ? `max(0px, calc(${messageLineHeight(theme)} - ${theme.spacing(rowPadding)}))`
            : 0,
        })}
      >
        {isOverriding ? (
          <Box
            sx={{
              width: inputWidth,
              maxWidth: '100%',
            }}
          >
            {input}
          </Box>
        ) : (
          <Button
            variant="outlined"
            size="small"
            onClick={() => onOverride(rows)}
            disabled={disabled}
            aria-label={`Override ${label}`}
            // Read out with the button, so a screen reader hears why a removal was refused.
            aria-describedby={removalError ? removalErrorId : undefined}
            sx={{ py: 0, textTransform: 'none' }}
          >
            Override
          </Button>
        )}
        {removalError && (
          <Typography
            id={removalErrorId}
            variant="caption"
            color="error"
            sx={{ textAlign: 'right' }}
          >
            {removalError}
          </Typography>
        )}
      </Box>

      {/* Every row has this cell, running its full height, whether or not there is a trash can in it. */}
      <Box
        sx={(theme) => ({
          alignSelf: 'stretch',
          display: 'flex',
          justifyContent: 'center',
          alignItems: 'center',
          my: -rowPadding,
          py: rowPadding,
          borderLeft: `1px solid ${theme.palette.divider}`,
          // Stacked, the cell sits beside the input only, so a line there wouldn't reach the dividers.
          [STACKED]: {
            my: 0,
            py: 0,
            borderLeft: 'none',
          },
        })}
      >
        {isOverriding && (
          <Tooltip title="Remove override" describeChild>
            {/* A disabled button gets no hover, so the tooltip listens on this wrapper. */}
            <span>
              <IconButton
                size="small"
                color="error"
                onClick={() => onRemove(rows)}
                disabled={disabled}
                aria-label={`Remove override for ${label}`}
              >
                <DeleteOutlineIcon fontSize="small" />
              </IconButton>
            </span>
          </Tooltip>
        )}
      </Box>
    </Box>
  )
}

type SystemSettingRowProps = RowActions & {
  row: SettingRowState
  onChange: (key: string, value: string) => void
  /** Called when the input loses focus, so its error can show. */
  onBlur: (key: string) => void
}

/** A setting that can be overridden on its own. */
const SystemSettingRow = ({
  row,
  onChange,
  onBlur,
  ...actions
}: SystemSettingRowProps) => {
  const descriptionId = row.setting.description
    ? `${inputIdFor(row.setting.key)}-description`
    : null

  return (
    <RowLayout
      {...actions}
      label={getSettingLabel(row.setting)}
      description={row.setting.description}
      descriptionId={descriptionId}
      rows={[row]}
      input={
        <SettingInput
          row={row}
          descriptionId={descriptionId}
          disabled={actions.disabled}
          onChange={onChange}
          onBlur={onBlur}
        />
      }
      inputWidth={getInputWidth(row)}
      hasMessageLine
    />
  )
}

type SystemSettingWindowRowProps = RowActions & {
  label: string
  /** What the window is for, shown under the label. */
  description: string
  start: SettingRowState
  end: SettingRowState
  /** The window starts the day before the scan date and ends on the scan date. */
  endsNextDay: boolean
  /** The window's error: a bad hour, or an end before the start. */
  error: string | null
  onChange: (key: string, value: string) => void
}

/** A scan window's start and end hours, overridden together with one slider. */
export const SystemSettingWindowRow = ({
  label,
  description,
  start,
  end,
  endsNextDay,
  error,
  onChange,
  ...actions
}: SystemSettingWindowRowProps) => {
  const descriptionId = `${inputIdFor(start.setting.key)}-description`

  return (
    <RowLayout
      {...actions}
      label={label}
      description={description}
      descriptionId={descriptionId}
      rows={[start, end]}
      input={
        <HourWindowInput
          label={label}
          start={start}
          end={end}
          endsNextDay={endsNextDay}
          descriptionId={descriptionId}
          error={error}
          disabled={actions.disabled}
          onChange={onChange}
        />
      }
      inputWidth={300}
      spacious
    />
  )
}

export default SystemSettingRow
