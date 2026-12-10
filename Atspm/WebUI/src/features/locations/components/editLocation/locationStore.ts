// #region license
// Copyright 2026 Utah Departement of Transportation
// for WebUI - locationStore.ts
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//http://www.apache.org/licenses/LICENSE-2.
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// #endregion
import {
  Approach,
  deleteApproachFromKey,
  deleteDetectorFromKey,
  Detector,
  Location,
} from '@/api/config'
import { devtools } from 'zustand/middleware'
import { createWithEqualityFn } from 'zustand/traditional'

export interface ConfigLocation extends Omit<Location, 'id' | 'approaches'> {
  id: number
}

export interface ConfigApproach
  extends Omit<Approach, 'id' | 'detectors' | 'protectedPhaseNumber'> {
  id: number
  index?: number
  open?: boolean
  isNew?: boolean
  detectors: ConfigDetector[]
  protectedPhaseNumber: number | null
}

export interface ConfigDetector extends Omit<Detector, 'id' | 'approachId'> {
  id: number
  approachId?: number
  isNew?: boolean
}

interface LocationSlice {
  location: ConfigLocation | null
  errors: Record<string, { error: string; id: string }> | null
  warnings: Record<string, { warning: string; id: string }> | null

  setLocation: (location: ConfigLocation | null) => void
  handleLocationEdit: (name: string, value: string) => void

  setErrors: (
    errors: Record<string, { error: string; id: string }> | null
  ) => void
  setWarnings: (
    warnings: Record<string, { warning: string; id: string }> | null
  ) => void
  clearErrorsAndWarnings: () => void
}

interface ApproachSlice {
  approaches: ConfigApproach[]
  savedApproaches: ConfigApproach[] //used to check for unsaved changes
  hasUnsavedChanges: () => boolean
  channelMap: Map<number, number>
  // Lanes each approach's lane strip keeps showing until the approach is
  // saved, even once no detector is in them
  keptLanes: Record<number, string[]>
  keepLanes: (approachId: number, lanes: string[]) => void
  // Changes a detector's lanes, keeping its old ones on the strip until save
  setDetectorLanes: (
    approachId: number,
    detectorId: number,
    lanes: string[]
  ) => void

  updateApproaches: (newApproaches: ConfigApproach[]) => void
  addApproach: () => void
  updateApproach: (updatedApproach: ConfigApproach) => void
  updateSavedApproach: (updatedApproach: ConfigApproach) => void
  updateSavedApproaches: (updatedApproaches: ConfigApproach[]) => void
  resetApproaches: () => void
  copyApproach: (approach: ConfigApproach) => void
  deleteApproach: (approach: ConfigApproach) => void
  resetStore: () => void

  addDetector: (approachId: number) => void
  updateDetector: (detectorId: number, name: string, val: unknown) => void
  deleteDetector: (approachId: number, detectorId: number) => void
}

export type LocationStore = LocationSlice & ApproachSlice

