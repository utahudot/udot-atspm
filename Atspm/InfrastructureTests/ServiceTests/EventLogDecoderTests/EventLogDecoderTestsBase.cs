#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ServiceTests.EventLogDecoderTests/EventLogDecoderTestsBase.cs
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
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Infrastructure.Services.EventLogDecoders;
using Utah.Udot.Atspm.InfrastructureTests.Attributes;
using Utah.Udot.Atspm.Services;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ServiceTests.EventLogDecoderTests
{
    /// <summary>
    /// Base test suite verifying <see cref="IEventLogDecoder"/> and <see cref="EventLogDecoderBase{T}"/> contracts
    /// for any concrete decoder implementation.
    /// </summary>
    /// <typeparam name="TDecoder">The concrete <see cref="IEventLogDecoder"/> type under test.</typeparam>
    [Trait("Feature", "EventLogDecoders")]
    [Trait("Interface", nameof(IEventLogDecoder))]
    public abstract class EventLogDecoderTestsBase<TDecoder> where TDecoder : class, IEventLogDecoder, new()
    {
        /// <summary>
        /// Creates a new instance of the decoder under test.
        /// </summary>
        protected virtual TDecoder CreateDecoder() => new();

        /// <summary>
        /// Creates a sample <see cref="Device"/> associated with the specified location identifier.
        /// </summary>
        /// <param name="locationId">Location identifier.</param>
        protected static Device CreateDevice(string locationId = "7115")
        {
            return new Device
            {
                Id = 1,
                DeviceIdentifier = locationId,
                Location = new Location { LocationIdentifier = locationId }
            };
        }

        [Fact]
        [Trait("Category", "Unit")]
        public void Decode_NullDevice_ThrowsArgumentNullException()
        {
            var sut = CreateDecoder();
            using var stream = new MemoryStream([1, 2, 3]);

            Assert.Throws<ArgumentNullException>(() => sut.Decode(null, stream));
        }

        [Fact]
        [Trait("Category", "Unit")]
        public void Decode_EmptyStream_ThrowsInvalidDataException()
        {
            var sut = CreateDecoder();
            using var empty = new MemoryStream();

            Assert.Throws<InvalidDataException>(() => sut.Decode(CreateDevice(), empty));
        }

        [Fact]
        [Trait("Category", "Unit")]
        public void Decode_CancelledToken_ThrowsOperationCanceledException()
        {
            var sut = CreateDecoder();
            using var stream = new MemoryStream([1, 2, 3]);
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Assert.Throws<OperationCanceledException>(() => sut.Decode(CreateDevice(), stream, cts.Token));
        }

        [Fact]
        [Trait("Category", "Unit")]
        public void IsCompressed_PlainAndGzipStreams_ReturnsExpectedResult()
        {
            var sut = CreateDecoder();
            using var plain = new MemoryStream(Encoding.ASCII.GetBytes("plain ascii text"));
            using var gzipped = new MemoryStream();
            using (var gz = new GZipStream(gzipped, CompressionLevel.Fastest, leaveOpen: true))
            {
                var payload = Encoding.ASCII.GetBytes("compressed payload");
                gz.Write(payload, 0, payload.Length);
            }
            gzipped.Position = 0;

            Assert.False(sut.IsCompressed(plain));
            Assert.True(sut.IsCompressed(gzipped));
        }

        [Fact]
        [Trait("Category", "Unit")]
        public void IsEncoded_AsciiAndBinaryStreams_ReturnsExpectedResult()
        {
            var sut = CreateDecoder();
            using var ascii = new MemoryStream(Encoding.ASCII.GetBytes("ASCII-123"));
            using var binary = new MemoryStream([0x10, 0x20, 0x80, 0xFF]);

            Assert.False(sut.IsEncoded(ascii));
            Assert.True(sut.IsEncoded(binary));
        }

        [Theory]
        [EncodedControllerTestFiles]
        [Trait("Category", "Integration")]
        [Trait("Requires", "TestData")]
        public void Decode_TestDataFilesForDecoder_ReturnsEvents(FileInfo file)
        {
            var sut = CreateDecoder();
            using var rawStream = new MemoryStream(File.ReadAllBytes(file.FullName));
            Stream decompressed = null;

            try
            {
                var decodeStream = sut.IsCompressed(rawStream)
                    ? (decompressed = sut.Decompress(rawStream))
                    : rawStream;

                var events = sut.Decode(CreateDevice("7115"), decodeStream).ToList();

                Assert.NotEmpty(events);
                Assert.All(events, e => Assert.Equal("7115", e.LocationIdentifier));
            }
            finally
            {
                decompressed?.Dispose();
            }
        }
    }

    /// <summary>
    /// Assembly-scanning contract tests automatically run against every concrete <see cref="IEventLogDecoder"/> in Infrastructure.
    /// </summary>
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogDecoders")]
    [Trait("Interface", nameof(IEventLogDecoder))]
    public class EventLogDecoderDiscoveryTests
    {
        /// <summary>
        /// Discovers all concrete <see cref="IEventLogDecoder"/> types with a parameterless constructor in the Infrastructure assembly.
        /// </summary>
        public static IEnumerable<object[]> DiscoverDecoders()
        {
            var assembly = typeof(AscToIndianaDecoder).Assembly;
            return assembly.GetTypes()
                .Where(t => !t.IsAbstract && !t.IsInterface && typeof(IEventLogDecoder).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
                .OrderBy(t => t.Name)
                .Select(t => new object[] { t });
        }

        [Theory]
        [MemberData(nameof(DiscoverDecoders))]
        public void AllDecoders_EnforceNullDeviceEmptyStreamAndCancellationGuards(Type decoderType)
        {
            var decoder = (IEventLogDecoder)Activator.CreateInstance(decoderType);
            var device = new Device { Id = 1, Location = new Location { LocationIdentifier = "7115" } };
            using var empty = new MemoryStream();
            using var nonEmpty = new MemoryStream([1, 2, 3]);
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Assert.NotNull(decoder);
            Assert.Throws<ArgumentNullException>(() => decoder.Decode(null, nonEmpty));
            Assert.Throws<InvalidDataException>(() => decoder.Decode(device, empty));
            Assert.Throws<OperationCanceledException>(() => decoder.Decode(device, nonEmpty, cts.Token));
        }
    }
}
