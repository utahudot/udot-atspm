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
import { configRequest } from '@/lib/axios'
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

export const defaultDetectorIdentifier = (
  locationIdentifier: string | null | undefined,
  channel: number | string | null | undefined
) => `${locationIdentifier ?? ''}${channel ?? ''}`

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

  scrollToApproach: number | null
  setScrollToApproach: (approachId: number | null) => void

  scrollToDetector: number | null
  setScrollToDetector: (detectorId: number | null) => void

  updateApproaches: (newApproaches: ConfigApproach[]) => void
  addApproach: (
    protectedPhaseNumber?: number,
    isOverlap?: boolean,
    properties?: Partial<ConfigApproach>
  ) => void
  updateApproach: (updatedApproach: ConfigApproach) => void
  updateSavedApproach: (updatedApproach: ConfigApproach) => void
  updateSavedApproaches: (updatedApproaches: ConfigApproach[]) => void
  resetApproaches: () => void
  copyApproach: (approach: ConfigApproach) => void
  deleteApproach: (approach: ConfigApproach) => Promise<boolean>
  resetStore: () => void

  addDetector: (
    approachId: number,
    detectorChannel?: number,
    properties?: Partial<ConfigDetector>
  ) => void
  updateDetector: (detectorId: number, name: string, val: unknown) => void
  deleteDetector: (detectorId: number) => Promise<boolean>
  reassignDetector: (detectorId: number, sourceApproachId: number, targetApproachId: number) => Promise<void>
  transferPermissiveDetectors: (sourceId: number, sourcePhase: number, targetId: number, targetPhase: number, opposingPhase: number, detectorIdsToDelete: number[]) => Promise<void>
}

export type LocationStore = LocationSlice & ApproachSlice

