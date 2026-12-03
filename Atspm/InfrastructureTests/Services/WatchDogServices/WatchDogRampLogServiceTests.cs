#region license
// Copyright 2026 Utah Departement of Transportation
// for InfrastructureTests - Utah.Udot.ATSPM.Infrastructure.Services.WatchDogServices.Tests/WatchDogRampLogServiceTests.cs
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
using Moq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Business.Watchdog;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Repositories.EventLogRepositories;
using Xunit;

namespace Utah.Udot.ATSPM.Infrastructure.Services.WatchDogServices.Tests
{
    public class WatchDogRampLogServiceTests
    {
        private readonly Mock<IIndianaEventLogRepository> _controllerEventLogRepositoryMock;
        private readonly Mock<ILogger<WatchDogRampLogService>> _loggerMock;
        private readonly WatchDogRampLogService _watchDogRampLogService;

        public WatchDogRampLogServiceTests()
        {
            _controllerEventLogRepositoryMock = new Mock<IIndianaEventLogRepository>();
            _loggerMock = new Mock<ILogger<WatchDogRampLogService>>();

            _watchDogRampLogService = new WatchDogRampLogService(
                _controllerEventLogRepositoryMock.Object,
                _loggerMock.Object
            );
        }

        [Fact]
        public void Constructor_Should_Create_Instance()
        {
            Assert.NotNull(_watchDogRampLogService);
        }

        [Fact]
        public async Task GetWatchDogIssues_Should_ReturnEmptyList_WhenLocationsEmpty()
        {
            // Arrange
            var options = new WatchdogRampLoggingOptions();
            var locations = new List<Location>();

            // Act
            var result = await _watchDogRampLogService.GetWatchDogIssues(options, locations, CancellationToken.None);

            // Assert
            Assert.NotNull(result);
            Assert.Empty(result);
        }

        [Fact]
        public void CheckRampMissedDetectorHits_Should_AddError_WhenNoEventsDetected()
        {
            // Arrange
            var options = new WatchdogRampLoggingOptions
            {
                RampMissedDetectorHitsStartScanDate = DateTime.Today.AddHours(6),
                RampMissedDetectorHitsEndScanDate = DateTime.Today.AddHours(9),
                RampMissedDetectorHitStartHour = 6,
                RampMissedDetectorHitEndHour = 9,
                RampMissedEventsThreshold = 0,
                RampDetectorStartHour = 6,
                RampDetectorEndHour = 9,
                LowHitRampThreshold = 0
            };

            var detector = new Detector
            {
                Id = 1,
                DetectorChannel = 1,
                DetectionTypes = new List<DetectionType>
        {
            new DetectionType { Id = (DetectionTypes)8 } // valid type
        }
            };

            var approach = new Approach
            {
                Id = 1,
                LocationId = 1,
                Detectors = new List<Detector> { detector } // detectors belong to approach
            };

            var location = new Location
            {
                Id = 1,
                LocationIdentifier = "LOC1",
                LocationTypeId = 2, // RM type required
                Approaches = new List<Approach> { approach } // approaches belong to location
            };

            var errors = new ConcurrentBag<WatchDogLogEvent>();
            var events = new List<IndianaEvent>(); // empty -> should trigger RampMissedDetectorHits

            // Act
            _watchDogRampLogService.CheckRampMissedDetectorHits(location, options, events, errors);

            // Assert
            Assert.Single(errors);
            var error = errors.First();
            Assert.Equal(WatchDogIssueTypes.RampMissedDetectorHits, error.IssueType);
            Assert.Equal(detector.Id, error.ComponentId);
            //Assert.Contains("No events received", error.Message);
        }

