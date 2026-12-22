import DayAvailabilityIndicator from '@/components/date-selection/DayAvailabilityIndicator'
import type { CalendarDayAvailability } from '@/features/dataAvailability/types'
import {
  getDayAvailabilityCalendarRange,
  useDayAvailability,
} from '@/features/dataAvailability/useDayAvailability'
import { Box, Typography } from '@mui/material'
import { styled } from '@mui/material/styles'
import { DateCalendar, PickersDay, PickersDayProps } from '@mui/x-date-pickers'
import {
  addDays,
  isSameDay,
  isSameMonth,
  isValid,
  startOfDay,
  startOfMonth,
} from 'date-fns'
import { useEffect, useMemo, useRef, useState } from 'react'
import { aggregationDataTypeByMetricGroup } from '../types/aggregateOptionsData'

interface RangeProps {
  inRange: boolean
  isFirst: boolean
  isLast: boolean
}

// A day shaded when it's in the range, rounded at the range's two ends.
const RangeDay = styled(PickersDay<Date>, {
  shouldForwardProp: (prop) =>
    prop !== 'inRange' && prop !== 'isFirst' && prop !== 'isLast',
})<RangeProps>(({ theme, inRange, isFirst, isLast }) => ({
  borderRadius: 0,
  ...(inRange && {
    backgroundColor: theme.palette.primary.main,
    color: theme.palette.primary.contrastText,
    '&:hover, &:focus': { backgroundColor: theme.palette.primary.dark },
  }),
  ...(isFirst && {
    borderTopLeftRadius: '50%',
    borderBottomLeftRadius: '50%',
  }),
  ...(isLast && {
    borderTopRightRadius: '50%',
    borderBottomRightRadius: '50%',
  }),
}))

interface DayProps extends PickersDayProps<Date> {
  rangeStart?: Date
  // The midnight after the last day charted, as End is.
  rangeEnd?: Date
  dayAvailability?: CalendarDayAvailability[]
}

const Day = ({
  day,
  rangeStart,
  rangeEnd,
  dayAvailability,
  ...other
}: DayProps) => {
  const isInRange = (date: Date) =>
    !!rangeStart &&
    !!rangeEnd &&
    date >= startOfDay(rangeStart) &&
    date < rangeEnd
  const inRange = isInRange(day)
  return (
    <DayAvailabilityIndicator
      availability={dayAvailability?.find((candidate) =>
        isSameDay(candidate.date, day)
      )}
    >
      <RangeDay
        {...other}
        day={day}
        disableMargin
        selected={false}
        // Every day in the range is read out as selected, not just Start.
        aria-selected={inRange}
        inRange={inRange}
        isFirst={inRange && !isInRange(addDays(day, -1))}
        isLast={inRange && !isInRange(addDays(day, 1))}
      />
    </DayAvailabilityIndicator>
  )
}

interface AggregateRangeCalendarProps {
  startDateTime: Date
  endDateTime: Date
  changeStartDate(date: Date): void
  changeEndDate(date: Date): void
  // The locations charted, excluded ones left out.
  locationIdentifiers: string[]
  metricType: string
}

