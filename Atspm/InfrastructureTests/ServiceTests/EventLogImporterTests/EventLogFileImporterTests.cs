#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.Atspm.InfrastructureTests.ServiceTests.EventLogImporterTests/EventLogFileImporterTests.cs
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

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Common;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Infrastructure.Configuration;
using Utah.Udot.Atspm.Infrastructure.Services.EventLogImporters;
using Utah.Udot.Atspm.Services;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ServiceTests.EventLogImporterTests
{
    /// <summary>
    /// Unit tests for <see cref="EventLogFileImporter"/>.
    /// </summary>
    public class EventLogFileImporterTests : ExecutableServiceTestsBase<EventLogFileImporter, Tuple<Device, FileInfo>, Tuple<Device, EventLogModelBase>, ControllerDecodeProgress>, IDisposable
    {
        private readonly string _validTempFile;

        /// <summary>
        /// Initializes a new instance of <see cref="EventLogFileImporterTests"/>.
        /// </summary>
        public EventLogFileImporterTests()
        {
            _validTempFile = Path.Combine(Path.GetTempPath(), $"atspm-valid-{Guid.NewGuid():N}.dat");
            File.WriteAllText(_validTempFile, "payload");
        }

        /// <inheritdoc/>
        protected override EventLogFileImporter CreateService() => CreateSut([new FakeDecoderA()], deleteSource: false);

        /// <inheritdoc/>
        protected override Tuple<Device, FileInfo> CreateValidInput() => Tuple.Create(CreateDevice(nameof(FakeDecoderA)), new FileInfo(_validTempFile));

        /// <inheritdoc/>
        protected override Tuple<Device, FileInfo> CreateInvalidInput() => Tuple.Create(CreateDevice(nameof(FakeDecoderA)), new FileInfo(Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.dat")));

        /// <inheritdoc/>
        public void Dispose()
        {
            if (File.Exists(_validTempFile))
            {
                File.Delete(_validTempFile);
            }
        }
        private sealed class FakeDecoderA : IEventLogDecoder
        {
            public List<EventLogModelBase> EventsToReturn { get; set; } = [];
            public bool ThrowCancel { get; set; }
            public bool IsCompressedResult { get; set; }

            public bool IsCompressed(Stream stream) => IsCompressedResult;
            public bool IsEncoded(Stream stream) => false;
            public Stream Decompress(Stream stream) => new MemoryStream([1, 2, 3]);

            public IEnumerable<EventLogModelBase> Decode(Device device, Stream stream, CancellationToken cancelToken = default)
            {
                if (ThrowCancel) throw new OperationCanceledException(cancelToken);
                return EventsToReturn;
            }
        }

        private sealed class FakeDecoderB : IEventLogDecoder
        {
            public List<EventLogModelBase> EventsToReturn { get; set; } = [];

            public bool IsCompressed(Stream stream) => false;
            public bool IsEncoded(Stream stream) => false;
            public Stream Decompress(Stream stream) => stream;

            public IEnumerable<EventLogModelBase> Decode(Device device, Stream stream, CancellationToken cancelToken = default)
            {
                return EventsToReturn;
            }
        }

        private static EventLogFileImporter CreateSut(
            IEnumerable<IEventLogDecoder> decoders,
            bool deleteSource = true,
            DateTime? earliestDate = null)
        {
            var config = new EventLogImporterConfiguration
            {
                DeleteSource = deleteSource,
                EarliestAcceptableDate = earliestDate ?? new DateTime(2020, 1, 1)
            };

            var options = new Mock<IOptionsSnapshot<EventLogImporterConfiguration>>();
            options.Setup(o => o.Get(nameof(EventLogFileImporter))).Returns(config);
            options.SetupGet(o => o.Value).Returns(config);

            var log = new Mock<ILogger<IEventLogImporter>>();
            return new EventLogFileImporter(decoders, log.Object, options.Object);
        }

        private static Device CreateDevice(params string[] decoders)
        {
            return new Device
            {
                Id = 1,
                DeviceIdentifier = "7115",
                Location = new Location { LocationIdentifier = "7115" },
                DeviceConfiguration = new DeviceConfiguration { Decoders = decoders }
            };
        }

        [Fact]
        public async Task Execute_NullParameterOrNullDeviceOrMissingFile_ThrowsExpectedExceptions()
        {
            using var sut = CreateSut([]);
            var missing = new FileInfo(Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.dat"));

            await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            {
                await foreach (var _ in sut.Execute(null)) { }
            });

            await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            {
                await foreach (var _ in sut.Execute(Tuple.Create<Device, FileInfo>(null, missing))) { }
            });

            await Assert.ThrowsAsync<FileNotFoundException>(async () =>
            {
                await foreach (var _ in sut.Execute(Tuple.Create(CreateDevice(nameof(FakeDecoderA)), missing))) { }
            });
        }

        [Fact]
        public async Task Execute_MultipleDecodersWithDeleteSource_RunsAllDecodersBeforeDeletingFile()
        {
            var tempFile = Path.Combine(Path.GetTempPath(), $"atspm-imp-{Guid.NewGuid():N}.dat");
            await File.WriteAllTextAsync(tempFile, "payload");

            try
            {
                var now = DateTime.Now.AddMinutes(-5);
                var decoderA = new FakeDecoderA
                {
                    IsCompressedResult = true,
                    EventsToReturn =
                    [
                        new IndianaEvent { LocationIdentifier = "7115", EventCode = 1, EventParam = 2, Timestamp = now },
                        new IndianaEvent { LocationIdentifier = "7115", EventCode = 1, EventParam = 3, Timestamp = new DateTime(1999, 1, 1) }
                    ]
                };
                var decoderB = new FakeDecoderB
                {
                    EventsToReturn =
                    [
                        new IndianaEvent { LocationIdentifier = "7115", EventCode = 131, EventParam = 4, Timestamp = now }
                    ]
                };

                using var sut = CreateSut([decoderA, decoderB], deleteSource: true);
                var device = CreateDevice(nameof(FakeDecoderA), nameof(FakeDecoderB));

                var results = new List<Tuple<Device, EventLogModelBase>>();
                await foreach (var item in sut.Execute(Tuple.Create(device, new FileInfo(tempFile))))
                {
                    results.Add(item);
                }

                Assert.Equal(2, results.Count);
                Assert.False(File.Exists(tempFile));
            }
            finally
            {
                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }
            }
        }

        [Fact]
        public async Task Execute_WhenCancelledInDecoder_PropagatesOperationCanceledException()
        {
            var tempFile = Path.Combine(Path.GetTempPath(), $"atspm-imp-cancel-{Guid.NewGuid():N}.dat");
            await File.WriteAllTextAsync(tempFile, "payload");

            try
            {
                var decoder = new FakeDecoderA { ThrowCancel = true };
                using var sut = CreateSut([decoder], deleteSource: true);
                var device = CreateDevice(nameof(FakeDecoderA));

                await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                {
                    await foreach (var _ in sut.Execute(Tuple.Create(device, new FileInfo(tempFile)))) { }
                });
            }
            finally
            {
                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }
            }
        }
    }
}
