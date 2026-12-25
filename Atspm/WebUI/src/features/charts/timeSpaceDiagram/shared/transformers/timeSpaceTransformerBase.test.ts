// #region license
// Copyright 2026 Utah Departement of Transportation
// for WebUI - timeSpaceTransformerBase.test.ts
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
import { init } from 'echarts'
import type { RawTimeSpaceAverageData } from '../types'
import {
  formatSignedOffsetSeconds,
  generateCycleLabels,
  generateCycles,
  generateGreenEventLines,
  getLocationsLabelOption,
  getOffsetDeltaVisuals,
} from './timeSpaceTransformerBase'
import { buildGreenStartInfoButtons } from '../../renderer/utils/timeSpaceChartGeometry'

let originalCanvasGetContext: typeof HTMLCanvasElement.prototype.getContext

function stripRichText(text: string): string {
  return text.replace(/\{[^|}]+\|([^}]+)\}/g, '$1')
}

function buildLocation(
  overrides: Partial<RawTimeSpaceAverageData> = {}
): RawTimeSpaceAverageData {
  return {
    start: '2026-03-20T00:00:00Z',
    end: '2026-03-20T01:00:00Z',
    locationIdentifier: '6192',
    locationDescription: '200 S / 220 S & State St (US-89)',
    phaseNumber: 2,
    phaseNumberSort: '2',
    distanceToNextLocation: 100,
    distanceToPreviousLocation: 0,
    speed: 35,
    approachId: 1,
    approachDescription: 'NB',
    phaseType: 'Primary',
    calculatedDistanceToNext: 100,
    calculatedDistanceToPrevious: 0,
    isIgnoredLocation: false,
    offset: 12,
    offsetLengthChangeEvents: 12,
    cycleLength: 100,
    programmedSplit: 50,
    coordinatedPhases: true,
    greenTimeEvents: [],
    cycleAllEvents: null,
    ...overrides,
  }
}

function collectRenderTexts(node: unknown): string[] {
  if (!node || typeof node !== 'object') {
    return []
  }

  const candidate = node as {
    children?: unknown[]
    style?: { text?: unknown }
  }

  const ownText =
    typeof candidate.style?.text === 'string'
      ? [stripRichText(candidate.style.text)]
      : []
  const childTexts = Array.isArray(candidate.children)
    ? candidate.children.flatMap((child) => collectRenderTexts(child))
    : []

  return [...ownText, ...childTexts]
}

function findTextStyle(
  node: unknown,
  text: string
): {
  fill?: unknown
  fontSize?: unknown
  fontWeight?: unknown
  rich?: unknown
  textAlign?: unknown
  align?: unknown
  x?: unknown
} | null {
  if (!node || typeof node !== 'object') {
    return null
  }

  const candidate = node as {
    children?: unknown[]
    style?: {
      text?: unknown
      fill?: unknown
      fontSize?: unknown
      fontWeight?: unknown
      rich?: unknown
      textAlign?: unknown
      align?: unknown
      x?: unknown
    }
  }

  if (candidate.style?.text === text) {
    return {
      fill: candidate.style.fill,
      fontSize: candidate.style.fontSize,
      fontWeight: candidate.style.fontWeight,
      rich: candidate.style.rich,
      textAlign: candidate.style.align ?? candidate.style.textAlign,
      x: candidate.style.x,
    }
  }

  if (!Array.isArray(candidate.children)) {
    return null
  }

  for (const child of candidate.children) {
    const match = findTextStyle(child, text)
    if (match) {
      return match
    }
  }

  return null
}

function findTextStyles(
  node: unknown,
  text: string
): Array<{
  fill?: unknown
  fontSize?: unknown
  fontWeight?: unknown
  rich?: unknown
  textAlign?: unknown
  align?: unknown
  x?: unknown
}> {
  if (!node || typeof node !== 'object') {
    return []
  }

  const candidate = node as {
    children?: unknown[]
    style?: {
      text?: unknown
      fill?: unknown
      fontSize?: unknown
      fontWeight?: unknown
      rich?: unknown
      textAlign?: unknown
      align?: unknown
      x?: unknown
    }
  }

  const matches =
    candidate.style?.text === text
      ? [
          {
            fill: candidate.style.fill,
            fontSize: candidate.style.fontSize,
            fontWeight: candidate.style.fontWeight,
            rich: candidate.style.rich,
            textAlign: candidate.style.align ?? candidate.style.textAlign,
            x: candidate.style.x,
          },
        ]
      : []

  return Array.isArray(candidate.children)
    ? [
        ...matches,
        ...candidate.children.flatMap((child) => findTextStyles(child, text)),
      ]
    : matches
}

