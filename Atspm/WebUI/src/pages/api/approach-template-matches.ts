import { directionCode } from '@/server/directionCode'
import type { NextApiRequest, NextApiResponse } from 'next'
import { z } from 'zod'

const number = z.number().int()
const assignment = z.object({
  protectedPhaseNumber: number.nullish(),
  isProtectedPhaseOverlap: z.boolean().nullish(),
  permissivePhaseNumber: number.nullish(),
  isPermissivePhaseOverlap: z.boolean().nullish(),
  directionTypeId: z.union([z.string(), number]).nullish().transform(directionCode),
})
const request = z.object({
  phases: z.array(number).max(256),
  overlaps: z.array(number).max(256),
  channels: z.array(number).max(4096),
  approaches: z.array(assignment.extend({ id: number })).max(128),
  template: z.array(assignment.extend({
    detectors: z.array(z.object({
      detectorChannel: number.nullish(),
      dateDisabled: z.string().nullish(),
    })).max(1024).nullish(),
  })).max(128),
})

export interface ApproachTemplateMatches {
  phases: Record<number, { approachIndex: number; permissive: boolean; destinationId?: number }>
  overlaps: ApproachTemplateMatches['phases']
  channels: Record<number, { approachIndex: number; detectorIndex: number; destinationId?: number }>
}

export default function handler(req: NextApiRequest, res: NextApiResponse) {
  res.setHeader('Cache-Control', 'no-store')
  if (req.method !== 'POST') {
    res.setHeader('Allow', 'POST')
    return res.status(405).json({ message: 'Use POST to compare template assignments.' })
  }
  const parsed = request.safeParse(req.body)
  if (!req.headers['content-type']?.startsWith('application/json') || !parsed.success) {
    return res.status(400).json({ message: 'Invalid template comparison inputs.' })
  }
  const { phases, overlaps, channels, approaches, template } = parsed.data
  const matches: ApproachTemplateMatches = { phases: {}, overlaps: {}, channels: {} }
  const sameDirection = (source: z.infer<typeof assignment>, current: z.infer<typeof assignment>) =>
    !source.directionTypeId || source.directionTypeId === 'NA' ||
    current.directionTypeId === source.directionTypeId
  const matchPhases = (numbers: number[], overlap: boolean) => {
    const results = overlap ? matches.overlaps : matches.phases
    for (const phase of numbers) {
      const candidates = template.flatMap((approach, approachIndex) => {
        if (approach.protectedPhaseNumber === phase && !!approach.isProtectedPhaseOverlap === overlap)
          return [{ approachIndex, permissive: false }]
        if (approach.permissivePhaseNumber === phase && !!approach.isPermissivePhaseOverlap === overlap)
          return [{ approachIndex, permissive: true }]
        return []
      })
      if (candidates.length !== 1) continue

      const match = candidates[0]
      const source = template[match.approachIndex]
      const destinations = approaches.filter((current) => sameDirection(source, current) &&
        (match.permissive
          ? !current.permissivePhaseNumber && (source.protectedPhaseNumber ?? 0) > 0 &&
            current.protectedPhaseNumber === source.protectedPhaseNumber &&
            !!current.isProtectedPhaseOverlap === !!source.isProtectedPhaseOverlap
          : !current.protectedPhaseNumber && (source.permissivePhaseNumber ?? 0) > 0 &&
            current.permissivePhaseNumber === source.permissivePhaseNumber &&
            !!current.isPermissivePhaseOverlap === !!source.isPermissivePhaseOverlap))
      results[phase] = destinations.length === 1
        ? { ...match, destinationId: destinations[0].id }
        : match
    }
  }
  matchPhases(phases, false)
  matchPhases(overlaps, true)

  const foundChannels = new Set(channels)
  const candidates = new Map<number, ApproachTemplateMatches['channels'][number][]>()
  template.forEach((approach, approachIndex) => {
    const destinations = approaches.filter((current) =>
      (approach.protectedPhaseNumber ?? 0) > 0 &&
      current.protectedPhaseNumber === approach.protectedPhaseNumber &&
      !!current.isProtectedPhaseOverlap === !!approach.isProtectedPhaseOverlap &&
      sameDirection(approach, current)
    )
    approach.detectors?.forEach((detector, detectorIndex) => {
      const channel = detector.detectorChannel
      if (channel == null || !foundChannels.has(channel) || detector.dateDisabled) return
      const existing = candidates.get(channel) ?? []
      existing.push({ approachIndex, detectorIndex,
        destinationId: destinations.length === 1 ? destinations[0].id : undefined })
      candidates.set(channel, existing)
    })
  })
  for (const [channel, entries] of candidates) {
    if (entries.length === 1) matches.channels[channel] = entries[0]
  }
  return res.status(200).json(matches)
}
