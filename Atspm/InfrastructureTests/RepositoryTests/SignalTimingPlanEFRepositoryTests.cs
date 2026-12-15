#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.RepositoryTests/SignalTimingPlanEFRepositoryTests.cs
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
using System.Linq;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Data;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Infrastructure.Repositories.AggregationRepositories;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.RepositoryTests
{
    /// <summary>
    /// SQLite in-memory tests for <see cref="SignalTimingPlanEFRepository"/>.
    /// </summary>
    [Trait("Category", "Integration")]
    [Trait("Feature", "SignalTimingPlans")]
    public class SignalTimingPlanEFRepositoryTests
    {
        [Fact]
        public async Task GetPlansInWindowAsync_ReturnsWindowAndImmediateBoundaryPlansForLocationOnly()
        {
            await using var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();

            var options = new DbContextOptionsBuilder<AggregationContext>()
                .UseSqlite(connection)
                .Options;

            await using var context = new AggregationContext(options);
            await context.Database.EnsureCreatedAsync();

            var t0 = new DateTime(2026, 12, 7, 8, 0, 0);
            context.SignalTimingPlans.AddRange(
                new SignalTimingPlan { LocationIdentifier = "7115", PlanNumber = 1, Start = t0.AddHours(-4), End = t0.AddHours(-2) },
                new SignalTimingPlan { LocationIdentifier = "7115", PlanNumber = 2, Start = t0.AddHours(-2), End = t0 },
                new SignalTimingPlan { LocationIdentifier = "7115", PlanNumber = 3, Start = t0.AddHours(1), End = t0.AddHours(3) },
                new SignalTimingPlan { LocationIdentifier = "7115", PlanNumber = 4, Start = t0.AddHours(5), End = t0.AddHours(7) },
                new SignalTimingPlan { LocationIdentifier = "7115", PlanNumber = 5, Start = t0.AddHours(8), End = t0.AddHours(9) },
                new SignalTimingPlan { LocationIdentifier = "9999", PlanNumber = 9, Start = t0.AddHours(1), End = t0.AddHours(2) });
            await context.SaveChangesAsync();

            var repo = new SignalTimingPlanEFRepository(context, new Mock<ILogger<SignalTimingPlanEFRepository>>().Object);

            var results = (await repo.GetPlansInWindowAsync("7115", t0, t0.AddHours(4)))
                .OrderBy(p => p.Start)
                .ToList();

            Assert.Equal([2, 3, 4], results.Select(p => (int)p.PlanNumber).ToArray());
            Assert.All(results, p => Assert.Equal("7115", p.LocationIdentifier));
        }

        [Fact]
        public async Task GetPlansInWindowAsync_EmptyTableOrNoMatchingLocation_ReturnsEmpty()
        {
            await using var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();

            var options = new DbContextOptionsBuilder<AggregationContext>()
                .UseSqlite(connection)
                .Options;

            await using var context = new AggregationContext(options);
            await context.Database.EnsureCreatedAsync();

            var repo = new SignalTimingPlanEFRepository(context, new Mock<ILogger<SignalTimingPlanEFRepository>>().Object);
            var t0 = new DateTime(2026, 12, 7, 8, 0, 0);

            var results = await repo.GetPlansInWindowAsync("0000", t0, t0.AddHours(4));

            Assert.Empty(results);
        }
    }
}