        [Fact]
        public void CheckRampMissedDetectorHits_Should_NotAddError_WhenRampMainlineMetricsExist()
        {
            // Arrange
            var options = new WatchdogRampLoggingOptions
            {
                RampMissedDetectorHitsStartScanDate = DateTime.Today.AddHours(6),
                RampMissedDetectorHitsEndScanDate = DateTime.Today.AddHours(7),
                RampMissedDetectorHitStartHour = 6,
                RampMissedDetectorHitEndHour = 7,
                RampMissedEventsThreshold = 0,
                RampDetectorStartHour = 6,
                RampDetectorEndHour = 7,
                LowHitRampThreshold = 0
            };

            var detector = new Detector
            {
                Id = 1,
                DetectorChannel = 1,
                DetectionTypes = new List<DetectionType>
        {
            new DetectionType { Id = (DetectionTypes)8 } // valid type
        }
            };

            var approach = new Approach
            {
                Id = 1,
                LocationId = 1,
                Detectors = new List<Detector> { detector } // detectors belong to approach
            };

            var location = new Location
            {
                Id = 1,
                LocationIdentifier = "LOC1",
                LocationTypeId = 2, // RM type required
                Approaches = new List<Approach> { approach } // approaches belong to location
            };

            var errors = new ConcurrentBag<WatchDogLogEvent>();
            var events = new List<IndianaEvent>();
            var eventCodes = new short[] { 1371, 1372, 1373 };

            for (var timestamp = options.RampMissedDetectorHitStart; timestamp < options.RampMissedDetectorHitEnd; timestamp = timestamp.AddSeconds(20))
            {
                var code = eventCodes[(int)((timestamp - options.RampMissedDetectorHitStart).TotalSeconds / 20) % eventCodes.Length];
                events.Add(new IndianaEvent
                {
                    LocationIdentifier = location.LocationIdentifier,
                    Timestamp = timestamp,
                    EventCode = code,
                    EventParam = (short)(code == 1371 ? 1700 : code == 1372 ? 118 : 116)
                });
            }

            // Act
            _watchDogRampLogService.CheckRampMissedDetectorHits(location, options, events, errors);

            // Assert
            Assert.Empty(errors);
        }

        [Fact]
        public void CheckForLowRampDetectorHits_Should_AddError_WhenHitsBelowThreshold()
        {
            // Arrange
            var options = new WatchdogRampLoggingOptions
            {

                RampMissedDetectorHitsStartScanDate = DateTime.Today.AddHours(6),
                RampMissedDetectorHitsEndScanDate = DateTime.Today.AddHours(9),
                RampMissedEventsThreshold = 0,
                RampDetectorStartHour = 6,
                RampDetectorEndHour = 9,
                LowHitRampThreshold = 5
            };

            var detector = new Detector
            {
                Id = 1,
                DetectorChannel = 1,
                DetectionTypes = new List<DetectionType>
        {
            new DetectionType { Id = (DetectionTypes)8 } // valid detection type
        }
            };

            var approach = new Approach
            {
                Id = 1,
                LocationId = 1,
                Detectors = new List<Detector> { detector }
            };

            var location = new Location
            {
                Id = 1,
                LocationIdentifier = "LOC1",
                LocationTypeId = 2, // required for ramp logic
                Approaches = new List<Approach> { approach }
            };

            var detectorEventCodes = new List<short> { 81, 82 };

            var locationEvents = new List<IndianaEvent>
            {
                new IndianaEvent
                {
                    LocationIdentifier = location.LocationIdentifier,
                    Timestamp = options.RampDetectorStart.AddMinutes(10),
                    EventCode = 81,
                    EventParam = 1
                },
                new IndianaEvent
                {
                    LocationIdentifier = location.LocationIdentifier,
                    Timestamp = options.RampDetectorStart.AddMinutes(20),
                    EventCode = 82,
                    EventParam = 1
                }
                // Only 2 hits, below threshold of 5
            };

            var errors = new ConcurrentBag<WatchDogLogEvent>();

            // Act
            _watchDogRampLogService.CheckForLowRampDetectorHits(
                location,
                options,
                locationEvents,
                errors,
                detectorEventCodes);

            // Assert
            Assert.Single(errors);

            var error = errors.First();
            Assert.Equal(WatchDogIssueTypes.LowRampDetectorHits, error.IssueType);
            Assert.Equal(detector.Id, error.ComponentId);
            //Assert.Contains("CH: 1", error.Message);
        }

