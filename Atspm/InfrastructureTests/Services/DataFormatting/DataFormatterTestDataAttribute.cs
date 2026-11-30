#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.Services.DataFormatting/DataFormatterTestDataAttribute.cs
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

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Utah.Udot.Atspm.Infrastructure.Services.DataFormatting;
using Utah.Udot.Atspm.Services.DataFormatting;
using Xunit.Sdk;

namespace Utah.Udot.Atspm.InfrastructureTests.Services.DataFormatting
{
    /// <summary>
    /// Discovers all concrete <see cref="IDataFormatter"/> implementations across loaded ATSPM assemblies
    /// and supplies instances to xUnit <see cref="Xunit.TheoryAttribute"/> tests.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class DataFormatterTestDataAttribute : DataAttribute
    {
        /// <summary>
        /// Discovers and instantiates all concrete <see cref="IDataFormatter"/> implementations.
        /// </summary>
        /// <returns>All discovered <see cref="IDataFormatter"/> instances.</returns>
        public static IReadOnlyList<IDataFormatter> DiscoverFormatters()
        {
            var anchorAssembly = typeof(JsonDataFormatter).Assembly;
            var assemblies = AppDomain.CurrentDomain.GetAssemblies()
                .Append(anchorAssembly)
                .Distinct();

            var formatterTypes = assemblies
                .SelectMany(GetLoadableTypes)
                .Where(t => typeof(IDataFormatter).IsAssignableFrom(t)
                            && !t.IsAbstract
                            && !t.IsInterface
                            && t.IsPublic
                            && t.GetConstructor(Type.EmptyTypes) != null)
                .Distinct()
                .OrderBy(t => t.Name, StringComparer.Ordinal)
                .ToList();

            return formatterTypes
                .Select(t => (IDataFormatter)Activator.CreateInstance(t)!)
                .ToList();
        }

        /// <inheritdoc/>
        public override IEnumerable<object[]> GetData(MethodInfo testMethod)
        {
            foreach (var formatter in DiscoverFormatters())
            {
                yield return [formatter];
            }
        }

        private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                return ex.Types.Where(t => t != null)!;
            }
        }
    }
}
