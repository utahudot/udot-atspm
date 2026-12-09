#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Business.Common/PlanService.cs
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

using Utah.Udot.Atspm.Business.ApproachSpeed;
using Utah.Udot.Atspm.Business.SplitFail;
using Utah.Udot.Atspm.Business.TransitSignalPriority;
using Utah.Udot.Atspm.Business.YellowRedActivations;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Extensions;
using Utah.Udot.Atspm.Repositories.AggregationRepositories;

namespace Utah.Udot.Atspm.Business.Common
{
    public class PlanService
    {
        private const string UnknownPlanNumber = "0";
        private readonly ISignalTimingPlanRepository signalTimingPlanRepository;

        public PlanService()
        {
        }

        public PlanService(ISignalTimingPlanRepository signalTimingPlanRepository)
        {
            this.signalTimingPlanRepository = signalTimingPlanRepository;
        }

        public async Task<IReadOnlyList<Plan>> GetPlansAsync(
            string locationIdentifier,
            DateTime start,
            DateTime end,
            CancellationToken cancellationToken = default)
        {
            var plans = await GetSignalTimingPlansAsync(locationIdentifier, start, end, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            return GetPlans(locationIdentifier, start, end, plans);
        }

        public async Task<IReadOnlyList<Plan>> GetPlansAsync(
            string locationIdentifier,
            DateTime start,
            DateTime end,
            IReadOnlyList<IndianaEvent> fallbackControllerEvents,
            CancellationToken cancellationToken = default)
        {
            if (fallbackControllerEvents == null)
                throw new ArgumentNullException(nameof(fallbackControllerEvents));

            var plans = await GetSignalTimingPlansAsync(locationIdentifier, start, end, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            var fallbackPlanEvents = GetFallbackPlanEvents(locationIdentifier, fallbackControllerEvents);

            if (ShouldUseFallbackForStaleOpenEndedPlan(plans, locationIdentifier, start, end, fallbackPlanEvents))
                return GetFallbackPlans(start, end, locationIdentifier, fallbackPlanEvents);

            if (plans.Any())
            {
                var tablePlans = GetPlans(locationIdentifier, start, end, plans);
                if (tablePlans.All(p => p.PlanNumber != UnknownPlanNumber))
                    return tablePlans;

                // A partially populated timing-plan table must not hide known controller patterns.
                // Keep its known windows and use controller events only to fill unknown windows.
                var eventPlans = GetFallbackPlans(start, end, locationIdentifier, fallbackPlanEvents);
                var combinedPlans = new List<Plan>();
                foreach (var tablePlan in tablePlans)
                {
                    if (tablePlan.PlanNumber != UnknownPlanNumber)
                    {
                        AddPlanWindow(combinedPlans, tablePlan.PlanNumber, tablePlan.Start, tablePlan.End);
                        continue;
                    }

                    foreach (var eventPlan in eventPlans.Where(p => p.Start < tablePlan.End && p.End > tablePlan.Start))
                    {
                        var planStart = eventPlan.Start > tablePlan.Start ? eventPlan.Start : tablePlan.Start;
                        var planEnd = eventPlan.End < tablePlan.End ? eventPlan.End : tablePlan.End;
                        AddPlanWindow(combinedPlans, eventPlan.PlanNumber, planStart, planEnd);
                    }
                }

                return combinedPlans;
            }

            return GetFallbackPlans(start, end, locationIdentifier, fallbackPlanEvents);
        }

        private IReadOnlyList<Plan> GetFallbackPlans(
            DateTime start,
            DateTime end,
            string locationIdentifier,
            IReadOnlyList<IndianaEvent> fallbackPlanEvents)
        {
            var eventPlans = GetBasicPlans(start, end, locationIdentifier, fallbackPlanEvents);

            return GetPlans(start, end, eventPlans);
        }

        private static IReadOnlyList<IndianaEvent> GetFallbackPlanEvents(
            string locationIdentifier,
            IReadOnlyList<IndianaEvent> fallbackControllerEvents)
        {
            return fallbackControllerEvents
                .Where(e => e != null
                    && e.LocationIdentifier == locationIdentifier
                    && e.EventCode == (short)IndianaEnumerations.CoordPatternChange)
                .Select(e => new IndianaEvent
                {
                    LocationIdentifier = e.LocationIdentifier,
                    EventCode = e.EventCode,
                    EventParam = e.EventParam,
                    Timestamp = e.Timestamp
                })
                .OrderBy(e => e.Timestamp)
                .ToList();
        }

        private static bool ShouldUseFallbackForStaleOpenEndedPlan(
            IReadOnlyList<SignalTimingPlan> signalTimingPlans,
            string locationIdentifier,
            DateTime start,
            DateTime end,
            IReadOnlyList<IndianaEvent> fallbackPlanEvents)
        {
            var matchingPlans = signalTimingPlans
                .Where(p => IsUsableSignalTimingPlan(p, locationIdentifier, start, end))
                .ToList();

            if (matchingPlans.Count != 1)
                return false;

            var singlePlan = matchingPlans[0];

            if (singlePlan.End != DateTime.MinValue || singlePlan.Start >= start)
                return false;

            if (matchingPlans.Any(p => p.Start >= start && p.Start < end))
                return false;

            return fallbackPlanEvents.Any(e =>
                e.Timestamp >= start &&
                e.Timestamp < end &&
                e.EventParam != singlePlan.PlanNumber);
        }

        private async Task<IReadOnlyList<SignalTimingPlan>> GetSignalTimingPlansAsync(
            string locationIdentifier,
            DateTime start,
            DateTime end,
            CancellationToken cancellationToken = default)
        {
            ValidatePlanRequest(locationIdentifier, start, end);
            cancellationToken.ThrowIfCancellationRequested();

            if (signalTimingPlanRepository == null)
                throw new InvalidOperationException($"{nameof(ISignalTimingPlanRepository)} is required to retrieve plans.");

            var plans = await signalTimingPlanRepository.GetListAsync(p =>
                p.LocationIdentifier == locationIdentifier &&
                p.Valid &&
                p.Start < end &&
                (p.End == DateTime.MinValue || p.End > start));

            return plans?
                .Where(p => IsUsableSignalTimingPlan(p, locationIdentifier, start, end))
                .ToList() ?? new List<SignalTimingPlan>();
        }

        public IReadOnlyList<Plan> GetPlans(
            string locationIdentifier,
            DateTime start,
            DateTime end,
            IEnumerable<SignalTimingPlan> signalTimingPlans)
        {
            ValidatePlanRequest(locationIdentifier, start, end);

            if (signalTimingPlans == null)
                throw new ArgumentNullException(nameof(signalTimingPlans));

            start = DateTime.SpecifyKind(start, DateTimeKind.Unspecified);
            end = DateTime.SpecifyKind(end, DateTimeKind.Unspecified);

            var timeline = signalTimingPlans
                .Where(p => IsUsableSignalTimingPlan(p, locationIdentifier, start, end))
                .OrderBy(p => p.Start)
                .ThenByDescending(p => p.End == DateTime.MinValue ? DateTime.MaxValue : p.End)
                .ThenBy(p => p.PlanNumber)
                .ToList();

            var plans = new List<Plan>();
            var cursor = start;

            foreach (var signalTimingPlan in timeline)
            {
                var clippedStart = signalTimingPlan.Start > start ? signalTimingPlan.Start : start;
                var planEnd = signalTimingPlan.End == DateTime.MinValue ? end : signalTimingPlan.End;
                var clippedEnd = planEnd < end ? planEnd : end;

                if (clippedEnd <= cursor)
                    continue;

                if (clippedStart > cursor)
                {
                    AddPlanWindow(plans, UnknownPlanNumber, cursor, clippedStart);
                    cursor = clippedStart;
                }

                var planStart = clippedStart > cursor ? clippedStart : cursor;
                AddPlanWindow(plans, signalTimingPlan.PlanNumber.ToString(), planStart, clippedEnd);
                cursor = clippedEnd;

                if (cursor >= end)
                    break;
            }

            if (cursor < end)
                AddPlanWindow(plans, UnknownPlanNumber, cursor, end);

            return plans;
        }

        public IReadOnlyList<Plan> GetPlans(
            DateTime start,
            DateTime end,
            IEnumerable<Plan> plans)
        {
            if (start >= end)
                throw new ArgumentException("start must be earlier than end.", nameof(start));

            if (plans == null)
                throw new ArgumentNullException(nameof(plans));

            start = DateTime.SpecifyKind(start, DateTimeKind.Unspecified);
            end = DateTime.SpecifyKind(end, DateTimeKind.Unspecified);

            var timeline = plans
                .Where(p => p != null && p.Start < end && p.End > start && p.End > p.Start)
                .OrderBy(p => p.Start)
                .ThenByDescending(p => p.End)
                .ThenBy(p => p.PlanNumber)
                .ToList();

            var normalizedPlans = new List<Plan>();
            var cursor = start;

            foreach (var plan in timeline)
            {
                var clippedStart = plan.Start > start ? plan.Start : start;
                var clippedEnd = plan.End < end ? plan.End : end;

                if (clippedEnd <= cursor)
                    continue;

                if (clippedStart > cursor)
                {
                    AddPlanWindow(normalizedPlans, UnknownPlanNumber, cursor, clippedStart);
                    cursor = clippedStart;
                }

                var planStart = clippedStart > cursor ? clippedStart : cursor;
                AddPlanWindow(normalizedPlans, plan.PlanNumber, planStart, clippedEnd);
                cursor = clippedEnd;

                if (cursor >= end)
                    break;
            }

            if (cursor < end)
                AddPlanWindow(normalizedPlans, UnknownPlanNumber, cursor, end);

            return normalizedPlans;
        }

        private static void AddPlanWindow(
            List<Plan> plans,
            string planNumber,
            DateTime start,
            DateTime end)
        {
            if (end <= start)
                return;

            var previousPlan = plans.LastOrDefault();

            if (previousPlan != null && previousPlan.PlanNumber == planNumber && previousPlan.End == start)
            {
                previousPlan.End = end;
                return;
            }

            plans.Add(new Plan(planNumber, start, end));
        }

        private static void ValidatePlanRequest(string locationIdentifier, DateTime start, DateTime end)
        {
            if (start >= end)
                throw new ArgumentException("start must be earlier than end.", nameof(start));

            if (string.IsNullOrWhiteSpace(locationIdentifier))
                throw new ArgumentException("locationIdentifier cannot be null or empty.", nameof(locationIdentifier));
        }

        private static bool IsUsableSignalTimingPlan(
            SignalTimingPlan signalTimingPlan,
            string locationIdentifier,
            DateTime start,
            DateTime end)
        {
            return signalTimingPlan != null
                && signalTimingPlan.Valid
                && signalTimingPlan.LocationIdentifier == locationIdentifier
                && signalTimingPlan.Start < end
                && (signalTimingPlan.End == DateTime.MinValue || signalTimingPlan.End > start)
                && (signalTimingPlan.End == DateTime.MinValue || signalTimingPlan.End > signalTimingPlan.Start);
        }

        public List<PurdueCoordinationPlan> GetPcdPlans(List<CyclePcd> cycles, DateTime startDate,
            DateTime endDate, Approach approach, List<IndianaEvent> events)
        {
            var planEvents = SetFirstAndLastPlan(startDate, endDate, approach.Location.LocationIdentifier, events.OrderBy(e => e.Timestamp).ToList());
            var plans = new List<PurdueCoordinationPlan>();
            for (var i = 0; i < planEvents.Count; i++)
                if (planEvents.Count - 1 == i)
                {
                    if (planEvents[i].Timestamp != endDate)
                    {
                        var planCycles = cycles
                            .Where(c => c.StartTime >= planEvents[i].Timestamp && c.StartTime < endDate).ToList();
                        plans.Add(new PurdueCoordinationPlan(planEvents[i].Timestamp, endDate, planEvents[i].EventParam.ToString(), planCycles));
                    }
                }
                else
                {
                    if (planEvents[i].Timestamp != planEvents[i + 1].Timestamp)
                    {
                        var planCycles = cycles.Where(c =>
                                c.StartTime >= planEvents[i].Timestamp && c.StartTime < planEvents[i + 1].Timestamp)
                            .ToList();
                        plans.Add(new PurdueCoordinationPlan(planEvents[i].Timestamp, planEvents[i + 1].Timestamp,
                            planEvents[i].EventParam.ToString(), planCycles));
                    }
                }
            return plans;
        }

        public List<PurdueCoordinationPlan> GetPcdPlans(
            List<CyclePcd> cycles,
            DateTime startDate,
            DateTime endDate,
            Approach approach,
            IReadOnlyList<Plan> plans)
        {
            return GetPlans(startDate, endDate, plans)
                .Select(plan => new PurdueCoordinationPlan(
                    plan.Start,
                    plan.End,
                    plan.PlanNumber,
                    cycles.Where(c => c.StartTime >= plan.Start && c.StartTime < plan.End).ToList()))
                .ToList();
        }

        public List<IndianaEvent> SetFirstAndLastPlan(
            DateTime startDate,
            DateTime endDate,
            string locationId,
            List<IndianaEvent> tempPlanEvents)
        {
            tempPlanEvents = tempPlanEvents.OrderBy(t => t.Timestamp).ToList();
            startDate = DateTime.SpecifyKind(startDate, DateTimeKind.Unspecified);
            endDate = DateTime.SpecifyKind(endDate, DateTimeKind.Unspecified);
            if (!tempPlanEvents.IsNullOrEmpty() && tempPlanEvents[0].Timestamp != startDate)
            {
                SetFirstPlan(startDate, locationId, tempPlanEvents);
            }
            else if (!tempPlanEvents.Any())
            {
                SetFirstPlan(startDate, locationId, tempPlanEvents);
            }
            SetLastPlan(startDate, endDate, tempPlanEvents);
            if (!tempPlanEvents.Any())
            {
                tempPlanEvents.Add(new IndianaEvent { LocationIdentifier = locationId, EventCode = 131, EventParam = 254, Timestamp = endDate });
            }

            return tempPlanEvents;
        }

        private static void SetLastPlan(DateTime startDate, DateTime endDate, List<IndianaEvent> tempPlanEvents)
        {
            // Find the index of the last event within the start and end dates
            var lastPlan = tempPlanEvents.Where(log => log.Timestamp >= startDate && log.Timestamp <= endDate).OrderBy(e => e.Timestamp).Last();
            int lastIndex = tempPlanEvents.IndexOf(lastPlan);

            if (lastIndex >= 0)
            {
                // Remove planEvents after the last event within the specified range
                tempPlanEvents.RemoveRange(lastIndex + 1, tempPlanEvents.Count - lastIndex - 1);
            }
            else
            {
                // If no event is found within the specified range, clear the list
                tempPlanEvents.Clear();
            }
        }

        private static void SetFirstPlan(DateTime startDate, string locationId, List<IndianaEvent> planEvents)
        {
            // Check if first plan has exact startDate as value in cleanPlanEvents
            var firstPlanEvent = planEvents.Find(e => e.Timestamp == startDate);
            firstPlanEvent ??= planEvents.Where(e => e.Timestamp < startDate).OrderByDescending(e => e.Timestamp).FirstOrDefault();

            if (firstPlanEvent != null)
            {
                // update the timestamp of the first event to match the start date
                firstPlanEvent.Timestamp = startDate;

                // remove all planEvents before the first event
                var indexToRemove = planEvents.IndexOf(firstPlanEvent);
                if (indexToRemove != -1)
                {
                    planEvents.RemoveRange(0, indexToRemove);
                }
            }
            else
            {
                // create a new event with the specified properties and add it to the beginning of the list
                firstPlanEvent = new IndianaEvent
                {
                    Timestamp = startDate,
                    EventCode = 131,
                    EventParam = 0,
                    LocationIdentifier = locationId
                };
                planEvents.Insert(0, firstPlanEvent);
            }
        }

        public IReadOnlyList<Plan> GetBasicPlans(
            DateTime startDate,
            DateTime endDate,
            string locationId,
            IReadOnlyList<IndianaEvent> events)
        {
            var planEvents = SetFirstAndLastPlan(startDate, endDate, locationId, events.ToList());
            var plans = planEvents.Select((x, i) => i == planEvents.Count - 1
                                        ? new Plan(x.EventParam.ToString(), x.Timestamp, endDate)
                                        : new Plan(x.EventParam.ToString(), x.Timestamp, planEvents[i + 1].Timestamp))
                                  .ToList();
            return GetPlans(startDate, endDate, plans);
        }

        public IReadOnlyList<Plan> GetBasicPlans(
            DateTime startDate,
            DateTime endDate,
            IReadOnlyList<Plan> plans)
        {
            return GetPlans(startDate, endDate, plans);
        }

        public List<TransitSignalPriorityBasicPlan> GetTransitSignalPriorityBasicPlans(
            DateTime startDate,
            DateTime endDate,
            string locationId,
            IReadOnlyList<IndianaEvent> planEvents)
        {
            // Validate input parameters
            if (startDate >= endDate)
                throw new ArgumentException("startDate must be earlier than endDate.", nameof(startDate));
            if (string.IsNullOrWhiteSpace(locationId))
                throw new ArgumentException("locationId cannot be null or empty.", nameof(locationId));
            if (planEvents.IsNullOrEmpty())
                return new List<TransitSignalPriorityBasicPlan>
                {
                    new TransitSignalPriorityBasicPlan(UnknownPlanNumber, startDate, endDate)
                };

            var plans = CreatePlansFromEvents(planEvents.ToList(), startDate, endDate);
            return plans.Select(p => new TransitSignalPriorityBasicPlan(p.PlanNumber, p.Start, p.End)).ToList();
        }

        public List<TransitSignalPriorityBasicPlan> GetTransitSignalPriorityBasicPlans(
            DateTime startDate,
            DateTime endDate,
            string locationId,
            IReadOnlyList<Plan> plans)
        {
            if (startDate >= endDate)
                throw new ArgumentException("startDate must be earlier than endDate.", nameof(startDate));
            if (string.IsNullOrWhiteSpace(locationId))
                throw new ArgumentException("locationId cannot be null or empty.", nameof(locationId));

            return GetPlans(startDate, endDate, plans)
                .Select(p => new TransitSignalPriorityBasicPlan(p.PlanNumber, p.Start, p.End))
                .ToList();
        }

        /// <summary>
        /// Creates plan objects based on cleaned events and the given time range.
        /// </summary>
        private List<Plan> CreatePlansFromEvents(List<IndianaEvent> planEvents, DateTime startDate, DateTime endDate)
        {
            planEvents = planEvents.OrderBy(e => e.Timestamp).ToList();
            var plans = new List<Plan>();

            for (int i = 0; i < planEvents.Count; i++)
            {
                DateTime planStart = planEvents[i].Timestamp;
                DateTime planEnd = (i == planEvents.Count - 1) ? endDate : planEvents[i + 1].Timestamp;

                // If the plan's duration is longer than a day, adjust the end to be at the start of the next day.
                if ((planEnd - planStart).TotalDays > 1)
                {
                    planEnd = planStart.Date.AddDays(1);
                }

                plans.Add(new Plan(planEvents[i].EventParam.ToString(), planStart, planEnd));
            }

            return plans;
        }

        public IReadOnlyList<YellowRedActivationPlan> GetYellowRedActivationPlans(
            DateTime startDate,
            DateTime endDate,
            List<YellowRedActivationsCycle> cycles,
            string locationIdentifier,
            double severeRedLightViolationSeconds,
            IReadOnlyList<IndianaEvent> planEvents)
        {
            var plans = GetBasicPlans(
                startDate,
                endDate,
                locationIdentifier,
                planEvents).ToList();
            if (plans.Count == 0)
                plans.Add(new Plan("0", startDate, endDate));
            return plans.Select(plan => new YellowRedActivationPlan(
                plan.Start,
                plan.End,
                plan.PlanNumber,
                cycles.Where(c => c.StartTime >= plan.Start && c.StartTime < plan.End).ToList(),
                severeRedLightViolationSeconds)).ToList();
        }

        public IReadOnlyList<YellowRedActivationPlan> GetYellowRedActivationPlans(
            DateTime startDate,
            DateTime endDate,
            List<YellowRedActivationsCycle> cycles,
            string locationIdentifier,
            double severeRedLightViolationSeconds,
            IReadOnlyList<Plan> plans)
        {
            return GetPlans(startDate, endDate, plans)
                .Select(plan => new YellowRedActivationPlan(
                    plan.Start,
                    plan.End,
                    plan.PlanNumber,
                    cycles.Where(c => c.StartTime >= plan.Start && c.StartTime < plan.End).ToList(),
                    severeRedLightViolationSeconds))
                .ToList();
        }

        public IReadOnlyList<PlanSplitMonitorData> GetSplitMonitorPlans(
            DateTime startDate,
            DateTime endDate,
            string locationId,
            IList<IndianaEvent> planEvents)
        {
            //var planEvents = SetFirstAndLastPlan(startDate, endDate, locationId, events.ToList());
            var plans = new List<PlanSplitMonitorData>();
            for (var i = 0; i < planEvents.Count; i++)
                if (planEvents.Count - 1 == i)
                {
                    if (planEvents[i].Timestamp != endDate)
                        plans.Add(new PlanSplitMonitorData(planEvents[i].Timestamp, endDate, planEvents[i].EventParam.ToString()));
                }
                else
                {
                    if (planEvents[i].Timestamp != planEvents[i + 1].Timestamp)
                        plans.Add(new PlanSplitMonitorData(planEvents[i].Timestamp, planEvents[i + 1].Timestamp,
                            planEvents[i].EventParam.ToString()));
                }
            return plans;
        }

        public IReadOnlyList<PlanSplitMonitorData> GetSplitMonitorPlans(
            DateTime startDate,
            DateTime endDate,
            string locationId,
            IReadOnlyList<Plan> plans)
        {
            return GetPlans(startDate, endDate, plans)
                .Select(plan => new PlanSplitMonitorData(plan.Start, plan.End, plan.PlanNumber))
                .ToList();
        }

        /// <summary>
        /// Needs event code 131
        /// </summary>
        /// <param name="cycles"></param>
        /// <param name="startDate"></param>
        /// <param name="endDate"></param>
        /// <param name="approach"></param>
        /// <param name="events"></param>
        /// <returns></returns>
        public List<SpeedPlan> GetSpeedPlans(List<CycleSpeed> cycles, DateTime startDate,
            DateTime endDate, Approach approach, List<IndianaEvent> events)
        {
            if (events.IsNullOrEmpty())
            {
                return new List<SpeedPlan>();
            }
            var planEvents = SetFirstAndLastPlan(startDate, endDate, approach.Location.LocationIdentifier, events);
            var plans = new List<SpeedPlan>();
            try
            {
                for (var i = 0; i < planEvents.Count; i++)
                {
                    var planStart = new DateTime();
                    var planEnd = new DateTime();
                    var planNumber = 0;
                    int? averageSpeed = null;
                    int? standardDeviation = null;
                    int? eightyFifthPercentile = null;
                    int? fifteenthPercentile = null;
                    List<int> speedEvents = null;
                    if (cycles
                        .SelectMany(c => c.SpeedEvents)
                        .Any(c => c.Timestamp >= planEvents[i].Timestamp && c.Timestamp < endDate))
                    {
                        speedEvents = cycles
                            .SelectMany(c => c.SpeedEvents)
                            .Where(c => c.Timestamp >= planEvents[i].Timestamp && c.Timestamp < endDate)
                            .Select(c => c.Mph)
                            .ToList();
                    }

                    if (planEvents.Count - 1 == i)
                    {
                        if (planEvents[i].Timestamp != endDate)
                        {
                            planStart = planEvents[i].Timestamp;
                            planEnd = endDate;
                            planNumber = planEvents[i].EventParam;
                            SetSpeedStatistics(
                                speedEvents,
                                out averageSpeed,
                                out standardDeviation,
                                out eightyFifthPercentile,
                                out fifteenthPercentile);
                        }
                    }
                    else
                    {
                        if (planEvents[i].Timestamp != planEvents[i + 1].Timestamp)
                        {
                            planStart = planEvents[i].Timestamp;
                            planEnd = planEvents[i + 1].Timestamp;
                            planNumber = planEvents[i].EventParam;
                            SetSpeedStatistics(
                                speedEvents,
                                out averageSpeed,
                                out standardDeviation,
                                out eightyFifthPercentile,
                                out fifteenthPercentile);
                        }
                    }
                    plans.Add(new SpeedPlan(
                        planStart,
                        planEnd,
                        planNumber.ToString(),
                        averageSpeed,
                        standardDeviation,
                        eightyFifthPercentile,
                        fifteenthPercentile));
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                throw;
            }
            return plans;
        }

        public List<SpeedPlan> GetSpeedPlans(
            List<CycleSpeed> cycles,
            DateTime startDate,
            DateTime endDate,
            Approach approach,
            IReadOnlyList<Plan> plans)
        {
            return GetPlans(startDate, endDate, plans)
                .Select(plan =>
                {
                    var speeds = cycles
                        .SelectMany(c => c.SpeedEvents)
                        .Where(c => c.Timestamp >= plan.Start && c.Timestamp < plan.End)
                        .Select(c => c.Mph)
                        .ToList();

                    SetSpeedStatistics(
                        speeds,
                        out var averageSpeed,
                        out var standardDeviation,
                        out var eightyFifthPercentile,
                        out var fifteenthPercentile);

                    return new SpeedPlan(
                        plan.Start,
                        plan.End,
                        plan.PlanNumber,
                        averageSpeed,
                        standardDeviation,
                        eightyFifthPercentile,
                        fifteenthPercentile);
                })
                .ToList();
        }

        public void SetSpeedStatistics(
            List<int> speeds,
            out int? avgSpeed,
            out int? stdDev,
            out int? eightyFifth,
            out int? fifteenth)
        {
            avgSpeed = null;
            stdDev = null;
            eightyFifth = null;
            fifteenth = null;
            if (speeds != null && speeds.Count > 0)
            {
                var rawaverage = speeds.Average();
                avgSpeed = Convert.ToInt32(Math.Round(rawaverage));
                stdDev =
                    Convert.ToInt32(Math.Round(Math.Sqrt(speeds.Average(v => Math.Pow(v - rawaverage, 2)))));
                eightyFifth = GetPercentile(speeds, .85);
                fifteenth = GetPercentile(speeds, .15);
            }
        }

        private static int? GetPercentile(IReadOnlyList<int> speeds, double percentile)
        {
            if (speeds.IsNullOrEmpty())
                return null;
            var sortedSpeeds = speeds.OrderBy(x => x).ToList();
            if (sortedSpeeds.Count == 1)
                return sortedSpeeds[0];

            var tempPercentileIndex = sortedSpeeds.Count * percentile - 1;
            var percentileIndex = 0;
            var percentileValue = 0;
            if (sortedSpeeds.Count > 3)
            {
                percentileIndex = Convert.ToInt32(Math.Round(tempPercentileIndex + 0.5));
                percentileValue = sortedSpeeds[Math.Clamp(percentileIndex, 0, sortedSpeeds.Count - 1)];
            }
            else
            {
                percentileIndex = Math.Clamp(Convert.ToInt32(tempPercentileIndex), 0, sortedSpeeds.Count - 1);
                var nextPercentileIndex = Math.Clamp(percentileIndex + 1, 0, sortedSpeeds.Count - 1);
                var speed1 = (double)sortedSpeeds[percentileIndex];
                var speed2 = (double)sortedSpeeds[nextPercentileIndex];
                double rawPercentile = (speed1 + speed2) / 2;
                percentileValue = Convert.ToInt32(Math.Round(rawPercentile));

            }
            return percentileValue;
        }

        public List<PlanSplitFail> GetSplitFailPlans(
            List<CycleSplitFail> cycles,
            SplitFailOptions options,
            Approach approach,
            IReadOnlyList<IndianaEvent> events)
        {
            var planEvents = SetFirstAndLastPlan(options.Start, options.End, approach.Location.LocationIdentifier, events.ToList());
            var plans = planEvents.Select((x, i) =>
            {
                var planCycles = cycles.Where(c => c.StartTime >= x.Timestamp && c.StartTime < (i + 1 < planEvents.Count ? planEvents[i + 1].Timestamp : options.End)).ToList();
                return new PlanSplitFail(x.Timestamp, i + 1 < planEvents.Count ? planEvents[i + 1].Timestamp : options.End, x.EventParam.ToString(), planCycles);
            })
                .ToList();
            return plans;
        }

        public List<PlanSplitFail> GetSplitFailPlans(
            List<CycleSplitFail> cycles,
            SplitFailOptions options,
            Approach approach,
            IReadOnlyList<Plan> plans)
        {
            return GetPlans(options.Start, options.End, plans)
                .Select(plan => new PlanSplitFail(plan.Start, plan.End, plan.PlanNumber, cycles))
                .ToList();
        }
    }
}
