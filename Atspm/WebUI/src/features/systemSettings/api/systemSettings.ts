import type { SystemSettingDto } from '@/api/config'
import {
  deleteSystemSettingsFromKey,
  getGetSystemSettingsQueryKey,
  getSystemSettings,
  putSystemSettingsFromKey,
  useGetSystemSettings,
} from '@/api/config'
import {
  OverrideChange,
  OverrideChangeResult,
} from '@/features/systemSettings/types'
import { ApiResponse } from '@/types'
import { AxiosError } from 'axios'
import { useMutation, useQueryClient } from 'react-query'

/** How long the page waits on a request. The generated calls set no limit of their own. */
const REQUEST_LIMIT_MS = 30_000

/** Stops waiting on a request the server never answers, so the page isn't held for good. */
const withTimeLimit = <T>(request: Promise<T>): Promise<T> => {
  let timer: ReturnType<typeof setTimeout>
  const limit = new Promise<never>((_, reject) => {
    timer = setTimeout(
      () => reject(new Error('The server did not answer in time.')),
      REQUEST_LIMIT_MS
    )
  })
  return Promise.race([request, limit]).finally(() => clearTimeout(timer))
}

export const useSystemSettings = () =>
  // The server wraps the list in `value`, where the specification describes a plain list.
  useGetSystemSettings<ApiResponse<SystemSettingDto>>(undefined, {
    query: {
      // The generated call, with the page's limit on how long it waits.
      queryFn: ({ signal }) =>
        withTimeLimit(getSystemSettings(undefined, signal)),
      // A failed load says so at once. It also keeps a save from waiting on retries when the list can't load again.
      retry: false,
    },
  })

// A key holds a colon, such as WatchdogConfiguration:AmStartHour, so it is encoded for the address.
const toPathKey = (key: string) => encodeURIComponent(key)

const isMissingError = (error: unknown) =>
  (error as AxiosError | undefined)?.response?.status === 404

/** The server's reason for refusing a save: plain text, or the same text wrapped in an object's value. */
const getRefusalReason = (data: unknown) => {
  const reason =
    typeof data === 'object' && data !== null && 'value' in data
      ? data.value
      : data
  return typeof reason === 'string' && reason.trim() !== '' ? reason : null
}

const getChangeError = (error: unknown) => {
  const response = (error as AxiosError | undefined)?.response
  const reason =
    response?.status === 400 ? getRefusalReason(response.data) : null
  return reason ?? 'Not saved. Try again.'
}

const applyChange = async ({ key, value }: OverrideChange) => {
  if (value !== null) {
    await withTimeLimit(putSystemSettingsFromKey(toPathKey(key), { value }))
    return
  }
  try {
    await withTimeLimit(deleteSystemSettingsFromKey(toPathKey(key)))
  } catch (error) {
    // Nothing to remove: the override is already gone.
    if (!isMissingError(error)) throw error
  }
}

/**
 * Sends each change on its own, since the server saves one setting at a time.
 * Some changes can save while others don't, so each one reports how it went.
 */
const saveOverrides = async (
  changes: OverrideChange[]
): Promise<OverrideChangeResult[]> => {
  const results = await Promise.allSettled(changes.map(applyChange))
  return changes.map(({ key }, index) => {
    const result = results[index]
    const isMissing =
      result.status === 'rejected' && isMissingError(result.reason)
    return {
      key,
      error:
        result.status === 'rejected' && !isMissing
          ? getChangeError(result.reason)
          : null,
      isMissing,
    }
  })
}

/**
 * Saves a set of changes in one go with the generated request calls, where the
 * generated hooks save one setting each and can't report on the set.
 */
export const useSaveSystemSettings = () => {
  // The app's own cache, so the page's list of settings loads again after a save.
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: saveOverrides,
    // Waits for the list to load again, so saved settings don't flash their old values.
    onSettled: () =>
      queryClient.invalidateQueries(getGetSystemSettingsQueryKey()),
  })
}
