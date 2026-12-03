import { SettingRowState } from '@/features/systemSettings/types'
import {
  formatChoice,
  getSettingLabel,
  parseSettingDate,
  SEARCHABLE_CHOICE_COUNT,
} from '@/features/systemSettings/utils/systemSettingUtils'
import {
  Autocomplete,
  Box,
  InputAdornment,
  MenuItem,
  Switch,
  TextField,
  Typography,
} from '@mui/material'
import { DatePicker } from '@mui/x-date-pickers/DatePicker'
import { format, isValid } from 'date-fns'
import { useEffect, useRef, useState } from 'react'

export const inputIdFor = (key: string) =>
  `system-setting-${key.replace(/[^A-Za-z0-9]/g, '-')}`

/** The gap MUI leaves above a small input's helper text; the switch's message uses it too. */
export const HELPER_TEXT_GAP = '4px'

/**
 * An input's message hangs just below it, outside the layout, so the input
 * stays in the middle of its row and nothing moves when a message appears. A
 * row that moves while the mouse is down loses the click. The row keeps room
 * for the message.
 */
const HANGING_MESSAGE_SX = {
  '& .MuiFormHelperText-root': {
    position: 'absolute',
    top: '100%',
    left: 0,
    right: 0,
  },
} as const

/** How wide the time zone list opens, so the longest names fit on one line. */
const CHOICE_LIST_WIDTH = 340

type DateInputProps = {
  draft: string
  inputId: string
  ariaLabel: string
  describedBy: string | undefined
  error: string | null
  disabled: boolean
  onChange: (value: string) => void
  onBlur: () => void
}

/** A date field that keeps a half-typed date, sending a blank value until the date is whole. */
const DateInput = ({
  draft,
  inputId,
  ariaLabel,
  describedBy,
  error,
  disabled,
  onChange,
  onBlur,
}: DateInputProps) => {
  const [value, setValue] = useState<Date | null>(() => parseSettingDate(draft))
  // What this field last sent. Any other value came from outside, such as Cancel.
  const lastSent = useRef(draft)

  // Follows a value from outside, but leaves a half-typed date alone.
  useEffect(() => {
    if (draft === lastSent.current) return
    lastSent.current = draft
    setValue(parseSettingDate(draft))
  }, [draft])

  return (
    <DatePicker
      value={value}
      disabled={disabled}
      onChange={(date: Date | null) => {
        const next = date && isValid(date) ? format(date, 'yyyy-MM-dd') : ''
        lastSent.current = next
        setValue(date)
        onChange(next)
      }}
      slotProps={{
        textField: {
          id: inputId,
          size: 'small',
          fullWidth: true,
          error: !!error,
          helperText: error,
          onBlur,
          sx: HANGING_MESSAGE_SX,
          inputProps: {
            'aria-label': ariaLabel,
            'aria-describedby': describedBy,
          },
        },
      }}
    />
  )
}

type SettingInputProps = {
  row: SettingRowState
  descriptionId: string | null
  disabled: boolean
  onChange: (key: string, value: string) => void
  onBlur: (key: string) => void
}

