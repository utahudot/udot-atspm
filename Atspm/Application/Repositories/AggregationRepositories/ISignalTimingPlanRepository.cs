#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Repositories.AggregationRepositories/ISignalTimingPlanRepository.cs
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

using Utah.Udot.NetStandardToolkit.Services;

namespace Utah.Udot.Atspm.Repositories.AggregationRepositories
{
    /// <summary>
    /// Signal timing plan repository
    /// </summary>
    public interface ISignalTimingPlanRepository : IAsyncRepository<SignalTimingPlan>
    {
        /// <summary>
        /// Retrieves all signal timing plans for a location within the specified start-time window,
        /// including the immediately preceding and immediately following boundary plans.
        /// </summary>
        /// <param name="locationIdentifier">The location identifier to query.</param>
        /// <param name="minStart">The inclusive lower bound of the start-time window.</param>
        /// <param name="maxStart">The exclusive upper bound of the start-time window.</param>
        /// <param name="cancellationToken">Token to cancel the asynchronous operation.</param>
        /// <returns>The matching signal timing plans including surrounding boundary plans.</returns>
        Task<IReadOnlyList<SignalTimingPlan>> GetPlansInWindowAsync(string locationIdentifier, DateTime minStart, DateTime maxStart, CancellationToken cancellationToken = default);
    }

}
