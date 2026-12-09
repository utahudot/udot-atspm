#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.Services.HostedServices/EventAggregationHostedService.cs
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
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Utah.Udot.Atspm.Infrastructure.Extensions;
using Utah.Udot.ATSPM.Infrastructure.Workflows;

namespace Utah.Udot.Atspm.Infrastructure.Services.HostedServices
{
    using Utah.Udot.Atspm.Toolkit.Common;

    /// <summary>
    /// Hosted service for running the event log aggregation workflow with console progress reporting
    /// and OpenTelemetry instrumentation.
    /// </summary>
    /// <param name="log">The logger service.</param>
    /// <param name="serviceProvider">The service scope factory provider.</param>
    /// <param name="options">The event log aggregation options and configurations.</param>
    public class EventAggregationHostedService(
        ILogger<EventAggregationHostedService> log,
        IServiceScopeFactory serviceProvider,
        IOptions<EventLogAggregateConfiguration> options)
        : HostedServiceBase(log, serviceProvider)
    {
        private readonly ILogger<EventAggregationHostedService> _log = log;
        private readonly IOptions<EventLogAggregateConfiguration> _options = options;

        /// <inheritdoc/>
        public override async Task Process(IServiceScope scope, Stopwatch stopwatch = null, CancellationToken cancellationToken = default)
        {
            scope.ServiceProvider.PrintHostInformation();

            Console.WriteLine($"{_options.Value}");
            Console.WriteLine($"{_options.Value.EventAggregationQueryOptions}");

            var locations = scope.ServiceProvider.GetRequiredService<ILocationRepository>();
            var eventLogs = scope.ServiceProvider.GetRequiredService<IEventLogRepository>();
            var scopeFactory = scope.ServiceProvider.GetRequiredService<IServiceScopeFactory>();

            foreach (var date in _options.Value.Dates)
            {
                var tl = date.CreateTimeline<StartEndRange>(TimeSpan.FromMinutes(15));
                var progress = CreateConsoleProgress(date);

                await using var workflow = new AggregationWorkflow(
                    scopeFactory,
                    tl,
                    _options.Value.ParallelProcesses,
                    cancellationToken);

                var dateSaved = 0;
                await foreach (var compressed in workflow.ExecuteAsync(
                    StreamLocationEventsAsync(locations, eventLogs, date, tl, cancellationToken),
                    progress,
                    cancellationToken))
                {
                    dateSaved++;
                    Console.WriteLine($"  [{date:yyyy-MM-dd}] saved: {compressed}");
                }

                _log.LogInformation(
                    "Completed aggregation for {Date:yyyy-MM-dd}: {SavedCount} compressed aggregations saved (total elapsed: {Elapsed:g}).",
                    date,
                    dateSaved,
                    stopwatch?.Elapsed ?? TimeSpan.Zero);
            }
        }

        private static IProgress<WorkflowProgress> CreateConsoleProgress(DateTime date)
        {
            return new SynchronousConsoleProgress(progress =>
            {
                Console.WriteLine(
                    $"[{date:yyyy-MM-dd}] [{progress.SourceName}] {progress.Status} | Elapsed: {progress.Elapsed:g} | Output: {progress.ItemsOutput}" +
                    (string.IsNullOrWhiteSpace(progress.Message) ? string.Empty : $" | {progress.Message}"));

                if (progress.StepProgresses is { Count: > 0 })
                {
                    foreach (var step in progress.StepProgresses)
                    {
                        Console.WriteLine(
                            $"    Step {step.SourceName}: {step.Status} | Processed={step.ItemsProcessed}, Passed={step.ItemsPassed}, Failed={step.ItemsFailed}");
                    }
                }
            });
        }

        private async IAsyncEnumerable<Tuple<Location, IEnumerable<CompressedEventLogBase>>> StreamLocationEventsAsync(
            ILocationRepository locations,
            IEventLogRepository eventLogs,
            DateTime date,
            Timeline<StartEndRange> timeline,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var location in locations.GetEventsForAggregation(date, _options.Value.EventAggregationQueryOptions).WithCancellation(cancellationToken))
            {
                var events = await eventLogs.GetData(location.LocationIdentifier, timeline.Start, timeline.End).ToListAsync(cancellationToken);
                yield return Tuple.Create<Location, IEnumerable<CompressedEventLogBase>>(location, events);
            }
        }

        private sealed class SynchronousConsoleProgress(Action<WorkflowProgress> handler) : IProgress<WorkflowProgress>
        {
            public void Report(WorkflowProgress value) => handler(value);
        }
    }
}
