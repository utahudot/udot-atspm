import type {
  SettingRowState,
  SystemSetting,
} from '@/features/systemSettings/types'
import '@testing-library/jest-dom'
import { act, fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { HourWindowInput } from './HourWindowInput'

const WATCHDOG = 'WatchdogConfiguration'

const makeSetting = (
  name: string,
  overrides: Partial<SystemSetting> = {}
): SystemSetting => ({
  key: `${WATCHDOG}:${name}`,
  section: WATCHDOG,
  name,
  displayName: null,
  isPercent: false,
  value: null,
  description: null,
  valueType: 'String',
  isOverridden: false,
  minimum: null,
  maximum: null,
  allowedValues: null,
  acceptsOtherValue: null,
  choiceLabels: null,
  isRequired: false,
  isEmail: false,
  ...overrides,
})

const makeHourRow = (name: string, draft: string): SettingRowState => ({
  setting: makeSetting(name, {
    valueType: 'Int32',
    minimum: 0,
    maximum: 23,
    value: draft,
  }),
  kind: 'integer',
  draft,
  isDirty: false,
  isOverriding: true,
  inputError: null,
  error: null,
})

type WindowDefinition = {
  label: string
  startName: string
  endName: string
  endsNextDay: boolean
}

const AM_WINDOW: WindowDefinition = {
  label: 'AM Window',
  startName: 'AmStartHour',
  endName: 'AmEndHour',
  endsNextDay: false,
}

const RAMP_DETECTOR_WINDOW: WindowDefinition = {
  label: 'Ramp Detector Window',
  startName: 'RampDetectorStartHour',
  endName: 'RampDetectorEndHour',
  endsNextDay: true,
}

const keyOf = (name: string) => `${WATCHDOG}:${name}`

type HourWindowProps = WindowDefinition & {
  startHour: number
  endHour: number
  onChange: (key: string, value: string) => void
}

/** The input inside a parent that keeps each hour it's given, as the page does. */
const HourWindow = ({
  label,
  startName,
  endName,
  endsNextDay,
  startHour,
  endHour,
  onChange,
}: HourWindowProps) => {
  const [drafts, setDrafts] = useState<Record<string, string>>({
    [keyOf(startName)]: String(startHour),
    [keyOf(endName)]: String(endHour),
  })
  return (
    <HourWindowInput
      label={label}
      start={makeHourRow(startName, drafts[keyOf(startName)])}
      end={makeHourRow(endName, drafts[keyOf(endName)])}
      endsNextDay={endsNextDay}
      descriptionId="window-description"
      error={null}
      disabled={false}
      onChange={(key, value) => {
        onChange(key, value)
        setDrafts((previous) => ({ ...previous, [key]: value }))
      }}
    />
  )
}

const renderWindow = (
  window: WindowDefinition,
  startHour: number,
  endHour: number
) => {
  const onChange = jest.fn()
  const user = userEvent.setup()
  render(
    <HourWindow
      {...window}
      startHour={startHour}
      endHour={endHour}
      onChange={onChange}
    />
  )
  return {
    user,
    onChange,
    startThumb: screen.getByRole('slider', { name: `${window.label} start` }),
    endThumb: screen.getByRole('slider', { name: `${window.label} end` }),
  }
}

/**
 * Presses an arrow key on a thumb. A browser moves a range input one step on
 * an arrow key and reports it as a change; jsdom doesn't, so this makes the
 * same change.
 */
const pressArrow = (thumb: HTMLElement, direction: 'left' | 'right') => {
  const value = Number((thumb as HTMLInputElement).value)
  fireEvent.change(thumb, {
    target: { value: String(value + (direction === 'right' ? 1 : -1)) },
  })
}

/** Presses Page Up or Page Down on a thumb, which moves it ten hours. */
const pressPageKey = async (
  user: ReturnType<typeof userEvent.setup>,
  thumb: HTMLElement,
  key: 'PageUp' | 'PageDown'
) => {
  act(() => thumb.focus())
  await user.keyboard(`{${key}}`)
}

describe('HourWindowInput', () => {
  describe('a window on one day', () => {
    const START = keyOf(AM_WINDOW.startName)
    const END = keyOf(AM_WINDOW.endName)

    it('moves the start one hour with an arrow key, and changes only the start', () => {
      const { onChange, startThumb } = renderWindow(AM_WINDOW, 6, 9)

      pressArrow(startThumb, 'right')

      expect(onChange.mock.calls).toEqual([[START, '7']])
      expect(screen.getByText('7 AM – 9 AM')).toBeInTheDocument()
    })

    it('does not let the start meet the end', () => {
      const { onChange, startThumb } = renderWindow(AM_WINDOW, 8, 9)

      pressArrow(startThumb, 'right')

      expect(onChange).not.toHaveBeenCalled()
      expect(screen.getByText('8 AM – 9 AM')).toBeInTheDocument()
    })

    it('stops the start an hour before the end when a bigger step would carry it past', async () => {
      const { user, onChange, startThumb } = renderWindow(AM_WINDOW, 2, 9)

      await pressPageKey(user, startThumb, 'PageUp')

      expect(onChange.mock.calls).toEqual([[START, '8']])
      expect(screen.getByText('8 AM – 9 AM')).toBeInTheDocument()
    })

    it('stops the end an hour after the start, even with the start at midnight', async () => {
      const { user, onChange, endThumb } = renderWindow(AM_WINDOW, 0, 5)

      await pressPageKey(user, endThumb, 'PageDown')

      expect(onChange.mock.calls).toEqual([[END, '1']])
      expect(screen.getByText('12 AM – 1 AM')).toBeInTheDocument()

      pressArrow(endThumb, 'left')

      expect(onChange).toHaveBeenCalledTimes(1)
      expect(screen.getByText('12 AM – 1 AM')).toBeInTheDocument()
    })
  })

  describe('a window on one day saved with its end before its start', () => {
    const START = keyOf(AM_WINDOW.startName)
    const END = keyOf(AM_WINDOW.endName)

    it('names each handle by the hour it holds', () => {
      const { startThumb, endThumb } = renderWindow(AM_WINDOW, 9, 6)

      expect(screen.getByText('9 AM – 6 AM')).toBeInTheDocument()
      expect(startThumb).toHaveAttribute('aria-valuetext', '9 AM')
      expect(endThumb).toHaveAttribute('aria-valuetext', '6 AM')
    })

    it('puts the window in order when a handle is moved', () => {
      const { onChange, endThumb } = renderWindow(AM_WINDOW, 9, 6)

      pressArrow(endThumb, 'right')

      expect(onChange.mock.calls).toEqual([
        [START, '7'],
        [END, '9'],
      ])
      expect(screen.getByText('7 AM – 9 AM')).toBeInTheDocument()
      expect(
        screen.getByRole('slider', { name: 'AM Window start' })
      ).toHaveAttribute('aria-valuetext', '7 AM')
      expect(
        screen.getByRole('slider', { name: 'AM Window end' })
      ).toHaveAttribute('aria-valuetext', '9 AM')
    })
  })

  describe('a window that starts the day before the scan date', () => {
    const START = keyOf(RAMP_DETECTOR_WINDOW.startName)
    const END = keyOf(RAMP_DETECTOR_WINDOW.endName)

    it('lets the end sit earlier in the day than the start', () => {
      const { onChange, endThumb } = renderWindow(RAMP_DETECTOR_WINDOW, 20, 5)

      pressArrow(endThumb, 'right')

      expect(onChange.mock.calls).toEqual([[END, '6']])
      expect(
        screen.getByText('8 PM day before → 6 AM scan date')
      ).toBeInTheDocument()
    })

    it('keeps the start on the day before', async () => {
      const { user, onChange, startThumb } = renderWindow(
        RAMP_DETECTOR_WINDOW,
        20,
        5
      )

      await pressPageKey(user, startThumb, 'PageUp')

      expect(onChange.mock.calls).toEqual([[START, '23']])
      expect(
        screen.getByText('11 PM day before → 5 AM scan date')
      ).toBeInTheDocument()

      pressArrow(startThumb, 'right')

      expect(onChange).toHaveBeenCalledTimes(1)
    })

    it('keeps the end on the scan date', async () => {
      const { user, onChange, endThumb } = renderWindow(
        RAMP_DETECTOR_WINDOW,
        20,
        5
      )

      await pressPageKey(user, endThumb, 'PageDown')

      expect(onChange.mock.calls).toEqual([[END, '0']])
      expect(
        screen.getByText('8 PM day before → 12 AM scan date')
      ).toBeInTheDocument()

      pressArrow(endThumb, 'left')

      expect(onChange).toHaveBeenCalledTimes(1)
    })
  })
})