/** The input that sets one setting: a switch, a date, a dropdown or a text box, by the setting's kind. */
export const SettingInput = ({
  row,
  descriptionId,
  disabled,
  onChange,
  onBlur,
}: SettingInputProps) => {
  const { setting, kind, draft, error } = row
  const ariaLabel = getSettingLabel(setting)
  const inputId = inputIdFor(setting.key)
  const describedBy =
    [descriptionId, error ? `${inputId}-helper-text` : null]
      .filter(Boolean)
      .join(' ') || undefined
  const change = (value: string) => onChange(setting.key, value)
  const blur = () => onBlur(setting.key)

  switch (kind) {
    case 'boolean': {
      const isOn = draft === 'true'
      // Off and On on either side of the switch, the current one darker. Clicking either sets it.
      const sideLabel = (text: string, value: boolean) => {
        const isCurrent = isOn === value
        // Clicking the word already chosen changes nothing, so it does nothing.
        const canClick = !disabled && !isCurrent
        return (
          <Typography
            aria-hidden
            variant="body2"
            onClick={canClick ? () => change(String(value)) : undefined}
            sx={{
              cursor: canClick ? 'pointer' : 'default',
              userSelect: 'none',
              fontWeight: isCurrent ? 600 : 400,
              color: disabled
                ? 'text.disabled'
                : isCurrent
                  ? 'text.primary'
                  : 'text.secondary',
            }}
          >
            {text}
          </Typography>
        )
      }
      return (
        // The switch sits at the right of its column.
        <Box
          sx={{
            position: 'relative',
            display: 'flex',
            justifyContent: 'flex-end',
          }}
        >
          <Box sx={{ display: 'flex', alignItems: 'center' }}>
            {sideLabel('Off', false)}
            <Switch
              checked={isOn}
              disabled={disabled}
              onChange={(event) =>
                change(event.target.checked ? 'true' : 'false')
              }
              inputProps={{
                'aria-label': ariaLabel,
                'aria-describedby': describedBy,
              }}
            />
            {sideLabel('On', true)}
          </Box>
          {/* A switch has no helper text of its own, so a refused save hangs below it here, like the other inputs' messages, and no wider than its column. */}
          {error && (
            <Typography
              id={`${inputId}-helper-text`}
              variant="caption"
              color="error"
              sx={{
                position: 'absolute',
                top: '100%',
                left: 0,
                right: 0,
                mt: HELPER_TEXT_GAP,
                textAlign: 'right',
              }}
            >
              {error}
            </Typography>
          )}
        </Box>
      )
    }
    case 'date':
      return (
        <DateInput
          draft={draft}
          inputId={inputId}
          ariaLabel={ariaLabel}
          describedBy={describedBy}
          error={error}
          disabled={disabled}
          onChange={change}
          onBlur={blur}
        />
      )
    default:
      if (setting.allowedValues) {
        // Keep a stored value that isn't on the list visible, so it can stay chosen or its error makes sense.
        const options = setting.allowedValues.includes(draft)
          ? setting.allowedValues
          : [...setting.allowedValues, draft]
        if (options.length > SEARCHABLE_CHOICE_COUNT) {
          return (
            <Autocomplete
              id={inputId}
              size="small"
              fullWidth
              disableClearable
              options={options}
              value={draft}
              disabled={disabled}
              getOptionLabel={(option) => formatChoice(setting, option)}
              // Wider than the field and lined up with its right edge, so long names fit on one line.
              slotProps={{
                popper: {
                  placement: 'bottom-end',
                  style: {
                    width: `min(${CHOICE_LIST_WIDTH}px, calc(100vw - 32px))`,
                  },
                },
              }}
              // A name too long for the field ends in an ellipsis instead of being cut off.
              sx={{ '& .MuiAutocomplete-input': { textOverflow: 'ellipsis' } }}
              onChange={(_, value) => change(value)}
              onBlur={blur}
              renderInput={(params) => (
                <TextField
                  {...params}
                  error={!!error}
                  helperText={error}
                  sx={HANGING_MESSAGE_SX}
                  inputProps={{
                    ...params.inputProps,
                    'aria-label': ariaLabel,
                    'aria-describedby': describedBy,
                  }}
                />
              )}
            />
          )
        }
        // No id: MUI would label the dropdown with its own selected text instead of the aria-label.
        return (
          <TextField
            select
            size="small"
            fullWidth
            value={draft}
            disabled={disabled}
            onChange={(event) => change(event.target.value)}
            onBlur={blur}
            error={!!error}
            helperText={error}
            FormHelperTextProps={{ id: `${inputId}-helper-text` }}
            sx={HANGING_MESSAGE_SX}
            inputProps={{
              'aria-label': ariaLabel,
              'aria-describedby': describedBy,
            }}
          >
            {options.map((option) => (
              <MenuItem key={option} value={option}>
                {formatChoice(setting, option)}
              </MenuItem>
            ))}
          </TextField>
        )
      }
      return (
        <TextField
          id={inputId}
          size="small"
          fullWidth
          value={draft}
          disabled={disabled}
          onChange={(event) => change(event.target.value)}
          onBlur={blur}
          error={!!error}
          helperText={error}
          sx={HANGING_MESSAGE_SX}
          InputProps={
            kind === 'percent'
              ? {
                  endAdornment: (
                    <InputAdornment position="end">%</InputAdornment>
                  ),
                }
              : undefined
          }
          inputProps={{
            'aria-label': ariaLabel,
            'aria-describedby': describedBy,
            inputMode:
              kind === 'integer'
                ? 'numeric'
                : kind === 'decimal' || kind === 'percent'
                  ? 'decimal'
                  : 'text',
          }}
        />
      )
  }
}

/** How wide inputs are: wide enough for every message to fit on the line kept under them. */
const INPUT_WIDTH = 260

/**
 * How wide a switch's column is: wider than the switch, so a refused save's
 * message fits under it on one line instead of running over the description.
 */
const SWITCH_WIDTH = 180

/** How wide an input is: a switch its own width, and every other input the same, so a category's inputs line up. */
export const getInputWidth = ({ kind }: SettingRowState) =>
  kind === 'boolean' ? SWITCH_WIDTH : INPUT_WIDTH
