// #region license
// Copyright 2026 Utah Departement of Transportation
// for WebUI - timeSpaceLocationCards.ts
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
  formatOffsetSeconds,
  formatSignedOffsetSeconds,
  getOffsetDeltaVisuals,
  getOffsetSecondsValue,
  hasModifiedOffset,
  normalizeOffsetSeconds,
  normalizeOffsetToCycleLengthSeconds,
} from '@/features/charts/timeSpaceDiagram/core/offsets/timeSpaceOffsets'
import type {
  RawTimeSpaceAverageData,
  TimeSpaceUnwrappedData,
} from '@/features/charts/timeSpaceDiagram/shared/types'
import type { TimeSpaceDisplayDistanceOffset } from '@/features/charts/timeSpaceDiagram/core/types/timeSpaceCore.types'
import { Color } from '@/features/charts/utils'
import { getDirectionAccentColor } from '@/features/locations/utils/directionAccent'
import type {
  CustomSeriesRenderItemParams,
  CustomSeriesRenderItemReturn,
  GridComponentOption,
  SeriesOption,
} from 'echarts'

// Canvas drawing order and HTML stacking order are separate coordinate systems.
const TIME_SPACE_SERIES_LAYERS = {
  locationCards: 10,
  distanceBadges: 11,
} as const

const TIME_SPACE_ELEMENT_LAYERS = {
  connector: 0,
  background: 1,
  decoration: 2,
  highlight: 3,
  text: 4,
} as const

export const TIME_SPACE_LOCATION_CARD_LAYOUT = {
  gridGap: 35,
  dotOffset: 36,
  cardGapToDot: 18,
  cardWidth: 200,
  cardRadius: 4,
  verticalOffsetY: 15,
  headerHeight: 36,
  bodyHeight: 48,
  bodyPaddingLeft: 8,
  bodyPaddingRight: 8,
  headerActionSize: 18,
  headerActionRight: 10,
  headerActionOverlayOffsetX: 15,
  headerActionOverlayOffsetY: 15,
} as const

const TIME_SPACE_LOCATION_METRIC_GAP = 8
const TIME_SPACE_LOCATION_OFFSET_LABEL_WIDTH = 115
export const TIME_SPACE_AVERAGE_CARD_LAYOUT = {
  headerHeight: 36,
  bodyHeight: 54,
  greenStartHeight: 44,
  minimumRowGap: 176,
  edgePadding: 76,
  infoButtonSize: 20,
} as const
export type TimeSpaceCardVariant = 'historic' | 'average'

type TimeSpaceLocationCardGeometry = {
  bodyContentWidth: number
  bodyRightX: number
  bodyTop: number
  cardHeight: number
  cardLeft: number
  cardRight: number
  cardTop: number
  bottomMetricRowY: number
  leftMetricWidth: number
  middleMetricRowY: number
  offsetMetricX: number
  rightMetricWidth: number
  textX: number
  topMetricRowY: number
  xDot: number
  xLine: number
}

type TimeSpaceLocationOffsetBadgeLayout = {
  highlightHeight: number
  highlightWidth: number
  highlightX: number
  highlightY: number
  iconCenterX: number
  iconCenterY: number
  iconContainerHeight: number
  iconContainerWidth: number
  iconContainerX: number
  iconContainerY: number
  iconLeftX: number
  iconSize: number
  iconTopY: number
  overlayHeight: number
  overlayWidth: number
  overlayX: number
  overlayY: number
  textRightX: number
}

export const TIME_SPACE_LOCATION_AXIS_SERIES_ID = 'Location axis'

const TIME_SPACE_DISTANCE_VALUE_CARD_WIDTH = 96

export const TIME_SPACE_CYCLE_LABEL_CARD_LAYOUT = {
  cardWidth: 90,
  cardRadius: 2,
  headerHeight: 18,
  cardGapFromPlot: 5,
  cardGapBetween: 5,
  verticalOffsetY: 0,
  bodyPaddingX: 7,
  bodyPaddingY: 4,
  lineHeight: 13,
  minBodyHeight: 16,
} as const

export const TIME_SPACE_CARD_CONNECTOR_STROKE = '#CBD5E1'
export const TIME_SPACE_CARD_CONNECTOR_IGNORED_STROKE = '#D8E0E8'
export const TIME_SPACE_CARD_CONNECTOR_WIDTH = 2
export const TIME_SPACE_PHASE_CONNECTOR_INNER_OFFSET = 45
export const TIME_SPACE_PHASE_CONNECTOR_END_INSET = 20
export const TIME_SPACE_PHASE_CONNECTOR_ARROW_SIZE = 5
export const TIME_SPACE_PHASE_CONNECTOR_MIN_LENGTH = 12

export type GreenStartPhase = {
  direction: string
  phaseNumber: number
  planOffset: number | null
  coordinated: boolean
  ringAdjustment?: number | null
  percentileAdjustment?: number | null
  precedingSplits?: number | null
  minimumProgrammedTotal?: number | null
}

export type GreenStartDetails = {
  location: string
  phases: GreenStartPhase[]
}

