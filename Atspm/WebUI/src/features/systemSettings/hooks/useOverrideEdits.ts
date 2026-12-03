import { useSaveSystemSettings } from '@/features/systemSettings/api/systemSettings'
import {
  OverrideChange,
  OverrideChangeResult,
  OverrideEdit,
  SettingRowState,
  SystemSetting,
} from '@/features/systemSettings/types'
import {
  getSettingError,
  getSettingKind,
  isSameValue,
  toDraftValue,
  toStoredValue,
} from '@/features/systemSettings/utils/systemSettingUtils'
import { useRef, useState } from 'react'

/** What became of a save: the settings that saved, the ones the server refused, and the ones it no longer has. */
type SaveOutcome = {
  savedKeys: string[]
  refusedKeys: string[]
  missingKeys: string[]
}

/**
 * The page's unsaved overrides, and the error each setting shows. Edits stay
 * until saved or cancelled, wherever the person goes on the page.
 *
 * An input's error waits until the person has typed in it and left it, or has
 * pressed Save. A saved override that breaks the rules, and the server's
 * refusals, show at once.
 */
export const useOverrideEdits = () => {
  const [edits, setEdits] = useState<Record<string, OverrideEdit>>({})
  // Why the server refused the last change to each setting, until that setting is changed again.
  const [saveErrors, setSaveErrors] = useState<Record<string, string>>({})
  const typedKeys = useRef(new Set<string>())
  const [revealedKeys, setRevealedKeys] = useState<Set<string>>(new Set())
  const { mutateAsync, isLoading: isSaving } = useSaveSystemSettings()

  /** A setting as its row shows it, with the unsaved edit applied. */
  const toRow = (setting: SystemSetting): SettingRowState => {
    const kind = getSettingKind(setting)
    const edit = edits[setting.key]
    const isOverriding = edit ? edit.type === 'set' : setting.isOverridden
    const draft =
      edit?.type === 'set' ? edit.value : toDraftValue(setting.value, kind)
    const inputError = isOverriding
      ? getSettingError(draft, setting, kind)
      : null
    // A typed value with an error counts as a change even when it means the same as the saved one,
    // such as 500.0 for a whole number saved as 500, so Save stops on it instead of passing it by.
    const isDirty =
      edit?.type === 'set'
        ? !setting.isOverridden ||
          !isSameValue(edit.value, setting.value, kind) ||
          inputError !== null
        : edit?.type === 'remove' && setting.isOverridden
    // A saved override that breaks the rules shows its error at once, and keeps showing it while being edited.
    const isSavedValueBroken =
      setting.isOverridden &&
      (edit
        ? getSettingError(toDraftValue(setting.value, kind), setting, kind) !==
          null
        : inputError !== null)
    const isInputErrorShown =
      revealedKeys.has(setting.key) || isSavedValueBroken
    const error =
      (isInputErrorShown ? inputError : null) ?? saveErrors[setting.key] ?? null
    return { setting, kind, draft, isDirty, isOverriding, inputError, error }
  }

  const clearSaveErrors = (keys: string[]) =>
    setSaveErrors((previous) => {
      const remaining = { ...previous }
      keys.forEach((key) => delete remaining[key])
      return remaining
    })

  /** Starts the settings over, so their errors wait again. */
  const forgetTyping = (keys: string[]) => {
    keys.forEach((key) => typedKeys.current.delete(key))
    setRevealedKeys((previous) => {
      const remaining = new Set(previous)
      keys.forEach((key) => remaining.delete(key))
      return remaining
    })
  }

  /** Sets or drops each setting's unsaved change; null drops it, going back to what is saved. */
  const applyEdits = (changes: [string, OverrideEdit | null][]) => {
    setEdits((previous) => {
      const next = { ...previous }
      changes.forEach(([key, edit]) => {
        if (edit) next[key] = edit
        else delete next[key]
      })
      return next
    })
    clearSaveErrors(changes.map(([key]) => key))
  }

  const setDraft = (key: string, value: string) => {
    typedKeys.current.add(key)
    applyEdits([[key, { type: 'set', value }]])
  }

  /** Shows an input's error once the person leaves it, if they typed in it. */
  const revealError = (key: string) => {
    if (!typedKeys.current.has(key) || revealedKeys.has(key)) return
    setRevealedKeys((previous) => new Set(previous).add(key))
  }

  /** Shows these settings' errors now, such as the ones stopping a save. */
  const revealErrors = (keys: string[]) =>
    setRevealedKeys((previous) => {
      const next = new Set(previous)
      keys.forEach((key) => next.add(key))
      return next
    })

  /** Starts overriding at the listed value, or keeps a saved override whose removal isn't saved yet. */
  const override = (rows: SettingRowState[]) => {
    forgetTyping(rows.map(({ setting }) => setting.key))
    applyEdits(
      rows.map(({ setting, draft }): [string, OverrideEdit | null] => [
        setting.key,
        setting.isOverridden ? null : { type: 'set', value: draft },
      ])
    )
  }

  /** Removes a saved override, or drops an override that isn't saved yet. */
  const removeOverride = (rows: SettingRowState[]) => {
    forgetTyping(rows.map(({ setting }) => setting.key))
    applyEdits(
      rows.map(({ setting }) => [
        setting.key,
        setting.isOverridden ? { type: 'remove' } : null,
      ])
    )
  }

  /**
   * Sets one of a window's hours and overrides the other hour too, so the
   * window's start and end both come from here.
   */
  const changeWindowHour =
    (start: SettingRowState, end: SettingRowState) =>
    (key: string, value: string) => {
      // One slider move can set both hours, so each change builds on the last.
      setEdits((previous) => {
        const next: Record<string, OverrideEdit> = {
          ...previous,
          [key]: { type: 'set', value },
        }
        ;[start, end].forEach(({ setting, draft }) => {
          const edit = next[setting.key]
          const willOverride = edit ? edit.type === 'set' : setting.isOverridden
          if (!willOverride) next[setting.key] = { type: 'set', value: draft }
        })
        return next
      })
      clearSaveErrors([start.setting.key, end.setting.key])
    }

  const cancel = () => {
    setEdits({})
    setSaveErrors({})
    typedKeys.current.clear()
    setRevealedKeys(new Set())
  }

  /**
   * Sends the changed settings. Saved ones clear and refused ones stay to fix,
   * each with the server's reason. Edits to settings the server no longer has
   * are dropped, since their rows leave the page. A change that never reaches
   * the server counts as refused.
   */
  const save = async (dirtyRows: SettingRowState[]): Promise<SaveOutcome> => {
    const changes: OverrideChange[] = dirtyRows.map(
      ({ setting, kind, draft, isOverriding }) => ({
        key: setting.key,
        value: isOverriding ? toStoredValue(draft, kind) : null,
      })
    )

    const results = await mutateAsync(changes)

    const savedKeys = results
      .filter(({ error, isMissing }) => error === null && !isMissing)
      .map(({ key }) => key)
    const missingKeys = results
      .filter(({ isMissing }) => isMissing)
      .map(({ key }) => key)
    const refused = results.filter(
      (result): result is OverrideChangeResult & { error: string } =>
        result.error !== null
    )
    const clearedKeys = [...savedKeys, ...missingKeys]
    setEdits((previous) => {
      const remaining = { ...previous }
      clearedKeys.forEach((key) => delete remaining[key])
      return remaining
    })
    forgetTyping(clearedKeys)
    setSaveErrors(
      Object.fromEntries(refused.map(({ key, error }) => [key, error]))
    )
    return {
      savedKeys,
      refusedKeys: refused.map(({ key }) => key),
      missingKeys,
    }
  }

  return {
    toRow,
    isSaving,
    setDraft,
    revealError,
    revealErrors,
    override,
    removeOverride,
    changeWindowHour,
    cancel,
    save,
  }
}
