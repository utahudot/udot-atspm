#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Repositories.AggregationRepositories/SignalTimingPlanEFRepository.cs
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

using Microsoft.Extensions.Logging;
using Utah.Udot.Atspm.Data;

namespace Utah.Udot.Atspm.Infrastructure.Repositories.AggregationRepositories
{
    ///<inheritdoc cref="ISignalTimingPlanRepository"/>
    public class SignalTimingPlanEFRepository(AggregationContext db, ILogger<SignalTimingPlanEFRepository> log)
        : LocationDataEFRepositoryBase<SignalTimingPlan>(db, log), ISignalTimingPlanRepository
    {
        /// <inheritdoc/>
        protected override ISpecification<SignalTimingPlan> CreateDateRangeSpecification(string locationIdentifier, DateTime start, DateTime end)
        {
            return new SignalTimingPlanSpecification(locationIdentifier, start, end);
        }

        /// <summary>
        /// Returns every day in the range on which a plan is in effect, not only the days plans start,
        /// because a plan can run past midnight and span several days.
        /// </summary>
        /// <inheritdoc cref="ILocationDataRepository{T}.GetDaysWithData(string, DateTime, DateTime)"/>
        public override IReadOnlyList<DateOnly> GetDaysWithData(string locationIdentifier, DateTime start, DateTime end)
        {
            var firstDay = DateOnly.FromDateTime(start);
            var lastDay = DateOnly.FromDateTime(end);

            return GetList()
                .FromSpecification(CreateDateRangeSpecification(locationIdentifier, start, end))
                .Select(x => new { x.Start, x.End })
                .AsEnumerable()
                .SelectMany(x => DaysInEffect(x.Start, x.End))
                .Where(d => d >= firstDay && d <= lastDay)
                .Distinct()
                .OrderBy(d => d)
                .ToList();
        }

        // The end is exclusive: a plan that ends at midnight does not run on the next day.
        private static IEnumerable<DateOnly> DaysInEffect(DateTime start, DateTime end)
        {
            var lastDay = DateOnly.FromDateTime(end.AddTicks(-1));
            for (var day = DateOnly.FromDateTime(start); day <= lastDay; day = day.AddDays(1))
            {
                yield return day;
            }
        }

        #region ISignalTimingPlanRepository

        #endregion
    }
}