function renderLocationCardNode(
  location: RawTimeSpaceAverageData,
  options?: {
    mutateDataPoint?: (dataPoint: unknown[]) => unknown[]
    opposingData?: RawTimeSpaceAverageData[]
  }
): unknown {
  const series = getLocationsLabelOption(
    [location],
    [0],
    {
      left: 100,
    } as GridComponentOption,
    options?.opposingData
  ) as {
    data?: unknown[]
    renderItem?: (
      params: {
        dataIndex: number
        dataIndexInside: number
        dataInsideLength: number
      },
      api: {
        coord: (value: unknown[]) => [number, number]
        value: (index: number, dataIndex?: number) => unknown
      }
    ) => unknown
  }

  const dataPoint = Array.isArray(series.data)
    ? (series.data[0] as unknown[])
    : []
  const resolvedDataPoint = options?.mutateDataPoint
    ? options.mutateDataPoint([...dataPoint])
    : dataPoint
  const renderResult = series.renderItem?.(
    {
      dataIndex: 0,
      dataIndexInside: 0,
      dataInsideLength: 1,
    },
    {
      coord: (value) => [0, Number(value[1] ?? 0)],
      value: (index) => resolvedDataPoint[index],
    }
  )

  return renderResult
}

function renderLocationCardTexts(
  location: RawTimeSpaceAverageData,
  options?: {
    mutateDataPoint?: (dataPoint: unknown[]) => unknown[]
  }
): string[] {
  return collectRenderTexts(renderLocationCardNode(location, options))
}

function renderCycleLabelNode(
  isIgnored: boolean,
  {
    column = 'right',
    distanceData = [0],
    rowIndex = 0,
    headerTexts,
  }: {
    column?: 'left' | 'right'
    distanceData?: number[]
    rowIndex?: number
    headerTexts?: string[]
  } = {}
): unknown {
  const series = generateCycleLabels(
    distanceData,
    'NB',
    0,
    headerTexts ?? distanceData.map(() => 'NB'),
    distanceData.map(() => ['AOG: 55%']),
    column,
    distanceData.map(() => isIgnored)
  ) as {
    data?: unknown[]
    renderItem?: (
      params: {
        dataIndex: number
        coordSys: { x: number; width: number }
      },
      api: {
        coord: (value: unknown[]) => [number, number]
        value: (index: number) => unknown
      }
    ) => unknown
  }

  const dataPoint =
    Array.isArray(series.data) && series.data.length > rowIndex
      ? series.data[rowIndex]
      : 0
  const renderResult = series.renderItem?.(
    {
      dataIndex: rowIndex,
      coordSys: { x: 0, width: 100 },
    },
    {
      coord: (value) => [0, Number(value[1] ?? 0)],
      value: () => dataPoint,
    }
  )

  return renderResult
}

function renderCycleLabelTexts(
  isIgnored: boolean,
  options?: {
    column?: 'left' | 'right'
    distanceData?: number[]
    rowIndex?: number
  }
): string[] {
  return collectRenderTexts(renderCycleLabelNode(isIgnored, options))
}

function renderCycleContinuationNode(
  location: RawTimeSpaceAverageData
): unknown {
  const series = generateCycles([location], [0], 'NB', 'test').find((entry) =>
    String(entry.id).startsWith('Cycle Continuation ')
  ) as {
    data?: unknown[]
    renderItem?: (
      params: {
        dataIndex: number
      },
      api: {
        coord: (value: unknown[]) => [number, number]
        value: (index: number, dataIndex?: number) => unknown
      }
    ) => unknown
  }

  const dataPoints = Array.isArray(series.data)
    ? (series.data as unknown[][])
    : []
  const renderResult = series.renderItem?.(
    {
      dataIndex: 0,
    },
    {
      coord: (value) => [
        typeof value[0] === 'number'
          ? value[0]
          : Date.parse(String(value[0] ?? '')),
        Number(value[1] ?? 0),
      ],
      value: (index, renderDataIndex) =>
        dataPoints[renderDataIndex ?? 0]?.[index],
    }
  )

  return renderResult
}