        [Fact]
        public void CheckForLowRampDetectorHits_Should_IgnoreHitsOnEndScanDate()
        {
            var startScanDate = new DateTime(2026, 11, 17);
            var endScanDate = new DateTime(2026, 11, 18);
            var options = new WatchdogRampLoggingOptions
            {
                RampMissedDetectorHitsStartScanDate = startScanDate,
                RampMissedDetectorHitsEndScanDate = endScanDate,
                RampDetectorStartHour = 7,
                RampDetectorEndHour = 8,
                LowHitRampThreshold = 10
            };
            var detector = new Detector
            {
                Id = 1,
                DetectorChannel = 1,
                DetectionTypes = new List<DetectionType>
                {
                    new DetectionType { Id = (DetectionTypes)8 }
                }
            };
            var location = new Location
            {
                Id = 1,
                LocationIdentifier = "LOC1",
                LocationTypeId = 2,
                Approaches = new List<Approach>
                {
                    new Approach
                    {
                        Id = 1,
                        LocationId = 1,
                        Detectors = new List<Detector> { detector }
                    }
                }
            };
            var locationEvents = new List<IndianaEvent>();

            for (var hit = 0; hit < 9; hit++)
            {
                locationEvents.Add(new IndianaEvent
                {
                    LocationIdentifier = location.LocationIdentifier,
                    Timestamp = options.RampDetectorStart.AddMinutes(10 + hit),
                    EventCode = 81,
                    EventParam = 1
                });
            }

            for (var hit = 0; hit < 10; hit++)
            {
                locationEvents.Add(new IndianaEvent
                {
                    LocationIdentifier = location.LocationIdentifier,
                    Timestamp = endScanDate.AddHours(7).AddMinutes(10 + hit),
                    EventCode = 81,
                    EventParam = 1
                });
            }

            var errors = new ConcurrentBag<WatchDogLogEvent>();

            _watchDogRampLogService.CheckForLowRampDetectorHits(
                location,
                options,
                locationEvents,
                errors,
                new List<short> { 81, 82 });

            var error = Assert.Single(errors);
            Assert.Equal(WatchDogIssueTypes.LowRampDetectorHits, error.IssueType);
            Assert.Equal(detector.Id, error.ComponentId);
        }

        [Fact]
        public void CheckForLowRampDetectorHits_Should_IgnoreDetectorsWithoutRampDetectionTypes()
        {
            // Arrange
            var options = new WatchdogRampLoggingOptions
            {
                RampMissedDetectorHitsStartScanDate = DateTime.Today.AddHours(6),
                RampMissedDetectorHitsEndScanDate = DateTime.Today.AddHours(9),
                RampMissedEventsThreshold = 0,
                RampDetectorStartHour = 7,
                RampDetectorEndHour = 8,
                LowHitRampThreshold = 5
            };

            var validDetector = new Detector
            {
                Id = 1,
                DetectorChannel = 1,
                DetectionTypes = new List<DetectionType>
                {
                    new DetectionType { Id = DetectionTypes.P }
                }
            };

            var nonRampDetector = new Detector
            {
                Id = 2,
                DetectorChannel = 2,
                DetectionTypes = new List<DetectionType>
                {
                    new DetectionType { Id = DetectionTypes.AC }
                }
            };

            var approach = new Approach
            {
                Id = 1,
                LocationId = 1,
                Detectors = new List<Detector> { validDetector, nonRampDetector }
            };

            var location = new Location
            {
                Id = 1,
                LocationIdentifier = "LOC1",
                LocationTypeId = 2,
                Approaches = new List<Approach> { approach }
            };

            var locationEvents = new List<IndianaEvent>
            {
                new IndianaEvent
                {
                    LocationIdentifier = location.LocationIdentifier,
                    Timestamp = options.RampDetectorStart.AddMinutes(10),
                    EventCode = 81,
                    EventParam = 1
                }
            };

            var errors = new ConcurrentBag<WatchDogLogEvent>();

            // Act
            _watchDogRampLogService.CheckForLowRampDetectorHits(
                location,
                options,
                locationEvents,
                errors,
                new List<short> { 81, 82 });

            // Assert
            Assert.Single(errors);
            Assert.Equal(validDetector.Id, errors.First().ComponentId);
        }

