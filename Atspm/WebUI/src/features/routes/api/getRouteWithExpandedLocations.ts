// #region license
// Copyright 2026 Utah Departement of Transportation
// for WebUI - getRouteWithExpandedLocations.ts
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
import { useGetRequest } from '@/hooks/useGetRequest'
import { Route, RouteWithExpandedLocations } from '../types'

type UseDataOptions = {
  routeId: string
  includeLocationDetail: boolean
}

export const useGetRouteWithExpandedLocations = <
  T extends Route | RouteWithExpandedLocations = Route,
>({
  routeId,
  includeLocationDetail,
}: UseDataOptions) => {
  const route = `GetRouteView/${routeId}?includeLocationDetail=${includeLocationDetail}`
  return useGetRequest<T>({ route, enabled: false })
}