export function getCalculatedGreenStart(
  phase?: RawTimeSpaceAverageData
): number | null {
  if (!phase || phase.isIgnoredLocation) return null
  if (typeof phase.ringOffset === 'number' && Number.isFinite(phase.ringOffset))
    return phase.ringOffset
  const firstGreen = phase.cycleAllEvents?.find(
    (event) => event.value === 1 || event.value === 61
  )
  if (!firstGreen) return null
  const seconds =
    (Date.parse(firstGreen.start) - Date.parse(phase.start)) / 1000
  return Number.isFinite(seconds) ? seconds : null
}

export function formatCalculatedGreenStart(
  value: unknown,
  userShift: number
): string {
  return typeof value === 'number' && Number.isFinite(value)
    ? formatOffsetSeconds(value + userShift)
    : 'Unavailable'
}

export function getGreenStartPhase(
  phase: RawTimeSpaceAverageData
): GreenStartPhase {
  return {
    direction:
      phase.direction ||
      phase.approachDescription?.split(' ')[0] ||
      phase.phaseType,
    phaseNumber: phase.phaseNumber,
    planOffset: phase.offset,
    coordinated: phase.coordinatedPhases,
    ringAdjustment: phase.ringAdjustment,
    percentileAdjustment: phase.percentileSplitAdjustment,
    precedingSplits: phase.precedingPercentileSplits,
    minimumProgrammedTotal: phase.minimumTimeBeforeCoordinatedPhase,
  }
}

export function getGreenStartRows(
  phases: GreenStartPhase[],
  greenStarts: unknown[],
  userShift: number
) {
  const signed = (value: number | null | undefined) =>
    typeof value === 'number' && Number.isFinite(value)
      ? formatSignedOffsetSeconds(value)
      : 'Unavailable'
  const rows = [
    {
      label: 'Plan offset',
      values: phases.map((phase) =>
        typeof phase.planOffset === 'number' &&
        Number.isFinite(phase.planOffset)
          ? formatOffsetSeconds(phase.planOffset)
          : 'Unavailable'
      ),
    },
  ]
  if (phases.some((phase) => phase.coordinated)) {
    rows.push({
      label: 'Ring adjustment',
      values: phases.map((phase) =>
        phase.coordinated ? signed(phase.ringAdjustment) : '—'
      ),
    })
    rows.push({
      label: 'Percentile adjustment',
      values: phases.map((phase) =>
        phase.coordinated ? signed(phase.percentileAdjustment) : '—'
      ),
    })
  }
  if (phases.some((phase) => !phase.coordinated)) {
    rows.push({
      label: 'Preceding percentile splits',
      values: phases.map((phase) =>
        !phase.coordinated ? signed(phase.precedingSplits) : '—'
      ),
    })
    rows.push({
      label: 'Minimum programmed total',
      values: phases.map((phase) =>
        !phase.coordinated
          ? signed(
              phase.minimumProgrammedTotal == null
                ? null
                : -phase.minimumProgrammedTotal
            )
          : '—'
      ),
    })
  }
  rows.push({
    label: 'User shift',
    values: phases.map(() => signed(userShift)),
  })
  rows.push({
    label: 'Calculated green start',
    values: phases.map((_, index) =>
      formatCalculatedGreenStart(greenStarts[index], userShift)
    ),
  })
  return rows
}

