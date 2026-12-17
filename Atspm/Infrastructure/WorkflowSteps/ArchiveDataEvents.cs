#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.ATSPM.Infrastructure.WorkflowSteps/ArchiveDataEvents.cs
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

using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks.Dataflow;
using Utah.Udot.Atspm.Data.Interfaces;
using Utah.Udot.Atspm.Data.Models.EventLogModels;

namespace Utah.Udot.ATSPM.Infrastructure.WorkflowSteps
{
    using Utah.Udot.Atspm.Toolkit.Workflows;
    /// <summary>
    /// returns a <see cref="CompressedEventLogs{T}"/> object to store to a repository that is grouped by:
    /// <list type="bullet">
    /// <item><see cref="ILocationLayer.LocationIdentifier"/></item>
    /// <item><see cref="ITimestamp.Timestamp"/></item>
    /// <item><see cref="Device"/></item>
    /// <item>Event type derived from <see cref="EventLogModelBase"/></item>
    /// </list>
    /// </summary>
    public class ArchiveDataEvents : TransformManyProcessStepBaseAsync<Tuple<Device, EventLogModelBase>[], CompressedEventLogBase>
    {
        private static readonly ConcurrentDictionary<Type, Func<string, int, IEnumerable<EventLogModelBase>, CompressedEventLogBase>> _factoryCache = new();
        private static readonly MethodInfo _createMethod = typeof(ArchiveDataEvents).GetMethod(nameof(CreateCompressedEventLog), BindingFlags.NonPublic | BindingFlags.Static)!;

        /// <summary>
        /// returns a <see cref="CompressedEventLogs{T}"/> object to store to a repository that is grouped by:
        /// <list type="bullet">
        /// <item><see cref="ILocationLayer.LocationIdentifier"/></item>
        /// <item><see cref="ITimestamp.Timestamp"/></item>
        /// <item><see cref="Device"/></item>
        /// <item>Event type derived from <see cref="EventLogModelBase"/></item>
        /// </list>
        /// </summary>
        /// <param name="dataflowBlockOptions">Optional execution options for the underlying dataflow block.</param>
        /// <param name="enablePerItemTracing">Whether to emit per-item OpenTelemetry trace spans.</param>
        public ArchiveDataEvents(
            ExecutionDataflowBlockOptions dataflowBlockOptions = default,
            bool enablePerItemTracing = false)
            : base(dataflowBlockOptions, enablePerItemTracing) { }

        /// <inheritdoc/>
        protected override async IAsyncEnumerable<CompressedEventLogBase> ProcessAsync(Tuple<Device, EventLogModelBase>[] input, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (input == null || input.Length == 0)
            {
                yield break;
            }

            var groups = input.GroupBy(g => (
                g.Item2.LocationIdentifier,
                g.Item2.Timestamp.Year,
                g.Item2.Timestamp.Month,
                g.Item2.Timestamp.Day,
                g.Item2.Timestamp.Hour,
                g.Item1.Id,
                DataType: g.Item2.GetType()));

            foreach (var group in groups)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var factory = _factoryCache.GetOrAdd(group.Key.DataType, CreateFactory);
                yield return factory(group.Key.LocationIdentifier, group.Key.Id, group.Select(x => x.Item2));
            }

            await Task.CompletedTask;
        }

        private static Func<string, int, IEnumerable<EventLogModelBase>, CompressedEventLogBase> CreateFactory(Type eventType)
        {
            var genericMethod = _createMethod.MakeGenericMethod(eventType);
            return genericMethod.CreateDelegate<Func<string, int, IEnumerable<EventLogModelBase>, CompressedEventLogBase>>();
        }

        private static CompressedEventLogBase CreateCompressedEventLog<T>(string locationIdentifier, int deviceId, IEnumerable<EventLogModelBase> events) where T : EventLogModelBase
        {
            var list = events.Cast<T>().ToList();
            var timeline = new Timeline<StartEndRange>(list, TimeSpan.FromHours(1));

            return new CompressedEventLogs<T>
            {
                LocationIdentifier = locationIdentifier,
                Start = timeline.Start,
                End = timeline.End,
                DataType = typeof(T),
                DeviceId = deviceId,
                Data = list
            };
        }
    }
}
