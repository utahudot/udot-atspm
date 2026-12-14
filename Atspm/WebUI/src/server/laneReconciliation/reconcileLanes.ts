import type { LaneComparisonInput } from '@/features/locations/components/ReconcileLanes/laneReviewContract'
import {
  active,
  defaultMinimumObservedCount,
  eligible,
  isExitLane,
  movementLabels,
  movementName,
  movements,
  zoneEvidenceLabel,
  type LaneReview,
  type Recommendation,
  type ZoneEvidence,
  type ZoneInventory,
} from '@/features/locations/components/ReconcileLanes/reconcileLanes'

type ComparableApproach = LaneComparisonInput['approaches'][number]
type ComparableDetector = ComparableApproach['detectors'][number]

const flatten = (approaches: ComparableApproach[]) =>
  approaches.flatMap((a) => a.detectors.map((d) => ({ a, d })))

const removalLabel = (d: ComparableDetector, removed: string[]) =>
  `Remove Channel ${d.detectorChannel} zone ${d.dectectorIdentifier} ${removed.map((m) => movementLabels[m] ?? m).join(' + ')}`

function movementCountLabel(movement: string, counts: Record<string, number>) {
  const total = counts.T + counts.L + counts.R
  const share = total ? (100 * counts[movement]) / total : 0
  const percentage = share > 0 && share < 0.1 ? '<0.1' : share.toFixed(1)
  return `${counts[movement]} ${movementLabels[movement]} (${percentage}%)`
}

function zoneCountExplanation(row: ZoneEvidence, counts: Record<string, number>) {
  const totals = ['T', 'L', 'R'].map(movement => movementCountLabel(movement, counts))
  return `Device ${row.deviceId} reported ${totals.join(', ')} across ${row.bins} returned bins for zone ${row.zoneName}.`
}