        [Fact]
        public void CheckForLowRampDetectorHits_Should_NotAddError_WhenRampMainlineMetricsExist_AndDetectorHitsAreAboveThreshold()
        {
            var options = new WatchdogRampLoggingOptions
            {
                RampMissedDetectorHitsStartScanDate = DateTime.Today.AddHours(6),
                RampMissedDetectorHitsEndScanDate = DateTime.Today.AddHours(9),
                RampMissedEventsThreshold = 0,
                RampDetectorStartHour = 6,
                RampDetectorEndHour = 9,
                LowHitRampThreshold = 2
            };

            var detector = new Detector
            {
                Id = 1,
                DetectorChannel = 1,
                DetectionTypes = new List<DetectionType>
                {
                    new DetectionType { Id = (DetectionTypes)8 }
                }
            };

            var approach = new Approach
            {
                Id = 1,
                LocationId = 1,
                Detectors = new List<Detector> { detector }
            };

            var location = new Location
            {
                Id = 1,
                LocationIdentifier = "LOC1",
                LocationTypeId = 2,
                Approaches = new List<Approach> { approach }
            };

            var locationEvents = new List<IndianaEvent>
            {
                new IndianaEvent
                {
                    LocationIdentifier = location.LocationIdentifier,
                    Timestamp = options.RampDetectorStart.AddMinutes(1),
                    EventCode = 81,
                    EventParam = 1
                },
                new IndianaEvent
                {
                    LocationIdentifier = location.LocationIdentifier,
                    Timestamp = options.RampDetectorStart.AddMinutes(2),
                    EventCode = 82,
                    EventParam = 1
                },
                new IndianaEvent
                {
                    LocationIdentifier = location.LocationIdentifier,
                    Timestamp = options.RampDetectorStart.AddMinutes(3),
                    EventCode = 1371,
                    EventParam = 1700
                },
                new IndianaEvent
                {
                    LocationIdentifier = location.LocationIdentifier,
                    Timestamp = options.RampDetectorStart.AddMinutes(3),
                    EventCode = 1372,
                    EventParam = 118
                },
                new IndianaEvent
                {
                    LocationIdentifier = location.LocationIdentifier,
                    Timestamp = options.RampDetectorStart.AddMinutes(3),
                    EventCode = 1373,
                    EventParam = 116
                }
            };

            var errors = new ConcurrentBag<WatchDogLogEvent>();

            _watchDogRampLogService.CheckForLowRampDetectorHits(
                location,
                options,
                locationEvents,
                errors,
                new List<short> { 81, 82 });

            Assert.Empty(errors);
        }

        [Fact]
        public async Task GetWatchDogIssues_Should_HonorCancellationToken()
        {
            // Arrange
            var options = new WatchdogRampLoggingOptions();
            var location = new Location { Id = 1, LocationIdentifier = "LOC1" };
            var cts = new CancellationTokenSource();
            cts.Cancel();

            // Act
            var result = await _watchDogRampLogService.GetWatchDogIssues(options, new List<Location> { location }, cts.Token);

            // Assert
            Assert.Empty(result); // Should return immediately due to cancellation
        }


    }
}
