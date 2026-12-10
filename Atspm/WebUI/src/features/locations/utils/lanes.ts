// Lane numbers are compared as text, so a lane of any length matches and
// shows as written; converting to a number would turn long ones into "1e+21".
const isLaneNumber = (lane: string) => /^\d+$/.test(lane) && /[1-9]/.test(lane)

// "007" and "7" are the same lane
const laneNumberKey = (lane: string) => lane.replace(/^0+/, '')

const compareLaneNumbers = (a: string, b: string) =>
  a.length - b.length || (a < b ? -1 : a > b ? 1 : 0)

// Drops repeats regardless of case, keeping the first spelling.
const mergeLanes = (lanes: string[]) => {
  const unique = new Map<string, string>()
  for (const lane of lanes) {
    const key = lane.toLowerCase()
    if (!unique.has(key)) unique.set(key, lane)
  }
  return [...unique.values()]
}

// Gaps fill in up to this lane; past it only lanes in use show, so a typo
// like "1000" doesn't draw a thousand lanes.
const FILLED_LANES = 12

const isFilledLane = (key: string) =>
  key.length <= String(FILLED_LANES).length && Number(key) <= FILLED_LANES

// Every lane on an approach: lanes 1 through the highest numbered lane up to
// 12, so lanes no detector is in still show, then any higher lanes in use.
// Lanes are added as numbers only, but a
// named lane already in the data still shows, after the numbered ones, in
// alphabetical order so turning one off doesn't move it.
export const getApproachLanes = (
  laneLists: (string[] | null | undefined)[]
) => {
  const all = laneLists.flatMap((lanes) => lanes ?? [])
  const used = [...new Set(all.filter(isLaneNumber).map(laneNumberKey))]
  const filledTo = Math.max(0, ...used.filter(isFilledLane).map(Number))
  const numbered = [
    ...Array.from({ length: filledTo }, (_, i) => String(i + 1)),
    ...used.filter((key) => !isFilledLane(key)).sort(compareLaneNumbers),
  ]
  const named = mergeLanes(all.filter((lane) => !isLaneNumber(lane))).sort(
    (a, b) => a.localeCompare(b, undefined, { sensitivity: 'base' })
  )
  return [...numbered, ...named]
}

// The lowest lane number not on the strip yet
export const nextLaneNumber = (approachLanes: string[]) => {
  const taken = new Set(approachLanes.filter(isLaneNumber).map(laneNumberKey))
  let next = 1
  while (taken.has(String(next))) next += 1
  return String(next)
}

export const hasLane = (lanes: string[] | null | undefined, slot: string) =>
  (lanes ?? []).some((lane) =>
    isLaneNumber(slot)
      ? isLaneNumber(lane) && laneNumberKey(lane) === laneNumberKey(slot)
      : lane.toLowerCase() === slot.toLowerCase()
  )

// The backend sorts a detector's lanes on save, so a lane turned on just goes
// at the end.
export const toggleLane = (lanes: string[], slot: string) =>
  hasLane(lanes, slot)
    ? lanes.filter((lane) => !hasLane([lane], slot))
    : [...lanes, slot]