export const useLocationStore = createWithEqualityFn<LocationStore>()(
  devtools((set, get) => ({
    location: null,
    errors: null,
    warnings: null,
    savedApproaches: [],
    scrollToApproach: null,
    scrollToDetector: null,

    setLocation: (location) => {
      const approachList = location?.approaches ?? []
      const newMap = new Map<number, number>()
      approachList.forEach((approach) =>
        approach.detectors.forEach((detector) =>
          newMap.set(detector.id, detector.detectorChannel || 0)
        )
      )

      set(() => ({
        location: location ? location : null,
        approaches: approachList,
        savedApproaches: JSON.parse(JSON.stringify(approachList)),
        channelMap: newMap,
      }))
    },

    hasUnsavedChanges: () => {
      const { approaches, savedApproaches } = get()
      if (approaches.length !== savedApproaches.length) return true

      const stable = (obj: any) => JSON.stringify(normalize(obj))

      for (const a of approaches) {
        const saved = savedApproaches.find((s) => s.id === a.id)
        if (!saved) return true

        if (stable(stripUIFlags(a)) !== stable(stripUIFlags(saved))) return true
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
      const { savedApproaches } = get()
      const idx = savedApproaches.findIndex((a) => a.id === updatedApproach.id)

      if (idx === -1) {
        set({ savedApproaches: [...savedApproaches, updatedApproach] })
        return
      }

      const copy = [...savedApproaches]
      copy[idx] = updatedApproach
      set({ savedApproaches: copy })
    },

    updateSavedApproaches: (updatedApproaches) => {
      set({ savedApproaches: updatedApproaches })
    },

    resetApproaches: () => {
      const { savedApproaches } = get()
      set({
        approaches: JSON.parse(JSON.stringify(savedApproaches)),
        // Discard draft channel additions/edits along with the detector drafts.
        channelMap: new Map(
          savedApproaches.flatMap((a) =>
            a.detectors.map((d) => [d.id, d.detectorChannel || 0] as const)
          )
        ),
      })
    },

    addApproach: (protectedPhaseNumber, isOverlap = false, properties) => {
      const { location, approaches } = get()
      const id = Math.round(Math.random() * 10000)
      const index = approaches.length

      const newApproach: ConfigApproach = {
        id,
        index,
        description: 'New Approach',
        isNew: true,
        detectors: [],
        isProtectedPhaseOverlap: isOverlap,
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
        protectedPhaseNumber: protectedPhaseNumber ?? null,
      }

      // Drafts may edit fields, but identity, ownership, and detector collection belong to the store.
      const {
        id: draftId,
        index: draftIndex,
        locationId: draftLocation,
        isNew: draftNew,
        detectors: draftDetectors,
        ...fields
      } = properties ?? {}
      Object.assign(newApproach, fields)
      set({
        approaches: [newApproach, ...approaches],
        scrollToApproach: newApproach.id,
      })
    },

    copyApproach: (approach) => {
      const { approaches } = get()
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
          dectectorIdentifier: '',
        })),
      }
      set({ approaches: [...approaches, newApproach] })
    },

    deleteApproach: async (approach) => {
      const locationId = get().location?.id
      if (!approach.isNew) {
        try {
          await deleteApproachFromKey(approach.id)
        } catch {
          return false
        }
      }
      if (get().location?.id !== locationId) return true
      set((state) => {
        const detectorIds = new Set(state.approaches.find((entry) => entry.id === approach.id)?.detectors.map((d) => d.id))
        return {
          approaches: state.approaches.filter((entry) => entry.id !== approach.id),
          savedApproaches: state.savedApproaches.filter((entry) => entry.id !== approach.id),
          channelMap: new Map([...state.channelMap].filter(([id]) => !detectorIds.has(id))),
        }
      })
      return true
    },

    resetStore: () => {
      set({
        location: null,
        approaches: [],
        savedApproaches: [],
        channelMap: new Map(),
        errors: null,
        warnings: null,
        scrollToApproach: null,
        scrollToDetector: null,
      })
    },

    addDetector: (approachId, detectorChannel, properties) => {
      const { approaches, location, updateApproach, setScrollToDetector } = get()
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
        laneNumber: null,
        latencyCorrection: 0,
        movementDelay: null,
        detectionTypes: [],
        dateAdded: new Date().toISOString(),
        detectorComments: [],
        detectionHardware: 'NA',
        movementType: 'NA',
        laneType: 'NA',
      }
      // Keep identity and destination controlled by the store, not the draft editor.
      const {
        id: draftId,
        approachId: draftApproach,
        isNew: draftNew,
        ...fields
      } = properties ?? {}
      Object.assign(newDetector, fields)
      if (detectorChannel != null) {
        newDetector.detectorChannel = detectorChannel
      }
      if (newDetector.detectorChannel && !newDetector.dectectorIdentifier?.trim()) {
        newDetector.dectectorIdentifier = defaultDetectorIdentifier(
          location?.locationIdentifier, newDetector.detectorChannel
        )
      }

      // Reconciliation supplies the channel before the detector reaches the editor.
      // Include it in the same map used by edits and the regular save validation.
      set({
        channelMap: new Map(get().channelMap).set(
          newDetector.id,
          newDetector.detectorChannel || 0
        ),
      })
      updateApproach({
        ...approach,
        detectors: [newDetector, ...approach.detectors],
      })
      setScrollToDetector(newDetector.id)
    },

    updateDetector: (detectorId, name, val) => {
      const { approaches, channelMap } = get()
      if (val === '') val = null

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

    deleteDetector: async (detectorId) => {
      const { approaches, location } = get()
      const detector = approaches.flatMap((a) => a.detectors).find((d) => d.id === detectorId)
      if (!detector) return false
      if (!detector.isNew) {
        try {
          await deleteDetectorFromKey(detectorId)
        } catch {
          return false
        }
      }
      if (get().location?.id !== location?.id) return true
      const withoutDetector = (items: ConfigApproach[]) => items.map((approach) => ({
        ...approach,
        detectors: approach.detectors.filter((d) => d.id !== detectorId),
      }))
      set((state) => ({
        approaches: withoutDetector(state.approaches),
        savedApproaches: withoutDetector(state.savedApproaches),
        channelMap: new Map([...state.channelMap].filter(([id]) => id !== detectorId)),
      }))
      return true
    },

    reassignDetector: async (detectorId, sourceApproachId, targetApproachId) => {
      const { location } = get()
      await configRequest<void>({
        method: 'POST',
        url: `/Detector/${detectorId}/Reassign`,
        data: { sourceApproachId, targetApproachId },
      })
      if (get().location?.id !== location?.id) return
      const moveDetector = (items: ConfigApproach[]) => {
        const detector = items.find((a) => a.id === sourceApproachId)?.detectors.find((d) => d.id === detectorId)
        if (!detector || !items.some((a) => a.id === targetApproachId)) return items
        return items.map((approach) => {
          if (approach.id === sourceApproachId)
            return { ...approach, detectors: approach.detectors.filter((d) => d.id !== detectorId) }
          if (approach.id === targetApproachId)
            return { ...approach, detectors: [...approach.detectors, { ...detector, approachId: targetApproachId }] }
          return approach
        })
      }
      set((state) => ({
        approaches: moveDetector(state.approaches),
        savedApproaches: moveDetector(state.savedApproaches),
      }))
    },

    transferPermissiveDetectors: async (sourceId, sourcePhase, targetId, targetPhase, opposingPhase, detectorIdsToDelete) => {
      const { location, approaches, savedApproaches } = get()
      const source = approaches.find(approach => approach.id === sourceId)
      const target = approaches.find(approach => approach.id === targetId)
      const matchesSaved = (approach: ConfigApproach) => {
        const saved = savedApproaches.find(entry => entry.id === approach.id)
        return saved && JSON.stringify(normalize(stripUIFlags(approach))) ===
          JSON.stringify(normalize(stripUIFlags(saved)))
      }
      if (!source || !target || !matchesSaved(source) || !matchesSaved(target))
        throw new Error('Save or discard edits on these two approaches before transferring detectors.')

      const moving = source.detectors.filter(detector => !detectorIdsToDelete.includes(detector.id))
      await configRequest<void>({
        method: 'POST',
        url: `/Approach/${sourceId}/TransferPermissiveDetectors`,
        data: { sourcePhase, targetApproachId: targetId, targetPhase, opposingPhase,
          detectorIds: moving.map(detector => detector.id), detectorIdsToDelete },
      })
      if (get().location?.id !== location?.id) return

      const transfer = (items: ConfigApproach[]) => items.filter(approach => approach.id !== sourceId).map(approach => {
        if (approach.id !== targetId) return approach
        return {
          ...approach,
          permissivePhaseNumber: opposingPhase,
          isPermissivePhaseOverlap: false,
          detectors: [...approach.detectors, ...moving.map(detector => ({
            ...detector,
            approachId: targetId,
          }))],
        }
      })
      set(state => ({
        approaches: transfer(state.approaches),
        savedApproaches: transfer(state.savedApproaches),
        channelMap: new Map([...state.channelMap].filter(([id]) => !detectorIdsToDelete.includes(id))),
      }))
    },

    setScrollToApproach: (approachId) => set({ scrollToApproach: approachId }),

    setScrollToDetector: (detectorId) => set({ scrollToDetector: detectorId }),
  }))
)

const deepClone = <T>(v: T): T => JSON.parse(JSON.stringify(v))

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
