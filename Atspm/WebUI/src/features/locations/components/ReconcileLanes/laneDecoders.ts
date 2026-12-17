import { configRequest, reportsRequest } from '@/lib/axios'
import { useQuery } from 'react-query'

export interface LaneDeviceCapability {
  id: number
  deviceIdentifier?: string
  laneDecoders: string[]
  canReadZones: boolean
  monitoringZoneNames?: string[]
}

export function hasLaneDecoder(device: LaneDeviceCapability) {
  return device.laneDecoders.length > 0
}

export function useLaneCapabilities(locationId?: number) {
  return useQuery(
    ['lane-capabilities', locationId],
    () => reportsRequest<LaneDeviceCapability[]>({
      url: `/api/v1/LaneReconciliation/capabilities/${locationId}`,
      method: 'GET',
    }),
    { enabled: !!locationId, staleTime: 30000, retry: false }
  )
}

// Configuration stays in Config API. Its provider is selected from the saved device,
// independently of the report decoder that supplies observed movement counts.
export async function readDeviceZones(configurationDeviceId: number, signal?: AbortSignal): Promise<string[]> {
  const names = await configRequest<string[]>({
    url: '/Detector/retrieveDetectionData',
    method: 'POST',
    data: { configurationDeviceId },
    signal,
  })
  if (!Array.isArray(names) || names.some((name) => typeof name !== 'string' || !name.trim()))
    throw new Error('Invalid zone inventory response')
  if (new Set(names).size !== names.length)
    throw new Error('Duplicate zone names on the device')
  return names
}
