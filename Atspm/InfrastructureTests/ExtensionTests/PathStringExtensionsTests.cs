#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ExtensionTests/PathStringExtensionsTests.cs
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

using Utah.Udot.Atspm.Infrastructure.Extensions;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ExtensionTests
{
    //HACK: move to toolkit

    /// <summary>
    /// Unit tests for <see cref="PathStringExtensions"/>.
    /// </summary>
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    public class PathStringExtensionsTests
    {
        [Theory]
        [InlineData(null, "")]
        [InlineData("", "")]
        [InlineData("   ", "")]
        [InlineData(" 5859\r\n ", "5859")]
        [InlineData("10.232.16.227\n", "10.232.16.227")]
        [InlineData("ECON_1.datZ", "ECON_1.datZ")]
        public void SanitizeFileName_StripsWhitespaceAndControlChars(string input, string expected)
        {
            Assert.Equal(expected, input.SanitizeFileName());
        }

        [Fact]
        public void SanitizeFileName_StripsInvalidFileNameChars()
        {
            var invalid = new string(System.IO.Path.GetInvalidFileNameChars());
            var input = $"dev{invalid}123";

            Assert.Equal("dev123", input.SanitizeFileName());
        }

        [Fact]
        public void HasInvalidFileNameChars_DetectsControlAndInvalidChars()
        {
            Assert.False(((string)null).HasInvalidFileNameChars());
            Assert.False(string.Empty.HasInvalidFileNameChars());
            Assert.False("valid_file-1.datZ".HasInvalidFileNameChars());
            Assert.True("bad\nname.dat".HasInvalidFileNameChars());
            Assert.True($"bad{System.IO.Path.GetInvalidFileNameChars()[0]}name.dat".HasInvalidFileNameChars());
        }

        [Fact]
        public void HasInvalidPathChars_DetectsControlAndInvalidChars()
        {
            Assert.False(((string)null).HasInvalidPathChars());
            Assert.False(string.Empty.HasInvalidPathChars());
            Assert.False(@"C:\temp\set1\file.dat".HasInvalidPathChars());
            Assert.True("bad\rpath".HasInvalidPathChars());
            Assert.True($"bad{System.IO.Path.GetInvalidPathChars()[0]}path".HasInvalidPathChars());
        }
    }
}
