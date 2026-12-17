#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.WorkflowSteps/SaveSignalTimingPlansStep.cs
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

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Tasks.Dataflow;

namespace Utah.Udot.Atspm.Infrastructure.WorkflowSteps
{
    using Utah.Udot.Atspm.Toolkit.Workflows;

    /// <summary>
    /// A workflow step responsible for atomically merging, reconciling, and persisting signal timing plans per location in the repository.
    /// </summary>
    public class SaveSignalTimingPlansStep(
        IServiceScopeFactory services,
        ExecutionDataflowBlockOptions dataflowBlockOptions = default,
        bool enablePerItemTracing = false)
        : TransformManyProcessStepBaseAsync<IEnumerable<SignalTimingPlan>, SignalTimingPlan>(dataflowBlockOptions, enablePerItemTracing)
    {
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> _locationLocks = new();
        private readonly IServiceScopeFactory _services = services;

        /// <inheritdoc/>
        protected override async IAsyncEnumerable<SignalTimingPlan> ProcessAsync(IEnumerable<SignalTimingPlan> input, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var groups = input.GroupBy(p => p.LocationIdentifier).ToList();
            if (groups.Count == 0) yield break;

            foreach (var group in groups)
            {
                var locationId = group.Key ?? string.Empty;
                var locationLock = _locationLocks.GetOrAdd(locationId, _ => new SemaphoreSlim(1, 1));

                List<SignalTimingPlan> savedPlans;

                await locationLock.WaitAsync(cancellationToken);
                try
                {
                    await using var scope = _services.CreateAsyncScope();
                    var repo = scope.ServiceProvider.GetRequiredService<ISignalTimingPlanRepository>();
                    var options = scope.ServiceProvider.GetService<IOptions<DeviceEventLoggingConfiguration>>();
                    var planOffset = options?.Value.SignalTimingPlanOffsetHours ?? 12;

                    var minStart = group.Min(p => p.Start).AddHours(-planOffset);
                    var maxStart = group.Max(p => p.Start).AddHours(planOffset);

                    var existingFromRepo = await repo.GetPlansInWindowAsync(group.Key, minStart, maxStart, cancellationToken);
                    List<SignalTimingPlan> existingAll;

                    if (existingFromRepo != null)
                    {
                        existingAll = existingFromRepo.ToList();
                    }
                    else
                    {
                        var queryable = repo.GetList();
                        if (queryable != null)
                        {
                            var locationPlans = queryable.Where(w => w.LocationIdentifier == group.Key);

                            existingAll = locationPlans
                                .Where(w => w.Start >= minStart && w.Start < maxStart)
                                .Concat(locationPlans.Where(w => w.Start < minStart).OrderByDescending(w => w.Start).Take(1))
                                .Concat(locationPlans.Where(w => w.Start >= maxStart).OrderBy(w => w.Start).Take(1))
                                .ToList();
                        }
                        else
                        {
                            existingAll = [];
                        }
                    }

                    var existingLookup = existingAll
                        .GroupBy(p => (p.LocationIdentifier, p.PlanNumber, p.Start))
                        .ToDictionary(g => g.Key, g => g.First());

                    var combined = existingAll
                        .Concat(group)
                        .GroupBy(p => (p.LocationIdentifier, p.PlanNumber, p.Start))
                        .Select(g => new SignalTimingPlan
                        {
                            LocationIdentifier = g.Key.LocationIdentifier,
                            PlanNumber = g.Key.PlanNumber,
                            Start = g.Key.Start,
                            End = g.Max(x => x.End)
                        })
                        .OrderBy(p => p.Start)
                        .ToList();

                    savedPlans = combined.Zip(combined.Skip(1).Append(null), (current, next) =>
                    {
                        if (next != null)
                        {
                            current.End = next.Start;
                        }
                        return current;
                    }).ToList();

                    foreach (var plan in savedPlans)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        var key = (plan.LocationIdentifier, plan.PlanNumber, plan.Start);

                        if (existingLookup.TryGetValue(key, out var existing))
                        {
                            if (existing.End != plan.End)
                            {
                                existing.End = plan.End;
                                await repo.UpdateAsync(existing);
                            }
                        }
                        else
                        {
                            var lookedUp = await repo.LookupAsync(plan);

                            if (lookedUp != null)
                            {
                                if (lookedUp.End != plan.End)
                                {
                                    lookedUp.End = plan.End;
                                    await repo.UpdateAsync(lookedUp);
                                }
                            }
                            else
                            {
                                await repo.AddAsync(plan);
                            }
                        }
                    }
                }
                finally
                {
                    locationLock.Release();
                }

                foreach (var plan in savedPlans)
                {
                    yield return plan;
                }
            }
        }
    }
}
