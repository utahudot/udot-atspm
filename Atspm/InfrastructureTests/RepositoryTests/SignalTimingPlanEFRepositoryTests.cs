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

using Microsoft.Extensions.Logging.Abstractions;
using System;
using Utah.Udot.Atspm.Data;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Infrastructure.Repositories.AggregationRepositories;
using Utah.Udot.Atspm.InfrastructureTests.Fixtures;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.RepositoryTests
{
    public class SignalTimingPlanEFRepositoryTests : IClassFixture<EFContextFixture<AggregationContext>>
    {
        private readonly AggregationContext _context;
        private readonly SignalTimingPlanEFRepository _repo;

        public SignalTimingPlanEFRepositoryTests(EFContextFixture<AggregationContext> fixture)
        {
            _context = fixture.Context;
            _context.SignalTimingPlans.RemoveRange(_context.SignalTimingPlans);
            _context.SaveChanges();

            _repo = new SignalTimingPlanEFRepository(_context, NullLogger<SignalTimingPlanEFRepository>.Instance);
        }

        private void AddPlan(string location, short planNumber, DateTime start, DateTime end)
        {
            _context.SignalTimingPlans.Add(new SignalTimingPlan { LocationIdentifier = location, PlanNumber = planNumber, Start = start, End = end });
            _context.SaveChanges();
            _context.ChangeTracker.Clear();
        }

        [Fact]
        [Trait(nameof(SignalTimingPlanEFRepository), nameof(SignalTimingPlanEFRepository.GetDaysWithData))]
        public void GetDaysWithData_IncludesEveryDayAPlanRuns()
        {
            AddPlan("L1", 0, new DateTime(2026, 4, 1, 23, 45, 0), new DateTime(2026, 4, 4, 17, 42, 0));

            var days = _repo.GetDaysWithData("L1", new DateTime(2026, 4, 1), new DateTime(2026, 4, 30, 23, 59, 59));

            Assert.Equal(
                [new DateOnly(2026, 4, 1), new DateOnly(2026, 4, 2), new DateOnly(2026, 4, 3), new DateOnly(2026, 4, 4)],
                days);
        }

        [Fact]
        [Trait(nameof(SignalTimingPlanEFRepository), nameof(SignalTimingPlanEFRepository.GetDaysWithData))]
        public void GetDaysWithData_ExcludesTheDayAPlanEndsAtMidnight()
        {
            AddPlan("L1", 1, new DateTime(2026, 4, 1, 6, 0, 0), new DateTime(2026, 4, 2));

            var days = _repo.GetDaysWithData("L1", new DateTime(2026, 4, 1), new DateTime(2026, 4, 30, 23, 59, 59));

            Assert.Equal([new DateOnly(2026, 4, 1)], days);
        }

        [Fact]
        [Trait(nameof(SignalTimingPlanEFRepository), nameof(SignalTimingPlanEFRepository.GetDaysWithData))]
        public void GetDaysWithData_OnlyReturnsDaysInsideTheRange()
        {
            AddPlan("L1", 254, new DateTime(2026, 3, 30, 22, 0, 0), new DateTime(2026, 4, 2, 6, 0, 0));
            AddPlan("L2", 1, new DateTime(2026, 4, 1, 6, 0, 0), new DateTime(2026, 4, 1, 9, 0, 0));

            var days = _repo.GetDaysWithData("L1", new DateTime(2026, 4, 1), new DateTime(2026, 4, 30, 23, 59, 59));

            Assert.Equal([new DateOnly(2026, 4, 1), new DateOnly(2026, 4, 2)], days);
        }
    }
}