function getCycleDurationLabelData(
  location: RawTimeSpaceAverageData
): unknown[] {
  const series = generateCycles([location], [0], 'NB', 'test').find((entry) =>
    String(entry.id).startsWith('Cycle Duration Labels ')
  ) as { data?: unknown[] } | undefined

  return Array.isArray(series?.data) ? series.data : []
}

function renderGreenBandNode(
  location: RawTimeSpaceAverageData,
  { dataIndex = 0 }: { dataIndex?: number } = {}
): unknown {
  const series = getGreenBandSeries(location) as {
    data?: unknown[]
    renderItem?: (
      params: {
        dataIndex: number
      },
      api: {
        coord: (value: unknown[]) => [number, number]
        value: (index: number, dataIndex?: number) => unknown
      }
    ) => unknown
  }

  const dataPoints = Array.isArray(series.data)
    ? (series.data as unknown[][])
    : []
  const renderResult = series.renderItem?.(
    {
      dataIndex,
    },
    {
      coord: (value) => [
        typeof value[0] === 'number'
          ? value[0]
          : Date.parse(String(value[0] ?? '')),
        Number(value[1] ?? 0),
      ],
      value: (index, renderDataIndex) =>
        dataPoints[renderDataIndex ?? dataIndex]?.[index],
    }
  )

  return renderResult
}

function getGreenBandSeries(location: RawTimeSpaceAverageData): unknown {
  return generateGreenEventLines([location], [0], 'NB', true, 1, 'test')[0]
}

