#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.Utility/NormalizedStringListToJsonValueConverterTests.cs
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

using System.Collections.Generic;
using Utah.Udot.Atspm.Data.Utility;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.Utility
{
    /// <summary>
    /// Unit tests for <see cref="NormalizedStringListToJsonValueConverter"/> and <see cref="StringListValueComparer"/>.
    /// </summary>
    public class NormalizedStringListToJsonValueConverterTests
    {
        private readonly NormalizedStringListToJsonValueConverter _converter = new();
        private readonly StringListToJsonValueConverter _plainConverter = new();
        private readonly StringListValueComparer _comparer = new();

        /// <summary>
        /// Verifies null and empty lists serialize to an empty JSON array.
        /// </summary>
        [Fact]
        public void ConvertToProvider_NullOrEmpty_ReturnsEmptyJsonArray()
        {
            var toProvider = _converter.ConvertToProviderExpression.Compile();

            Assert.Equal("[]", toProvider(null!));
            Assert.Equal("[]", toProvider([]));
        }

        /// <summary>
        /// Verifies entries are trimmed, empty entries removed, deduplicated case-insensitively, and sorted numerically then ordinally.
        /// </summary>
        [Fact]
        public void ConvertToProvider_NormalizesTrimsDeduplicatesAndSorts()
        {
            var toProvider = _converter.ConvertToProviderExpression.Compile();
            var input = new List<string> { " 10 ", "2", "", "  ", "1", "B", "a", "A", "2", "L1" };

            var json = toProvider(input);

            Assert.Equal("[\"1\",\"2\",\"10\",\"a\",\"B\",\"L1\"]", json);
        }

        /// <summary>
        /// Verifies null, empty, whitespace, or invalid JSON deserializes safely to an empty list.
        /// </summary>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("[]")]
        [InlineData("not-valid-json")]
        public void ConvertFromProvider_NullEmptyOrInvalid_ReturnsEmptyList(string? json)
        {
            var fromProvider = _converter.ConvertFromProviderExpression.Compile();

            var result = fromProvider(json!);

            Assert.NotNull(result);
            Assert.Empty(result);
        }

        /// <summary>
        /// Verifies round-trip serialization and deserialization preserves normalized order.
        /// </summary>
        [Fact]
        public void RoundTrip_PreservesNormalizedValues()
        {
            var toProvider = _converter.ConvertToProviderExpression.Compile();
            var fromProvider = _converter.ConvertFromProviderExpression.Compile();

            var json = toProvider(["3", "1", "2"]);
            var result = fromProvider(json);

            Assert.Equal(["1", "2", "3"], result);
        }

        /// <summary>
        /// Verifies value comparer detects equality, inequality, consistent hash codes, and isolated snapshots.
        /// </summary>
        [Fact]
        public void StringListValueComparer_ComparesAndSnapshotsCorrectly()
        {
            var first = new List<string> { "1", "2" };
            var same = new List<string> { "1", "2" };
            var different = new List<string> { "2", "1" };

            Assert.True(_comparer.Equals(first, same));
            Assert.False(_comparer.Equals(first, different));
            Assert.Equal(_comparer.GetHashCode(first), _comparer.GetHashCode(same));

            var snapshot = _comparer.Snapshot(first);
            first.Add("3");

            Assert.Equal(["1", "2"], snapshot);
            Assert.False(_comparer.Equals(first, snapshot));
        }

        /// <summary>
        /// Verifies <see cref="StringListToJsonValueConverter"/> preserves exact element order and handles null/empty/invalid JSON safely.
        /// </summary>
        [Fact]
        public void StringListToJsonValueConverter_PreservesOrderAndHandlesEdgeCases()
        {
            var toProvider = _plainConverter.ConvertToProviderExpression.Compile();
            var fromProvider = _plainConverter.ConvertFromProviderExpression.Compile();

            Assert.Equal("[]", toProvider(null!));
            Assert.Equal("[]", toProvider([]));

            var json = toProvider(["datZ", "dat", "datZ"]);
            Assert.Equal("[\"datZ\",\"dat\",\"datZ\"]", json);
            Assert.Equal(["datZ", "dat", "datZ"], fromProvider(json));

            Assert.Empty(fromProvider(null!));
            Assert.Empty(fromProvider(""));
            Assert.Empty(fromProvider("not-valid-json"));
        }
    }
}
