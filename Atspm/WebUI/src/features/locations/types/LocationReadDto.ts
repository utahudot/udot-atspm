export interface ConfigModelReadDto {
  id: number
  created: string | null
  modified: string | null
  createdBy: string | null
  modifiedBy: string | null
}

export interface LocationReadDto extends ConfigModelReadDto {
  latitude: number
  longitude: number
  primaryName: string
  secondaryName: string
  chartEnabled: boolean
  versionAction: string
  note: string
  start: string
  pedsAre1to1: boolean
  locationIdentifier: string
  jurisdictionId: number | null
  locationTypeId: number
  regionId: number | null
  jurisdiction: JurisdictionDto | null
  locationType: LocationTypeDto | null
  region: RegionDto | null
  approaches: ApproachReadDto[]
  areas: AreaDto[]
  devices: DeviceSummaryDto[]
}

export type LocationVersionSummary = Pick<
  LocationReadDto,
  'id' | 'locationIdentifier' | 'start' | 'note'
>

export interface AreaDto extends ConfigModelReadDto {
  name: string
}

export interface JurisdictionDto extends ConfigModelReadDto {
  name: string
  mpo: string
  countyParish: string
  otherPartners: string
}

export interface RegionDto extends ConfigModelReadDto {
  description: string
}

export interface LocationTypeDto extends ConfigModelReadDto {
  name: string
  icon: string
}

export interface ApproachReadDto extends ConfigModelReadDto {
  description: string
  mph: number | null
  protectedPhaseNumber: number
  isProtectedPhaseOverlap: boolean
  permissivePhaseNumber: number | null
  isPermissivePhaseOverlap: boolean
  pedestrianPhaseNumber: number | null
  isPedestrianPhaseOverlap: boolean
  pedestrianDetectors: string
  transitSignalPriorityNumber: number | null
  locationId: number
  directionTypeId: string
  directionType: DirectionTypeDto | null
  detectors: DetectorReadDto[]
}

export interface DirectionTypeDto {
  id: string
  description: string
  abbreviation: string
  displayOrder: number
}

export interface DetectorReadDto extends ConfigModelReadDto {
  dectectorIdentifier: string
  detectorChannel: number
  distanceFromStopBar: number | null
  minSpeedFilter: number | null
  dateAdded: string
  dateDisabled: string | null
  laneNumber: number | null
  movementType: string
  laneType: string
  detectionHardware: string
  decisionPoint: number | null
  movementDelay: number | null
  latencyCorrection: number
  approachId: number
  detectionTypes: DetectionTypeDto[]
  detectorComments: DetectorCommentDto[]
}

export interface DetectionTypeDto {
  id: string
  description: string
  abbreviation: string
  displayOrder: number
}

export interface DetectorCommentDto extends ConfigModelReadDto {
  timeStamp: string
  comment: string
  detectorId: number
}

export interface DeviceSummaryDto extends ConfigModelReadDto {
  deviceType: string
  deviceStatus: string
  loggingEnabled: boolean
}