/** The current location already includes its template. Match exact configured zone names without a naming convention. */
export function reconcileLanes(
  approaches: ComparableApproach[],
  inventory: ZoneInventory[],
  evidence: ZoneEvidence[],
  minimum = defaultMinimumObservedCount,
  allowZoneRepair = true
): LaneReview {
  const recommendations: Recommendation[] = []
  const warnings: string[] = []
  const warningActions: Record<string, string> = Object.create(null)
  const addWarning = (description: string, action: string) => {
    warnings.push(description)
    warningActions[description] = action
  }
  const unusedZones: LaneReview['unusedZones'] = []
  const manualActions: LaneReview['manualActions'] = []
  const monitoringZones = inventory.flatMap(({ deviceId, names, monitoringNames }) =>
    (monitoringNames ?? [])
      .filter((name) => names.includes(name) || evidence.some((row) => row.deviceId === deviceId && row.zoneName === name))
      .map((name) => ({ name, deviceId }))
  )
  // Detector identifiers are shared across cameras. Keep a known monitoring name out of editable findings.
  const monitoringNames = new Set(monitoringZones.map(({ name }) => name))
  const configured = flatten(approaches).filter(({ d }) =>
    eligible(d) && !monitoringNames.has(d.dectectorIdentifier ?? '')
  )
  // Build indexes once rather than rescanning every detector and bin row per lane.
  const groups = new Map<string, typeof configured>()
  for (const entry of configured) {
    const name = entry.d.dectectorIdentifier ?? ''
    const group = groups.get(name) ?? []
    group.push(entry)
    groups.set(name, group)
  }
  const assignments = new Map(
    [...groups].map(([name, group]) => {
      const assigned = group.flatMap(
        ({ d }) => movements[movementName(d.movementType)] ?? []
      )
      return [
        name,
        {
          assigned: new Set(assigned),
          overlap: new Set(assigned).size !== assigned.length,
        },
      ]
    })
  )
  const evidenceByDevice = new Map<number, Map<string, ZoneEvidence[]>>()
  for (const row of evidence) {
    if (!row.zoneName?.trim()) {
      addWarning(
        `${zoneEvidenceLabel(row)} on device ${row.deviceId}: configure a zone name before matching lanes.`,
        'Verify the zone name in the camera configuration'
      )
      continue
    }
    if (row.bins === 0) continue // No observations: use the missing-evidence review.
    const zones =
      evidenceByDevice.get(row.deviceId) ?? new Map<string, ZoneEvidence[]>()
    const rows = zones.get(row.zoneName) ?? []
    rows.push(row)
    zones.set(row.zoneName, rows)
    evidenceByDevice.set(row.deviceId, zones)
  }
  const owners = new Map<string, number[]>()
  for (const camera of inventory) {
    if (camera.error)
      addWarning(
        `Device ${camera.deviceId}: zone inventory unavailable (${camera.error}). Missing zones cannot be verified.`,
        'Restore the camera zone inventory and rerun the comparison'
      )
    else
      for (const name of new Set(camera.names))
        if (!monitoringNames.has(name))
          owners.set(name, [...(owners.get(name) ?? []), camera.deviceId])
  }
  const completeInventory =
    inventory.length > 0 && inventory.every((i) => !i.error)
  for (const { d } of configured) {
    const label = `Channel ${d.detectorChannel}, zone ${d.dectectorIdentifier || '(unassigned)'}`
    const name = d.dectectorIdentifier ?? ''
    const devices = owners.get(name) ?? []
    if (devices.length !== 1) {
      if (devices.length > 1)
        addWarning(
          `${label}: zone name occurs on multiple devices. The importer matches names; verify uniqueness before applying changes.`,
          'Check which camera owns this zone'
        )
      else if (completeInventory) {
        addWarning(
          `${label}: not returned by the devices. Verify the assignment or camera configuration; do not delete the lane automatically.`,
          'Check the saved zone identifier against the camera'
        )
        manualActions.push({ warning: warnings[warnings.length - 1], zone: name, detectorIds: [d.id], remove: true })
      }
      continue
    }
    if (!completeInventory) continue // Another unreachable device could own the same zone name.
    const rows = evidenceByDevice.get(devices[0])?.get(name) ?? []
    if (rows.length !== 1) {
      addWarning(
        `${label}: no unambiguous bin evidence in the selected period.`,
        'Check the camera counts for the selected date'
      )
      if (
        name.trim() &&
        ['V', '1'].includes(String(d.laneType)) &&
        rows.length === 0
      )
        recommendations.push({
          id: `remove-${d.id}`,
          warning: warnings[warnings.length - 1],
          detectorId: d.id,
          remove: true,
          description: removalLabel(
            d,
            movements[movementName(d.movementType)] ?? [
              movementName(d.movementType),
            ]
          ),
        })
      continue
    }
    const counts: Record<string, number> = {
      T: rows[0].through,
      L: rows[0].left,
      R: rows[0].right,
    }
    const group = groups.get(name)!
    const { assigned, overlap } = assignments.get(name)!
    if (overlap) {
      if (group[0].d.id === d.id) {
        addWarning(
          `Zone ${name}: overlapping movement assignments can double-count vehicles. Review channels ${group.map((r) => r.d.detectorChannel).join(', ')}.`,
          'Check which detector should count each movement'
        )
        manualActions.push({ warning: warnings[warnings.length - 1], zone: name, detectorIds: group.map(({ d }) => d.id), remove: true })
      }
      continue
    }
    const declared = movements[movementName(d.movementType)]
    if (!declared || !['V', '1'].includes(String(d.laneType))) {
      const exit = isExitLane(d.laneType)
      addWarning(
        exit
          ? `${label}, is configured as an Exit detector. An exit zone can count vehicles leaving from several approaches.`
          : `${label}: the saved detector type or movement needs review.`,
        exit
          ? 'Verify the zone monitors departing traffic and keep the Exit type if confirmed'
          : 'Review the detector lane type and movement'
      )
      manualActions.push({ warning: warnings[warnings.length - 1], zone: name, detectorIds: [d.id] })
      continue
    }
    const unassigned = Object.keys(counts).filter(
      (m) => counts[m] > 0 && !assigned.has(m)
    )
    const qualifying = unassigned.filter((movement) => counts[movement] >= minimum)
    if (group.length === 1 && declared.length === 1 && counts[declared[0]] < minimum && qualifying.length) {
      const configuredCount = movementCountLabel(declared[0], counts)
      const observed = qualifying.map((movement) => movementCountLabel(movement, counts)).join(', ')
      const warning = `Verify the camera zone and permitted movement for channel ${d.detectorChannel}, zone ${name}. The camera recorded ${configuredCount} for the configured movement, below the minimum of ${minimum}, and ${observed} for unassigned movements.`
      addWarning(warning, 'Check the camera zone and the movement assigned to this detector')
      manualActions.push({ warning, zone: name, detectorIds: [d.id] })
      continue
    }
    const absent = declared.filter((m) => counts[m] === 0)
    const retained = declared.filter((m) => !absent.includes(m))
    if (declared.includes('T') && counts.T === 0 && retained.length === 1 &&
        ['L', 'R'].includes(retained[0])) {
      recommendations.push({
        id: `remove-${d.id}`,
        detectorId: d.id,
        action: 'turnOnly',
        movements: retained,
        description: `${zoneCountExplanation(rows[0], counts)} Channel ${d.detectorChannel} includes Through in its configuration. Confirm the permitted lane movement before removing Through. Zero observed counts can occur on a lane that allows through traffic.`,
      })
      continue
    }
    if (absent.length) {
      addWarning(
        `${label}: no ${absent.join('/')} observed. Zero counts do not establish a turn-only lane; verify permitted movements before choosing removal.`,
        'Confirm the permitted movements before removing a movement'
      )
      const retainedType = Object.keys(movements).find(
        (key) =>
          movements[key].length === retained.length &&
          retained.every((movement) => movements[key].includes(movement))
      )
      // Removal narrows this entry; splitting is a separate, explicit choice.
      // ATSPM has no combined LR type, so that case needs a manual review.
      if (!retained.length || retainedType)
        recommendations.push({
          id: `remove-${d.id}`,
          warning: warnings[warnings.length - 1],
          detectorId: d.id,
          ...(retainedType ? { movements: [retainedType] } : { remove: true }),
          description: removalLabel(d, absent),
        })
      else
        addWarning(
          `${label}: the remaining Left/Right movements cannot be represented by one entry. Review and split the lane before removing Through.`,
          'Review whether separate Left and Right detectors are needed'
        )
    }
    // Do not infer which of several physical lanes sharing a zone should receive another movement.
    const samePhysicalLane = group.every(
      ({ a, d: other }) =>
        a.id === group[0].a.id &&
        Number(other.laneNumber) > 0 &&
        Number(other.laneNumber) === Number(d.laneNumber) &&
        ['V', '1'].includes(String(other.laneType))
    )
    if (group.length > 1 && unassigned.length && !samePhysicalLane) {
      addWarning(
        `Zone ${name}: unassigned ${unassigned.join('/')} observed across multiple configured lanes; verify which lane serves it.`,
        'Verify which physical lane serves the observed movement'
      )
      if (group[0].d.id === d.id) manualActions.push({ warning: warnings[warnings.length - 1], zone: name, detectorIds: [], add: true, movements: unassigned })
      continue
    }
    // Shared movement entries need only one proposal for the missing movement.
    const enough =
      group[0].d.id === d.id
        ? qualifying
        : []
    const lowVolume = unassigned.filter((movement) => counts[movement] < minimum)
    if (lowVolume.length) {
      const observed = lowVolume.map((movement) => movementCountLabel(movement, counts)).join(', ')
      addWarning(
        `${label}: low-volume unassigned movements below the minimum of ${minimum} (${observed}).`,
        `Verify the lane permits ${lowVolume.map((movement) => movementLabels[movement]).join(' or ')} before adding a detector`
      )
      if (group[0].d.id === d.id) manualActions.push({ warning: warnings[warnings.length - 1], zone: name, detectorIds: [], add: true, movements: lowVolume })
    }
    if (Number(d.laneNumber) > 0 && (declared.length > 1 || enough.length)) {
      const next = [...new Set([...declared, ...enough])]
      const proposals =
        declared.length === 1
          ? enough.map((movement) => [declared[0], movement])
          : [next]
      proposals.forEach((proposal, index) => {
        const newMovements = proposal.filter((movement) => enough.includes(movement))
        const observed = newMovements.map((movement) => movementCountLabel(movement, counts))
        const reasons = []
        const splitThroughTurn = group.length === 1 && declared.length > 1 &&
          declared.includes('T') && proposal.includes('T') && proposal.every(movement => counts[movement] > 0)
        if (declared.length > 1) {
          reasons.push(`Channel ${d.detectorChannel} combines ${declared.map((movement) => movementLabels[movement]).join(' and ')}. This suggestion gives each movement its own entry on the same lane.`)
        }
        if (observed.length) {
          reasons.push(`The camera reported ${observed.join(', ')} for unassigned movements. Each meets the minimum of ${minimum} for the selected period. Percentages are shares of the zone’s observed turning movements.`)
        }
        if (splitThroughTurn || (observed.length && proposal.includes('T'))) {
          reasons.push(zoneCountExplanation(rows[0], counts))
        }
        if (splitThroughTurn) {
          reasons.push('Confirm that these counts come from this lane. The split keeps one channel for each movement, with the same zone and lane number.')
        }
        recommendations.push({
          id: `movements-${d.id}${index ? `-${proposal[1]}` : ''}`,
          detectorId: d.id,
          independentAddition: declared.length === 1,
          ...(splitThroughTurn ? { action: 'splitThroughTurn' as const } : {}),
          movements: proposal,
          movementEvidence: { counts, minimum },
          description: reasons.join(' '),
        })
      })
    } else if (enough.length) {
      addWarning(
        `${label}: unassigned ${enough.join('/')} observed; configured lane number needs verification before recommending a split.`,
        'Check the configured lane number'
      )
      manualActions.push({ warning: warnings[warnings.length - 1], zone: name, detectorIds: [d.id] })
    }
  }
  // Prefer repairing an existing single-movement entry on the same physical
  // lane over creating a duplicate. An absent zone is evidence to review, not
  // permission to remap a detector automatically.
  const repairs = new Map<Recommendation, (typeof configured)[number]>()
  const ambiguous = new Set<Recommendation>()
  for (const proposal of recommendations) {
    if (!proposal.independentAddition || proposal.movements?.length !== 2)
      continue
    const source = configured.find(({ d }) => d.id === proposal.detectorId)!
    const candidates = configured.filter(
      ({ a, d }) =>
        a.id === source.a.id &&
        Number(d.laneNumber) > 0 &&
        Number(d.laneNumber) === Number(source.d.laneNumber) &&
        ['V', '1'].includes(String(d.laneType)) &&
        movementName(d.movementType) === proposal.movements![1] &&
        !owners.has(d.dectectorIdentifier ?? '')
    )
    if (candidates.length && !allowZoneRepair) {
      ambiguous.add(proposal)
      addWarning(
        `Zone ${source.d.dectectorIdentifier}: another configured decoder may own the existing turn detector. Verify device ownership before changing its zone; no additional detector is recommended.`,
        'Check which camera owns the existing detector'
      )
    } else if (candidates.length === 1) repairs.set(proposal, candidates[0])
    else if (candidates.length > 1) {
      ambiguous.add(proposal)
      addWarning(
        `Zone ${source.d.dectectorIdentifier}: several existing ${movementLabels[proposal.movements[1]]} detectors could share this zone (channels ${candidates.map(({ d }) => d.detectorChannel).join(', ')}). Verify which detector to reassign; no additional detector is recommended.`,
        'Identify which existing detector belongs to the zone'
      )
    }
  }
  for (const [proposal, candidate] of repairs) {
    if (
      [...repairs.values()].filter(({ d }) => d.id === candidate.d.id).length >
      1
    ) {
      ambiguous.add(proposal)
      addWarning(
        `Channel ${candidate.d.detectorChannel}: multiple camera zones could match this detector. Verify the zone assignment manually.`,
        'Verify the detector’s zone assignment in the camera view'
      )
      continue
    }
    const source = configured.find(({ d }) => d.id === proposal.detectorId)!.d
    const from = candidate.d.dectectorIdentifier ?? ''
    const to = source.dectectorIdentifier!
    const row = evidenceByDevice.get(owners.get(to)?.[0] ?? -1)?.get(to)?.[0]
    const shareThroughTurn = proposal.movements!.includes('T') &&
      proposal.movements!.some(movement => movement === 'L' || movement === 'R')
    Object.assign(proposal, {
      id: `zone-${candidate.d.id}`,
      detectorId: candidate.d.id,
      independentAddition: false,
      movements: undefined,
      zoneChange: { from, to },
      ...(shareThroughTurn && row && proposal.movementEvidence
        ? {
            action: 'shareZone',
            sharedZoneDetectorId: source.id,
            description: `${zoneCountExplanation(row, proposal.movementEvidence.counts)} Channels ${source.detectorChannel} and ${candidate.d.detectorChannel} are separate movement entries on lane ${source.laneNumber}. Channel ${candidate.d.detectorChannel} uses ${from || 'a blank zone identifier'}, which has no match in the returned zone inventory. Confirm both detectors use zone ${to}.`,
          }
        : { description: `Change Channel ${candidate.d.detectorChannel} zone ${from || '(unassigned)'} to ${to}` }),
    })
  }
  for (let i = recommendations.length - 1; i >= 0; i--)
    if (ambiguous.has(recommendations[i])) recommendations.splice(i, 1)
  const allAssigned = new Set(
    flatten(approaches)
      .filter(({ d }) => active(d))
      .map(({ d }) => d.dectectorIdentifier)
  )
  for (const [name, devices] of owners) {
    // Zones used exclusively on channels 1–64 are deliberately outside this review.
    if (!allAssigned.has(name)) {
      const warning = `Unused zone ${name} (device ${devices.join(', ')}): no configured detector uses it. Assign only after verifying its purpose.`
      addWarning(warning, 'Check what the zone monitors before assigning a detector')
      if (name.trim()) unusedZones.push({ name, deviceIds: devices, warning })
    }
  }
  for (const row of evidence)
    if (
      row.zoneName?.trim() &&
      !monitoringNames.has(row.zoneName) &&
      !owners.get(row.zoneName)?.includes(row.deviceId)
    )
      addWarning(
        `Bin zone ${row.zoneName} on device ${row.deviceId} is absent from the current inventory; configuration may have changed.`,
        'Check whether the camera zone was renamed or removed'
      )
  return { recommendations, warnings: [...new Set(warnings)], warningActions, unusedZones, manualActions, monitoringZones }
}

/** Reserve distinct defaults across proposals, including channels on disabled entries. */
export function suggestLaneChannels(
  approaches: ComparableApproach[],
  recommendations: Recommendation[],
  preferredChannels?: ReadonlyMap<string, (number | undefined)[]>
): Record<string, string[]> {
  const used = new Set(
    flatten(approaches).map(({ d }) => Number(d.detectorChannel))
  )
  // Allocate template matches before filling gaps so earlier fallbacks cannot take them.
  const reserved = new Map<string, (number | undefined)[]>()
  for (const recommendation of recommendations) {
    reserved.set(recommendation.id, (recommendation.movements?.slice(1) ?? []).map((_, index) => {
      const preferred = preferredChannels?.get(recommendation.id)?.[index]
      if (preferred === undefined || !Number.isInteger(preferred) || preferred <= 64 || used.has(preferred))
        return undefined
      used.add(preferred)
      return preferred
    }))
  }

  let next = 65
  return Object.fromEntries(
    recommendations.map((r) => [
      r.id,
      (reserved.get(r.id) ?? []).map(preferred => {
        if (preferred !== undefined) return String(preferred)
        while (used.has(next)) next++
        used.add(next)
        return String(next++)
      }),
    ])
  )
}
