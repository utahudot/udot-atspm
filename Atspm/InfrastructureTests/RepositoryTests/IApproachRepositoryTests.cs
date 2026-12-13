#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.RepositoryTests/IApproachRepositoryTests.cs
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
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Data;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Infrastructure.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.InfrastructureTests.Fixtures;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Xunit.Abstractions;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.RepositoryTests
{
    public class PermissiveDetectorTransferTests
    {
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task MovesSavedDetectorsAndSetsDestinationPermissivePhaseTogether(bool deleteInactive)
        {
            await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
            await connection.OpenAsync();
            await using var context = new ConfigContext(new DbContextOptionsBuilder<ConfigContext>().UseSqlite(connection).Options);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE Approaches (
                    Id INTEGER PRIMARY KEY, LocationId INTEGER, ProtectedPhaseNumber INTEGER, DirectionTypeId INTEGER,
                    IsProtectedPhaseOverlap INTEGER, PermissivePhaseNumber INTEGER,
                    IsPermissivePhaseOverlap INTEGER, Modified TEXT, ModifiedBy TEXT
                );
                CREATE TABLE Detectors (
                    Id INTEGER PRIMARY KEY, ApproachId INTEGER REFERENCES Approaches(Id) ON DELETE CASCADE,
                    DetectorChannel INTEGER, MovementType INTEGER,
                    DateDisabled TEXT, Modified TEXT, ModifiedBy TEXT
                );
                INSERT INTO Approaches VALUES
                    (1, 100, 1, 2, 0, NULL, 0, NULL, NULL),
                    (2, 100, 6, 2, 0, NULL, 0, NULL, NULL),
                    (3, 100, 8, 4, 0, NULL, 0, NULL, NULL),
                    (4, 100, 2, 1, 0, 4, 0, NULL, NULL),
                    (5, 101, 6, 2, 0, NULL, 0, NULL, NULL),
                    (6, 100, 4, 3, 0, NULL, 0, NULL, NULL);
                INSERT INTO Detectors (Id, ApproachId, DetectorChannel, MovementType) VALUES
                    (10, 1, 338, 3), (11, 1, 38, 3), (12, 2, 33, 1),
                    (13, 3, 338, 1), (14, 4, 1, 1), (15, 5, 34, 1), (16, 6, 17, 1);
                """);
            var repository = new ApproachEFRepository(context, NullLogger<ApproachEFRepository>.Instance);
            var ids = new[] { 10, 11 };
            var movingIds = deleteInactive ? new[] { 10 } : ids;
            var deletingIds = deleteInactive ? new[] { 11 } : Array.Empty<int>();
            var token = CancellationToken.None;
            Assert.False(await repository.TransferPermissiveDetectorsAsync(1, 1, 3, 8, 4, ids, "Reviewer", token));
            Assert.False(await repository.TransferPermissiveDetectorsAsync(1, 1, 4, 2, 6, ids, "Reviewer", token));
            Assert.False(await repository.TransferPermissiveDetectorsAsync(1, 1, 5, 6, 2, ids, "Reviewer", token));
            Assert.False(await repository.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 8, ids, "Reviewer", token));
            Assert.False(await repository.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, new[] { 10 }, "Reviewer", token));
            Assert.False(await repository.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, ids, "Reviewer", token, new[] { 11 }));
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TRIGGER SkipOneMove BEFORE UPDATE OF ApproachId ON Detectors WHEN OLD.Id = 10
                BEGIN SELECT RAISE(IGNORE); END;
                """);
            Assert.False(await repository.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, movingIds, "Reviewer", token, deletingIds));
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT count(*) FROM Detectors WHERE Id IN (10,11) AND ApproachId = 1";
            Assert.Equal(2L, await command.ExecuteScalarAsync());
            command.CommandText = "SELECT PermissivePhaseNumber FROM Approaches WHERE Id = 2";
            Assert.Equal(System.DBNull.Value, await command.ExecuteScalarAsync());
            await context.Database.ExecuteSqlRawAsync("DROP TRIGGER SkipOneMove");

            await context.Database.ExecuteSqlRawAsync("""
                CREATE TRIGGER KeepSource BEFORE DELETE ON Approaches WHEN OLD.Id = 1
                BEGIN SELECT RAISE(IGNORE); END;
                """);
            Assert.False(await repository.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, movingIds, "Reviewer", token, deletingIds));
            command.CommandText = "SELECT count(*) FROM Detectors WHERE Id IN (10,11) AND ApproachId = 1";
            Assert.Equal(2L, await command.ExecuteScalarAsync());
            command.CommandText = "SELECT PermissivePhaseNumber FROM Approaches WHERE Id = 2";
            Assert.Equal(System.DBNull.Value, await command.ExecuteScalarAsync());
            await context.Database.ExecuteSqlRawAsync("DROP TRIGGER KeepSource");

            Assert.True(await repository.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, movingIds, "Reviewer", token, deletingIds));
            Assert.False(await repository.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, ids, "Reviewer", token));

            command.CommandText = "SELECT count(*) FROM Detectors WHERE Id IN (10,11) AND ApproachId = 2 AND MovementType = 3";
            Assert.Equal((long)movingIds.Length, await command.ExecuteScalarAsync());
            command.CommandText = "SELECT count(*) FROM Detectors WHERE Id = 11";
            Assert.Equal(deleteInactive ? 0L : 1L, await command.ExecuteScalarAsync());
            command.CommandText = "SELECT PermissivePhaseNumber FROM Approaches WHERE Id = 2 AND ProtectedPhaseNumber = 6";
            Assert.Equal(2L, await command.ExecuteScalarAsync());
            command.CommandText = "SELECT count(*) FROM Approaches WHERE Id = 1";
            Assert.Equal(0L, await command.ExecuteScalarAsync());
            command.CommandText = "SELECT count(*) FROM Approaches WHERE Id IN (3,5) AND PermissivePhaseNumber IS NULL";
            Assert.Equal(2L, await command.ExecuteScalarAsync());
        }
    }

    //[TestCaseOrderer("InfrastructureTests.Orderers.TraitValueTestCaseOrderer", "InfrastructureTests")]
    public class IApproachRepositoryTests : RepositoryTestBase<Approach, IApproachRepository, ConfigContext, int>
    {
        private List<Approach> _list = new List<Approach>();

        public IApproachRepositoryTests(EFContextFixture<ConfigContext> dbFixture, ITestOutputHelper output) : base(dbFixture, output) { }

        protected override async void SeedTestData()
        {
            if (_repo.GetList().Count() < 1)
            {
                for (int x = 1; x <= Enum.GetValues(typeof(DirectionTypes)).Length - 1; x++)
                {
                    var s = ModelFixture.Create<Location>();
                    s.Id = x + 1000;

                    var f = ModelFixture.Create<Approach>();
                    f.LocationId = s.Id;
                    f.Location = s;

                    await _repo.AddAsync(f);
                }
            }

            _list = _repo.GetList().ToList();

            foreach (var s in _list)
            {
                _output.WriteLine($"Seed Data: {s.Id} - {s.LocationId} - {s.Description} - {s.DirectionTypeId}");
            }
        }

        #region IApproachRepository

        #endregion

        #region IApproachRepositoryExtensions

        //[Fact]
        //public void IApproachRepositoryGetApproachesByIds()
        //{
        //    var result = _repo.GetApproachesByIds(_list.Select(i => i.Id));

        //    foreach (var r in result)
        //    {
        //        _output.WriteLine($"result: {r.Id} - {r.LocationId} - {r.Id} - {r.DirectionTypeId}");
        //    }

        //    //compare to initial collection
        //    Assert.Equal(_list, result);
        //}

        #endregion
    }
}
