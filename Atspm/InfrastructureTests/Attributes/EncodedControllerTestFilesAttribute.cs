#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.Attributes/EncodedControllerTestFilesAttribute.cs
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
using System.IO;
using System.Linq;
using System.Reflection;
using Utah.Udot.Atspm.Services;
using Xunit.Sdk;

namespace Utah.Udot.Atspm.InfrastructureTests.Attributes
{
    /// <summary>
    /// Custom xUnit data attribute that resolves local controller event log test files
    /// from <c>ServiceTests/EventLogDecoderTests/TestData/{DecoderName}</c> by inferring the decoder type
    /// from <c>EventLogDecoderTestsBase&lt;TDecoder&gt;</c> or an explicit decoder type parameter.
    /// </summary>
    public class EncodedControllerTestFilesAttribute : DataAttribute
    {
        private readonly Type _decoderType;

        /// <summary>
        /// Initializes a new instance of <see cref="EncodedControllerTestFilesAttribute"/> inferring the decoder type from the declaring test class.
        /// </summary>
        public EncodedControllerTestFilesAttribute()
        {
        }

        /// <summary>
        /// Initializes a new instance of <see cref="EncodedControllerTestFilesAttribute"/> for an explicit decoder type.
        /// </summary>
        /// <param name="decoderType">The concrete <see cref="IEventLogDecoder"/> type.</param>
        public EncodedControllerTestFilesAttribute(Type decoderType)
        {
            _decoderType = decoderType;
        }

        /// <summary>
        /// Resolves the <c>ServiceTests/EventLogDecoderTests/TestData/{decoderName}</c> directory relative to the test project root.
        /// </summary>
        /// <param name="decoderName">The concrete decoder class name.</param>
        /// <returns>The resolved <see cref="DirectoryInfo"/>.</returns>
        public static DirectoryInfo ResolveTestDataDirectory(string decoderName)
        {
            var projectRoot = Path.GetFullPath(@"..\..\..\");
            return new DirectoryInfo(Path.Combine(projectRoot, "ServiceTests", "EventLogDecoderTests", "TestData", decoderName));
        }

        /// <inheritdoc/>
        public override IEnumerable<object[]> GetData(MethodInfo testMethod)
        {
            var decoderType = _decoderType ?? InferDecoderType(testMethod.ReflectedType ?? testMethod.DeclaringType);
            if (decoderType == null)
            {
                yield break;
            }

            var dir = ResolveTestDataDirectory(decoderType.Name);
            if (!dir.Exists)
            {
                yield break;
            }

            var files = dir.GetFiles()
                .Where(f => !f.Name.Contains(" - Copy", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f.Name);

            foreach (var file in files)
            {
                yield return [file];
            }
        }

        private static Type InferDecoderType(Type testClassType)
        {
            var current = testClassType;
            while (current != null && current != typeof(object))
            {
                if (current.IsGenericType)
                {
                    var args = current.GetGenericArguments();
                    var decoderArg = args.FirstOrDefault(a => typeof(IEventLogDecoder).IsAssignableFrom(a));
                    if (decoderArg != null)
                    {
                        return decoderArg;
                    }
                }

                current = current.BaseType;
            }

            return null;
        }
    }
}
