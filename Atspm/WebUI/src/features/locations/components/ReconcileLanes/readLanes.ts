import { reportsRequest } from '@/lib/axios'
import { addDays, format, parseISO } from 'date-fns'
import { readDeviceZones, type LaneDeviceCapability } from './laneDecoders'
import type { LaneComparisonInput } from './laneReviewContract'
import type { ZoneEvidence, ZoneInventory } from './reconcileLanes'

/** What the cameras reported for a day. It doesn't depend on the saved lanes, so edits can reuse it. */
export type LaneReading = Omit<LaneComparisonInput, 'approaches' | 'minimum'>

export async function readLanes(
  { locationId, locationIdentifier, devices, decoder, date }: {
    locationId: number
    locationIdentifier?: string | null
    devices: LaneDeviceCapability[]
    decoder: string
    date: string
  },
  signal: AbortSignal
): Promise<LaneReading> {
  const chosen = devices
    .filter((device) => device.laneDecoders.includes(decoder))
    .sort((a, b) => a.id - b.id)
  const result = await reportsRequest<{
    zoneEvidence: ZoneEvidence[]
    sourceDeviceIds: number[]
    warnings: string[]
  }>({
    url: '/api/v1/LaneReconciliation/evidence',
    method: 'POST',
    data: {
      locationIdentifier,
      locationId,
      deviceIds: chosen.map((d) => d.id),
      decoder,
      start: `${date}T00:00`,
      end: format(addDays(parseISO(date), 1), "yyyy-MM-dd'T'00:00'"),
      binSize: 15,
    },
    signal,
  })
  if (
    !Array.isArray(result.zoneEvidence) ||
    !Array.isArray(result.sourceDeviceIds) ||
    result.sourceDeviceIds.length === 0 ||
    result.sourceDeviceIds.some((id) => !chosen.some((d) => d.id === id))
  )
    throw new Error(
      'The lane evidence response is incomplete or contains unexpected devices.'
    )
  // The decoder resolves index/serial aliases. Use its selection for inventory too,
  // including cameras with no returned bins; evidence alone is not an inventory.
  const inventory: ZoneInventory[] = await Promise.all(
    chosen
      .filter((d) => result.sourceDeviceIds.includes(d.id))
      .map(async (d) => {
        const source = { deviceId: d.id, monitoringNames: d.monitoringZoneNames }
        if (!d.canReadZones)
          return { ...source, names: [], error: 'No compatible zone provider is configured for this device.' }
        try {
          return { ...source, names: await readDeviceZones(d.id, signal) }
        } catch (error) {
          const data = (error as { response?: { data?: string | { error?: { message?: string } } } }).response?.data
          const detail = typeof data === 'string' ? data : data?.error?.message
          return { ...source, names: [], error: detail ? `Get Zones failed: ${detail}` : 'Get Zones failed; verify the device connection and compatible zone provider.' }
        }
      })
  )
  return {
    inventory,
    evidence: result.zoneEvidence,
    // A camera handled by another decoder can own the existing zone.
    allowZoneRepair: devices.every((device) => device.laneDecoders.includes(decoder)),
    sourceWarnings: result.warnings ?? [],
  }
}
