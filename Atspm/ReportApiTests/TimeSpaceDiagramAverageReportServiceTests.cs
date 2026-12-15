#region license
// Copyright 2026 Utah Departement of Transportation
// for ReportApiTests - ReportApiTests/TimeSpaceDiagramAverageReportServiceTests.cs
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

using Moq;
using Utah.Udot.Atspm.Business.Common;
using Utah.Udot.Atspm.Business.TimeSpaceDiagram;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Data.Models.MeasureOptions;
using Utah.Udot.Atspm.Repositories.AggregationRepositories;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.Repositories.EventLogRepositories;
using Utah.Udot.Atspm.ReportApi.ReportServices;

namespace ReportApiTests;

public class TimeSpaceDiagramAverageReportServiceTests
{
    private static readonly DateTime Start = new(2026, 4, 15, 16, 0, 0);

    [Theory]
    [InlineData(2, 6, false, 46, 40, 36, 50)]
    [InlineData(3, 7, false, 76, 12, 84, 10)]
    [InlineData(3, 7, true, 76, 22, 84, 10)]
    public async Task ExecuteAsync_AppliesReferencePointFlowToBothDirections(
        int primaryPhase,
        int opposingPhase,
        bool primaryOverlap,
        double primaryStart,
        double primaryGreen,
        double opposingStart,
        double opposingGreen)
    {
        var primaryDirection = new DirectionType { Abbreviation = "NB" };
        var opposingDirection = new DirectionType { Abbreviation = "SB" };
        var location = new Location { LocationIdentifier = "1001" };
        location.Approaches.Add(new Approach
        {
            Id = 1,
            Location = location,
            ProtectedPhaseNumber = primaryPhase,
            IsProtectedPhaseOverlap = primaryOverlap,
            DirectionType = primaryDirection,
            Mph = 35
        });
        location.Approaches.Add(new Approach
        {
            Id = 2,
            Location = location,
            ProtectedPhaseNumber = opposingPhase,
            DirectionType = opposingDirection,
            Mph = 35
        });
        var routeLocation = new RouteLocation
        {
            RouteId = 1,
            LocationIdentifier = "1001",
            PrimaryPhase = primaryPhase,
            OpposingPhase = opposingPhase,
            PrimaryDirection = primaryDirection,
            OpposingDirection = opposingDirection,
            IsPrimaryOverlap = primaryOverlap,
            NextLocationDistance = new RouteDistance { Distance = 100 }
        };
        var locations = new Mock<ILocationRepository>();
        locations.Setup(repository => repository.GetLatestVersionOfLocation("1001")).Returns(location);
        var routeLocations = new Mock<IRouteLocationsRepository>();
        routeLocations.Setup(repository => repository.GetList())
            .Returns(new[] { routeLocation }.AsQueryable());
        var routes = new Mock<IRouteRepository>();
        routes.Setup(repository => repository.GetList())
            .Returns(new[] { new Route { Id = 1, Name = "Test route" } }.AsQueryable());
        var events = BuildEvents(primaryOverlap);
        var eventRepository = new Mock<IIndianaEventLogRepository>();
        eventRepository.Setup(repository => repository.GetEventsBetweenDates("1001", It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .Returns(events);
        var service = new TimeSpaceDiagramAverageReportService(
            eventRepository.Object,
            locations.Object,
            new PhaseService(),
            routeLocations.Object,
            new PlanService(Mock.Of<ISignalTimingPlanRepository>()),
            new TimeSpaceAverageService(new CycleService()),
            routes.Object);
        var options = new TimeSpaceDiagramAverageOptions
        {
            RouteId = 1,
            StartDate = DateOnly.FromDateTime(Start),
            EndDate = DateOnly.FromDateTime(Start),
            StartTime = TimeOnly.FromDateTime(Start),
            EndTime = TimeOnly.FromDateTime(Start.AddMinutes(5)),
            DaysOfWeek = new[] { (int)Start.DayOfWeek },
            Sequence = new List<LocationWithSequence>
            {
                new() { LocationIdentifier = "1001", Sequence = new[] { new[] { 1, 2, 3, 4 }, new[] { 5, 6, 7, 8 } } }
            },
            CoordinatedPhases = new List<LocationWithCoordPhases>
            {
                new() { LocationIdentifier = "1001", CoordinatedPhases = new[] { 2, 6 } }
            }
        };

        var results = (await service.ExecuteAsync(options, null, default)).ToList();

        Assert.Equal(2, results.Count);
        Assert.All(results, result => Assert.True(result.IsSuccess, result.Error));
        AssertPhase(results.Single(r => r.Result.PhaseType == "Primary").Result, primaryPhase, primaryStart, primaryGreen);
        AssertPhase(results.Single(r => r.Result.PhaseType == "Opposing").Result, opposingPhase, opposingStart, opposingGreen);
    }

    private static void AssertPhase(TimeSpaceDiagramAverageResult result, int phase, double startSeconds, double greenSeconds)
    {
        Assert.Equal(phase, result.PhaseNumber);
        var green = result.CycleAllEvents.First(e => e.Value == 1);
        var yellow = result.CycleAllEvents.First(e => e.Value == 8);
        Assert.Equal(Start.AddSeconds(startSeconds), green.Start);
        Assert.Equal(greenSeconds, (yellow.Start - green.Start).TotalSeconds);
        Assert.Equal(30d, result.Offset);
        Assert.Equal(startSeconds, result.RingOffset);
        var json = System.Text.Json.JsonSerializer.SerializeToElement(result,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        Assert.Equal(startSeconds, json.GetProperty("ringOffset").GetDouble());
        Assert.Equal(30d, json.GetProperty("offset").GetDouble());
    }

    private static List<IndianaEvent> BuildEvents(bool primaryOverlap)
    {
        var events = new List<IndianaEvent> { Event(0, 131, 1), Event(0, 132, 100), Event(0, 133, 30) };
        var programmedSplits = new short[] { 20, 50, 15, 15, 10, 60, 15, 15 };
        var greens = new double[] { 8, 40, 12, 20, 6, 50, 10, 20 };
        for (var index = 0; index < programmedSplits.Length; index++)
        {
            events.Add(Event(0, (short)(134 + index), programmedSplits[index]));
            var phase = (short)(index + 1);
            events.Add(Event(0, 1, phase));
            events.Add(Event(greens[index], 8, phase));
            events.Add(Event(greens[index] + 4, 9, phase));
            events.Add(Event(greens[index] + 6, 11, phase));
            events.Add(Event(100, 1, phase));
        }
        if (primaryOverlap)
        {
            events.AddRange(new[] { Event(0, 61, 3), Event(1, 62, 3), Event(22, 63, 3), Event(26, 64, 3), Event(100, 61, 3) });
        }
        return events.OrderBy(e => e.Timestamp).ToList();
    }

    private static IndianaEvent Event(double seconds, short code, short parameter)
        => new()
        {
            LocationIdentifier = "1001",
            Timestamp = Start.AddSeconds(seconds),
            EventCode = code,
            EventParam = parameter
        };
}
