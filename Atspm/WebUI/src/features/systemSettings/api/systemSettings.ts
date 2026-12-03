import {
  OverrideChange,
  OverrideChangeResult,
  SystemSettingDto,
} from '@/features/systemSettings/types'
import { configAxios } from '@/lib/axios'
import { ApiResponse } from '@/types'
import { AxiosError } from 'axios'
import { useMutation, useQuery, useQueryClient } from 'react-query'

const route = '/SystemSettings'
// A request the server never answers ends here, so the page doesn't wait on it for good.
const REQUEST_LIMIT = { timeout: 30_000 }
const systemSettingsQueryKey = ['systemSettings']

export const useSystemSettings = () =>
  useQuery({
    queryKey: systemSettingsQueryKey,
    queryFn: (): Promise<ApiResponse<SystemSettingDto>> =>
      configAxios.get(route, REQUEST_LIMIT),
    // A failed load says so at once. It also keeps a save from waiting on retries when the list can't load again.
    retry: false,
  })

// A key holds a colon, such as WatchdogConfiguration:AmStartHour, so it is encoded for the address.
const settingPath = (key: string) => `${route}/${encodeURIComponent(key)}`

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
    await configAxios.put(settingPath(key), { value }, REQUEST_LIMIT)
    return
  }
  try {
    await configAxios.delete(settingPath(key), REQUEST_LIMIT)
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

export const useSaveSystemSettings = () => {
  // The app's own cache, so the page's list of settings loads again after a save.
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: saveOverrides,
    // Waits for the list to load again, so saved settings don't flash their old values.
    onSettled: () => queryClient.invalidateQueries(systemSettingsQueryKey),
  })
}