export const useLocationStore = createWithEqualityFn<LocationStore>()(
  devtools((set, get) => ({
    location: null,
    errors: null,
    warnings: null,
    savedApproaches: [],

    setLocation: (location) => {
      const approachList = location?.approaches ?? []
      const newMap = new Map<number, number>()
      approachList.forEach((approach) =>
        approach.detectors.forEach((detector) =>
          newMap.set(detector.id, detector.detectorChannel || 0)
        )
      )

      set((state) => ({
        location: location ? location : null,
        approaches: approachList,
        savedApproaches: JSON.parse(JSON.stringify(approachList)),
        channelMap: newMap,
        // Edits to the same location, such as its general options, keep the
        // lanes; another location starts fresh
        keptLanes:
          location && location.id === state.location?.id ? state.keptLanes : {},
      }))
    },

    hasUnsavedChanges: () => {
      const { approaches, savedApproaches } = get()
      if (approaches.length !== savedApproaches.length) return true

      const stable = (obj: any) => JSON.stringify(normalize(obj))

      for (const a of approaches) {
        const saved = savedApproaches.find((s) => s.id === a.id)
        if (!saved) return true

        if (
          stable(withSortedLanes(stripUIFlags(a))) !==
          stable(withSortedLanes(stripUIFlags(saved)))
        )
          return true
      }
      return false
    },

    handleLocationEdit: (name, value) => {
      set((state) => ({
        location: state.location
          ? { ...state.location, [name]: value }
          : state.location,
      }))
    },

    setErrors: (errors) => set({ errors }),
    setWarnings: (warnings) => set({ warnings }),
    clearErrorsAndWarnings: () => set({ errors: null, warnings: null }),

    approaches: [],
    channelMap: new Map(),
    keptLanes: {},

    keepLanes: (approachId, lanes) => {
      set((state) => ({
        keptLanes: withKept(state.keptLanes, approachId, lanes),
      }))
    },

    setDetectorLanes: (approachId, detectorId, lanes) => {
      const { approaches, keptLanes } = get()
      // Looked up by approach too: a copied detector's temporary id can
      // match a real detector's on another approach
      const owner = approaches.find((a) => a.id === approachId)
      const detector = owner?.detectors.find((d) => d.id === detectorId)
      if (!owner || !detector) return

      set({
        approaches: approaches.map((approach) =>
          approach === owner
            ? {
                ...approach,
                detectors: approach.detectors.map((d) =>
                  d === detector ? { ...d, laneIdentifiers: lanes } : d
                ),
              }
            : approach
        ),
        keptLanes: withKept(
          keptLanes,
          owner.id,
          detector.laneIdentifiers ?? []
        ),
      })
    },

    updateApproaches: (newApproaches) => {
      set(() => ({ approaches: newApproaches }))
    },

    updateApproach: (updatedApproach) => {
      const { approaches } = get()
      const idx = approaches.findIndex((a) => a.id === updatedApproach.id)

      if (idx === -1) {
        set({ approaches: [...approaches, updatedApproach] })
        return
      }

      const copy = [...approaches]
      copy[idx] = updatedApproach
      set({ approaches: copy })
    },

    updateSavedApproach: (updatedApproach) => {
      const { savedApproaches, keptLanes } = get()
      const idx = savedApproaches.findIndex((a) => a.id === updatedApproach.id)
      // Saving drops the lanes no detector is in
      const lanesAfterSave = withoutApproach(keptLanes, updatedApproach.id)

      if (idx === -1) {
        set({
          savedApproaches: [...savedApproaches, updatedApproach],
          keptLanes: lanesAfterSave,
        })
        return
      }

      const copy = [...savedApproaches]
      copy[idx] = updatedApproach
      set({ savedApproaches: copy, keptLanes: lanesAfterSave })
    },

    updateSavedApproaches: (updatedApproaches) => {
      set({ savedApproaches: updatedApproaches })
    },

    resetApproaches: () => {
      const { savedApproaches } = get()
      set({
        approaches: JSON.parse(JSON.stringify(savedApproaches)),
        keptLanes: {},
      })
    },

    addApproach: () => {
      const { location, approaches } = get()
      const id = Math.round(Math.random() * 10000)
      const index = approaches.length

      const newApproach: ConfigApproach = {
        id,
        index,
        description: 'New Approach',
        isNew: true,
        detectors: [],
        isProtectedPhaseOverlap: false,
        isPermissivePhaseOverlap: false,
        isPedestrianPhaseOverlap: false,
        permissivePhaseNumber: null,
        pedestrianPhaseNumber: null,
        pedestrianDetectors: '',
        locationId: location?.id,
        directionType: {
          id: '0',
          abbreviation: 'NA',
          description: 'Unknown',
          displayOrder: 0,
        },
        protectedPhaseNumber: null,
      }

      set({ approaches: [newApproach, ...approaches] })
    },

    copyApproach: (approach) => {
      const { approaches, keptLanes } = get()
      const newApproach: ConfigApproach = {
        ...approach,
        id: Math.round(Math.random() * 10000),
        index: approaches.length,
        isNew: true,
        description: `${approach.description} (copy)`,
        detectors: approach.detectors.map(({ id, ...rest }) => ({
          ...rest,
          id: Math.round(Math.random() * 10000),
          isNew: true,
          detectorChannel: null,
        })),
      }
      set({
        approaches: [...approaches, newApproach],
        // The copy's lane strip matches the original's
        keptLanes: withKept(
          keptLanes,
          newApproach.id,
          keptLanes[approach.id] ?? []
        ),
      })
    },

    deleteApproach: (approach) => {
      const { approaches } = get()
      const filtered = approaches.filter((a) => a.id !== approach.id)

      if (!approach.isNew) {
        try {
          deleteApproachFromKey(approach.id)
        } catch (err) {
          console.error(err)
        }
      }

      const approachDetectors = approach.detectors.map((d) => d.id)
      const { channelMap } = get()
      approachDetectors.forEach((id) => channelMap.delete(id))
      set({
        approaches: filtered,
        savedApproaches: toBaseline(filtered),
        channelMap: new Map(channelMap),
        keptLanes: withoutApproach(get().keptLanes, approach.id),
      })
    },

    resetStore: () => {
      set({
        location: null,
        approaches: [],
        savedApproaches: [],
        channelMap: new Map(),
        keptLanes: {},
        errors: null,
        warnings: null,
      })
    },

    addDetector: (approachId) => {
      const { approaches, updateApproach } = get()
      const approach = approaches.find((a) => a.id === approachId)
      if (!approach) return

      const newDetector: ConfigDetector = {
        isNew: true,
        id: Math.floor(Math.random() * 1e8),
        approachId,
        dateDisabled: null,
        decisionPoint: null,
        dectectorIdentifier: '',
        distanceFromStopBar: null,
        laneIdentifiers: [],
        latencyCorrection: 0,
        movementDelay: null,
        detectionTypes: [],
        dateAdded: new Date().toISOString(),
        detectorComments: [],
        detectionHardware: 'NA',
        movementType: 'NA',
        laneType: 'NA',
      }

      updateApproach({
        ...approach,
        detectors: [newDetector, ...approach.detectors],
      })
    },

    updateDetector: (detectorId, name, val) => {
      const { approaches, channelMap } = get()

      const updatedApproaches = approaches.map((approach) => {
        let found = false
        const newDetectors = approach.detectors.map((det) => {
          if (det.id === detectorId) {
            found = true
            return { ...det, [name]: val }
          }
          return det
        })
        if (!found) {
          return approach
        }
        return { ...approach, detectors: newDetectors }
      })

      if (name === 'detectorChannel') {
        const newChannel =
          typeof val === 'number' ? val : parseInt(val as string) || 0
        channelMap.set(detectorId, newChannel)
        set({ channelMap: new Map(channelMap) })
      }

      set({ approaches: updatedApproaches })
    },

    deleteDetector: (approachId, detectorId) => {
      const { approaches, channelMap, keptLanes } = get()
      let shouldCallApi = false

      const owner = approaches.find((a) => a.id === approachId)
      const deleted = owner?.detectors.find((d) => d.id === detectorId)

      const updatedApproaches = approaches.map((approach) => {
        const index = approach.detectors.findIndex((d) => d.id === detectorId)
        if (index === -1) {
          return approach
        }
        const filtered = approach.detectors.filter((d) => {
          if (d.id === detectorId && !d.isNew) {
            shouldCallApi = true
          }
          return d.id !== detectorId
        })
        return { ...approach, detectors: filtered }
      })

      if (shouldCallApi) {
        try {
          deleteDetectorFromKey(detectorId)
          channelMap.delete(detectorId)
        } catch (err) {
          console.error(err)
        }
      }

      set({
        approaches: updatedApproaches,
        savedApproaches: toBaseline(updatedApproaches),
        channelMap: new Map(channelMap),
        // The deleted detector's lanes stay on the strip until the approach
        // is saved
        keptLanes:
          owner && deleted
            ? withKept(keptLanes, owner.id, deleted.laneIdentifiers ?? [])
            : keptLanes,
      })
    },
  }))
)

