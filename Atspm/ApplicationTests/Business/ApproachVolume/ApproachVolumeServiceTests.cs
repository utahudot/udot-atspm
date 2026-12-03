using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Utah.Udot.Atspm.Business.ApproachVolume;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Data.Models.MeasureOptions;
using Xunit;

namespace Utah.Udot.Atspm.ApplicationTests.Business.ApproachVolume;

public class ApproachVolumeServiceTests
{
    private static readonly DateTime Start = new(2026, 12, 1, 8, 0, 0);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(10)]
    [InlineData(12)]
    [InlineData(15)]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(60)]
    public void ValidBinSizes_PassRequestValidationAndPreservePeakHourFactors(int binSize)
    {
        var options = new ApproachVolumeOptions { BinSize = binSize };
        Assert.True(Validator.TryValidateObject(options, new ValidationContext(options), new List<ValidationResult>(), true));
        var binCount = 60 / binSize;
        var primary = Enumerable.Range(0, binCount)
            .SelectMany(index => EventsAt(index * binSize, index == binCount - 1 ? 30 : 10)).ToList();
        var opposing = primary.Concat(primary).ToList();

        var result = GetChartData(binSize, primary, opposing);

        var expectedVolume = (binCount - 1) * 10 + 30;
        var expectedFactor = expectedVolume / (30.0 * binCount);
        Assert.Equal(expectedVolume, result.SummaryData.PrimaryPeakHourVolume);
        Assert.Equal(expectedVolume * 2, result.SummaryData.OpposingPeakHourVolume);
        Assert.Equal(expectedVolume * 3, result.SummaryData.PeakHourVolume);
        Assert.Equal(expectedFactor, result.SummaryData.PrimaryPeakHourFactor, 10);
        Assert.Equal(expectedFactor, result.SummaryData.OpposingPeakHourFactor, 10);
        Assert.Equal(expectedFactor, result.SummaryData.PeakHourFactor, 10);
    }

    [Theory]
    [InlineData(-7)]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(11)]
    [InlineData(59)]
    [InlineData(61)]
    [InlineData(120)]
    public void InvalidBinSizes_FailRequestValidationWithBinSizeError(int binSize)
    {
        var options = new ApproachVolumeOptions { BinSize = binSize };
        var errors = new List<ValidationResult>();

        Assert.False(Validator.TryValidateObject(options, new ValidationContext(options), errors, true));

        var error = Assert.Single(errors);
        Assert.Equal(new[] { nameof(ApproachVolumeOptions.BinSize) }, error.MemberNames);
        if (binSize == 7)
            Assert.Equal("Bin size must divide evenly into 60 minutes.", error.ErrorMessage);
    }

    [Theory]
    [InlineData(-7)]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(11)]
    [InlineData(59)]
    [InlineData(61)]
    [InlineData(120)]
    public void GetChartData_InvalidBinSizes_AreRejectedEvenWhenRequestValidationIsBypassed(int binSize)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            GetChartData(binSize, EventsAt(0, 10).ToList(), EventsAt(0, 20).ToList()));

        Assert.Equal(nameof(ApproachVolumeOptions.BinSize), exception.ParamName);
        Assert.Contains("divide evenly into 60 minutes", exception.Message);
    }

    private static IEnumerable<IndianaEvent> EventsAt(int minute, int count) =>
        Enumerable.Range(0, count).Select(_ => new IndianaEvent
        {
            Timestamp = Start.AddMinutes(minute).AddSeconds(1),
            EventCode = 82,
            EventParam = 1
        });

    private static ApproachVolumeResult GetChartData(int binSize, List<IndianaEvent> primary, List<IndianaEvent> opposing) =>
        new ApproachVolumeService().GetChartData(
            new ApproachVolumeOptions { LocationIdentifier = "7115", Start = Start, End = Start.AddHours(1), BinSize = binSize },
            new Location { LocationIdentifier = "7115" },
            primary, opposing, new List<Approach>(), new List<Approach>(), 0,
            new DetectionType { Id = DetectionTypes.AC }, DirectionTypes.NB, DirectionTypes.SB);
}
