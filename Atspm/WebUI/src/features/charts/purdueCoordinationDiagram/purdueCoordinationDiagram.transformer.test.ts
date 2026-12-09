// #region license
// Copyright 2026 Utah Departement of Transportation
// for WebUI - purdueCoordinationDiagram.transformer.test.ts
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// http://www.apache.org/licenses/LICENSE-2.
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// #endregion
import { transformPcdData } from './purdueCoordinationDiagram.transformer'
import type { RawPurdueCoordinationDiagramData } from './types'

it.each([
  { ratio: null, label: 'N/A' },
  { ratio: undefined, label: 'N/A' },
  { ratio: 0, label: '0.00' },
  { ratio: 3, label: '3.00' },
])('formats a platoon ratio of $ratio as $label in the plan label', ({ ratio, label }) => {
  const start = '2026-12-04T06:00:00'
  const end = '2026-12-04T07:00:00'
  const data: RawPurdueCoordinationDiagramData = {
    locationIdentifier: '5344',
    locationDescription: 'Redwood Rd & 1100 N',
    approachId: 1,
    approachDescription: 'Southbound',
    phaseNumber: 6,
    phaseDescription: 'SBT Ph6',
    start,
    end,
    totalOnGreenEvents: 0,
    totalDetectorHits: 1,
    percentArrivalOnGreen: 0,
    plans: [
      {
        planNumber: '1',
        planDescription: 'Plan 1',
        start,
        end,
        percentGreenTime: 0,
        percentArrivalOnGreen: 0,
        platoonRatio: ratio,
      },
    ],
    volumePerHour: [],
    redSeries: [],
    yellowSeries: [],
    greenSeries: [],
    detectorEvents: [],
  }

  expect(transformPcdData(data).series).toEqual(
    expect.arrayContaining([
      expect.objectContaining({
        name: 'Plans',
        data: [
          [
            expect.any(String),
            1,
            `{plan|Plan 1}\n{info|GT: 0%}\n{info|AoG: 0%}\n{info|PR: ${label}}`,
          ],
        ],
      }),
    ])
  )
})