const deepClone = <T>(v: T): T => JSON.parse(JSON.stringify(v))

const withKept = (
  keptLanes: Record<number, string[]>,
  approachId: number,
  lanes: string[]
) => ({
  ...keptLanes,
  [approachId]: [...new Set([...(keptLanes[approachId] ?? []), ...lanes])],
})

const withoutApproach = (
  keptLanes: Record<number, string[]>,
  approachId: number
) => {
  const { [approachId]: _dropped, ...rest } = keptLanes
  return rest
}

const toBaseline = (approaches: ConfigApproach[]) =>
  deepClone(approaches.map(stripUIFlags))

const normalize = (v: any): any => {
  if (Array.isArray(v)) return v.map(normalize)
  if (v !== null && typeof v === 'object')
    return Object.fromEntries(
      Object.entries(v).map(([k, val]) => [k, normalize(val)])
    )
  return typeof v === 'number' ? String(v) : v
}

const stripUIFlags = (approach: ConfigApproach) => {
  const { open, index, isNew, ...clean } = approach
  return {
    ...clean,
    detectors: approach.detectors.map(({ isNew: _dNew, ...d }) => d),
  }
}

// The backend sorts a detector's lanes on save, so their order isn't a change
const withSortedLanes = (approach: ReturnType<typeof stripUIFlags>) => ({
  ...approach,
  detectors: approach.detectors.map((d) => ({
    ...d,
    laneIdentifiers: [...(d.laneIdentifiers ?? [])].sort(),
  })),
})
