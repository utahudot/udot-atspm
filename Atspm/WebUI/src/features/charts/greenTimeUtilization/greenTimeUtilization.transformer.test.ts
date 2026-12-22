// #region license
// Copyright 2026 Utah Departement of Transportation
// for WebUI - greenTimeUtilization.transformer.test.ts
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
import { ChartType } from '@/features/charts/common/types'
import type { EChartsOption } from 'echarts'
import { init, setPlatformAPI } from 'echarts'
import transformGreenTimeUtilizationData from './greenTimeUtilization.transformer'
import type { RawGreenTimeUtilizationResponse } from './types'

const START = '2026-04-01T08:00:00'
const END = '2026-04-01T09:00:00'

const response: RawGreenTimeUtilizationResponse = {
  type: ChartType.GreenTimeUtilization,
  data: [
    {
      locationIdentifier: '1001',
      locationDescription: '#1001 - 1200 West & 600 North',
      approachId: 1,
      approachDescription: 'NBT Ph2',
      phaseNumber: 2,
      start: START,
      end: END,
      xAxisBinSize: 15,
      yAxisBinSize: 4,
      plans: [
        {
          planNumber: '1',
          planDescription: 'Plan 1',
          start: START,
          end: END,
        },
      ],
      // One cell in each 15-minute column, each with a value that appears
      // nowhere else on the chart.
      bins: [
        { x: 0, y: 0, value: 0.37 },
        { x: 1, y: 1, value: 1.25 },
        { x: 2, y: 0, value: 0.62 },
        { x: 3, y: 2, value: 1.88 },
      ],
      averageSplits: [
        { timestamp: '2026-04-01T08:00:00', value: 9 },
        { timestamp: '2026-04-01T08:15:00', value: 10.5 },
        { timestamp: '2026-04-01T08:30:00', value: 8 },
        { timestamp: '2026-04-01T08:45:00', value: 11 },
      ],
      programmedSplits: [{ timestamp: START, value: 12 }],
    },
  ],
}

// The test environment has no canvas for ECharts to measure text with, so
// give it a rough width instead.
setPlatformAPI({
  measureText: (text = '') => ({ width: text.length * 7 }),
})

// Draws the chart with ECharts and returns every piece of text on it.
function drawChartText(option: EChartsOption) {
  const chart = init(null, null, {
    renderer: 'svg',
    ssr: true,
    width: 1200,
    height: 550,
  })
  chart.setOption({ ...option, animation: false })
  const svg = chart.renderToSVGString()
  chart.dispose()

  return [...svg.matchAll(/<text[^>]*>([^<]*)<\/text>/g)].map(
    ([, text]) => text
  )
}

// These tests draw the chart instead of reading its options. An ECharts
// upgrade once left the options as they were but stopped drawing the cells and
// the time labels, which a test of the options alone cannot see.
describe('transformGreenTimeUtilizationData', () => {
  let chartText: string[]

  beforeAll(() => {
    const { chart } = transformGreenTimeUtilizationData(response).data.charts[0]
    chartText = drawChartText(chart as EChartsOption)
  })

  it('labels the time axis with the start of each column', () => {
    expect(chartText).toEqual(
      expect.arrayContaining(['08:00', '08:15', '08:30', '08:45'])
    )
  })

  it('draws each cell with its value', () => {
    expect(chartText).toEqual(
      expect.arrayContaining(['0.37', '1.25', '0.62', '1.88'])
    )
  })
})
