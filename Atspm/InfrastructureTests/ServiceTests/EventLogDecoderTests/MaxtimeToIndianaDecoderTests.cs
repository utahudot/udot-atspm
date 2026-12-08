#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ServiceTests.EventLogDecoderTests/MaxtimeToIndianaDecoderTests.cs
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

using System.IO;
using System.Linq;
using System.Text;
using Utah.Udot.Atspm.Exceptions;
using Utah.Udot.Atspm.Infrastructure.Services.EventLogDecoders;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ServiceTests.EventLogDecoderTests
{
    /// <summary>
    /// Unit tests for <see cref="MaxtimeToIndianaDecoder"/>.
    /// </summary>
    public class MaxtimeToIndianaDecoderTests : EventLogDecoderTestsBase<MaxtimeToIndianaDecoder>
    {
        [Fact]
        [Trait("Category", "Unit")]
        public void Decode_SyntheticValidXml_DecodesExpectedIndianaEvents()
        {
            const string xml = """
                <EventResponse>
                    <Event EventTypeID="1" Parameter="2" TimeStamp="2026-12-07T13:30:01.5" />
                    <Event EventTypeID="131" Parameter="5" TimeStamp="2026-12-07T13:31:00.0" />
                </EventResponse>
                """;

            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
            var sut = CreateDecoder();

            var results = sut.Decode(CreateDevice("7115"), stream).ToList();

            Assert.Equal(2, results.Count);
            Assert.Contains(results, e => e.EventCode == 1 && e.EventParam == 2 && e.LocationIdentifier == "7115");
            Assert.Contains(results, e => e.EventCode == 131 && e.EventParam == 5 && e.LocationIdentifier == "7115");
        }

        [Fact]
        [Trait("Category", "Unit")]
        public void Decode_MalformedXml_ThrowsEventLogDecoderException()
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<EventResponse><Broken"));
            var sut = CreateDecoder();

            Assert.Throws<EventLogDecoderException>(() => sut.Decode(CreateDevice(), stream));
        }

        [Fact]
        [Trait("Category", "Unit")]
        public void Decode_XmlWithNoEventNodes_ReturnsEmpty()
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<EventResponse></EventResponse>"));
            var sut = CreateDecoder();

            var results = sut.Decode(CreateDevice("7115"), stream).ToList();

            Assert.Empty(results);
        }

        [Fact]
        [Trait("Category", "Unit")]
        public void Decode_EventMissingRequiredAttributes_ThrowsEventLogDecoderException()
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<EventResponse><Event EventTypeID=\"1\" /></EventResponse>"));
            var sut = CreateDecoder();

            Assert.Throws<EventLogDecoderException>(() => sut.Decode(CreateDevice("7115"), stream));
        }
    }
}
