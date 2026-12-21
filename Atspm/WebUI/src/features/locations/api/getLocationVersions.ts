// #region license
// Copyright 2026 Utah Departement of Transportation
// for WebUI - getLocationVersions.ts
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
import { LocationVersionSummary } from '@/features/locations/types'
import { configRequest } from '@/lib/axios'
import { ExtractFnReturnType, QueryConfig } from '@/lib/react-query'
import { ApiResponse } from '@/types'
import { QueryFunctionContext, useQuery } from 'react-query'

export const fetchVersionData = async (
  locationId: string | null,
  signal?: AbortSignal
): Promise<LocationVersionSummary[]> => {
  if (!locationId) throw new Error('A location identifier is required.')

  const identifier = encodeURIComponent(locationId.replace(/'/g, "''"))
  const response = await configRequest<ApiResponse<LocationVersionSummary>>({
    url: `Location/GetAllVersionsOfLocation(identifier='${identifier}')?$select=id,locationIdentifier,start,note`,
    method: 'GET',
    signal,
  })

  return response.value
}

export const locationVersionQueryOptions = (locationId: string | null) => ({
  queryKey: ['versionData', locationId] as const,
  queryFn: ({ signal }: QueryFunctionContext) =>
    fetchVersionData(locationId, signal),
  staleTime: 5 * 60 * 1000,
})

type QueryFnType = typeof fetchVersionData

type useConfigOptions = {
  locationId: string | null
  config?: QueryConfig<QueryFnType>
}

export const useLocationVersions = ({
  locationId,
  config,
}: useConfigOptions) => {
  return useQuery<ExtractFnReturnType<QueryFnType>>({
    ...locationVersionQueryOptions(locationId),
    ...config,
    enabled: !!locationId && config?.enabled !== false,
  })
}
