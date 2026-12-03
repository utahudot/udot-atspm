import type {
  OverrideChangeResult,
  SystemSetting,
} from '@/features/systemSettings/types'
import { act, renderHook } from '@testing-library/react'
import { useOverrideEdits } from './useOverrideEdits'

const mockMutateAsync = jest.fn()
let mockIsLoading = false

jest.mock('@/features/systemSettings/api/systemSettings', () => ({
  useSaveSystemSettings: () => ({
    mutateAsync: (...args: unknown[]) => mockMutateAsync(...args),
    isLoading: mockIsLoading,
  }),
}))

const makeSetting = (
  name: string,
  overrides: Partial<SystemSetting> = {}
): SystemSetting => ({
  key: `WatchdogConfiguration:${name}`,
  section: 'WatchdogConfiguration',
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

const HOUR_ERROR = 'Enter a whole number from 0 to 23.'

const percent = makeSetting('PercentThreshold', {
  valueType: 'Double',
  isPercent: true,
  minimum: 0,
  maximum: 1,
  value: '0.9',
})
const amStart = makeSetting('AmStartHour', {
  valueType: 'Int32',
  minimum: 0,
  maximum: 23,
  value: '6',
})
const amEnd = makeSetting('AmEndHour', {
  valueType: 'Int32',
  minimum: 0,
  maximum: 23,
  value: '9',
})
const email = makeSetting('DefaultEmailAddress', {
  isRequired: true,
  isEmail: true,
  value: 'watchdog@example.com',
})

const saved = (setting: SystemSetting, value = setting.value) => ({
  ...setting,
  value,
  isOverridden: true,
})

const renderEdits = () => renderHook(() => useOverrideEdits())

describe('useOverrideEdits', () => {
  beforeEach(() => {
    mockMutateAsync.mockReset()
    mockIsLoading = false
  })

  describe('toRow', () => {
    it('drafts a row from the server value', () => {
      const { result } = renderEdits()

      expect(result.current.toRow(percent)).toEqual({
        setting: percent,
        kind: 'percent',
        draft: '90',
        isDirty: false,
        isOverriding: false,
        inputError: null,
        error: null,
      })
    })

    it('reads a saved override', () => {
      const { result } = renderEdits()

      expect(result.current.toRow(saved(percent))).toMatchObject({
        isOverriding: true,
        isDirty: false,
      })
    })
  })

  describe('override and removeOverride', () => {
    it('starts overriding at the value shown', () => {
      const { result } = renderEdits()

      act(() => result.current.override([result.current.toRow(amStart)]))

      expect(result.current.toRow(amStart)).toMatchObject({
        draft: '6',
        isOverriding: true,
        isDirty: true,
      })
    })

    it('drops an override that is not saved yet', () => {
      const { result } = renderEdits()
      act(() => result.current.override([result.current.toRow(amStart)]))

      act(() => result.current.removeOverride([result.current.toRow(amStart)]))

      expect(result.current.toRow(amStart)).toMatchObject({
        isOverriding: false,
        isDirty: false,
      })
    })

    it('removes a saved override, and keeps it again when overridden', () => {
      const setting = saved(amStart)
      const { result } = renderEdits()

      act(() => result.current.removeOverride([result.current.toRow(setting)]))

      expect(result.current.toRow(setting)).toMatchObject({
        draft: '6',
        isOverriding: false,
        isDirty: true,
      })

      act(() => result.current.override([result.current.toRow(setting)]))

      expect(result.current.toRow(setting)).toMatchObject({
        isOverriding: true,
        isDirty: false,
      })
    })
  })

  describe('setDraft and errors', () => {
    it('is dirty only while the value differs from the saved one', () => {
      const setting = saved(percent)
      const { result } = renderEdits()

      act(() => result.current.setDraft(setting.key, '80'))
      expect(result.current.toRow(setting)).toMatchObject({
        draft: '80',
        isDirty: true,
      })

      act(() => result.current.setDraft(setting.key, '90'))
      expect(result.current.toRow(setting).isDirty).toBe(false)
    })

    it('overrides a setting when typed in', () => {
      const { result } = renderEdits()

      act(() => result.current.setDraft(amStart.key, '7'))

      expect(result.current.toRow(amStart)).toMatchObject({
        draft: '7',
        isOverriding: true,
        isDirty: true,
      })
    })

    it('shows an input error after typing and leaving the input', () => {
      const { result } = renderEdits()

      act(() => result.current.setDraft(amStart.key, '30'))

      expect(result.current.toRow(amStart)).toMatchObject({
        inputError: HOUR_ERROR,
        error: null,
      })

      act(() => result.current.revealError(amStart.key))

      expect(result.current.toRow(amStart).error).toBe(HOUR_ERROR)
    })

    it('does not show an error on leaving an input that was not typed in', () => {
      const blankEmail = { ...email, value: '' }
      const { result } = renderEdits()
      act(() => result.current.override([result.current.toRow(blankEmail)]))

      act(() => result.current.revealError(blankEmail.key))

      expect(result.current.toRow(blankEmail)).toMatchObject({
        inputError: 'Enter a value.',
        error: null,
      })
    })

    it('shows errors at once when asked', () => {
      const { result } = renderEdits()
      act(() => result.current.setDraft(amStart.key, '30'))

      act(() => result.current.revealErrors([amStart.key]))

      expect(result.current.toRow(amStart).error).toBe(HOUR_ERROR)
    })

    it('shows a saved override that breaks a rule at once, and while it is edited', () => {
      const broken = saved(amStart, '30')
      const { result } = renderEdits()

      expect(result.current.toRow(broken).error).toBe(HOUR_ERROR)

      act(() => result.current.setDraft(broken.key, '40'))
      expect(result.current.toRow(broken).error).toBe(HOUR_ERROR)

      act(() => result.current.setDraft(broken.key, '5'))
      expect(result.current.toRow(broken).error).toBeNull()
    })

    it('does not show an error for an override being removed', () => {
      const broken = saved(amStart, '30')
      const { result } = renderEdits()

      act(() => result.current.removeOverride([result.current.toRow(broken)]))

      expect(result.current.toRow(broken)).toMatchObject({
        inputError: null,
        error: null,
      })
    })
  })

  describe('a typed value that means the same as the saved one', () => {
    it('is not a change when it is valid', () => {
      const { result } = renderEdits()
      const setting = saved(percent)

      act(() => result.current.setDraft(setting.key, '90.0'))

      const row = result.current.toRow(setting)
      expect(row.inputError).toBeNull()
      expect(row.isDirty).toBe(false)
    })

    it('is a change when it has an error, so Save stops on it', () => {
      const { result } = renderEdits()
      const setting = saved(amStart)

      act(() => result.current.setDraft(setting.key, '6.0'))

      const row = result.current.toRow(setting)
      expect(row.inputError).toBe(HOUR_ERROR)
      expect(row.isDirty).toBe(true)
    })
  })

  describe('changeWindowHour', () => {
    it('overrides the other hour too', () => {
      const { result } = renderEdits()
      const change = result.current.changeWindowHour(
        result.current.toRow(amStart),
        result.current.toRow(amEnd)
      )

      act(() => change(amStart.key, '7'))

      expect(result.current.toRow(amStart)).toMatchObject({
        draft: '7',
        isOverriding: true,
        isDirty: true,
      })
      expect(result.current.toRow(amEnd)).toMatchObject({
        draft: '9',
        isOverriding: true,
        isDirty: true,
      })
    })

    it('leaves a saved hour as it is', () => {
      const savedEnd = saved(amEnd)
      const { result } = renderEdits()
      const change = result.current.changeWindowHour(
        result.current.toRow(amStart),
        result.current.toRow(savedEnd)
      )

      act(() => change(amStart.key, '7'))

      expect(result.current.toRow(savedEnd)).toMatchObject({
        draft: '9',
        isOverriding: true,
        isDirty: false,
      })
    })

    it('keeps both hours when one move sets each of them', () => {
      const { result } = renderEdits()
      const change = result.current.changeWindowHour(
        result.current.toRow(amStart),
        result.current.toRow(amEnd)
      )

      act(() => {
        change(amStart.key, '7')
        change(amEnd.key, '12')
      })

      expect(result.current.toRow(amStart).draft).toBe('7')
      expect(result.current.toRow(amEnd).draft).toBe('12')
    })
  })

  describe('cancel', () => {
    it('drops every edit and error', async () => {
      mockMutateAsync.mockResolvedValue([
        { key: percent.key, error: 'Refused.', isMissing: false },
      ])
      const { result } = renderEdits()
      act(() => {
        result.current.setDraft(percent.key, '80')
        result.current.setDraft(amStart.key, '30')
        result.current.revealErrors([amStart.key])
      })
      await act(async () => {
        await result.current.save([result.current.toRow(percent)])
      })
      expect(result.current.toRow(percent).error).toBe('Refused.')
      expect(result.current.toRow(amStart).error).toBe(HOUR_ERROR)

      act(() => result.current.cancel())

      expect(result.current.toRow(percent)).toMatchObject({
        draft: '90',
        isOverriding: false,
        isDirty: false,
        error: null,
      })
      expect(result.current.toRow(amStart)).toMatchObject({
        draft: '6',
        isOverriding: false,
        isDirty: false,
        error: null,
      })
    })

    it('makes errors wait for typing again', () => {
      const blankEmail = { ...email, value: '' }
      const { result } = renderEdits()
      act(() => result.current.setDraft(blankEmail.key, ''))
      act(() => result.current.cancel())
      act(() => result.current.override([result.current.toRow(blankEmail)]))

      act(() => result.current.revealError(blankEmail.key))

      expect(result.current.toRow(blankEmail).error).toBeNull()
    })
  })

  describe('save', () => {
    it('sends stored values, with null for a removal', async () => {
      const savedEnd = saved(amEnd)
      mockMutateAsync.mockResolvedValue([])
      const { result } = renderEdits()
      act(() => {
        result.current.setDraft(percent.key, '80')
        result.current.removeOverride([result.current.toRow(savedEnd)])
      })

      await act(async () => {
        await result.current.save([
          result.current.toRow(percent),
          result.current.toRow(savedEnd),
        ])
      })

      expect(mockMutateAsync).toHaveBeenCalledWith([
        { key: percent.key, value: '0.8' },
        { key: amEnd.key, value: null },
      ])
    })

    it('clears saved and missing edits and keeps refused ones with their errors', async () => {
      const results: OverrideChangeResult[] = [
        { key: percent.key, error: null, isMissing: false },
        { key: amStart.key, error: 'Bad hour.', isMissing: false },
        { key: email.key, error: null, isMissing: true },
      ]
      mockMutateAsync.mockResolvedValue(results)
      const { result } = renderEdits()
      act(() => {
        result.current.setDraft(percent.key, '80')
        result.current.setDraft(amStart.key, '7')
        result.current.setDraft(email.key, 'alerts@example.com')
      })

      let outcome: Awaited<ReturnType<typeof result.current.save>> | undefined
      await act(async () => {
        outcome = await result.current.save([
          result.current.toRow(percent),
          result.current.toRow(amStart),
          result.current.toRow(email),
        ])
      })

      expect(outcome).toEqual({
        savedKeys: [percent.key],
        refusedKeys: [amStart.key],
        missingKeys: [email.key],
      })
      expect(result.current.toRow(percent)).toMatchObject({
        draft: '90',
        isDirty: false,
      })
      expect(result.current.toRow(email)).toMatchObject({
        draft: 'watchdog@example.com',
        isDirty: false,
      })
      expect(result.current.toRow(amStart)).toMatchObject({
        draft: '7',
        isDirty: true,
        error: 'Bad hour.',
      })
    })

    it('clears a refusal once the setting changes again', async () => {
      mockMutateAsync.mockResolvedValue([
        { key: amStart.key, error: 'Bad hour.', isMissing: false },
      ])
      const { result } = renderEdits()
      act(() => result.current.setDraft(amStart.key, '7'))
      await act(async () => {
        await result.current.save([result.current.toRow(amStart)])
      })

      act(() => result.current.setDraft(amStart.key, '8'))

      expect(result.current.toRow(amStart).error).toBeNull()
    })

    it('reports when a save is under way', () => {
      mockIsLoading = true

      expect(renderEdits().result.current.isSaving).toBe(true)
    })
  })
})
