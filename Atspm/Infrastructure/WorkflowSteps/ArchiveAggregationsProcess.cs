#region license
// Copyright 2026 Utah Departement of Transportation
// for Infrastructure - Utah.Udot.Atspm.Infrastructure.WorkflowSteps/ArchiveAggregationsProcess.cs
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

using System.Collections;
using System.Runtime.CompilerServices;
using System.Threading.Tasks.Dataflow;

namespace Utah.Udot.Atspm.Infrastructure.WorkflowSteps
{
    using Utah.Udot.Atspm.Toolkit.Workflows;

    /// <summary>
    /// Groups and compresses <see cref="AggregationModelBase"/> records by location, day, and concrete aggregation type.
    /// </summary>
    /// <param name="dataflowBlockOptions">Optional execution options for the underlying dataflow block.</param>
    /// <param name="enablePerItemTracing">Whether to emit per-item OpenTelemetry trace spans.</param>
    public class ArchiveAggregationsProcess(ExecutionDataflowBlockOptions dataflowBlockOptions = default, bool enablePerItemTracing = false)
        : TransformManyProcessStepBaseAsync<IEnumerable<AggregationModelBase>, CompressedAggregationBase>(dataflowBlockOptions, enablePerItemTracing)
    {
        /// <inheritdoc/>
        protected override async IAsyncEnumerable<CompressedAggregationBase> ProcessAsync(
            IEnumerable<AggregationModelBase> input,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var grouped = input.GroupBy(g => new GroupKey(
                g.LocationIdentifier,
                g.Start.Year,
                g.Start.Month,
                g.Start.Day,
                g.GetType()
            ));

            foreach (var group in grouped)
            {
                cancellationToken.ThrowIfCancellationRequested();

                dynamic list = CreateTypedList(group, group.Key.DataType);
                var tl = new Timeline<StartEndRange>(group.Min(m => m.Start), group.Max(m => m.Start), TimeSpan.FromDays(1));

                var compressed = CreateCompressedAggregation(group.Key.DataType);
                compressed.LocationIdentifier = group.Key.LocationIdentifier;
                compressed.Start = tl.Start;
                compressed.End = tl.End;
                compressed.DataType = group.Key.DataType;
                compressed.Data = list;

                yield return compressed;
            }

            await Task.CompletedTask;
        }

        private static IList CreateTypedList(IEnumerable<AggregationModelBase> source, Type type)
        {
            var listType = typeof(List<>).MakeGenericType(type);
            var list = (IList)Activator.CreateInstance(listType)!;

            foreach (var item in source)
            {
                list.Add(item);
            }

            return list;
        }

        private static CompressedAggregationBase CreateCompressedAggregation(Type type)
        {
            var compType = typeof(CompressedAggregations<>).MakeGenericType(type);
            return (CompressedAggregationBase)Activator.CreateInstance(compType)!;
        }

        private record GroupKey(string LocationIdentifier, int Year, int Month, int Day, Type DataType);
    }
}