// Picks Start with one click and the last day with the next, shades the
// range, and marks the days missing data for the locations and Metric Type.
export const AggregateRangeCalendar = ({
  startDateTime,
  endDateTime,
  changeStartDate,
  changeEndDate,
  locationIdentifiers,
  metricType,
}: AggregateRangeCalendarProps) => {
  const [pickingEnd, setPickingEnd] = useState(false)
  // The Start this calendar last set, to tell its own clicks from Start
  // being typed in or reset.
  const startSetHere = useRef<number | null>(null)
  // The first of the month shown, so availability is looked up again only
  // when the month changes.
  const [month, setMonth] = useState(() =>
    startOfMonth(isValid(startDateTime) ? startDateTime : new Date())
  )
  const changeMonth = (date: Date) => {
    // Only a whole year is looked up, not one still being typed into Start.
    if (!isValid(date) || date.getFullYear() < 2000) return
    setMonth((shown) => (isSameMonth(date, shown) ? shown : startOfMonth(date)))
  }

  // The calendar follows Start when it's typed in or reset, and a range half
  // picked is dropped: the next click starts a new one.
  useEffect(() => {
    changeMonth(startDateTime)
    if (startDateTime.getTime() !== startSetHere.current) setPickingEnd(false)
    // Used once: a later Reset or typed Start to the same day still counts
    // as a change from outside.
    startSetHere.current = null
  }, [startDateTime])

  const dataType =
    aggregationDataTypeByMetricGroup[
      metricType.split('-')[0] as keyof typeof aggregationDataTypeByMetricGroup
    ]
  const { start, end } = useMemo(
    () => getDayAvailabilityCalendarRange(month),
    [month]
  )
  // A new array only when the locations change, so availability isn't looked
  // up again on every render. No locations, no lookup.
  const identifiersKey = locationIdentifiers.join()
  const identifiers = useMemo(
    () => (dataType ? identifiersKey.split(',').filter(Boolean) : []),
    [identifiersKey, dataType]
  )
  const dayAvailability = useDayAvailability(
    identifiers,
    start,
    end,
    undefined,
    {
      dataCategory: 'aggregation',
      // Never requested without a data type: identifiers is empty then. The
      // hook just needs a valid value.
      dataType: dataType ?? 'DetectorEventCountAggregation',
    }
  )

  // The first click starts a new one-day range; the next one ends it on the
  // day clicked. A day before Start, or a year picked in the header (which
  // the calendar reports as 'partial'), starts again from that day.
  const handleDay = (
    day: Date | null,
    selection?: 'partial' | 'shallow' | 'finish'
  ) => {
    if (!day) return
    if (
      !pickingEnd ||
      selection === 'partial' ||
      day < startOfDay(startDateTime)
    ) {
      const first = startOfDay(day)
      startSetHere.current = first.getTime()
      changeStartDate(first)
      changeEndDate(addDays(first, 1))
      setPickingEnd(true)
      return
    }
    changeEndDate(addDays(startOfDay(day), 1))
    setPickingEnd(false)
  }

  return (
    <Box sx={{ width: 320, flexShrink: 0 }}>
      <DateCalendar
        value={isValid(startDateTime) ? startDateTime : null}
        onChange={handleDay}
        onMonthChange={changeMonth}
        onYearChange={changeMonth}
        disableFuture
        showDaysOutsideCurrentMonth
        slots={{ day: Day }}
        slotProps={{
          day: {
            rangeStart: isValid(startDateTime) ? startDateTime : undefined,
            rangeEnd: isValid(endDateTime) ? endDateTime : undefined,
            dayAvailability,
            // The slot's type doesn't know about the props this day adds.
            // eslint-disable-next-line @typescript-eslint/no-explicit-any
          } as any,
        }}
        sx={{
          height: 'auto',
          maxHeight: 'none',
          // Always tall enough for a six-week month, so the card doesn't
          // change height as months change.
          '& .MuiDayCalendar-slideTransition': { minHeight: 230 },
          '& .MuiPickersCalendarHeader-root': { mt: 0 },
          '& .MuiDayCalendar-monthContainer': { position: 'relative' },
          // The month sliding out lies over the one sliding in, so the
          // calendar keeps the new month's height.
          '& .MuiDayCalendar-monthContainer.MuiPickersSlideTransition-slideExit':
            { position: 'absolute', top: 0, left: 0, right: 0 },
        }}
      />
      <Typography
        variant="caption"
        color="text.secondary"
        component="p"
        textAlign="center"
        aria-live="polite"
      >
        {pickingEnd
          ? 'Now click the last day.'
          : 'Click the first day, then the last day.'}
      </Typography>
    </Box>
  )
}
