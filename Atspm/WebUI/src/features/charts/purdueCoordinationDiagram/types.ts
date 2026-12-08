// #region license
// Copyright 2026 Utah Departement of Transportation
// for WebUI - types.ts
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
import type {
  PerdueCoordinationPlanViewModel,
  PurdueCoordinationDiagramOptions,
  PurdueCoordinationDiagramResult,
} from '@/api/reports/report-api.schemas'
import type {
  BaseChartOptions,
  BasePlan,
  ChartType,
  DataPoint,
} from '@/features/charts/common/types'
import type { Default } from '@/features/charts/types'

export type PurdueCoordinationDiagramChartOptions = BaseChartOptions &
  Required<
    Pick<
      PurdueCoordinationDiagramOptions,
      'binSize' | 'showPlanStatistics' | 'getVolume'
    >
  >

type OptionDefault<Value extends Default['value']> = Omit<Default, 'value'> & {
  value: Value
}

export interface PurdueCoordinationDiagramChartOptionsDefaults {
  binSize: OptionDefault<string>
  yAxisDefault: OptionDefault<string>
  showPlanStatistics: OptionDefault<boolean>
  getVolume: OptionDefault<boolean>
}

type PurdueCoordinationDiagramPlan = BasePlan &
  Required<
    Pick<
      PerdueCoordinationPlanViewModel,
      'percentGreenTime' | 'percentArrivalOnGreen'
    >
  > &
  Pick<PerdueCoordinationPlanViewModel, 'platoonRatio'>

type RequiredChartFields<T> = {
  [Field in keyof T]-?: NonNullable<T[Field]>
}

export interface RawPurdueCoordinationDiagramData
  extends RequiredChartFields<PurdueCoordinationDiagramResult> {
  plans: PurdueCoordinationDiagramPlan[]
  volumePerHour: DataPoint[]
  redSeries: DataPoint[]
  yellowSeries: DataPoint[]
  greenSeries: DataPoint[]
  detectorEvents: DataPoint[]
}

export interface RawPurdueCoordinationDiagramResponse {
  type: ChartType.PurdueCoordinationDiagram
  data: RawPurdueCoordinationDiagramData[]
}
