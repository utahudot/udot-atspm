import { analyzeLaneReview } from '@/server/laneReconciliation/analyzeLaneReview'
import type { NextApiRequest, NextApiResponse } from 'next'
import { z } from 'zod'

const code = z.union([z.number().int(), z.string()])
const detector = z.object({
  detectorChannel: code.nullish(),
  dectectorIdentifier: z.string().nullish(),
  dateDisabled: z.string().nullish(),
  laneNumber: code.nullish(),
  laneType: code.nullish(),
  movementType: code.nullish(),
})
const approach = z.object({
  description: z.string().nullish(),
  directionTypeId: code.nullish(),
  protectedPhaseNumber: z.number().int().nullish(),
  permissivePhaseNumber: z.number().int().nullish(),
  isProtectedPhaseOverlap: z.boolean().nullish(),
  isPermissivePhaseOverlap: z.boolean().nullish(),
})
const count = z.number().int().nonnegative()
const request = z.object({
  approaches: z.array(approach.extend({
    id: z.number().int(),
    detectors: z.array(detector.extend({ id: z.number().int() })).max(1024),
  })).max(128),
  inventory: z.array(z.object({
    deviceId: z.number().int(),
    names: z.array(z.string()),
    monitoringNames: z.array(z.string()).optional(),
    error: z.string().optional(),
  })).max(128),
  evidence: z.array(z.object({
    deviceId: z.number().int(),
    zoneName: z.string().nullable(),
    zoneId: z.number().int().nullish(),
    through: count,
    left: count,
    right: count,
    bins: count,
  })).max(8192),
  minimum: count.positive(),
  allowZoneRepair: z.boolean(),
  sourceWarnings: z.array(z.string()),
  reference: z.object({
    name: z.string().nullish(),
    approaches: z.array(approach.extend({ detectors: z.array(detector).max(1024).nullish() })).max(128),
  }).optional(),
})

export default function handler(req: NextApiRequest, res: NextApiResponse) {
  res.setHeader('Cache-Control', 'no-store')
  if (req.method !== 'POST') {
    res.setHeader('Allow', 'POST')
    return res.status(405).json({ message: 'Use POST to compare lanes.' })
  }

  const input = request.safeParse(req.body)
  if (!req.headers['content-type']?.startsWith('application/json') || !input.success) {
    return res.status(400).json({ message: 'Invalid lane comparison inputs.' })
  }
  return res.status(200).json(analyzeLaneReview(input.data))
}
