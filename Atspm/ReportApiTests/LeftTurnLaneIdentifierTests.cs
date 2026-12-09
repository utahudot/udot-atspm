using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Utah.Udot.Atspm.Business.LeftTurnGapReport;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.MeasureOptions;
using Utah.Udot.Atspm.ReportApi.Controllers;
using Utah.Udot.Atspm.ReportApi.ReportServices;
using Utah.Udot.Atspm.Repositories.AggregationRepositories;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;

namespace ReportApiTests;

public class LeftTurnLaneIdentifierTests
{
    [Theory]
    [InlineData("1", 1, 41, true)]
    [InlineData("1,2", 2, 41, false)]
    [InlineData("1,2,3", 3, 53, false)]
    public async Task ReportEndpointsUseTheSameOpposingLaneCount(
        string identifiers, int expectedLanes, int expectedCapacity, bool expectedCrossProductReview)
    {
        const string locationIdentifier = "1001";
        var start = new DateTime(2026, 9, 8);
        var end = start.AddHours(23);
        var days = new[] { (int)start.DayOfWeek };
        var location = new Location { LocationIdentifier = locationIdentifier };
        var left = new Approach
        {
            Id = 1, Location = location, ProtectedPhaseNumber = 1,
            DirectionType = new DirectionType { Abbreviation = "EB" },
            Detectors = [Detector(1, 1, MovementTypes.L, ["1"])]
        };
        var opposing = new Approach
        {
            Id = 2, Location = location, ProtectedPhaseNumber = 2,
            DirectionType = new DirectionType { Abbreviation = "WB" },
            Detectors = [Detector(2, 2, MovementTypes.T, identifiers.Split(','))]
        };
        location.Approaches = [left, opposing];

        var locations = new Mock<ILocationRepository>();
        locations.Setup(repository => repository.GetLatestVersionOfLocation(locationIdentifier, start)).Returns(location);
        var detectorCounts = new[] { start.AddHours(8), start.AddHours(16) }.SelectMany(time => new[]
        {
            new DetectorEventCountAggregation { ApproachId = 1, DetectorPrimaryId = 1, Start = time, EventCount = 100 },
            new DetectorEventCountAggregation { ApproachId = 2, DetectorPrimaryId = 2, Start = time, EventCount = 150 }
        }).ToList();
        var counts = new Mock<IDetectorEventCountAggregationRepository>();
        counts.Setup(repository => repository.GetAggregationsBetweenDates(locationIdentifier, start, It.IsAny<DateTime>()))
            .Returns(detectorCounts);
        var gaps = new Mock<IPhaseLeftTurnGapAggregationRepository>();
        gaps.Setup(repository => repository.GetAggregationsBetweenDates(locationIdentifier, start, end))
            .Returns(new List<PhaseLeftTurnGapAggregation>
            {
                new() { Start = start.AddHours(8), SumGapDuration1 = 41, SumGapDuration2 = 53 }
            });

        var common = new LeftTurnReportService();
        var volumeService = new LeftTurnVolumeService(locations.Object, counts.Object, new VolumeService(common),
            NullLogger<LeftTurnSplitFailService>.Instance);
        var gapService = new LeftTurnGapDurationService(locations.Object, gaps.Object, counts.Object,
            new GapDurationService(common), common, NullLogger<LeftTurnGapDurationService>.Instance);
        var combinedService = new LeftTurnGapReportService(null!, locations.Object, counts.Object, null!, null!, null!,
            null!, gaps.Object, common, null!, gapService, null!, null!, volumeService,
            NullLogger<LeftTurnGapReportDataCheckService>.Instance);

        var volume = new LeftTurnVolumeController(volumeService, NullLogger<LeftTurnVolumeController>.Instance)
        {
            ControllerContext = Context("LeftTurnVolume")
        };
        var gap = new LeftTurnGapDurationController(gapService, NullLogger<LeftTurnGapDurationController>.Instance)
        {
            ControllerContext = Context("LeftTurnGapDuration")
        };
        var combined = new LeftTurnGapReportController(combinedService, NullLogger<LeftTurnGapReportController>.Instance)
        {
            ControllerContext = Context("LeftTurnGapReport")
        };

        var volumeResponse = await volume.GetReportData(new VolumeOptions
        {
            LocationIdentifier = locationIdentifier, Start = start, End = end, EndHour = 23, ApproachId = 1, DaysOfWeek = days
        });
        var gapResponse = await gap.GetReportData(new GapDurationOptions
        {
            LocationIdentifier = locationIdentifier, Start = start, End = end, EndHour = 23, ApproachId = 1, DaysOfWeek = days
        });
        var combinedResponse = await combined.GetReportData(new LeftTurnGapReportOptions
        {
            LocationIdentifier = locationIdentifier, Start = start, End = end, EndHour = 23, ApproachIds = [1],
            DaysOfWeek = days, GetGapReport = true, GetConflictingVolume = true
        });

        var volumeResult = Unwrap(volumeResponse);
        var gapResult = Unwrap(gapResponse);
        var combinedResult = Assert.Single(Unwrap(combinedResponse));
        Assert.Equal(expectedLanes, volumeResult.OpposingLanes);
        Assert.Equal(expectedCrossProductReview, volumeResult.CrossProductReview);
        Assert.Equal(200, volumeResult.LeftTurnVolume);
        Assert.Equal(300, volumeResult.OpposingThroughVolume);
        Assert.Equal(expectedCapacity, gapResult.Capacity);
        Assert.Equal(volumeResult.OpposingLanes, combinedResult.OpposingLanes);
        Assert.Equal(volumeResult.CrossProductReview, combinedResult.CrossProductReview);
        Assert.Equal(gapResult.Capacity, combinedResult.Capacity);
        Assert.Equal(gapResult.Demand, combinedResult.Demand);
    }

    [Fact]
    public void OpposingLaneCountDeduplicatesWithinApproachAndFallsBackForIncompleteApproaches()
    {
        var location = new Location
        {
            Approaches =
            [
                new Approach { Id = 1, ProtectedPhaseNumber = 2, Detectors =
                    [Detector(1, 1, MovementTypes.T, ["1", "BUS"]), Detector(2, 1, MovementTypes.TR, [" bus ", "2"])] },
                new Approach { Id = 2, ProtectedPhaseNumber = 2, Detectors =
                    [Detector(3, 2, MovementTypes.T, ["1", "2", "3"]), Detector(4, 2, MovementTypes.TL, [])] },
                new Approach { Id = 3, ProtectedPhaseNumber = 2, Detectors = [Detector(5, 3, MovementTypes.T, ["1"])] }
            ]
        };
        var service = new GapDurationService(new LeftTurnReportService());
        Assert.Equal(6, service.GetNumberOfOpposingLanes(location, 2));
        Assert.Equal(0, service.GetNumberOfOpposingLanes(location, 6));
    }

    private static Detector Detector(int id, int approachId, MovementTypes movement, IEnumerable<string> identifiers) => new()
    {
        Id = id,
        ApproachId = approachId,
        MovementType = movement,
        LaneIdentifiers = identifiers.ToList(),
        DetectionTypes = [new DetectionType { Id = DetectionTypes.LLC }]
    };

    private static ControllerContext Context(string controller) => new()
    {
        HttpContext = new DefaultHttpContext(),
        RouteData = new() { Values = { ["controller"] = controller } }
    };

    private static T Unwrap<T>(ActionResult<T> result)
    {
        Assert.True(result.Result is OkObjectResult, (result.Result as ObjectResult)?.Value?.ToString());
        return Assert.IsAssignableFrom<T>(((OkObjectResult)result.Result!).Value);
    }
}
