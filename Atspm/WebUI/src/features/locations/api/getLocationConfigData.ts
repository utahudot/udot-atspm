// #region license
// Copyright 2026 Utah Departement of Transportation
// for WebUI - getLocationConfigData.ts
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
import { LocationReadDto } from '@/features/locations/types'
import { configRequest } from '@/lib/axios'
import { ExtractFnReturnType, QueryConfig } from '@/lib/react-query'
import { QueryFunctionContext, useQuery, useQueryClient } from 'react-query'
import { locationVersionQueryOptions } from './getLocationVersions'

const staleTime = 5 * 60 * 1000

export const fetchLocationConfiguration = async (
  locationId: string | number | null,
  signal?: AbortSignal
): Promise<LocationReadDto> => {
  if (!locationId) throw new Error('A location version is required.')

  return configRequest<LocationReadDto>({
    url: `Location/${locationId}/GetPublicLocation`,
    method: 'GET',
    signal,
  })
}

export const publicLocationQueryOptions = (locationId: string | number | null) => ({
  queryKey: ['publicLocation', String(locationId ?? '')] as const,
  queryFn: ({ signal }: QueryFunctionContext) =>
    fetchLocationConfiguration(locationId, signal),
  staleTime,
})

type QueryFnType = typeof fetchLocationConfiguration

type useConfigOptions = {
  locationId: string | number | null
  config?: QueryConfig<QueryFnType>
}

export const useLocationConfigData = ({
  locationId,
  config,
}: useConfigOptions) => {
  return useQuery<ExtractFnReturnType<QueryFnType>>({
    ...publicLocationQueryOptions(locationId),
    ...config,
    enabled: !!locationId && config?.enabled !== false,
  })
}

export const usePrefetchLocationConfiguration = (
  locationIdentifier: string | null | undefined,
  currentVersionId?: string | number
) => {
  const queryClient = useQueryClient()

  return useQuery({
    queryKey: [
      'prefetchLocationConfig',
      locationIdentifier,
      String(currentVersionId ?? ''),
    ],
    enabled: !!locationIdentifier,
    staleTime,
    useErrorBoundary: false,
    retry: false,
    queryFn: async ({ signal }) => {
      if (!locationIdentifier) return false

      // Start the version list and selected version together, before the panel opens.
      const [versions] = await Promise.all([
        queryClient.fetchQuery(locationVersionQueryOptions(locationIdentifier)),
        currentVersionId
          ? queryClient.prefetchQuery(publicLocationQueryOptions(currentVersionId))
          : Promise.resolve(),
      ])

      const recentVersions = [...versions]
        .sort((a, b) => Date.parse(b.start) - Date.parse(a.start) || b.id - a.id)
        .filter((version) => String(version.id) !== String(currentVersionId))
        .slice(0, currentVersionId ? 3 : 4)
      let nextVersion = 0

      // Warm recent versions with at most two requests; older versions load on demand.
      const prefetchNext = async () => {
        while (!signal?.aborted && nextVersion < recentVersions.length) {
          const version = recentVersions[nextVersion++]
          await queryClient.prefetchQuery(publicLocationQueryOptions(version.id))
        }
      }

      await Promise.all([prefetchNext(), prefetchNext()])
      return true
    },
  })
}