function splitPrimarySecondary(desc: string | undefined) {
  const raw = (desc ?? '').trim()
  const noId = raw.replace(/^\s*#?\d+\s*-\s*/, '')
  const [primary, secondary = ''] = noId.split(/\s*&\s*/, 2)

  return {
    primary: (primary ?? '').trim(),
    secondary: (secondary ?? '').trim(),
  }
}

export function splitIdentifierAndDescription(text: string | undefined) {
  const raw = (text ?? '').trim()
  const match = raw.match(/^\s*(#?\d+)\s*-\s*(.+)$/)

  return {
    identifier: match?.[1]?.trim() ?? '',
    description: match?.[2]?.trim() ?? raw,
  }
}

export function buildIdentifierAndNameTitle(
  identifier: string | undefined,
  description: string | undefined,
  maxCharacters?: number
) {
  const ident = (identifier ?? '').trim()
  const { primary, secondary } = splitPrimarySecondary(description)
  let name =
    primary && secondary ? `${primary} & ${secondary}` : primary || secondary
  const reservedIdentifierLength = ident ? ident.length + 3 : 0
  const maxNameCharacters =
    maxCharacters == null
      ? undefined
      : Math.max(0, maxCharacters - reservedIdentifierLength)

  if (maxNameCharacters != null && name.length > maxNameCharacters) {
    name = truncateWithEllipsis(name, maxNameCharacters)
  }

  if (ident && name) {
    return `{ident|${ident}}{name| - ${name}}`
  }

  if (ident) {
    return `{ident|${ident}}`
  }

  if (name) {
    return `{name|${name}}`
  }

  return ''
}

function truncateWithEllipsis(text: string, maxCharacters: number) {
  if (text.length <= maxCharacters) {
    return text
  }

  if (maxCharacters <= 3) {
    return '.'.repeat(Math.max(0, maxCharacters))
  }

  return `${text.slice(0, maxCharacters - 3).trimEnd()}...`
}

export function getTimeSpaceLocationCardGeometry(
  gridLeft: number,
  y: number,
  variant: TimeSpaceCardVariant = 'historic'
): TimeSpaceLocationCardGeometry {
  const {
    gridGap,
    dotOffset,
    cardGapToDot,
    cardWidth,
    bodyPaddingLeft,
    bodyPaddingRight,
    verticalOffsetY,
  } = TIME_SPACE_LOCATION_CARD_LAYOUT
  const { headerHeight, bodyHeight } =
    variant === 'average'
      ? TIME_SPACE_AVERAGE_CARD_LAYOUT
      : TIME_SPACE_LOCATION_CARD_LAYOUT
  const cardHeight =
    headerHeight +
    bodyHeight +
    (variant === 'average'
      ? TIME_SPACE_AVERAGE_CARD_LAYOUT.greenStartHeight
      : 0)
  const xTextRight = gridLeft - gridGap
  const xDot = xTextRight + dotOffset
  const cardRight = xDot - cardGapToDot
  const cardLeft = cardRight - cardWidth
  const xLine = cardRight + (gridLeft - cardRight) / 2
  const cardTop =
    y - cardHeight / 2 + (variant === 'average' ? 0 : verticalOffsetY)
  const textX = cardLeft + bodyPaddingLeft
  const bodyTop = cardTop + headerHeight
  const bodyContentWidth = cardWidth - bodyPaddingLeft - bodyPaddingRight
  const bodyRightX = cardRight - bodyPaddingRight
  const topMetricContentWidth =
    bodyContentWidth - TIME_SPACE_LOCATION_METRIC_GAP
  const leftMetricWidth = Math.round(topMetricContentWidth * 0.45)
  const rightMetricWidth = topMetricContentWidth - leftMetricWidth
  const offsetMetricX = textX + leftMetricWidth + TIME_SPACE_LOCATION_METRIC_GAP
  const topMetricRowY = bodyTop + (variant === 'average' ? 10 : 8)
  const middleMetricRowY = bodyTop + bodyHeight / 2
  const bottomMetricRowY =
    bodyTop + bodyHeight - (variant === 'average' ? 10 : 8)

  return {
    bodyContentWidth,
    bodyRightX,
    bodyTop,
    cardHeight,
    cardLeft,
    cardRight,
    cardTop,
    bottomMetricRowY,
    leftMetricWidth,
    middleMetricRowY,
    offsetMetricX,
    rightMetricWidth,
    textX,
    topMetricRowY,
    xDot,
    xLine,
  }
}

export function getTimeSpaceLocationOffsetBadgeLayout(
  gridLeft: number,
  y: number,
  offsetText: string,
  showResetIcon: boolean,
  variant: TimeSpaceCardVariant = 'historic'
): TimeSpaceLocationOffsetBadgeLayout {
  const {
    bodyRightX,
    bottomMetricRowY,
    cardLeft,
    cardRight,
    middleMetricRowY,
    textX,
    topMetricRowY,
  } = getTimeSpaceLocationCardGeometry(gridLeft, y, variant)
  void offsetText
  void showResetIcon
  const iconContainerSize = 0
  const iconContainerX = Math.round(bodyRightX)
  const textRightX = bodyRightX
  const overlayX = cardLeft
  const overlayY =
    variant === 'average'
      ? (middleMetricRowY + bottomMetricRowY) / 2
      : (topMetricRowY + middleMetricRowY) / 2
  const overlayBottomY =
    variant === 'average'
      ? bottomMetricRowY + 8
      : (middleMetricRowY + bottomMetricRowY) / 2
  const overlayHeight = Math.max(0, overlayBottomY - overlayY)
  const overlayWidth = Math.max(0, cardRight - cardLeft)
  const highlightX = textX + TIME_SPACE_LOCATION_OFFSET_LABEL_WIDTH
  const highlightY = overlayY
  const highlightHeight = overlayHeight
  const highlightWidth = Math.max(0, cardRight - highlightX)
  const iconSize = 0
  const iconContainerY = Math.round(topMetricRowY - iconContainerSize / 2)
  const iconLeftX = iconContainerX + (iconContainerSize - iconSize) / 2
  const iconTopY = iconContainerY + (iconContainerSize - iconSize) / 2

  return {
    highlightHeight,
    highlightWidth,
    highlightX,
    highlightY,
    iconCenterX: iconContainerX + iconContainerSize / 2,
    iconCenterY: iconContainerY + iconContainerSize / 2,
    iconContainerHeight: iconContainerSize,
    iconContainerWidth: iconContainerSize,
    iconContainerX,
    iconContainerY,
    iconLeftX,
    iconSize,
    iconTopY,
    overlayHeight,
    overlayWidth,
    overlayX,
    overlayY,
    textRightX,
  }
}

function formatCycleLengthSummaryValue(value: unknown) {
  if (typeof value === 'number' && Number.isFinite(value) && value > 0) {
    return `${value}s`
  }

  return 'unknown'
}

function formatCycleLengthValue(value: unknown) {
  if (typeof value === 'number' && Number.isFinite(value) && value > 0) {
    return `${value}s`
  }

  return 'unknown'
}

function formatOffsetTotalSeconds(
  offsetValue: unknown,
  cycleLengthValue: unknown
) {
  const offsetSeconds = getOffsetSecondsValue(offsetValue)

  if (offsetSeconds == null) {
    return 'unknown'
  }

  const cycleLengthSeconds = getOffsetSecondsValue(cycleLengthValue)
  if (cycleLengthSeconds == null || cycleLengthSeconds <= 0) {
    return formatOffsetSeconds(Math.abs(offsetSeconds))
  }

  const wrappedOffsetSeconds =
    ((offsetSeconds % cycleLengthSeconds) + cycleLengthSeconds) %
    cycleLengthSeconds

  return formatOffsetSeconds(normalizeOffsetSeconds(wrappedOffsetSeconds))
}

function getLocationInitialOffsetSeconds(
  location: TimeSpaceUnwrappedData[number]
): number | null {
  const offset =
    'offset' in location ? getOffsetSecondsValue(location.offset) : null
  const offsetLengthChangeEvents =
    'offsetLengthChangeEvents' in location
      ? getOffsetSecondsValue(location.offsetLengthChangeEvents)
      : null

  return offset ?? offsetLengthChangeEvents
}

function getRenderedGridLeft(
  params: CustomSeriesRenderItemParams,
  fallback: number
) {
  const coordinateSystem = params.coordSys
  return coordinateSystem &&
    'x' in coordinateSystem &&
    typeof coordinateSystem.x === 'number'
    ? coordinateSystem.x
    : fallback
}

export function getLocationsLabelOption(
  data: TimeSpaceUnwrappedData,
  distanceData: number[],
  grid: GridComponentOption,
  opposingData?: TimeSpaceUnwrappedData
): SeriesOption {
  const showCalculatedGreenStarts = opposingData !== undefined

  const { cardWidth, cardRadius, headerActionSize, headerActionRight } =
    TIME_SPACE_LOCATION_CARD_LAYOUT
  const variant = showCalculatedGreenStarts ? 'average' : 'historic'
  const { headerHeight, bodyHeight } = showCalculatedGreenStarts
    ? TIME_SPACE_AVERAGE_CARD_LAYOUT
    : TIME_SPACE_LOCATION_CARD_LAYOUT
  const greenStartDetails: GreenStartDetails[] | undefined =
    showCalculatedGreenStarts
      ? data
          .filter((location) => !location.isIgnoredLocation)
          .map((location) => ({
            location: location.locationIdentifier,
            phases: [
              location,
              ...(opposingData?.filter(
                (phase) =>
                  phase.locationIdentifier === location.locationIdentifier &&
                  !phase.isIgnoredLocation
              ) ?? []),
            ].map((phase) =>
              getGreenStartPhase(phase as RawTimeSpaceAverageData)
            ),
          }))
      : undefined

  const series: SeriesOption & { greenStartDetails?: GreenStartDetails[] } = {
    id: TIME_SPACE_LOCATION_AXIS_SERIES_ID,
    name: TIME_SPACE_LOCATION_AXIS_SERIES_ID,
    type: 'custom',
    silent: true,
    z: TIME_SPACE_SERIES_LAYERS.locationCards,
    clip: false,
    tooltip: { show: false },
    greenStartDetails,
    renderItem: (params, api) => {
      const gridLeft = getRenderedGridLeft(params, (grid.left as number) ?? 0)
      const idx = params.dataIndexInside ?? params.dataIndex
      const len = params.dataInsideLength ?? distanceData.length

      const [, y] = api.coord([api.value(0), api.value(1)])
      const {
        bodyContentWidth,
        bodyRightX,
        cardHeight,
        cardLeft,
        cardRight,
        cardTop,
        bottomMetricRowY,
        textX,
        middleMetricRowY,
        topMetricRowY,
        xLine,
      } = getTimeSpaceLocationCardGeometry(gridLeft, y, variant)
      const iconLeft = cardRight - headerActionRight - headerActionSize
      const dividerX = iconLeft - 8
      const titleWidth = Math.max(0, dividerX - textX - 8)

      const children: NonNullable<CustomSeriesRenderItemReturn>[] = []

      if (idx === 0 && len > 1) {
        const last = len - 1
        const [, yTop] = api.coord([api.value(0, 0), api.value(1, 0)])
        const [, yBottom] = api.coord([api.value(0, last), api.value(1, last)])

        children.push({
          type: 'line',
          shape: { x1: xLine, y1: yTop, x2: xLine, y2: yBottom },
          style: { stroke: Color.PlanB, lineWidth: 3 },
          z2: TIME_SPACE_ELEMENT_LAYERS.connector,
        })
      }

      const location = data.find(
        (loc) => loc.locationIdentifier === api.value(2).toString()
      )
      const isIgnored = Boolean(location?.isIgnoredLocation)

      children.push({
        type: 'line',
        shape: { x1: xLine, y1: y, x2: gridLeft, y2: y },
        style: {
          stroke: isIgnored
            ? TIME_SPACE_CARD_CONNECTOR_IGNORED_STROKE
            : TIME_SPACE_CARD_CONNECTOR_STROKE,
          lineWidth: TIME_SPACE_CARD_CONNECTOR_WIDTH,
        },
        z2: TIME_SPACE_ELEMENT_LAYERS.connector,
      })

      children.push({
        type: 'circle',
        shape: { cx: xLine, cy: y, r: 4 },
        style: {
          fill: isIgnored ? '#CBD5E1' : Color.LightBlue,
          stroke: '#FFFFFF',
          lineWidth: 1.5,
        },
        z2: TIME_SPACE_ELEMENT_LAYERS.decoration,
      })

      const ident = String(api.value(2) ?? '')
      const maxTitleCharacters = Math.max(0, Math.floor(titleWidth / 6) * 2)
      const titleText = buildIdentifierAndNameTitle(
        ident,
        String(api.value(3) ?? ''),
        maxTitleCharacters
      )
      const cycleLengthValue = api.value(4)
      const currentOffsetValue = api.value(5)
      const actualOffsetValue = api.value(6)
      const userAdjustmentValue = api.value(7)
      const currentOffsetSecondsRaw = getOffsetSecondsValue(currentOffsetValue)
      const actualOffsetSecondsRaw =
        getOffsetSecondsValue(actualOffsetValue) ?? currentOffsetSecondsRaw
      const currentOffsetSeconds =
        currentOffsetSecondsRaw == null
          ? null
          : normalizeOffsetToCycleLengthSeconds(
              currentOffsetSecondsRaw,
              cycleLengthValue
            )
      const actualOffsetSeconds =
        actualOffsetSecondsRaw == null
          ? null
          : normalizeOffsetToCycleLengthSeconds(
              actualOffsetSecondsRaw,
              cycleLengthValue
            )
      const isDeltaOffsetModified = hasModifiedOffset(
        currentOffsetSeconds,
        actualOffsetSeconds,
        userAdjustmentValue
      )
      const userAdjustmentSeconds =
        getOffsetSecondsValue(userAdjustmentValue) ?? 0
      const opposingPhase = opposingData?.find(
        (phase) => phase.locationIdentifier === location?.locationIdentifier
      )
      const greenStarts =
        showCalculatedGreenStarts && location
          ? [location, ...(opposingPhase ? [opposingPhase] : [])].map(
              (phase, index) => ({
                direction: getGreenStartPhase(phase as RawTimeSpaceAverageData)
                  .direction,
                phaseNumber: phase.phaseNumber,
                text: formatCalculatedGreenStart(
                  api.value(8 + index),
                  userAdjustmentSeconds
                ),
              })
            )
          : []
      const offsetDirectionSeconds =
        Math.abs(userAdjustmentSeconds) >= 0.0001
          ? userAdjustmentSeconds
          : currentOffsetSeconds != null && actualOffsetSeconds != null
            ? currentOffsetSeconds - actualOffsetSeconds
            : 0
      const deltaOffsetVisuals = getOffsetDeltaVisuals(offsetDirectionSeconds)
      const offsetLabelWidth = TIME_SPACE_LOCATION_OFFSET_LABEL_WIDTH
      const offsetValueWidth = Math.max(0, bodyContentWidth - offsetLabelWidth)
      const cycleLabelWidth = 120
      const cycleValueWidth = Math.max(0, bodyContentWidth - cycleLabelWidth)
      const cycleText = formatCycleLengthValue(cycleLengthValue)
      const programmedOffsetText = formatOffsetTotalSeconds(
        actualOffsetSeconds,
        cycleLengthValue
      )
      const userAdjustedOffsetText = formatOffsetTotalSeconds(
        currentOffsetSeconds,
        cycleLengthValue
      )
      const deltaOffsetBadgeLayout = getTimeSpaceLocationOffsetBadgeLayout(
        gridLeft,
        y,
        userAdjustedOffsetText,
        false,
        variant
      )
      const bodyChildren: NonNullable<CustomSeriesRenderItemReturn>[] =
        isIgnored
          ? []
          : [
              ...(isDeltaOffsetModified
                ? [
                    {
                      type: 'rect' as const,
                      z2: TIME_SPACE_ELEMENT_LAYERS.highlight,
                      shape: {
                        x: deltaOffsetBadgeLayout.highlightX,
                        y: deltaOffsetBadgeLayout.highlightY,
                        width: deltaOffsetBadgeLayout.highlightWidth,
                        height: deltaOffsetBadgeLayout.highlightHeight,
                        r: 0,
                      },
                      style: {
                        fill: deltaOffsetVisuals.highlightFill,
                        stroke: deltaOffsetVisuals.highlightStroke,
                        lineWidth: 1,
                      },
                    },
                  ]
                : []),
              {
                type: 'text' as const,
                z2: TIME_SPACE_ELEMENT_LAYERS.text,
                style: {
                  x: textX,
                  y: showCalculatedGreenStarts
                    ? middleMetricRowY
                    : topMetricRowY,
                  text: showCalculatedGreenStarts
                    ? 'Plan offset'
                    : 'Programmed Offset',
                  width: offsetLabelWidth,
                  overflow: 'truncate',
                  align: 'left',
                  verticalAlign: 'middle',
                  fill: '#64748B',
                  fontSize: 11,
                  fontWeight: 500,
                },
              },
              {
                type: 'text' as const,
                z2: TIME_SPACE_ELEMENT_LAYERS.text,
                style: {
                  x: bodyRightX,
                  y: showCalculatedGreenStarts
                    ? middleMetricRowY
                    : topMetricRowY,
                  text: programmedOffsetText,
                  width: offsetValueWidth,
                  overflow: 'truncate',
                  align: 'right',
                  verticalAlign: 'middle',
                  fill: '#111827',
                  fontSize: 11,
                  fontWeight: 700,
                },
              },
              {
                type: 'text' as const,
                z2: TIME_SPACE_ELEMENT_LAYERS.text,
                style: {
                  x: textX,
                  y: showCalculatedGreenStarts
                    ? bottomMetricRowY
                    : middleMetricRowY,
                  text: showCalculatedGreenStarts
                    ? 'Adjusted offset'
                    : 'User-Adjusted Offset',
                  width: offsetLabelWidth,
                  overflow: 'truncate',
                  align: 'left',
                  verticalAlign: 'middle',
                  fill: '#64748B',
                  fontSize: 11,
                  fontWeight: 500,
                },
              },
              {
                type: 'text' as const,
                z2: TIME_SPACE_ELEMENT_LAYERS.text,
                style: {
                  x: bodyRightX,
                  y: showCalculatedGreenStarts
                    ? bottomMetricRowY
                    : middleMetricRowY,
                  text: userAdjustedOffsetText,
                  width: offsetValueWidth,
                  overflow: 'truncate',
                  align: 'right',
                  verticalAlign: 'middle',
                  fill: isDeltaOffsetModified
                    ? deltaOffsetVisuals.valueColor
                    : '#111827',
                  fontSize: 11,
                  fontWeight: 700,
                },
              },
              {
                type: 'text' as const,
                z2: TIME_SPACE_ELEMENT_LAYERS.text,
                style: {
                  x: textX,
                  y: showCalculatedGreenStarts
                    ? topMetricRowY
                    : bottomMetricRowY,
                  text: showCalculatedGreenStarts
                    ? 'Cycle length'
                    : 'Cycle Length',
                  width: cycleLabelWidth,
                  overflow: 'truncate',
                  align: 'left',
                  verticalAlign: 'middle',
                  fill: '#64748B',
                  fontSize: 11,
                  fontWeight: 500,
                },
              },
              {
                type: 'text' as const,
                z2: TIME_SPACE_ELEMENT_LAYERS.text,
                style: {
                  x: bodyRightX,
                  y: showCalculatedGreenStarts
                    ? topMetricRowY
                    : bottomMetricRowY,
                  text: cycleText,
                  width: cycleValueWidth,
                  overflow: 'truncate',
                  align: 'right',
                  verticalAlign: 'middle',
                  fill: '#111827',
                  fontSize: 11,
                  fontWeight: 700,
                },
              },
            ]

      children.push({
        type: 'group',
        children: [
          {
            type: 'rect',
            z2: TIME_SPACE_ELEMENT_LAYERS.background,
            shape: {
              x: cardLeft,
              y: cardTop,
              width: cardWidth,
              height: cardHeight,
              r: showCalculatedGreenStarts ? 6 : cardRadius,
            },
            style: {
              fill: isIgnored ? '#F8FAFC' : '#FFFFFF',
              stroke: isIgnored ? '#D5DCE5' : '#D9DEE6',
              lineWidth: 1,
              opacity: isIgnored ? 0.82 : 1,
            },
          },
          {
            type: 'rect',
            z2: TIME_SPACE_ELEMENT_LAYERS.decoration,
            shape: {
              x: cardLeft,
              y: cardTop,
              width: cardWidth,
              height: headerHeight,
              r: bodyHeight > 0 ? [cardRadius, cardRadius, 0, 0] : cardRadius,
            },
            style: {
              fill: isIgnored
                ? '#F1F5F9'
                : showCalculatedGreenStarts
                  ? '#F8FAFC'
                  : '#EEF1F5',
              opacity: isIgnored ? 0.88 : 1,
            },
          },
          {
            type: 'text',
            z2: TIME_SPACE_ELEMENT_LAYERS.text,
            style: {
              x: textX,
              y: cardTop + 3,
              text: titleText,
              width: titleWidth,
              height: 28,
              overflow: 'break',
              lineOverflow: 'truncate',
              lineHeight: 14,
              align: 'left',
              verticalAlign: 'top',
              rich: {
                ident: {
                  fill: isIgnored ? '#334155' : '#111',
                  fontSize: 11,
                  fontWeight: 700,
                  opacity: isIgnored ? 0.6 : 1,
                },
                name: {
                  fill: isIgnored ? '#64748B' : '#111',
                  fontSize: 11,
                  fontWeight: 400,
                  opacity: isIgnored ? 0.72 : 1,
                },
              },
            },
          },
          {
            type: 'line',
            z2: TIME_SPACE_ELEMENT_LAYERS.text,
            shape: {
              x1: dividerX,
              y1: cardTop + 6,
              x2: dividerX,
              y2: cardTop + headerHeight - 6,
            },
            style: {
              stroke: isIgnored ? '#D8E0E8' : '#CBD5E1',
              lineWidth: 1,
            },
          },
          ...bodyChildren,
          ...(!isIgnored && showCalculatedGreenStarts
            ? [
                {
                  type: 'line' as const,
                  z2: TIME_SPACE_ELEMENT_LAYERS.decoration,
                  shape: {
                    x1: textX,
                    x2: bodyRightX,
                    y1: cardTop + headerHeight + bodyHeight,
                    y2: cardTop + headerHeight + bodyHeight,
                  },
                  style: { stroke: '#E2E8F0', lineWidth: 1 },
                },
                {
                  type: 'text' as const,
                  z2: TIME_SPACE_ELEMENT_LAYERS.text,
                  style: {
                    x: textX,
                    y: cardTop + headerHeight + bodyHeight + 12,
                    text: 'Calculated green start',
                    fill: '#64748B',
                    fontSize: 10,
                    verticalAlign: 'middle' as const,
                  },
                },
                ...greenStarts.map((point, index) => ({
                  type: 'text' as const,
                  z2: TIME_SPACE_ELEMENT_LAYERS.text,
                  style: {
                    x: textX + (index * bodyContentWidth) / 2,
                    y: cardTop + headerHeight + bodyHeight + 31,
                    text: `${point.direction} · P${point.phaseNumber}  ${point.text === 'Unavailable' ? '—' : point.text}`,
                    width: bodyContentWidth / 2 - 4,
                    overflow: 'truncate' as const,
                    fill: getDirectionAccentColor(point.direction),
                    fontSize: 11,
                    fontWeight: 700,
                    verticalAlign: 'middle' as const,
                  },
                })),
              ]
            : []),
        ],
      })

      return { type: 'group', children }
    },
    data: distanceData.map((distance, index) => {
      const location = data[index]
      const initialOffset = getLocationInitialOffsetSeconds(location)
      const opposingPhase = opposingData?.find(
        (phase) => phase.locationIdentifier === location.locationIdentifier
      ) as RawTimeSpaceAverageData | undefined

      return [
        location.start,
        distance,
        location.locationIdentifier,
        location.locationDescription,
        location.cycleLength,
        initialOffset,
        initialOffset,
        0,
        ...(showCalculatedGreenStarts
          ? [
              getCalculatedGreenStart(location as RawTimeSpaceAverageData),
              getCalculatedGreenStart(opposingPhase),
            ]
          : []),
      ]
    }),
  }
  return series
}

export function getOffsetAndProgramSplitLabel(
  primaryPhaseData: RawTimeSpaceAverageData[],
  opposingPhaseData: RawTimeSpaceAverageData[],
  distanceData: number[],
  primaryDirection: string,
  opposingDirection: string,
  endDate: string
): SeriesOption {
  return {
    name: 'Labels offset and program split',
    type: 'custom',
    renderItem: (params: CustomSeriesRenderItemParams, api) => {
      const [, y] = api.coord([api.value(0), api.value(1)])
      const width = (params.coordSys as { width: number }).width

      return {
        type: 'group',
        position: [width + 140, y + 11],
        children: [
          {
            type: 'text',
            style: {
              x: 60,
              y: 10,
              textVerticalAlign: 'bottom',
              textAlign: 'center',
              text:
                'Cycle Length: ' +
                formatCycleLengthSummaryValue(api.value(2)) +
                '\n' +
                `Offset (${primaryDirection}: ${api.value(
                  3
                )}s | ${opposingDirection}: ${api.value(5)}s)\n` +
                `Split (${primaryDirection}: ${api.value(
                  4
                )}s | ${opposingDirection}: ${api.value(6)}s)\n`,
              textFill: '#000',
              fontSize: 10,
            },
          },
        ],
      }
    },
    data: distanceData.map((distance, index) => [
      endDate,
      distance,
      primaryPhaseData[index].cycleLength,
      primaryPhaseData[index].offset,
      primaryPhaseData[index].programmedSplit,
      opposingPhaseData[distanceData.length - 1 - index].offset,
      opposingPhaseData[distanceData.length - 1 - index].programmedSplit,
    ]),
  }
}

export function getDistancesLabelOption(
  data: TimeSpaceUnwrappedData,
  distanceData: number[],
  configuredGridLeft: number,
  distanceScale = 1,
  displayDistanceOffset?: TimeSpaceDisplayDistanceOffset,
  cardVariant: TimeSpaceCardVariant = 'historic'
): SeriesOption {
  const { gridGap, dotOffset, cardGapToDot, verticalOffsetY } =
    TIME_SPACE_LOCATION_CARD_LAYOUT
  const dataPoints = distanceData.map((distance, index) => {
    const distanceToNext =
      index !== distanceData.length - 1 ? data[index].distanceToNextLocation : 0
    const displayDistanceToNext =
      displayDistanceOffset?.(index, distanceToNext) ??
      distanceToNext * distanceScale

    return [
      data[index].end,
      distance,
      distanceToNext,
      index !== distanceData.length - 1 ? data[index].speed : '',
      displayDistanceToNext,
    ]
  })
  return {
    name: 'Labels distance',
    type: 'custom',
    z: TIME_SPACE_SERIES_LAYERS.distanceBadges,
    silent: true,
    selectedMode: false,
    tooltip: { show: false },
    renderItem: (params, api) => {
      const gridLeft = getRenderedGridLeft(params, configuredGridLeft)
      if (params.dataIndex === dataPoints.length - 1) {
        return
      }

      const xDot = gridLeft - gridGap + dotOffset
      const cardRight = xDot - cardGapToDot
      const xLine = cardRight + (gridLeft - cardRight) / 2
      const valueCardWidth = TIME_SPACE_DISTANCE_VALUE_CARD_WIDTH
      const valueCardHeight = 26
      const valueCardRight = cardRight
      const valueCardLeft = valueCardRight - valueCardWidth
      const dividerX = valueCardLeft + valueCardWidth / 2
      const distanceText = `${(api.value(2) as number).toLocaleString()} ft`
      const speedText = `${api.value(3)} mph`
      const [, rawY] = api.coord([
        0,
        (api.value(1) as number) + (api.value(4) as number) / 2,
      ])
      const y = rawY + (cardVariant === 'average' ? 0 : verticalOffsetY)

      return {
        type: 'group',
        silent: true,
        emphasisDisabled: true,
        children: [
          {
            type: 'line',
            z2: TIME_SPACE_ELEMENT_LAYERS.connector,
            shape: {
              x1: xLine,
              y1: y,
              x2: valueCardRight,
              y2: y,
            },
            style: {
              stroke: Color.PlanB,
              lineWidth: 3,
            },
          },
          {
            type: 'rect',
            z2: TIME_SPACE_ELEMENT_LAYERS.background,
            shape: {
              x: valueCardLeft,
              y: y - valueCardHeight / 2,
              width: valueCardWidth,
              height: valueCardHeight,
              r: 4,
            },
            style: {
              fill: '#e7f4fc',
              stroke: 'rgba(86, 180, 233, 0.38)',
              lineWidth: 1,
            },
          },
          {
            type: 'line',
            z2: TIME_SPACE_ELEMENT_LAYERS.decoration,
            shape: {
              x1: dividerX,
              y1: y - 8,
              x2: dividerX,
              y2: y + 8,
            },
            style: {
              stroke: 'rgba(86, 180, 233, 0.34)',
              lineWidth: 1,
            },
          },
          {
            type: 'text',
            z2: TIME_SPACE_ELEMENT_LAYERS.text,
            style: {
              x: valueCardLeft + valueCardWidth / 4,
              y,
              text: distanceText,
              textFill: '#000',
              fontSize: 10,
              fontWeight: 600,
              textAlign: 'center',
              textVerticalAlign: 'middle',
            },
          },
          {
            type: 'text',
            z2: TIME_SPACE_ELEMENT_LAYERS.text,
            style: {
              x: valueCardLeft + (valueCardWidth * 3) / 4,
              y,
              text: speedText,
              textFill: '#2B4C68',
              fontSize: 10,
              textAlign: 'center',
              textVerticalAlign: 'middle',
            },
          },
        ],
      }
    },
    data: dataPoints,
  }
}

export function getDraggableOffsetabelOption(
  data: TimeSpaceUnwrappedData,
  distanceData: number[],
  phaseType?: string,
  extraLinesByIndex?: Array<string[] | undefined>
): SeriesOption[] {
  const seriesOptions: SeriesOption[] = []

  for (let i = 0; i < data.length; i++) {
    const location = data[i]
    const distance = distanceData[i]

    const dataPoint: [string, number, number, number][] = [
      [
        location.end,
        distance,
        i !== distanceData.length - 1 ? location.distanceToNextLocation : 0,
        0,
      ],
    ]

    seriesOptions.push({
      name: 'Offset amount',
      id: `Offset ${location.locationIdentifier} ${phaseType?.length ? phaseType : ''}`,
      type: 'custom',
      data: dataPoint,
      renderItem: (params, api) => {
        const coordSys = params.coordSys
        const [, y] = api.coord([0, api.value(1) as number])

        const textX = coordSys.x + coordSys.width + 40
        const offsetValue = api.value(3)
        const fontSize = 10
        const lineGap = 12
        const extra = extraLinesByIndex?.[params.dataIndex] ?? []
        const lines = [`Offset: ${offsetValue}s`, ...extra]
        const blockTopY = y - 6
        const lineX = textX - 6
        const lineY1 = blockTopY - 2
        const lineY2 = blockTopY + (lines.length - 1) * lineGap + fontSize + 2

        return {
          type: 'group',
          children: [
            {
              type: 'line',
              shape: { x1: lineX, y1: lineY1, x2: lineX, y2: lineY2 },
              style: { stroke: '#000', lineWidth: 1 },
            },
            ...lines.map((text, index) => ({
              type: 'text',
              style: {
                x: textX,
                y: blockTopY + index * lineGap,
                text,
                textFill: '#000',
                fontSize,
              },
            })),
          ],
        }
      },
      clip: false,
    })
  }

  return seriesOptions
}
