import { inputIdFor } from '@/features/systemSettings/components/SettingInput'
import { SettingRowState } from '@/features/systemSettings/types'
import {
  formatHour,
  formatHourWindow,
  toHour,
} from '@/features/systemSettings/utils/systemSettingUtils'
import { Box, Slider, Typography } from '@mui/material'

const HOURS_PER_DAY = 24
const LAST_HOUR = HOURS_PER_DAY - 1

const clamp = (value: number, min: number, max: number) =>
  Math.min(Math.max(value, min), max)

const toMarks = (hours: number[]) =>
  hours.map((hour) => ({ value: hour, label: formatHour(hour) }))

const SAME_DAY_MARKS = toMarks([0, 6, 12, 18])
const NEXT_DAY_MARKS = toMarks([0, 12, HOURS_PER_DAY, HOURS_PER_DAY + 12])

/** The last hour on a two-day slider: 11 PM on the scan date. */
const TWO_DAY_MAX = HOURS_PER_DAY + LAST_HOUR
/** Where midnight before the scan date sits along a two-day slider. */
const MIDNIGHT_PERCENT = (HOURS_PER_DAY / TWO_DAY_MAX) * 100
const DAY_NAME_HEIGHT = 20
/** The slider's bar with the space MUI leaves above and below it. */
const SLIDER_BAR_HEIGHT = 30

/**
 * A note when only one of a window's hours is overridden: saved outside this
 * page, or one of the window's two saves was refused and the other kept.
 */
const describeOneHourOverride = (
  start: SettingRowState,
  end: SettingRowState
) => {
  if (start.isOverriding === end.isOverriding) return null
  return start.isOverriding
    ? 'Only the start hour is overridden.'
    : 'Only the end hour is overridden.'
}

type HourWindowInputProps = {
  /** The window's name, such as AM, which names the slider's two thumbs. */
  label: string
  start: SettingRowState
  end: SettingRowState
  /** The window starts the day before the scan date and ends on the scan date. */
  endsNextDay: boolean
  descriptionId: string
  /** The window's error: a bad hour, or an end before the start. */
  error: string | null
  disabled: boolean
  onChange: (key: string, value: string) => void
}

/**
 * The start and end hours of a scan window, set with one slider. A window that
 * ends the next day uses a two-day slider: the start on the first day, the end on the second.
 */
export const HourWindowInput = ({
  label,
  start,
  end,
  endsNextDay,
  descriptionId,
  error,
  disabled,
  onChange,
}: HourWindowInputProps) => {
  const startHour = toHour(start.draft)
  const endHour = toHour(end.draft)
  // On a two-day slider the end is on the second day, 24 hours along.
  const endOffset = endsNextDay ? HOURS_PER_DAY : 0
  // A window on one day saved with its end before its start. The slider puts the
  // lower hour on its first thumb, so that thumb holds the end until the window is put in order.
  const isOutOfOrder = !endsNextDay && startHour > endHour
  const note = describeOneHourOverride(start, end)
  const errorId = `${inputIdFor(start.setting.key)}-window-error`
  const noteId = `${inputIdFor(start.setting.key)}-window-note`
  const describedBy = [descriptionId, note && noteId, error && errorId]
    .filter(Boolean)
    .join(' ')

  const handleChange = (
    _: Event,
    value: number | number[],
    activeThumb: number
  ) => {
    if (!Array.isArray(value)) return
    // The lower hour becomes the start, so moving a thumb puts an out-of-order window in order.
    let [newStart, newEnd] = value
    if (endsNextDay) {
      newStart = clamp(newStart, 0, LAST_HOUR)
      newEnd = clamp(newEnd, HOURS_PER_DAY, HOURS_PER_DAY + LAST_HOUR)
    } else if (activeThumb === 0) {
      newStart = clamp(newStart, 0, Math.max(newEnd - 1, 0))
    } else {
      newEnd = clamp(newEnd, newStart + 1, LAST_HOUR)
    }
    if (newStart !== startHour) onChange(start.setting.key, String(newStart))
    if (newEnd - endOffset !== endHour) {
      onChange(end.setting.key, String(newEnd - endOffset))
    }
  }

  const formatThumb = (value: number) =>
    endsNextDay
      ? `${formatHour(value)} ${value >= HOURS_PER_DAY ? 'scan date' : 'day before'}`
      : formatHour(value)

  return (
    <Box>
      <Typography variant="body2" sx={{ mb: 0.5 }}>
        {formatHourWindow(startHour, endHour, endsNextDay)}
      </Typography>
      <Box sx={{ px: 1 }}>
        {/* As wide as the slider, so midnight's percentage lines up with its bar. */}
        <Box sx={{ position: 'relative' }}>
          {endsNextDay && (
            <>
              {/* The day before in a light gray block, so the two days read apart. */}
              <Box
                aria-hidden
                sx={{
                  position: 'absolute',
                  top: 0,
                  left: -8,
                  width: `calc(${MIDNIGHT_PERCENT}% + 8px)`,
                  height: DAY_NAME_HEIGHT + SLIDER_BAR_HEIGHT,
                  bgcolor: 'action.hover',
                  borderRadius: 1,
                }}
              />
              <Box
                aria-hidden
                sx={{ position: 'relative', height: DAY_NAME_HEIGHT }}
              >
                <Typography
                  variant="caption"
                  color="text.secondary"
                  sx={{ position: 'absolute', left: 0, top: 2 }}
                >
                  Day before
                </Typography>
                <Typography
                  variant="caption"
                  color="text.secondary"
                  sx={{
                    position: 'absolute',
                    left: `calc(${MIDNIGHT_PERCENT}% + 6px)`,
                    top: 2,
                  }}
                >
                  Scan date
                </Typography>
              </Box>
            </>
          )}
          <Slider
            value={[startHour, endHour + endOffset]}
            min={0}
            max={endsNextDay ? TWO_DAY_MAX : LAST_HOUR}
            step={1}
            marks={endsNextDay ? NEXT_DAY_MARKS : SAME_DAY_MARKS}
            disableSwap
            disabled={disabled}
            onChange={handleChange}
            valueLabelDisplay="auto"
            valueLabelFormat={formatThumb}
            getAriaLabel={(index) =>
              `${label} ${(index === 0) !== isOutOfOrder ? 'start' : 'end'}`
            }
            getAriaValueText={formatThumb}
            slotProps={{
              input: { 'aria-describedby': describedBy },
            }}
            sx={{
              // Room for the hour labels under the bar, plus a gap before the next row.
              mb: '28px',
              // Keep the first mark's label inside the row instead of centered on the edge.
              '& .MuiSlider-markLabel[data-index="0"]': {
                transform: 'translateX(-8px)',
              },
            }}
          />
          {endsNextDay && (
            // Midnight before the scan date, down through the day names and the bar.
            <Box
              aria-hidden
              sx={{
                position: 'absolute',
                top: 0,
                left: `${MIDNIGHT_PERCENT}%`,
                height: DAY_NAME_HEIGHT + SLIDER_BAR_HEIGHT,
                borderLeft: '1px dashed',
                borderColor: 'text.secondary',
                pointerEvents: 'none',
              }}
            />
          )}
        </Box>
      </Box>
      {note && (
        <Typography
          id={noteId}
          variant="caption"
          color="text.secondary"
          display="block"
        >
          {note}
        </Typography>
      )}
      {error && (
        <Typography
          id={errorId}
          variant="caption"
          color="error"
          display="block"
        >
          {error}
        </Typography>
      )}
    </Box>
  )
}
