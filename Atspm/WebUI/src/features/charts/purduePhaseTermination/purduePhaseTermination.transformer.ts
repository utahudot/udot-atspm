// #region license
// Copyright 2026 Utah Departement of Transportation
// for WebUI - purduePhaseTermination.transformer.ts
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
  createDataZoom,
  createDisplayProps,
  createGrid,
  createInfoString,
  createLegend,
  createPlans,
  createSeries,
  createTitle,
  createToolbox,
  createTooltip,
  createXAxis,
  createYAxis,
  formatExportFileName,
} from '@/features/charts/common/transformers'
import { ChartType } from '@/features/charts/common/types'
import {
  Phase,
  RawPurduePhaseTerminationData,
  RawPurduePhaseTerminationResponse,
} from '@/features/charts/purduePhaseTermination/types'
import {
  ExtendedEChartsOption,
  TransformedChartResponse,
} from '@/features/charts/types'
import {
  Color,
  formatChartDateTimeRange,
  triangleSvgSymbol,
} from '@/features/charts/utils'
import { SeriesOption, TooltipComponentOption } from 'echarts'

export default function transformPurduePhaseTerminationData(
  response: RawPurduePhaseTerminationResponse
): TransformedChartResponse {
  const chart = transformData(response.data)

  return {
    type: ChartType.PurduePhaseTermination,
    data: {
      charts: [chart],
    },
  }
}
function transformData(data: RawPurduePhaseTerminationData) {
  const { phases, plans } = data

  const info = createInfoString([
    `Showing Force Offs, Max Outs and Gap Outs in runs of ${data.consecutiveCount} or more. Triangles mark steady Don't Walk regardless of consecutive count.`,
    '',
  ])

  const titleHeader = `Phase Termination\n${data.locationDescription}`
  const dateRange = formatChartDateTimeRange(data.start, data.end)

  const title = createTitle({
    title: 'Purdue Phase Termination',
    location: data.locationDescription,
    dateRange,
    info,
  })

  const xAxis = createXAxis(data.start, data.end)
  const yAxis = createYAxis(true, {
    name: 'Phase Number',
    type: 'category',
    boundaryGap: true,
    splitLine: { show: true },
    data: phases.map((phase) => phase.phaseNumber),
  })

  const grid = createGrid({
    top: 160,
    left: 60,
    right: 270,
  })

  const gapOuts = 'Gap Outs'
  const forceOffs = 'Force Offs'
  const maxOuts = 'Max Outs'
  const steadyDontWalkBegins = "Steady Don't Walk Begins"
  const unknownTerminations = 'Unknown Terminations'

  const legend = createLegend({
    top: grid.top,
    data: [
      { name: gapOuts },
      { name: forceOffs },
      { name: maxOuts },
      { name: steadyDontWalkBegins, icon: triangleSvgSymbol },
      { name: unknownTerminations },
    ],
  })

  const tooltip = createTooltip()

  const dataZoom = createDataZoom([
    {
      type: 'slider',
      orient: 'vertical',
      right: grid.right - 50,
    },
  ])

  const toolbox = createToolbox(
    {
      title: formatExportFileName(titleHeader, data.start, data.end),
      dateRange,
    },
    data.locationIdentifier,
    ChartType.PurduePhaseTermination
  )

  const combinedGapOuts = combineArrays(data, 'gapOuts')
  const combinedForceOffs = combineArrays(data, 'forceOffs')
  const combinedMaxOuts = combineArrays(data, 'maxOuts')
  const combinedSteadyDontWalkBegins = combineArrays(data, 'pedWalkBegins')
  const combinedUnknownTerminations = combineArrays(data, 'unknownTerminations')

  const symbolSize = 4

  const seriesTooltip = {
    trigger: 'item',
    valueFormatter: (value: string[]) =>
      new Date(value[0]).toLocaleString(undefined, { hour12: false }),
  }

  const series = createSeries(
    {
      name: gapOuts,
      data: combinedGapOuts,
      type: 'scatter',
      symbolSize,
      color: Color.Green,
      symbolOffset: [0, '-300%'],
      tooltip: seriesTooltip as TooltipComponentOption,
    },
    {
      name: forceOffs,
      data: combinedForceOffs,
      type: 'scatter',
      symbolSize,
      color: Color.Blue,
      symbolOffset: [0, '-150%'],
      tooltip: seriesTooltip as TooltipComponentOption,
    },
    {
      name: maxOuts,
      data: combinedMaxOuts,
      type: 'scatter',
      symbolSize,
      color: Color.Pink,
      tooltip: seriesTooltip as TooltipComponentOption,
    },
    {
      name: steadyDontWalkBegins,
      data: combinedSteadyDontWalkBegins,
      type: 'scatter',
      symbolSize,
      color: Color.Red,
      symbol: triangleSvgSymbol,
      symbolOffset: [0, '150%'],
      tooltip: seriesTooltip as TooltipComponentOption,
    },
    {
      name: unknownTerminations,
      data: combinedUnknownTerminations,
      type: 'scatter',
      symbolSize,
      color: Color.Yellow,
      symbolOffset: [0, '300%'],
      tooltip: seriesTooltip as TooltipComponentOption,
    }
  )

  const planSeries: SeriesOption = {
    ...createPlans(plans, yAxis.length, undefined, 125),
    tooltip: { trigger: 'none' },
  }

  const displayProps = createDisplayProps({
    height: 650,
  })

  const chartOptions: ExtendedEChartsOption = {
    title,
    xAxis,
    yAxis,
    grid,
    legend,
    dataZoom,
    toolbox,
    animation: false,
    series: [...series, planSeries],
    tooltip,
    displayProps,
  }

  return { chart: chartOptions }
}

function combineArrays<T extends keyof Phase>(
  locationData: { phases: Phase[] },
  prop: T
): [string, number][] {
  const combinedItems: [string, number][] = []

  for (let i = locationData.phases.length - 1; i >= 0; i--) {
    const phase = locationData.phases[i]
    const items = phase[prop] as string[]

    for (const item of items) {
      combinedItems.push([item, i])
    }
  }

  return combinedItems
}