describe('timeSpaceTransformerBase offset formatting', () => {
  beforeAll(() => {
    originalCanvasGetContext = HTMLCanvasElement.prototype.getContext
    HTMLCanvasElement.prototype.getContext = jest.fn(() => null)
  })

  afterAll(() => {
    HTMLCanvasElement.prototype.getContext = originalCanvasGetContext
  })

  it('renders calculated green starts in the existing card with an API response that has no ringOffset field', () => {
    const primary = buildLocation({
      direction: 'NB',
      offset: 30,
      cycleAllEvents: [{ start: '2026-03-20T00:00:46Z', value: 1 }],
    })
    const opposing = buildLocation({
      direction: 'SB',
      phaseType: 'Opposing',
      phaseNumber: 6,
      cycleAllEvents: [{ start: '2026-03-20T00:00:36Z', value: 1 }],
    })
    const series = getLocationsLabelOption([primary], [0], { left: 300 }, [
      opposing,
    ])
    const cardData = Array.isArray(series.data) ? series.data[0] : []
    expect(Array.isArray(cardData) ? cardData.slice(8) : []).toEqual([46, 36])
    const chart = init(null, undefined, {
      renderer: 'svg',
      ssr: true,
      width: 900,
      height: 400,
    })
    try {
      chart.setOption({
        animation: false,
        xAxis: { type: 'time', min: primary.start, max: primary.end },
        yAxis: { type: 'value', min: -100, max: 100 },
        grid: { left: 300 },
        series: [series],
      })
      const svg = chart.renderToSVGString()
      const buttons = buildGreenStartInfoButtons(
        chart,
        chart.getOption() as EChartsOption
      )
      expect(buttons).toHaveLength(1)
      expect(buttons[0]).toMatchObject({ greenStarts: [46, 36], userShift: 0 })
      const values = [...(cardData as unknown[])]
      values[7] = 5
      chart.setOption({
        series: [
          { id: 'Location axis', type: 'custom', data: [values as never] },
        ],
      })
      expect(
        buildGreenStartInfoButtons(chart, chart.getOption() as EChartsOption)[0]
      ).toMatchObject({ greenStarts: [46, 36], userShift: 5 })
      expect(svg).toContain('Calculated green start')
      expect(svg).toContain('NB · P2  46s')
      expect(svg).toContain('SB · P6  36s')
    } finally {
      chart.dispose()
    }
  })

  it('includes both shifted green starts inside the location card using numeric chart dimensions', () => {
    const primary = buildLocation({
      direction: 'NB',
      offset: 30,
      ringOffset: 46,
    })
    const opposing = buildLocation({
      direction: 'SB',
      phaseType: 'Opposing',
      phaseNumber: 6,
      ringOffset: 36,
    })
    const node = renderLocationCardNode(primary, {
      opposingData: [opposing],
      mutateDataPoint: (point) => {
        point[7] = 5
        return point
      },
    })
    expect(collectRenderTexts(node)).toEqual(
      expect.arrayContaining([
        'Plan offset',
        'Cycle length',
        'Calculated green start',
        'NB · P2  51s',
        'SB · P6  41s',
      ])
    )
  })

  it('keeps the average green-start row visible when no cycles are available', () => {
    const node = renderLocationCardNode(
      buildLocation({ direction: 'NB', ringOffset: null, cycleAllEvents: [] }),
      { opposingData: [] }
    )
    expect(collectRenderTexts(node)).toEqual(
      expect.arrayContaining(['Calculated green start', 'NB · P2  —'])
    )
  })

  it('preserves negative and fractional green starts without wrapping them to the cycle length', () => {
    const primary = buildLocation({ direction: 'NB', ringOffset: -5.25 })
    const opposing = buildLocation({
      direction: 'SB',
      phaseType: 'Opposing',
      ringOffset: 146,
    })
    const node = renderLocationCardNode(primary, { opposingData: [opposing] })
    expect(collectRenderTexts(node)).toEqual(
      expect.arrayContaining(['NB · P2  -5.3s', 'SB · P2  146s'])
    )
  })

  it('provides both phase calculations for the HTML popup without enabling the canvas tooltip', () => {
    const primary = buildLocation({
      direction: 'NB',
      offset: 30,
      ringOffset: 46,
      ringAdjustment: 10,
      percentileSplitAdjustment: 6,
    })
    const opposing = buildLocation({
      direction: 'SB',
      phaseType: 'Opposing',
      phaseNumber: 6,
      offset: 30,
      ringOffset: 36,
      ringAdjustment: 0,
      percentileSplitAdjustment: 6,
    })
    const series = getLocationsLabelOption([primary], [0], { left: 300 }, [
      opposing,
    ]) as unknown as {
      data: unknown[][]
      tooltip: { show: boolean }
      greenStartDetails: unknown[]
    }
    expect(series.tooltip.show).toBe(false)
    expect(series.greenStartDetails).toEqual([
      expect.objectContaining({
        location: primary.locationIdentifier,
        phases: [
          expect.objectContaining({
            direction: 'NB',
            phaseNumber: 2,
            ringAdjustment: 10,
          }),
          expect.objectContaining({
            direction: 'SB',
            phaseNumber: 6,
            ringAdjustment: 0,
          }),
        ],
      }),
    ])
  })

  it('hides the added row for ignored locations and leaves historic cards unchanged', () => {
    const ignored = renderLocationCardNode(
      buildLocation({ isIgnoredLocation: true, ringOffset: 46 }),
      { opposingData: [] }
    )
    expect(collectRenderTexts(ignored)).not.toContain('Calculated green start')
    expect(
      collectRenderTexts(
        renderLocationCardNode(buildLocation({ ringOffset: 46 }))
      )
    ).not.toContain('Calculated green start')
  })

  it('formats positive offsets with an explicit plus sign', () => {
    expect(formatSignedOffsetSeconds(5)).toBe('+5s')
    expect(formatSignedOffsetSeconds(0.5)).toBe('+0.5s')
  })

  it('preserves negative offsets and keeps zero neutral', () => {
    expect(formatSignedOffsetSeconds(-3)).toBe('-3s')
    expect(formatSignedOffsetSeconds(0)).toBe('0s')
    expect(formatSignedOffsetSeconds(-0.04)).toBe('0s')
  })

  it('returns sign-aware visuals for the location card', () => {
    expect(getOffsetDeltaVisuals(4, false)).toMatchObject({
      direction: 'positive',
      valueColor: '#357A60',
    })

    expect(getOffsetDeltaVisuals(-2, false)).toMatchObject({
      direction: 'negative',
      valueColor: '#B45757',
    })

    expect(getOffsetDeltaVisuals(0, false)).toMatchObject({
      direction: 'neutral',
      valueColor: '#0F172A',
    })
  })

  it('omits the location card body for ignored locations', () => {
    const visibleTexts = renderLocationCardTexts(buildLocation())
    const hiddenTexts = renderLocationCardTexts(
      buildLocation({
        isIgnoredLocation: true,
        cycleLength: Number.NaN,
        offset: Number.NaN,
      })
    )

    expect(visibleTexts).toContain('Programmed Offset')
    expect(visibleTexts).toContain('User-Adjusted Offset')
    expect(visibleTexts).toContain('Cycle Length')
    expect(visibleTexts).toContain('12s')
    expect(visibleTexts).toContain('100s')
    expect(visibleTexts.join(' ')).not.toContain('(+')
    expect(hiddenTexts).not.toContain('Programmed Offset')
    expect(hiddenTexts).not.toContain('Cycle Length')
    expect(hiddenTexts).not.toContain('Offset')
    expect(hiddenTexts.join(' ')).not.toContain('NaN')
  })

  it('renders unknown when the cycle length is missing', () => {
    const texts = renderLocationCardTexts(
      buildLocation({
        cycleLength: null,
      })
    )

    expect(texts).toContain('Programmed Offset')
    expect(texts).toContain('User-Adjusted Offset')
    expect(texts).toContain('12s')
    expect(texts).toContain('Cycle Length')
    expect(texts).toContain('unknown')
  })

  it('falls back to offset length-change events when the direct offset is missing', () => {
    const texts = renderLocationCardTexts(
      buildLocation({
        offset: Number.NaN,
      })
    )

    expect(texts).toContain('Programmed Offset')
    expect(texts).toContain('User-Adjusted Offset')
    expect(texts).toContain('12s')
  })

  it('renders unknown when both backend offset sources are missing', () => {
    const texts = renderLocationCardTexts(
      buildLocation({
        offset: Number.NaN,
        offsetLengthChangeEvents: null,
      })
    )

    expect(texts).toContain('Programmed Offset')
    expect(texts).toContain('User-Adjusted Offset')
    expect(texts).toContain('unknown')
  })

  it('uses the same font size for programmed and adjusted offset text', () => {
    const locationCardNode = renderLocationCardNode(buildLocation(), {
      mutateDataPoint: (dataPoint) => {
        dataPoint[5] = 17
        dataPoint[7] = 5
        return dataPoint
      },
    })
    const baseOffsetStyle = findTextStyle(locationCardNode, '12s')
    const adjustedOffsetStyle = findTextStyle(locationCardNode, '17s')

    expect(baseOffsetStyle).toMatchObject({
      fontSize: 11,
      fontWeight: 700,
    })
    expect(adjustedOffsetStyle).toMatchObject({
      fontSize: 11,
      fontWeight: 700,
    })
  })

  it('anchors the adjusted offset text to the same right edge as the unmodified value', () => {
    const unmodifiedOffsetStyle = findTextStyle(
      renderLocationCardNode(
        buildLocation({
          offset: 12,
        })
      ),
      '12s'
    )
    const adjustedOffsetStyle = findTextStyle(
      renderLocationCardNode(buildLocation(), {
        mutateDataPoint: (dataPoint) => {
          dataPoint[5] = 17
          dataPoint[7] = 5
          return dataPoint
        },
      }),
      '17s'
    )

    expect(unmodifiedOffsetStyle).toMatchObject({
      textAlign: 'right',
    })
    expect(adjustedOffsetStyle).toMatchObject({
      textAlign: 'right',
    })
    expect(unmodifiedOffsetStyle?.x).toBe(adjustedOffsetStyle?.x)
  })

  it('adds one-timespan continuation bands to both sides of the cycle row', () => {
    const cycleNode = renderCycleContinuationNode(
      buildLocation({
        end: '2026-03-20T00:01:00Z',
        cycleAllEvents: [
          { start: '2026-03-20T00:00:10Z', value: 1 },
          { start: '2026-03-20T00:00:20Z', value: 3 },
        ],
      })
    ) as {
      children?: Array<{
        children?: Array<{
          shape?: { width?: number }
        }>
      }>
    }

    expect(cycleNode?.children).toHaveLength(2)
    expect(cycleNode.children?.[0]?.children?.[0]?.shape?.width).toBe(60000)
    expect(cycleNode.children?.[1]?.children?.[0]?.shape?.width).toBe(60000)
  })

  it('combines yellow and red clearance labels into the programmed split green label', () => {
    const labelData = getCycleDurationLabelData(
      buildLocation({
        cycleAllEvents: [
          { start: '2026-03-20T00:00:00Z', value: 1 },
          { start: '2026-03-20T00:01:08Z', value: 8 },
          { start: '2026-03-20T00:01:14Z', value: 9 },
          { start: '2026-03-20T00:01:16Z', value: 11 },
        ],
      })
    ) as Array<[number, number, string]>
    const labels = labelData.map((datum) => datum[2])

    expect(labels).toEqual(['76'])
    expect(labelData[0]?.[0]).toBe(Date.parse('2026-03-20T00:00:34Z'))
  })

  it('renders only the requested green band without continuation copies', () => {
    const greenBandNode = renderGreenBandNode(
      buildLocation({
        end: '2026-03-20T00:01:00Z',
        greenTimeEvents: [
          {
            initialX: '2026-03-20T00:00:10Z',
            isDetectorOn: true,
          },
          {
            initialX: '2026-03-20T00:00:20Z',
            isDetectorOn: false,
          },
        ],
      })
    ) as {
      type?: unknown
      emphasisDisabled?: unknown
      style?: { fill?: unknown; opacity?: unknown }
      children?: unknown[]
    }

    expect(greenBandNode?.emphasisDisabled).toBe(true)
    expect(greenBandNode?.type).toBe('polygon')
    expect(greenBandNode?.style).toMatchObject({
      fill: '#4f9bac',
      opacity: 0.3,
    })
    expect(greenBandNode?.children).toBeUndefined()
  })

  it('excludes buffered green intervals outside the requested chart range', () => {
    const series = getGreenBandSeries(
      buildLocation({
        end: '2026-03-20T00:20:00Z',
        greenTimeEvents: [
          {
            initialX: '2026-03-19T23:58:10Z',
            isDetectorOn: true,
          },
          {
            initialX: '2026-03-19T23:58:20Z',
            isDetectorOn: false,
          },
          {
            initialX: '2026-03-20T00:00:10Z',
            isDetectorOn: true,
          },
          {
            initialX: '2026-03-20T00:00:20Z',
            isDetectorOn: false,
          },
          {
            initialX: '2026-03-20T00:20:10Z',
            isDetectorOn: true,
          },
          {
            initialX: '2026-03-20T00:20:20Z',
            isDetectorOn: false,
          },
        ],
      })
    ) as { data?: unknown[] }

    expect(series.data).toEqual([
      ['2026-03-20T00:00:10Z', 0],
      ['2026-03-20T00:00:20Z', 0],
    ])
  })

  it('clips green intervals that cross a requested chart boundary', () => {
    const series = getGreenBandSeries(
      buildLocation({
        end: '2026-03-20T00:20:00Z',
        greenTimeEvents: [
          {
            initialX: '2026-03-19T23:59:50Z',
            isDetectorOn: true,
          },
          {
            initialX: '2026-03-20T00:00:20Z',
            isDetectorOn: false,
          },
          {
            initialX: '2026-03-20T00:19:50Z',
            isDetectorOn: true,
          },
          {
            initialX: '2026-03-20T00:20:10Z',
            isDetectorOn: false,
          },
        ],
      })
    ) as { data?: unknown[] }

    expect(series.data).toEqual([
      ['2026-03-20T00:00:00Z', 0],
      ['2026-03-20T00:00:20Z', 0],
      ['2026-03-20T00:19:50Z', 0],
      ['2026-03-20T00:20:00Z', 0],
    ])
  })

  it('marks green-band series as non-interactable', () => {
    const series = getGreenBandSeries(
      buildLocation({
        greenTimeEvents: [
          {
            initialX: '2026-03-20T00:00:10Z',
            isDetectorOn: true,
          },
          {
            initialX: '2026-03-20T00:00:20Z',
            isDetectorOn: false,
          },
        ],
      })
    ) as {
      silent?: unknown
      selectedMode?: unknown
      tooltip?: { show?: unknown }
    }

    expect(series?.silent).toBe(true)
    expect(series?.selectedMode).toBe(false)
    expect(series?.tooltip).toMatchObject({ show: false })
  })

  it('uses row-to-row distance, not calculated travel distance, for green-band display offsets', () => {
    const displayDistanceOffset = jest.fn(() => 42)
    const location = buildLocation({
      calculatedDistanceToNext: 250,
      distanceToNextLocation: 100,
      greenTimeEvents: [
        {
          initialX: '2026-03-20T00:00:10Z',
          isDetectorOn: true,
        },
        {
          initialX: '2026-03-20T00:00:20Z',
          isDetectorOn: false,
        },
      ],
    })
    const series = generateGreenEventLines(
      [location],
      [0],
      'NB',
      true,
      1,
      displayDistanceOffset,
      'test'
    )[0] as {
      data?: unknown[]
      renderItem?: (
        params: {
          dataIndex: number
        },
        api: {
          coord: (value: unknown[]) => [number, number]
          value: (index: number, dataIndex?: number) => unknown
        }
      ) => unknown
    }
    const dataPoints = Array.isArray(series.data)
      ? (series.data as unknown[][])
      : []

    series.renderItem?.(
      {
        dataIndex: 0,
      },
      {
        coord: (value) => [
          typeof value[0] === 'number'
            ? value[0]
            : Date.parse(String(value[0] ?? '')),
          Number(value[1] ?? 0),
        ],
        value: (index, renderDataIndex) =>
          dataPoints[renderDataIndex ?? 0]?.[index],
      }
    )

    expect(displayDistanceOffset).toHaveBeenCalledWith(0, 100)
  })

  it('keeps a full-cycle user adjustment visible even when the displayed offset matches the base value', () => {
    const locationCardNode = renderLocationCardNode(buildLocation(), {
      mutateDataPoint: (dataPoint) => {
        dataPoint[7] = 100
        return dataPoint
      },
    })
    const texts = collectRenderTexts(locationCardNode)
    const adjustedOffsetStyles = findTextStyles(locationCardNode, '12s')

    expect(texts).toContain('12s')
    expect(texts.join(' ')).not.toContain('(+')
    expect(adjustedOffsetStyles.some((style) => style.fill === '#357A60')).toBe(
      true
    )
  })

  it('colors a wrapped leftward adjusted offset red without showing a sign', () => {
    const locationCardNode = renderLocationCardNode(
      buildLocation({
        offset: 80,
        cycleLength: 100,
      }),
      {
        mutateDataPoint: (dataPoint) => {
          dataPoint[5] = -1
          dataPoint[7] = -81
          return dataPoint
        },
      }
    )
    const texts = collectRenderTexts(locationCardNode)
    const wrappedOffsetStyle = findTextStyle(locationCardNode, '99s')

    expect(texts).toContain('99s')
    expect(texts.join(' ')).not.toContain('-99s')
    expect(wrappedOffsetStyle).toMatchObject({
      fill: '#B45757',
    })
  })

  it('omits phase-card detail lines for ignored locations', () => {
    const visibleTexts = renderCycleLabelTexts(false)
    const hiddenTexts = renderCycleLabelTexts(true)

    expect(visibleTexts).toContain('NB')
    expect(visibleTexts).toContain('AOG')
    expect(visibleTexts).toContain('55%')
    expect(hiddenTexts).toContain('NB')
    expect(hiddenTexts).not.toContain('AOG')
    expect(hiddenTexts).not.toContain('55%')
  })

  it('styles the AOG label like the location-card metric labels', () => {
    const cycleMetricStyle = findTextStyle(
      renderLocationCardNode(buildLocation()),
      'Programmed Offset'
    )
    const aogStyle = findTextStyle(renderCycleLabelNode(false), 'AOG')

    expect(cycleMetricStyle).toMatchObject({
      fill: '#64748B',
      fontSize: 11,
      fontWeight: 500,
    })
    expect(aogStyle).toMatchObject({
      fill: '#64748B',
      fontSize: 10,
      fontWeight: 500,
    })
  })

  it('styles phase-card identifier/name headers like location-card titles', () => {
    const headerStyle = findTextStyle(
      renderCycleLabelNode(false, {
        headerTexts: ['6192 - 200 S & State St'],
      }),
      '{ident|6192}{name| - 200 S & State St}'
    )

    expect(headerStyle).toMatchObject({
      fontSize: 10,
      rich: {
        ident: {
          fontWeight: 700,
        },
        name: {
          fontWeight: 400,
        },
      },
    })
  })

  it('does not render a primary footer inside the phase card series', () => {
    const texts = renderCycleLabelTexts(false, {
      column: 'left',
      distanceData: [0, 100],
      rowIndex: 1,
    })

    expect(texts).not.toContain('primary')
  })

  it('does not render an opposing footer inside the phase card series', () => {
    const texts = renderCycleLabelTexts(false, {
      column: 'right',
      distanceData: [0, 100],
      rowIndex: 1,
    })

    expect(texts).not.toContain('opposing')
  })
})
