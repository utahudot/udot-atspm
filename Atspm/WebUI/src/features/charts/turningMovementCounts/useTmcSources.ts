import type { Device, Location } from '@/api/config'
import { getDeviceActiveDevicesByLocationFromLocationId } from '@/api/config/device/device'
import { reportsRequest } from '@/lib/axios'
import { useQuery } from 'react-query'

type TmcDevice = Omit<Device, 'deviceStatus'> & {
  deviceStatus?: number | string
  deviceProperties?: Record<string, unknown>
  TmcDecoder?: string
}
export function normalizeTmcDevices(
  data?: TmcDevice[] | { value?: TmcDevice[] } | null
): TmcDevice[] {
  return Array.isArray(data) ? data : (data?.value ?? [])
}
export interface TmcSource {
  key: string
  name: string
  deviceIds: number[]
  decoder?: string
}
export const ATSPM_SOURCE: TmcSource = {
  key: 'atspm',
  name: 'Indiana Events (ATSPM)',
  deviceIds: [],
}

export function formatDecoderLabel(name: string): string {
  return name
    .replace(/([A-Z]+)([A-Z][a-z])/g, '$1 $2')
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
}

interface TmcDecoderInfo {
  name: string
  supportsLaneReconciliation: boolean
}

export function useTmcDecoderCatalog(enabled = true) {
  return useQuery(
    ['tmc-decoder-catalog'],
    () =>
      reportsRequest<TmcDecoderInfo[]>({
        url: '/api/v1/TurningMovementCounts/decoders',
        method: 'GET',
      }),
    { enabled, staleTime: 60000, retry: false, useErrorBoundary: false }
  )
}

export function groupTmcSources(
  devices: TmcDevice[],
  catalog: TmcDecoderInfo[] = []
): TmcSource[] {
  const groups = new Map<string, TmcDevice[]>()
  const registered = new Set(catalog.map(({ name }) => name))
  for (const device of devices) {
    if (device.deviceStatus !== 'Active' && device.deviceStatus !== 3) continue

    const configured = (device.deviceConfiguration?.decoders ?? [])
      .map((name) => name?.trim())
      .filter((name) => registered.has(name))
    const legacy = device.deviceProperties?.TmcDecoder ?? device.TmcDecoder
    const legacyNames = typeof legacy === 'string'
      ? legacy.split(',').map((name) => name.trim()).filter(Boolean)
      : []
    const names = configured.length > 0 ? configured : legacyNames
    for (const name of new Set(names)) {
      groups.set(name, [...(groups.get(name) ?? []), device])
    }
  }
  return [
    ATSPM_SOURCE,
    ...Array.from(groups, ([decoder, cameras]) => {
      const deviceIds = cameras.map((d) => d.id!).sort((a, b) => a - b)
      const count = new Set(
        cameras.map(
          (d) =>
            `${d.ipaddress}:${d.deviceConfiguration?.port}/${d.deviceIdentifier?.replace(/-bins$/, '')}`
        )
      ).size
      return {
        key: `devices:${decoder}:${deviceIds.join(',')}`,
        deviceIds,
        decoder,
        name: `${formatDecoderLabel(decoder)} (${count} camera${count === 1 ? '' : 's'})`,
      }
    }),
  ]
}

export const TMC_DEVICE_SOURCES_FLAG_KEY = ['tmc-device-sources-enabled']
export const TMC_DEVICE_SOURCES_FLAG_STALE_TIME = 60000

export const getTmcDeviceSourcesEnabled = () =>
  reportsRequest<boolean>({
    url: '/api/v1/TurningMovementCounts/deviceSourcesEnabled',
    method: 'GET',
  })

export function useTmcSources(location?: Location | null, enabled = true) {
  const flag = useQuery(
    TMC_DEVICE_SOURCES_FLAG_KEY,
    getTmcDeviceSourcesEnabled,
    { enabled, staleTime: TMC_DEVICE_SOURCES_FLAG_STALE_TIME }
  )
  const devicesEnabled = enabled && flag.data === true
  const catalog = useTmcDecoderCatalog(devicesEnabled)
  const loaded =
    Array.isArray(location?.devices) &&
    location.devices.every(
      (d) =>
        d.deviceConfiguration?.decoders !== undefined ||
        d.deviceConfiguration === null
    )
  const devices = useQuery(
    ['tmc-devices', location?.id],
    () => getDeviceActiveDevicesByLocationFromLocationId(location!.id!),
    {
      enabled: enabled && flag.data === true && !!location?.id && !loaded,
      staleTime: 30000,
    }
  )
  const loadingDevices = !loaded && !!location?.id && flag.data === true && devices.isLoading
  const sources =
    devicesEnabled && !catalog.isLoading && !loadingDevices
      ? groupTmcSources(
          normalizeTmcDevices(
            loaded ? location?.devices : devices.data ?? location?.devices
          ),
          catalog.data
        )
      : [ATSPM_SOURCE]
  return {
    sources,
    catalogError: devicesEnabled && catalog.isError,
    retryCatalog: catalog.refetch,
    loading: flag.isLoading || catalog.isLoading || loadingDevices,
  }
}
