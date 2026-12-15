#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ServiceTests.EventLogDecoderTests/AscToIndianaDecoderTests.cs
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
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Utah.Udot.Atspm.Infrastructure.Services.EventLogDecoders;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ServiceTests.EventLogDecoderTests
{
    /// <summary>
    /// Unit tests for <see cref="AscToIndianaDecoder"/>.
    /// </summary>
    public class AscToIndianaDecoderTests : EventLogDecoderTestsBase<AscToIndianaDecoder>
    {
        private static MemoryStream BuildSyntheticAscStream(DateTime startTime, params (byte Code, byte Param, short TenthsOffset)[] events)
        {
            var ms = new MemoryStream();
            var header = $"{startTime:MM-dd-yyyy HH:mm:ss}.0\nRes\nInt\n10.0.0.1\n00:11:22\nBegin\n1,2,3\n";
            var headerBytes = Encoding.ASCII.GetBytes(header);
            ms.Write(headerBytes, 0, headerBytes.Length);

            foreach (var (code, param, tenths) in events)
            {
                var offsetBytes = BitConverter.GetBytes(tenths);
                Array.Reverse(offsetBytes);
                ms.WriteByte(code);
                ms.WriteByte(param);
                ms.Write(offsetBytes, 0, 2);
            }

            ms.Position = 0;
            return ms;
        }

        [Fact]
        [Trait("Category", "Unit")]
        public void Decode_SyntheticValidStream_DecodesExpectedIndianaEvents()
        {
            var start = new DateTime(2026, 12, 7, 13, 30, 0);
            using var stream = BuildSyntheticAscStream(start, (1, 2, 15), (131, 4, 30));
            var sut = CreateDecoder();

            var results = sut.Decode(CreateDevice("7115"), stream).ToList();

            Assert.Equal(2, results.Count);
            Assert.Contains(results, e => e.LocationIdentifier == "7115" && e.EventCode == 1 && e.EventParam == 2 && e.Timestamp == start.AddSeconds(1.5));
            Assert.Contains(results, e => e.LocationIdentifier == "7115" && e.EventCode == 131 && e.EventParam == 4 && e.Timestamp == start.AddSeconds(3.0));
        }

        [Fact]
        [Trait("Category", "Unit")]
        public void Decode_InvalidHeaderOrTruncatedStream_ReturnsEmpty()
        {
            var sut = CreateDecoder();
            using var invalidHeader = new MemoryStream(Encoding.ASCII.GetBytes("NOT-A-VALID-TIMESTAMP-HEADER"));

            var results = sut.Decode(CreateDevice("7115"), invalidHeader).ToList();

            Assert.Empty(results);
        }

        [Fact]
        [Trait("Category", "Unit")]
        public void Decompress_ZlibDeflateStream_DecompressesPayload()
        {
            var sut = CreateDecoder();
            var expected = Encoding.ASCII.GetBytes("synthetic-asc-payload");
            using var compressed = new MemoryStream();
            compressed.WriteByte(0x78);
            compressed.WriteByte(0x9C);
            using (var deflate = new DeflateStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
            {
                deflate.Write(expected, 0, expected.Length);
            }
            compressed.Position = 0;

            using var result = sut.Decompress(compressed);
            using var reader = new StreamReader(result, Encoding.ASCII);

            Assert.Equal("synthetic-asc-payload", reader.ReadToEnd());
        }
    }
}
