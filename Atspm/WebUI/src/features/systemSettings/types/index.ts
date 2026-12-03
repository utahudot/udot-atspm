/** A setting as the configuration service lists it. */
export type SystemSettingDto = {
  key: string
  section: string | null
  name: string | null
  /** The override when there is one; otherwise the configuration service's own value, or the built-in default. */
  value: string | null
  description: string | null
  valueType: string | null
  /** True when the setting has no override. */
  isDefault: boolean
}

/** A setting with the name, rules and description the page gives it. */
export type SystemSetting = {
  key: string
  section: string | null
  /** The property name in the code, such as PercentThreshold. */
  name: string | null
  /** The name to show people, such as Max-Out and Force-Off Percent; null when the page gives none. */
  displayName: string | null
  /** True when the value is a fraction from 0 to 1 that the page shows and takes as a percent from 0 to 100. */
  isPercent: boolean
  /** The override when there is one; otherwise the configuration service's own value, or the built-in default. */
  value: string | null
  description: string | null
  valueType: string | null
  /** True when an override is saved. */
  isOverridden: boolean
  /** Lowest allowed number, or null when there is no lower limit. */
  minimum: number | null
  /** Highest allowed number, or null when there is no upper limit. */
  maximum: number | null
  /** The only values allowed, or null when any value is allowed. */
  allowedValues: string[] | null
  /**
   * Whether the value the server sent is still valid when it isn't one of the
   * allowed values, such as a time zone this browser lists under an older
   * name. Null when only the allowed values are valid.
   */
  acceptsOtherValue: ((value: string) => boolean) | null
  /** How each allowed value reads in the dropdown, such as Timestamp for timestamp; null shows them as stored. */
  choiceLabels: Record<string, string> | null
  /** True when the setting cannot be blank. */
  isRequired: boolean
  /** True when the value must be an email address. */
  isEmail: boolean
}

export type SettingKind =
  | 'boolean'
  | 'integer'
  | 'decimal'
  | 'percent'
  | 'date'
  | 'text'

/** A setting as the page shows it: its input value, in the form the input edits, and whether it will be overridden once the edits are saved. */
export type SettingRowState = {
  setting: SystemSetting
  kind: SettingKind
  draft: string
  /** True when saving would change the setting. */
  isDirty: boolean
  /** True when the setting will have an override once the edits are saved. */
  isOverriding: boolean
  /** Why the input value breaks the setting's rules. It stops the save, where a refused save doesn't. */
  inputError: string | null
  /**
   * The error the row shows: the input error once it's revealed (after typing
   * and leaving the field, or pressing Save; at once for a saved override), or
   * why the server refused the last save.
   */
  error: string | null
}

/** An unsaved change: a new value to override with, or removing the override. */
export type OverrideEdit = { type: 'set'; value: string } | { type: 'remove' }

/** A change to send: the value to store as the override, or null to remove the override. */
export type OverrideChange = {
  key: string
  value: string | null
}

/** What became of one change. */
export type OverrideChangeResult = {
  key: string
  /** Why the server refused the change; null when it was saved or the setting no longer exists. */
  error: string | null
  /** True when the server no longer has the setting. */
  isMissing: boolean
}
