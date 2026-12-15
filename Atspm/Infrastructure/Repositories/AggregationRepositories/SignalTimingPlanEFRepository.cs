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

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Utah.Udot.Atspm.Data;

namespace Utah.Udot.Atspm.Infrastructure.Repositories.AggregationRepositories
{
    ///<inheritdoc cref="ISignalTimingPlanRepository"/>
    public class SignalTimingPlanEFRepository : ATSPMRepositoryEFBase<SignalTimingPlan>, ISignalTimingPlanRepository
    {
        ///<inheritdoc/>
        public SignalTimingPlanEFRepository(AggregationContext db, ILogger<SignalTimingPlanEFRepository> log) : base(db, log) { }

        #region ISignalTimingPlanRepository

        /// <inheritdoc/>
        public async Task<IReadOnlyList<SignalTimingPlan>> GetPlansInWindowAsync(string locationIdentifier, DateTime minStart, DateTime maxStart, CancellationToken cancellationToken = default)
        {
            var locationPlans = GetList().Where(w => w.LocationIdentifier == locationIdentifier);

            return await locationPlans
                .Where(w => w.Start >= minStart && w.Start < maxStart)
                .Concat(locationPlans.Where(w => w.Start < minStart).OrderByDescending(w => w.Start).Take(1))
                .Concat(locationPlans.Where(w => w.Start >= maxStart).OrderBy(w => w.Start).Take(1))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        #endregion
    }
}
