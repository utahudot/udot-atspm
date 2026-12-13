#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.RepositoryTests/IDetectorRepositoryTests.cs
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

using AutoFixture;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Data;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Infrastructure.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.InfrastructureTests.Fixtures;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Xunit;
using Xunit.Abstractions;

namespace Utah.Udot.Atspm.InfrastructureTests.RepositoryTests
{
    public class DetectorReassignmentTests
    {
        [Fact]
        public async Task MoveIsLimitedToTheExpectedSourceAndLocationAndPreservesTheDetector()
        {
            await using var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<ConfigContext>().UseSqlite(connection).Options;
            await using var context = new ConfigContext(options);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE Approaches (Id INTEGER PRIMARY KEY, LocationId INTEGER NOT NULL);
                CREATE TABLE Detectors (Id INTEGER PRIMARY KEY, ApproachId INTEGER NOT NULL, DetectorChannel INTEGER NOT NULL, Modified TEXT, ModifiedBy TEXT);
                INSERT INTO Approaches VALUES (1, 100), (2, 100), (3, 101), (4, 100);
                INSERT INTO Detectors (Id, ApproachId, DetectorChannel) VALUES (10, 1, 338), (11, 4, 338);
                """);
            var repository = new DetectorEFRepository(context, NullLogger<DetectorEFRepository>.Instance);

            Assert.False(await repository.ReassignAsync(10, 1, 3, "Reviewer", CancellationToken.None));
            Assert.False(await repository.ReassignAsync(10, 1, 4, "Reviewer", CancellationToken.None));
            Assert.True(await repository.ReassignAsync(10, 1, 2, "Reviewer", CancellationToken.None));
            Assert.False(await repository.ReassignAsync(10, 1, 4, "Reviewer", CancellationToken.None));
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT DetectorChannel FROM Detectors WHERE Id = 10 AND ApproachId = 2 AND ModifiedBy = 'Reviewer' AND Modified IS NOT NULL";
            Assert.Equal(338L, await command.ExecuteScalarAsync());
        }
    }

    //[TestCaseOrderer("InfrastructureTests.Orderers.TraitValueTestCaseOrderer", "InfrastructureTests")]
    public class IDetectorRepositoryTests : RepositoryTestBase<Detector, IDetectorRepository, ConfigContext, int>
    {
        private const int ItemCount = 1;

        private List<Detector> _list = new List<Detector>();

        public IDetectorRepositoryTests(EFContextFixture<ConfigContext> dbFixture, ITestOutputHelper output) : base(dbFixture, output) { }

        protected override async void SeedTestData()
        {
            if (_repo.GetList().Count() < ItemCount)
            {
                var s = ModelFixture.Create<Location>();

                var a = ModelFixture.Create<Approach>();
                a.Location = s;

                for (int x = 1; x <= ItemCount; x++)
                {
                    var d = ModelFixture.Create<Detector>();
                    d.Approach = a;

                    await _repo.AddAsync(d);
                }
            }

            _list = _repo.GetList().ToList();

            foreach (var s in _list)
            {
                _output.WriteLine($"Seed Data: {s.Id} - {s.Approach} - {s.DetectionHardware} - {s.LaneType} - {s.MovementType}");
            }
        }

        #region IDetectorRepository

        #endregion

        #region IDetectorRepositoryExtensions

        [Fact(Skip = "Not Complete")]
        public void IDetectorRepositoryGetMostRecentDetectorByDetectorID()
        {
            Assert.False(true);
        }

        #endregion
    }
}
