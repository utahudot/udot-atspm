#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Extensions/IDeviceRepositoryExtensions.cs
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
#endregion

using Microsoft.EntityFrameworkCore;
using Utah.Udot.Atspm.Data.Enums;

namespace Utah.Udot.Atspm.Infrastructure.Extensions
{
    /// <summary>
    /// Extensions for <see cref="IDeviceRepository"/>
    /// </summary>
    public static class IDeviceRepositoryExtensions
    {
        /// <summary>
        /// <see cref="Device"/> query builder for the EventLogUtility.
        /// </summary>
        /// <param name="repo"></param>
        /// <param name="queryOptions"></param>
        /// <returns></returns>
        public static IAsyncEnumerable<Device> GetDevicesForLogging(this IDeviceRepository repo, DeviceEventLoggingQueryOptions queryOptions)
        {
            var query = repo.GetList()
                .AsNoTracking()
                .AsSplitQuery()
                .Where(w => w.LoggingEnabled);

            if (queryOptions != null)
            {
                if (queryOptions.DeviceType != DeviceTypes.Unknown)
                {
                    query = query.Where(w => w.DeviceType == queryOptions.DeviceType);
                }

                if (queryOptions.DeviceStatus != DeviceStatus.Unknown)
                {
                    query = query.Where(w => w.DeviceStatus == queryOptions.DeviceStatus);
                }

                if (queryOptions.TransportProtocol != TransportProtocols.Unknown)
                {
                    query = query.Where(w => w.DeviceConfiguration.Protocol == queryOptions.TransportProtocol);
                }

                var includedDevices = queryOptions.IncludedDevices?.ToList();
                if (includedDevices?.Count > 0)
                {
                    query = query.Where(w => includedDevices.Contains(w.DeviceIdentifier));
                }

                var includeConfigurations = queryOptions.IncludeConfigurations?.ToList();
                if (includeConfigurations?.Count > 0)
                {
                    query = query.Where(w => w.DeviceConfigurationId.HasValue && includeConfigurations.Contains(w.DeviceConfigurationId.Value));
                }

                var includedLocations = queryOptions.IncludedLocations?.ToList();
                if (includedLocations?.Count > 0)
                {
                    query = query.Where(w => includedLocations.Contains(w.Location.LocationIdentifier));
                }

                var excludedLocations = queryOptions.ExcludedLocations?.ToList();
                if (excludedLocations?.Count > 0)
                {
                    query = query.Where(w => !excludedLocations.Contains(w.Location.LocationIdentifier));
                }

                var includedAreas = queryOptions.IncludedAreas?.ToList();
                if (includedAreas?.Count > 0)
                {
                    query = query.Where(w => w.Location.Areas.Any(a => includedAreas.Contains(a.Name)));
                }

                var includedRegions = queryOptions.IncludedRegions?.ToList();
                if (includedRegions?.Count > 0)
                {
                    query = query.Where(w => includedRegions.Contains(w.Location.Region.Description));
                }

                var includedJurisdictions = queryOptions.IncludedJurisdictions?.ToList();
                if (includedJurisdictions?.Count > 0)
                {
                    query = query.Where(w => includedJurisdictions.Contains(w.Location.Jurisdiction.Name));
                }

                var includedLocationTypes = queryOptions.IncludedLocationTypes?.ToList();
                if (includedLocationTypes?.Count > 0)
                {
                    query = query.Where(w => includedLocationTypes.Contains(w.Location.LocationType.Name));
                }
            }

            return query is IAsyncEnumerable<Device> asyncQuery
                ? asyncQuery
                : query.ToAsyncEnumerable();
        }

        /// <summary>
        /// Updates the <see cref="Device.LocationId"/> to new location version
        /// </summary>
        /// <param name="repo"></param>
        /// <param name="deviceIds"></param>
        /// <param name="locationId"></param>
        public static void UpdateDevicesForNewVersion(this IDeviceRepository repo, List<int> deviceIds, int locationId)
        {
            var devices = repo.GetList().Where(w => deviceIds.Contains(w.Id)).ToList();
            foreach (var device in devices)
            {
                device.LocationId = locationId;
                repo.Update(device);
            }
        }
    }
}
