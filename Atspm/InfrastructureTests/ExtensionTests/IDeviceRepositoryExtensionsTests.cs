#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ExtensionTests/IDeviceRepositoryExtensionsTests.cs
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

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Data;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Infrastructure.Configuration;
using Utah.Udot.Atspm.Infrastructure.Extensions;
using Utah.Udot.Atspm.Infrastructure.Repositories.ConfigurationRepositories;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ExtensionTests
{
    /// <summary>
    /// SQLite in-memory tests for <see cref="IDeviceRepositoryExtensions.GetDevicesForLogging"/>.
    /// </summary>
    [Trait("Category", "Integration")]
    [Trait("Feature", "EventLogUtility")]
    public class IDeviceRepositoryExtensionsTests
    {
        private static async Task<(SqliteConnection Connection, ConfigContext Context, DeviceEFRepository Repo)> CreateSeededRepositoryAsync()
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();

            var options = new DbContextOptionsBuilder<ConfigContext>()
                .UseSqlite(connection)
                .Options;

            var context = new ConfigContext(options);
            await context.Database.EnsureCreatedAsync();

            var region1 = new Region { Description = "Region 1" };
            var region2 = new Region { Description = "Region 2" };
            var jurisdiction1 = new Jurisdiction { Name = "UDOT" };
            var area1 = new Area { Name = "Salt Lake" };
            var locTypeSignal = new LocationType { Name = "Signal" };
            var locTypeRamp = new LocationType { Name = "Ramp" };
            var product = new Product { Manufacturer = "Econolite", Model = "Cobalt" };

            var ftpConfig = new DeviceConfiguration
            {
                Description = "FTP Config",
                Protocol = TransportProtocols.Ftp,
                Port = 21,
                Product = product,
                Query = [".dat"],
                Decoders = ["AscToIndianaDecoder"]
            };

            var sftpConfig = new DeviceConfiguration
            {
                Description = "SFTP Config",
                Protocol = TransportProtocols.Sftp,
                Port = 22,
                Product = product,
                Query = [".datZ"],
                Decoders = ["AscToIndianaDecoder"]
            };

            var loc1 = new Location
            {
                LocationIdentifier = "7115",
                PrimaryName = "Main",
                SecondaryName = "100 S",
                Latitude = 40.76,
                Longitude = -111.89,
                Start = new DateTime(2025, 1, 1),
                Region = region1,
                Jurisdiction = jurisdiction1,
                LocationType = locTypeSignal,
                Areas = [area1]
            };

            var loc2 = new Location
            {
                LocationIdentifier = "7200",
                PrimaryName = "State",
                SecondaryName = "200 S",
                Latitude = 40.75,
                Longitude = -111.88,
                Start = new DateTime(2025, 1, 1),
                Region = region2,
                Jurisdiction = jurisdiction1,
                LocationType = locTypeRamp
            };

            context.Devices.AddRange(
                new Device
                {
                    DeviceIdentifier = "D-FTP-1",
                    Ipaddress = "10.0.0.1",
                    LoggingEnabled = true,
                    DeviceStatus = DeviceStatus.Active,
                    DeviceType = DeviceTypes.SignalController,
                    Location = loc1,
                    DeviceConfiguration = ftpConfig
                },
                new Device
                {
                    DeviceIdentifier = "D-SFTP-2",
                    Ipaddress = "10.0.0.2",
                    LoggingEnabled = true,
                    DeviceStatus = DeviceStatus.Active,
                    DeviceType = DeviceTypes.RampController,
                    Location = loc2,
                    DeviceConfiguration = sftpConfig
                },
                new Device
                {
                    DeviceIdentifier = "D-DISABLED",
                    Ipaddress = "10.0.0.3",
                    LoggingEnabled = false,
                    DeviceStatus = DeviceStatus.Inactive,
                    DeviceType = DeviceTypes.SignalController,
                    Location = loc1,
                    DeviceConfiguration = ftpConfig
                });

            await context.SaveChangesAsync();

            var repo = new DeviceEFRepository(context, new Mock<ILogger<DeviceEFRepository>>().Object);
            return (connection, context, repo);
        }

        [Fact]
        public async Task GetDevicesForLogging_FiltersByProtocolLocationTypeAreaAndExclusionsInSql()
        {
            var (connection, context, repo) = await CreateSeededRepositoryAsync();
            await using var _ = connection;
            await using var __ = context;

            var allEnabled = await repo.GetDevicesForLogging(new DeviceEventLoggingQueryOptions()).ToListAsync();
            Assert.Equal(2, allEnabled.Count);

            var byLocationType = await repo.GetDevicesForLogging(new DeviceEventLoggingQueryOptions
            {
                IncludedLocationTypes = ["Signal"],
                IncludedAreas = ["Salt Lake"],
                IncludedRegions = ["Region 1"],
                IncludedJurisdictions = ["UDOT"],
                TransportProtocol = TransportProtocols.Ftp
            }).ToListAsync();

            var single = Assert.Single(byLocationType);
            Assert.Equal("D-FTP-1", single.DeviceIdentifier);

            var excluded = await repo.GetDevicesForLogging(new DeviceEventLoggingQueryOptions
            {
                ExcludedLocations = ["7115"]
            }).ToListAsync();

            var remaining = Assert.Single(excluded);
            Assert.Equal("D-SFTP-2", remaining.DeviceIdentifier);
        }

        [Fact]
        public async Task GetDevicesForLogging_FiltersByNullOptionsDeviceIdConfigIdDeviceTypeAndStatus()
        {
            var (connection, context, repo) = await CreateSeededRepositoryAsync();
            await using var _ = connection;
            await using var __ = context;

            var nullOptions = await repo.GetDevicesForLogging(null).ToListAsync();
            Assert.Equal(2, nullOptions.Count);

            var byDeviceId = await repo.GetDevicesForLogging(new DeviceEventLoggingQueryOptions
            {
                IncludedDevices = ["D-SFTP-2"],
                DeviceType = DeviceTypes.RampController,
                DeviceStatus = DeviceStatus.Active,
                IncludedLocations = ["7200"]
            }).ToListAsync();

            var single = Assert.Single(byDeviceId);
            Assert.Equal("D-SFTP-2", single.DeviceIdentifier);

            var configId = single.DeviceConfigurationId.Value;
            var byConfig = await repo.GetDevicesForLogging(new DeviceEventLoggingQueryOptions
            {
                IncludeConfigurations = [configId]
            }).ToListAsync();

            Assert.Single(byConfig);
            Assert.Equal(configId, byConfig[0].DeviceConfigurationId);
        }
    }
}
