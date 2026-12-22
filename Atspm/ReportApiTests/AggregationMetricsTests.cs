using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Utah.Udot.Atspm.Business.Aggregation;
using Utah.Udot.Atspm.Business.Aggregation.FilterExtensions;
using Utah.Udot.Atspm.Business.Bins;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Enums;
using Utah.Udot.Atspm.Repositories.AggregationRepositories;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.ReportApi.DataAggregation;

namespace ReportApiTests
{
    // Each metric is built from fake stored records, one location at a time.
    public class AggregationMetricsTests
    {
        private static readonly DateTime Day = new(2026, 10, 1);
        private static readonly ILocationRepository NoLocations = new Mock<ILocationRepository>().Object;

        private static AggregationOptions HourBins(int dataType, int hours = 24) => new()
        {
            Start = Day,
            End = Day.AddHours(hours),
            DataType = dataType,
            SelectedAggregationType = AggregationCalculationType.Sum,
            TimeOptions = new TimeOptions
            {
                Start = Day,
                End = Day.AddHours(hours),
                SelectedBinSize = TimeOptions.BinSize.Hour,
                TimeOption = TimeOptions.TimePeriodOptions.StartToEnd
            }
        };

        // October and November, 06:00 to 09:00. Month bins with a time period come in one container per month.
        private static AggregationOptions MonthBinsOfMornings(int dataType)
        {
            var options = HourBins(dataType);
            options.End = options.TimeOptions.End = new DateTime(2026, 12, 1);
            options.TimeOptions.SelectedBinSize = TimeOptions.BinSize.Month;
            options.TimeOptions.TimeOption = TimeOptions.TimePeriodOptions.TimePeriod;
            options.TimeOptions.TimeOfDayStartHour = 6;
            options.TimeOptions.TimeOfDayStartMinute = 0;
            options.TimeOptions.TimeOfDayEndHour = 9;
            options.TimeOptions.TimeOfDayEndMinute = 0;
            options.TimeOptions.DaysOfWeek = Enum.GetValues<DayOfWeek>().ToList();
            return options;
        }

        private static Approach ApproachOf(int id, DirectionTypes direction, int protectedPhase, int? permissivePhase = null) => new()
        {
            Id = id,
            Description = $"{direction} {protectedPhase}",
            DirectionTypeId = direction,
            DirectionType = new DirectionType { Id = direction },
            ProtectedPhaseNumber = protectedPhase,
            PermissivePhaseNumber = permissivePhase,
            Detectors = new List<Detector>()
        };

        private static Location LocationWith(string identifier, params Approach[] approaches)
        {
            var location = new Location { LocationIdentifier = identifier, Approaches = approaches.ToList() };
            foreach (var approach in approaches)
                approach.Location = location;
            return location;
        }

        private static Location LocationWith(params Approach[] approaches) => LocationWith("7115", approaches);

        // Records are told apart by approach or phase, so every location gets them all.
        private static T RepositoryOf<T, TRecord>(params TRecord[] records)
            where T : class, IAggregationRepository<TRecord>
            where TRecord : AggregationModelBase
        {
            var repository = new Mock<T>();
            repository
                .Setup(r => r.GetAggregationsBetweenDates(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()))
                .Returns(records.ToList());
            return repository.Object;
        }

        private static Bin BinAt(List<BinsContainer> binsContainers, int hour) =>
            binsContainers.Single().Bins.Single(bin => bin.Start == Day.AddHours(hour));

        // The 15 minutes a 07:00 record covers.
        private static (DateTime Start, DateTime End) QuarterHour() =>
            (Day.AddHours(7), Day.AddHours(7).AddMinutes(15));

        // Speed

        private static ApproachSpeedAggregation SpeedAt(int approachId, int minute, int speed85th, int volume, int summedSpeed = 0) => new()
        {
            ApproachId = approachId,
            Start = Day.AddHours(7).AddMinutes(minute),
            End = Day.AddHours(7).AddMinutes(minute + 15),
            Speed85th = speed85th,
            Speed15th = speed85th - 10,
            SpeedVolume = volume,
            SummedSpeed = summedSpeed
        };

        private static ApproachSpeedAggregationOptions SpeedOptions(IApproachSpeedAggregationRepository repository) =>
            new(repository, NoLocations, NullLogger<ApproachSpeedAggregationOptions>.Instance);

        [Fact]
        public void Speed85th_AveragesAnHoursRecordsInsteadOfAddingThem()
        {
            var repository = RepositoryOf<IApproachSpeedAggregationRepository, ApproachSpeedAggregation>(
                SpeedAt(1, 0, 44, 10), SpeedAt(1, 15, 46, 10), SpeedAt(1, 30, 45, 10), SpeedAt(1, 45, 47, 10));
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2));

            var speeds = new SpeedAggregationBySignal(SpeedOptions(repository), location, repository,
                HourBins((int)SpeedAggregationDataTypes.Percentile85Speed));

            Assert.Equal(45.5, BinAt(speeds.BinsContainers, 7).Sum);
        }

        [Fact]
        public void AverageSpeed_WeighsApproachesByVolumeAndSkipsApproachesWithoutData()
        {
            // Northbound 100 vehicles at 40, southbound 300 at 50, eastbound no speed data.
            var repository = RepositoryOf<IApproachSpeedAggregationRepository, ApproachSpeedAggregation>(
                SpeedAt(1, 0, 0, 100, 4000), SpeedAt(2, 0, 0, 300, 15000));
            var location = LocationWith(
                ApproachOf(1, DirectionTypes.NB, 2, permissivePhase: 5),
                ApproachOf(2, DirectionTypes.SB, 6),
                ApproachOf(3, DirectionTypes.EB, 4));

            var speeds = new SpeedAggregationBySignal(SpeedOptions(repository), location, repository,
                HourBins((int)SpeedAggregationDataTypes.AverageSpeed));

            Assert.Equal(3, speeds.ApproachSpeedEvents.Count);
            Assert.Equal(47.5, BinAt(speeds.BinsContainers, 7).Sum);
            Assert.Equal(47.5, BinAt(speeds.BinsContainers, 7).Average);
        }

        [Fact]
        public void SpeedVolume_StillAddsApproaches_CountingAPermissivePhaseApproachOnce()
        {
            var repository = RepositoryOf<IApproachSpeedAggregationRepository, ApproachSpeedAggregation>(
                SpeedAt(1, 0, 0, 100), SpeedAt(2, 0, 0, 300));
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2, permissivePhase: 5), ApproachOf(2, DirectionTypes.SB, 6));

            var speeds = new SpeedAggregationBySignal(SpeedOptions(repository), location, repository,
                HourBins((int)SpeedAggregationDataTypes.SpeedVolume));

            Assert.Equal(400, speeds.Total);
        }

        [Fact]
        public void SpeedByDirection_ReadsTheDirectionsApproaches()
        {
            var repository = RepositoryOf<IApproachSpeedAggregationRepository, ApproachSpeedAggregation>(
                SpeedAt(1, 0, 0, 100), SpeedAt(2, 0, 0, 300));
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2), ApproachOf(2, DirectionTypes.SB, 6));

            var speeds = new SpeedAggregationBySignal(SpeedOptions(repository), location, DirectionTypes.NB, repository,
                HourBins((int)SpeedAggregationDataTypes.SpeedVolume));

            Assert.Equal(100, speeds.Total);
        }

        [Fact]
        public void SpeedRoute_WeighsLocationsByVolume()
        {
            var repository = RepositoryOf<IApproachSpeedAggregationRepository, ApproachSpeedAggregation>(
                SpeedAt(1, 0, 40, 100), SpeedAt(2, 0, 50, 300));
            var first = LocationWith("7115", ApproachOf(1, DirectionTypes.NB, 2));
            var second = LocationWith("7116", ApproachOf(2, DirectionTypes.NB, 2));

            var route = SpeedOptions(repository).GetBinsContainersByRoute(new List<Location> { first, second },
                HourBins((int)SpeedAggregationDataTypes.Percentile85Speed));

            Assert.Equal(47.5, BinAt(route, 7).Sum);
        }

        private class SpeedMetric : ApproachSpeedAggregationOptions
        {
            public SpeedMetric(IApproachSpeedAggregationRepository repository)
                : base(repository, NoLocations, NullLogger<ApproachSpeedAggregationOptions>.Instance) { }

            public AggregationResult ApproachChart(Location location, AggregationOptions options) =>
                GetApproachXAxisChart(location, options);

            public AggregationResult TimeChart(Location location, AggregationOptions options) =>
                GetTimeXAxisApproachSeriesChart(location, options);

            public AggregationResult TimeOfDayChart(Location location, AggregationOptions options) =>
                GetTimeOfDayXAxisApproachSeriesChart(location, options);

            public List<Series> PhaseNumberSeries(List<Location> locations, AggregationOptions options) =>
                GetSignalsXAxisPhaseNumberSeries(locations, options);

            public AggregationResult TimeOfDayDirectionChart(Location location, AggregationOptions options) =>
                GetTimeOfDayXAxisDirectionSeriesChart(location, options);
        }

        [Fact]
        public void Speed_ChartsNoPermissiveSeries()
        {
            // Speed records have no protected or permissive split, so phase 5 would repeat phase 2.
            var repository = RepositoryOf<IApproachSpeedAggregationRepository, ApproachSpeedAggregation>(SpeedAt(1, 0, 0, 100));
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2, permissivePhase: 5));
            var metric = new SpeedMetric(repository);
            var options = HourBins((int)SpeedAggregationDataTypes.SpeedVolume);

            Assert.Single(metric.ApproachChart(location, options).Series.Single().DataPoints);
            Assert.Single(metric.TimeChart(location, options).Series);
            options.SelectedXAxisType = XAxisType.TimeOfDay;
            SignalAggregationMetricOptions.SetTimeOfDayWindow(options);
            Assert.Single(metric.TimeOfDayChart(location, options).Series);
        }

        [Fact]
        public void Speed_ChartsAPermissiveOnlyApproachUnderItsPermissivePhase()
        {
            // A permissive-only left turn has protected phase 0.
            var repository = RepositoryOf<IApproachSpeedAggregationRepository, ApproachSpeedAggregation>(SpeedAt(1, 0, 0, 100));
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 0, permissivePhase: 6));
            var metric = new SpeedMetric(repository);
            var options = HourBins((int)SpeedAggregationDataTypes.SpeedVolume);

            Assert.EndsWith("PH 6", metric.TimeChart(location, options).Series.Single().Identifier);
            Assert.EndsWith("PH 6", metric.ApproachChart(location, options).Series.Single().DataPoints.Single().Identifier);
            var byPhase = metric.PhaseNumberSeries(new List<Location> { location }, options).Single();
            Assert.Equal("Phase 6", byPhase.Identifier);
            Assert.Equal(100, byPhase.DataPoints.Single().Value);
        }

        // The repositories share one database context, which fails when queried in parallel.
        // This repository notes whether a second read starts before the first one finishes.
        private sealed class OverlapWatchingRepository
        {
            private int active;
            public bool Overlapped { get; private set; }
            public Mock<IApproachSpeedAggregationRepository> Mock { get; } = new();

            public OverlapWatchingRepository()
            {
                Mock
                    .Setup(r => r.GetAggregationsBetweenDates(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()))
                    .Returns(() =>
                    {
                        if (Interlocked.Increment(ref active) > 1)
                            Overlapped = true;
                        Thread.Sleep(20);
                        Interlocked.Decrement(ref active);
                        return new List<ApproachSpeedAggregation>();
                    });
            }
        }

        [Fact]
        public void Route_ReadsOneLocationAtATime()
        {
            var repository = new OverlapWatchingRepository();
            var locations = Enumerable.Range(0, 4)
                .Select(i => LocationWith($"71{i}", ApproachOf(i, DirectionTypes.NB, 2)))
                .ToList();

            SpeedOptions(repository.Mock.Object).GetBinsContainersByRoute(locations, HourBins(0));

            Assert.False(repository.Overlapped);
        }

        [Fact]
        public void TimeOfDay_ReadsOneApproachAndDirectionAtATime()
        {
            var repository = new OverlapWatchingRepository();
            var location = LocationWith(
                ApproachOf(1, DirectionTypes.NB, 2), ApproachOf(2, DirectionTypes.SB, 6),
                ApproachOf(3, DirectionTypes.EB, 4), ApproachOf(4, DirectionTypes.WB, 8));
            var metric = new SpeedMetric(repository.Mock.Object);
            var options = HourBins((int)SpeedAggregationDataTypes.SpeedVolume);
            options.SelectedXAxisType = XAxisType.TimeOfDay;
            SignalAggregationMetricOptions.SetTimeOfDayWindow(options);

            metric.TimeOfDayChart(location, options);
            metric.TimeOfDayDirectionChart(location, options);

            Assert.False(repository.Overlapped);
        }

        // Split Fail

        private class SplitFailMetric : ApproachSplitFailAggregationOptions
        {
            public SplitFailMetric(IApproachSplitFailAggregationRepository repository)
                : base(repository, NoLocations, NullLogger<ApproachSplitFailAggregationOptions>.Instance) { }

            public double SumByDirection(Location location, DirectionTypes direction, AggregationOptions options) =>
                GetSumByDirection(location, direction, options);

            public List<Series> DirectionSeries(List<Location> locations, AggregationOptions options) =>
                GetSignalsXAxisDirectionSeries(locations, options);

            public AggregationResult ApproachChart(Location location, AggregationOptions options) =>
                GetApproachXAxisChart(location, options);

            public AggregationResult TimeChart(Location location, AggregationOptions options) =>
                GetTimeXAxisApproachSeriesChart(location, options);

            public AggregationResult TimeOfDayChart(Location location, AggregationOptions options) =>
                GetTimeOfDayXAxisApproachSeriesChart(location, options);

            public List<Series> PhaseNumberSeries(List<Location> locations, AggregationOptions options) =>
                GetSignalsXAxisPhaseNumberSeries(locations, options);
        }

        private static ApproachSplitFailAggregation SplitFailsAt(int approachId, int hour, int splitFailures, bool isProtectedPhase = true) => new()
        {
            ApproachId = approachId,
            IsProtectedPhase = isProtectedPhase,
            Start = Day.AddHours(hour),
            End = Day.AddHours(hour).AddMinutes(15),
            SplitFailures = splitFailures
        };

        [Fact]
        public void SplitFailSumByDirection_ReturnsTheTotal()
        {
            var repository = RepositoryOf<IApproachSplitFailAggregationRepository, ApproachSplitFailAggregation>(
                SplitFailsAt(1, 7, 40), SplitFailsAt(1, 8, 56), SplitFailsAt(2, 7, 1000));
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2), ApproachOf(2, DirectionTypes.SB, 6));

            var sum = new SplitFailMetric(repository).SumByDirection(location, DirectionTypes.NB,
                HourBins((int)SplitFailDataTypes.SplitFailures));

            Assert.Equal(96, sum);
        }

        [Fact]
        public void SplitFailDirectionAverage_IsTheLocationsAverageBin()
        {
            // Two hour bins with 1 and 0 northbound split failures, beside a location with two other directions.
            var repository = RepositoryOf<IApproachSplitFailAggregationRepository, ApproachSplitFailAggregation>(
                SplitFailsAt(1, 0, 1));
            var northboundOnly = LocationWith("7115", ApproachOf(1, DirectionTypes.NB, 2));
            var other = LocationWith("7116", ApproachOf(2, DirectionTypes.SB, 6), ApproachOf(3, DirectionTypes.EB, 4));
            var options = HourBins((int)SplitFailDataTypes.SplitFailures, hours: 2);
            options.SelectedAggregationType = AggregationCalculationType.Average;

            // Directions are charted in the order the locations list them, so northbound comes first.
            var northbound = new SplitFailMetric(repository).DirectionSeries(new List<Location> { northboundOnly, other }, options).First();

            Assert.Equal(0.5, northbound.DataPoints.First().Value);
        }

        [Fact]
        public void SplitFailPhaseNumberAverage_IsTheAverageBin()
        {
            // 1 and 0 split failures in two hour bins average to half, which isn't rounded away.
            var repository = RepositoryOf<IApproachSplitFailAggregationRepository, ApproachSplitFailAggregation>(
                SplitFailsAt(1, 0, 1));
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2));
            var options = HourBins((int)SplitFailDataTypes.SplitFailures, hours: 2);
            options.SelectedAggregationType = AggregationCalculationType.Average;

            var series = new SplitFailMetric(repository).GetSignalXAxisPhaseNumberSeries(new List<Location> { location }, 2, "Phase 2", options);

            Assert.Equal(0.5, series.DataPoints.Single().Value);
        }

        [Fact]
        public void SplitFailPhaseNumber_IncludesApproachesWhosePermissivePhaseItIs()
        {
            // Phase 2 is the first approach's protected phase and the second's permissive phase.
            var repository = RepositoryOf<IApproachSplitFailAggregationRepository, ApproachSplitFailAggregation>(
                SplitFailsAt(1, 7, 10), SplitFailsAt(2, 7, 7, isProtectedPhase: false), SplitFailsAt(2, 7, 100));
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2), ApproachOf(2, DirectionTypes.SB, 5, permissivePhase: 2));

            var phase = new SplitFailAggregationBySignal(new SplitFailMetric(repository), location, 2, repository,
                HourBins((int)SplitFailDataTypes.SplitFailures));

            Assert.Equal(17, phase.Total);
        }

        [Fact]
        public void SplitFailAverages_KeepTheirDecimalsOnTheDirectionAndApproachAxes()
        {
            // 1 split failure over two hour bins averages to half.
            var repository = RepositoryOf<IApproachSplitFailAggregationRepository, ApproachSplitFailAggregation>(
                SplitFailsAt(1, 0, 1), SplitFailsAt(1, 0, 1, isProtectedPhase: false));
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 5, permissivePhase: 2));
            var metric = new SplitFailMetric(repository);
            var options = HourBins((int)SplitFailDataTypes.SplitFailures, hours: 2);
            options.SelectedAggregationType = AggregationCalculationType.Average;

            Assert.Equal(new[] { 0.5, 0.5 }, metric.ApproachChart(location, options).Series.Single().DataPoints.Select(point => point.Value));

            var protectedOnly = LocationWith(ApproachOf(1, DirectionTypes.NB, 5));
            Assert.Equal(0.5, metric.GetDirectionXAxisDirectionSeries(protectedOnly, options).DataPoints
                .Single(point => point.Value != 0).Value);
        }

        [Fact]
        public void SplitFailApproachAxis_CountsEveryMonth()
        {
            var october = SplitFailsAt(1, 7, 10);
            var november = SplitFailsAt(1, 7, 4);
            november.Start = new DateTime(2026, 11, 3, 7, 0, 0);
            november.End = november.Start.AddMinutes(15);
            var repository = RepositoryOf<IApproachSplitFailAggregationRepository, ApproachSplitFailAggregation>(october, november);
            var options = MonthBinsOfMornings((int)SplitFailDataTypes.SplitFailures);

            var chart = new SplitFailMetric(repository).ApproachChart(LocationWith(ApproachOf(1, DirectionTypes.NB, 2)), options);

            Assert.Equal(14, chart.Series.Single().DataPoints.Single().Value);
        }

        [Fact]
        public void SplitFail_LeavesOutThePhaseZeroOfAPermissiveOnlyApproach()
        {
            var repository = RepositoryOf<IApproachSplitFailAggregationRepository, ApproachSplitFailAggregation>(
                SplitFailsAt(1, 7, 10, isProtectedPhase: false));
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 0, permissivePhase: 2));
            var metric = new SplitFailMetric(repository);
            var options = HourBins((int)SplitFailDataTypes.SplitFailures);

            Assert.Equal(10, BinAt(new SplitFailAggregationBySignal(metric, location, DirectionTypes.NB, repository, options).BinsContainers, 7).Average);
            Assert.Equal(10, BinAt(new SplitFailAggregationBySignal(metric, location, repository, options).BinsContainers, 7).Average);
            Assert.EndsWith("PH 2", metric.ApproachChart(location, options).Series.Single().DataPoints.Single().Identifier);
            Assert.EndsWith("PH 2", metric.TimeChart(location, options).Series.Single().Identifier);
            Assert.Equal("Phase 2", metric.PhaseNumberSeries(new List<Location> { location }, options).Single().Identifier);
            options.SelectedXAxisType = XAxisType.TimeOfDay;
            SignalAggregationMetricOptions.SetTimeOfDayWindow(options);
            Assert.EndsWith("PH 2", metric.TimeOfDayChart(location, options).Series.Single().Identifier);
        }

        // PCD

        [Theory]
        [InlineData(PcdAggregationDataTypes.ArrivalsOnGreen, 1)]
        [InlineData(PcdAggregationDataTypes.ArrivalsOnRed, 2)]
        [InlineData(PcdAggregationDataTypes.ArrivalsOnYellow, 3)]
        [InlineData(PcdAggregationDataTypes.Volume, 4)]
        [InlineData(PcdAggregationDataTypes.TotalDelay, 5)]
        public void Pcd_ChartsTheChosenDataType(PcdAggregationDataTypes dataType, double expected)
        {
            var repository = RepositoryOf<IApproachPcdAggregationRepository, ApproachPcdAggregation>(new ApproachPcdAggregation
            {
                ApproachId = 1,
                IsProtectedPhase = true,
                Start = Day.AddHours(7),
                End = Day.AddHours(7).AddMinutes(15),
                ArrivalsOnGreen = 1,
                ArrivalsOnRed = 2,
                ArrivalsOnYellow = 3,
                Volume = 4,
                TotalDelay = 5
            });
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2));
            var options = new ApproachPcdAggregationOptions(repository, NoLocations, NullLogger<ApproachPcdAggregationOptions>.Instance);

            var pcds = new PcdAggregationBySignal(options, location, repository, HourBins((int)dataType));

            Assert.Equal(expected, pcds.Total);
        }

        [Fact]
        public void PcdPhaseNumber_IncludesApproachesWhosePermissivePhaseItIs()
        {
            var repository = RepositoryOf<IApproachPcdAggregationRepository, ApproachPcdAggregation>(
                new ApproachPcdAggregation { ApproachId = 1, IsProtectedPhase = true, Start = Day.AddHours(7), End = Day.AddHours(7).AddMinutes(15), Volume = 10 },
                new ApproachPcdAggregation { ApproachId = 2, IsProtectedPhase = false, Start = Day.AddHours(7), End = Day.AddHours(7).AddMinutes(15), Volume = 7 },
                new ApproachPcdAggregation { ApproachId = 2, IsProtectedPhase = true, Start = Day.AddHours(7), End = Day.AddHours(7).AddMinutes(15), Volume = 100 });
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2), ApproachOf(2, DirectionTypes.SB, 5, permissivePhase: 2));
            var options = new ApproachPcdAggregationOptions(repository, NoLocations, NullLogger<ApproachPcdAggregationOptions>.Instance);

            var phase = new PcdAggregationBySignal(options, location, 2, repository, HourBins((int)PcdAggregationDataTypes.Volume));

            Assert.Equal(17, phase.Total);
        }

        // Detector

        [Fact]
        public void Detector_ReadsItsRecordsOnce()
        {
            var repository = new Mock<IDetectorEventCountAggregationRepository>();
            repository
                .Setup(r => r.GetAggregationsBetweenDates(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()))
                .Returns(new List<DetectorEventCountAggregation>());
            var approach = ApproachOf(1, DirectionTypes.NB, 2);
            var detector = new Detector { Id = 1, DectectorIdentifier = "711501", Approach = approach };
            approach.Detectors.Add(detector);
            LocationWith(approach);
            var options = new DetectorVolumeAggregationOptions(repository.Object, NoLocations, NullLogger<DetectorVolumeAggregationOptions>.Instance);

            new DetectorAggregationByDetector(detector, options, repository.Object, HourBins(0));

            repository.Verify(r => r.GetAggregationsBetweenDates(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()), Times.Once);
        }

        [Fact]
        public void Detector_CountsAnApproachWithAPermissivePhaseOnce()
        {
            var (start, end) = QuarterHour();
            var repository = RepositoryOf<IDetectorEventCountAggregationRepository, DetectorEventCountAggregation>(
                new DetectorEventCountAggregation { DetectorPrimaryId = 1, Start = start, End = end, EventCount = 12 });
            var approach = ApproachOf(1, DirectionTypes.NB, 2, permissivePhase: 5);
            approach.Detectors.Add(new Detector { Id = 1, DectectorIdentifier = "711501", Approach = approach });
            var options = new DetectorVolumeAggregationOptions(repository, NoLocations, NullLogger<DetectorVolumeAggregationOptions>.Instance);

            var volumes = new DetectorAggregationBySignal(options, LocationWith(approach), repository,
                HourBins((int)DetectorVolumeDataTypes.DetectorActivationCount));

            Assert.Equal(12, volumes.Total);
        }

        // The one point on the Detector axis for a location whose only detector stored these records.
        private static double? DetectorAxisValue(AggregationOptions options, params (DateTime Start, int Count)[] records)
        {
            var repository = RepositoryOf<IDetectorEventCountAggregationRepository, DetectorEventCountAggregation>(records
                .Select(r => new DetectorEventCountAggregation { DetectorPrimaryId = 1, Start = r.Start, End = r.Start.AddMinutes(15), EventCount = r.Count })
                .ToArray());
            var approach = ApproachOf(1, DirectionTypes.NB, 2);
            approach.Detectors.Add(new Detector { Id = 1, DectectorIdentifier = "711501", Approach = approach });
            var locations = new Mock<ILocationRepository>();
            locations.Setup(l => l.GetLatestVersionOfLocation("7115", It.IsAny<DateTime>())).Returns(LocationWith(approach));
            options.Locations = new List<FilterSignal> { new() { LocationIdentifier = "7115" } };
            options.SelectedXAxisType = XAxisType.Detector;
            options.SelectedSeries = SeriesType.Detector;

            var charts = new DetectorVolumeAggregationOptions(repository, locations.Object, NullLogger<DetectorVolumeAggregationOptions>.Instance)
                .CreateMetric(options);

            var point = charts.Single().Series.Single().DataPoints.Single();
            Assert.Equal("711501", point.Identifier);
            return point.Value;
        }

        [Fact]
        public void DetectorAxis_CountsEveryMonth()
        {
            var options = MonthBinsOfMornings((int)DetectorVolumeDataTypes.DetectorActivationCount);

            Assert.Equal(14, DetectorAxisValue(options, (Day.AddHours(7), 10), (new DateTime(2026, 11, 3, 7, 0, 0), 4)));
        }

        [Fact]
        public void DetectorAxis_KeepsTheDecimalsOfAnAverage()
        {
            var options = HourBins((int)DetectorVolumeDataTypes.DetectorActivationCount, hours: 2);
            options.SelectedAggregationType = AggregationCalculationType.Average;

            Assert.Equal(0.5, DetectorAxisValue(options, (Day, 1)));
        }

        // Yellow Red Activations

        [Fact]
        public void YellowRed_ByPhaseAndDirectionIncludesThePermissivePhase()
        {
            // Phase 2 is the first approach's protected phase and the second's permissive phase.
            var (start, end) = QuarterHour();
            ApproachYellowRedActivationAggregation ViolationsAt(int approachId, bool isProtectedPhase, int violations) => new()
            {
                ApproachId = approachId, IsProtectedPhase = isProtectedPhase, Start = start, End = end, TotalRedLightViolations = violations
            };
            var repository = RepositoryOf<IApproachYellowRedActivationAggregationRepository, ApproachYellowRedActivationAggregation>(
                ViolationsAt(1, true, 10), ViolationsAt(2, false, 7), ViolationsAt(2, true, 100));
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2), ApproachOf(2, DirectionTypes.SB, 5, permissivePhase: 2));
            var metric = new ApproachYellowRedActivationsAggregationOptions(repository, NoLocations, NullLogger<ApproachYellowRedActivationsAggregationOptions>.Instance);
            var options = HourBins((int)YellowRedActivationsDataTypes.TotalRedLightViolations);

            Assert.Equal(17, new YellowRedActivationsAggregationBySignal(metric, location, 2, repository, options).Total);
            Assert.Equal(107, new YellowRedActivationsAggregationBySignal(metric, location, DirectionTypes.SB, repository, options).Total);
        }

        // Cycle

        [Fact]
        public void Cycle_CountsAnApproachWithAPermissivePhaseOnce()
        {
            var (start, end) = QuarterHour();
            var repository = RepositoryOf<IPhaseCycleAggregationRepository, PhaseCycleAggregation>(
                new PhaseCycleAggregation { ApproachId = 1, PhaseNumber = 2, Start = start, End = end, TotalRedToRedCycles = 9 });
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2, permissivePhase: 5));
            var metric = new PhaseCycleAggregationOptions(repository, NoLocations, NullLogger<PhaseCycleAggregationOptions>.Instance);

            var cycles = new PhaseCycleAggregationBySignal(metric, location, repository, HourBins((int)PhaseCycleDataTypes.TotalRedToRedCycles));

            Assert.Equal(9, cycles.Total);
        }

        [Fact]
        public void Cycle_CountsAPhaseTwoApproachesShareOnce()
        {
            // Northbound through and right share phase 2, so each stores its 9 cycles. The permissive-only left
            // also runs on phase 2, but has no protected phase to store cycles for.
            var (start, end) = QuarterHour();
            PhaseCycleAggregation CyclesAt(int approachId, int phaseNumber, int cycles) => new()
            {
                ApproachId = approachId, PhaseNumber = phaseNumber, Start = start, End = end, TotalRedToRedCycles = cycles
            };
            var repository = RepositoryOf<IPhaseCycleAggregationRepository, PhaseCycleAggregation>(
                CyclesAt(1, 2, 9), CyclesAt(2, 2, 9), CyclesAt(3, 5, 4), CyclesAt(4, 0, 0));
            var location = LocationWith(ApproachOf(4, DirectionTypes.NB, 0, permissivePhase: 2), ApproachOf(1, DirectionTypes.NB, 2), ApproachOf(2, DirectionTypes.NB, 2), ApproachOf(3, DirectionTypes.NB, 5));
            var metric = new PhaseCycleAggregationOptions(repository, NoLocations, NullLogger<PhaseCycleAggregationOptions>.Instance);
            var options = HourBins((int)PhaseCycleDataTypes.TotalRedToRedCycles);

            Assert.Equal(13, new PhaseCycleAggregationBySignal(metric, location, repository, options).Total);
            Assert.Equal(9, new PhaseCycleAggregationBySignal(metric, location, 2, repository, options).Total);
            var northbound = new PhaseCycleAggregationBySignal(metric, location, DirectionTypes.NB, options, repository);
            Assert.Equal(13, northbound.Total);
            Assert.Equal(6.5, BinAt(northbound.BinsContainers, 7).Average);
        }

        // Left Turn Gap

        [Fact]
        public void LeftTurnGap_ReadsEachApproachsOwnRecordsOnce()
        {
            var repository = RepositoryOf<IPhaseLeftTurnGapAggregationRepository, PhaseLeftTurnGapAggregation>(
                new PhaseLeftTurnGapAggregation { ApproachId = 1, PhaseNumber = 2, Start = Day.AddHours(7), End = Day.AddHours(7).AddMinutes(15), GapCount1 = 3 },
                new PhaseLeftTurnGapAggregation { ApproachId = 2, PhaseNumber = 6, Start = Day.AddHours(7), End = Day.AddHours(7).AddMinutes(15), GapCount1 = 5 });
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2, permissivePhase: 5), ApproachOf(2, DirectionTypes.SB, 6));
            var options = new PhaseLeftTurnGapAggregationOptions(repository, NoLocations, NullLogger<PhaseLeftTurnGapAggregationOptions>.Instance);

            var gaps = new PhaseLeftTurnGapAggregationBySignal(options, location, repository, HourBins((int)LeftTurnGapDataTypes.GapCount1));

            Assert.Equal(new double[] { 3, 5 }, gaps.ApproachLeftTurnGaps.Select(a => a.Total));
            Assert.Equal(8, gaps.Total);
        }

        [Theory]
        [InlineData(LeftTurnGapDataTypes.SumGapDuration1, 1.5)]
        [InlineData(LeftTurnGapDataTypes.SumGapDuration2, 2.5)]
        [InlineData(LeftTurnGapDataTypes.SumGapDuration3, 0.9)]
        [InlineData(LeftTurnGapDataTypes.SumGreenTime, 312.8)]
        public void LeftTurnGapDurations_KeepTheirDecimals(LeftTurnGapDataTypes dataType, double expected)
        {
            var (start, end) = QuarterHour();
            var repository = RepositoryOf<IPhaseLeftTurnGapAggregationRepository, PhaseLeftTurnGapAggregation>(new PhaseLeftTurnGapAggregation
            {
                ApproachId = 1, PhaseNumber = 2, Start = start, End = end,
                SumGapDuration1 = 1.5, SumGapDuration2 = 2.5, SumGapDuration3 = 0.9, SumGreenTime = 312.8
            });
            var options = new PhaseLeftTurnGapAggregationOptions(repository, NoLocations, NullLogger<PhaseLeftTurnGapAggregationOptions>.Instance);

            var gaps = new PhaseLeftTurnGapAggregationBySignal(options, LocationWith(ApproachOf(1, DirectionTypes.NB, 2)), repository, HourBins((int)dataType));

            Assert.Equal(expected, gaps.Total);
        }

        // Priority

        [Fact]
        public void PriorityServiceExtendedGreen_ChartsExtendedGreen()
        {
            var repository = RepositoryOf<IPriorityAggregationRepository, PriorityAggregation>(new PriorityAggregation
            {
                Start = Day.AddHours(7),
                End = Day.AddHours(7).AddMinutes(15),
                PriorityServiceEarlyGreen = 1,
                PriorityServiceExtendedGreen = 9
            });
            var options = new PriorityAggregationOptions(repository, NoLocations, NullLogger<PriorityAggregationOptions>.Instance);

            var priority = new PriorityAggregationBySignal(options, LocationWith(), repository,
                HourBins((int)PriorityDataTypes.PriorityServiceExtendedGreen));

            Assert.Equal(9, priority.Total);
        }

        [Fact]
        public void PriorityRouteAverage_KeepsItsDecimals()
        {
            // One location has 1 request and the other none.
            var repository = new Mock<IPriorityAggregationRepository>();
            repository
                .Setup(r => r.GetAggregationsBetweenDates("7115", It.IsAny<DateTime>(), It.IsAny<DateTime>()))
                .Returns(new List<PriorityAggregation> { new() { Start = Day.AddHours(7), End = Day.AddHours(7).AddMinutes(15), PriorityRequests = 1 } });
            repository
                .Setup(r => r.GetAggregationsBetweenDates("7116", It.IsAny<DateTime>(), It.IsAny<DateTime>()))
                .Returns(new List<PriorityAggregation>());
            var options = new PriorityAggregationOptions(repository.Object, NoLocations, NullLogger<PriorityAggregationOptions>.Instance);

            var route = options.GetBinsContainersByRoute(new List<Location> { LocationWith("7115"), LocationWith("7116") },
                HourBins((int)PriorityDataTypes.PriorityRequests));

            Assert.Equal(0.5, BinAt(route, 7).Average);
        }

        // Phase Termination

        private class TerminationMetric : PhaseTerminationAggregationOptions
        {
            public TerminationMetric(IPhaseTerminationAggregationRepository repository)
                : base(repository, NoLocations, NullLogger<PhaseTerminationAggregationOptions>.Instance) { }

            public double SumByPhase(Location location, int phaseNumber, AggregationOptions options) =>
                GetSumByPhaseNumber(location, phaseNumber, options);
        }

        private static PhaseTerminationAggregation GapOutsAt(int phaseNumber, int gapOuts) => new()
        {
            PhaseNumber = phaseNumber,
            Start = Day.AddHours(7),
            End = Day.AddHours(7).AddMinutes(15),
            GapOuts = gapOuts
        };

        [Fact]
        public void PhaseTermination_CountsEachPhaseOnce()
        {
            var repository = RepositoryOf<IPhaseTerminationAggregationRepository, PhaseTerminationAggregation>(
                GapOutsAt(2, 10), GapOutsAt(4, 30));

            var terminations = new PhaseTerminationAggregationBySignal(new TerminationMetric(repository), LocationWith(), repository,
                HourBins((int)PhaseTerminationDataType.GapOuts));

            Assert.Equal(40, terminations.Total);
        }

        [Fact]
        public void PhaseTerminationByPhase_IsThatPhasesOwnCount()
        {
            var repository = RepositoryOf<IPhaseTerminationAggregationRepository, PhaseTerminationAggregation>(
                GapOutsAt(2, 10), GapOutsAt(4, 30));
            var metric = new TerminationMetric(repository);
            var options = HourBins((int)PhaseTerminationDataType.GapOuts);

            Assert.Equal(10, metric.SumByPhase(LocationWith(), 2, options));
            Assert.Equal(30, metric.SumByPhase(LocationWith(), 4, options));
        }

        [Fact]
        public void PhaseTermination_CountsAPhaseTwoApproachesShareOnce()
        {
            // Each approach stores the same record for the phase they share.
            var repository = RepositoryOf<IPhaseTerminationAggregationRepository, PhaseTerminationAggregation>(
                GapOutsAt(4, 10), GapOutsAt(4, 10));

            Assert.Equal(10, new TerminationMetric(repository).SumByPhase(LocationWith(), 4, HourBins((int)PhaseTerminationDataType.GapOuts)));
        }

        // Pedestrian

        private static PhasePedAggregation PedAt(int phaseNumber, int minute, double maxDelay, double minDelay) => new()
        {
            PhaseNumber = phaseNumber,
            Start = Day.AddHours(7).AddMinutes(minute),
            End = Day.AddHours(7).AddMinutes(minute + 15),
            MaxPedDelay = maxDelay,
            MinPedDelay = minDelay
        };

        [Theory]
        [InlineData(PedDataTypes.MaxPedDelay, 70)]
        [InlineData(PedDataTypes.MinPedDelay, 3)]
        public void PedDelay_TakesTheHighestOrLowestAndSkipsRecordsWithoutADelay(PedDataTypes dataType, double expected)
        {
            // A record with no pedestrian delay stores zeros.
            var repository = RepositoryOf<IPhasePedAggregationRepository, PhasePedAggregation>(
                PedAt(2, 0, 30, 5), PedAt(2, 15, 50, 8), PedAt(2, 30, 0, 0), PedAt(4, 0, 70, 3));
            var options = new PhasePedAggregationOptions(repository, NoLocations, NullLogger<PhasePedAggregationOptions>.Instance);

            var peds = new PhasePedAggregationBySignal(options, LocationWith(), repository, HourBins((int)dataType));

            Assert.Equal(expected, BinAt(peds.BinsContainers, 7).Sum);
            Assert.Equal(expected, peds.Total);
        }

        private class PedMetric : PhasePedAggregationOptions
        {
            public PedMetric(IPhasePedAggregationRepository repository)
                : base(repository, NoLocations, NullLogger<PhasePedAggregationOptions>.Instance) { }

            public double SumByPhase(Location location, int phaseNumber, AggregationOptions options) =>
                GetSumByPhaseNumber(location, phaseNumber, options);
        }

        [Fact]
        public void PedDelaySumByPhase_KeepsItsDecimals()
        {
            var repository = RepositoryOf<IPhasePedAggregationRepository, PhasePedAggregation>(PedAt(2, 0, 45.7, 5));

            var highest = new PedMetric(repository).SumByPhase(LocationWith(), 2, HourBins((int)PedDataTypes.MaxPedDelay));

            Assert.Equal(45.7, highest);
        }

        [Fact]
        public void PedAverageByPhase_KeepsItsDecimals()
        {
            // 1 request over two hour bins averages to half.
            var repository = RepositoryOf<IPhasePedAggregationRepository, PhasePedAggregation>(
                new PhasePedAggregation { PhaseNumber = 2, Start = Day, End = Day.AddMinutes(15), PedRequests = 1 });
            var options = HourBins((int)PedDataTypes.PedRequests, hours: 2);
            options.SelectedAggregationType = AggregationCalculationType.Average;

            var series = new PedMetric(repository).GetPhaseXAxisPhaseSeries(LocationWith(ApproachOf(1, DirectionTypes.NB, 2)), options);

            Assert.Equal(0.5, series.DataPoints.Single().Value);
        }

        [Fact]
        public void PedRequests_CountsAPhaseTwoApproachesShareOnceButKeepsAnOverlap()
        {
            var (start, end) = QuarterHour();
            PhasePedAggregation RequestsAt(int requests) => new() { PhaseNumber = 4, Start = start, End = end, PedRequests = requests };
            var repository = RepositoryOf<IPhasePedAggregationRepository, PhasePedAggregation>(RequestsAt(6), RequestsAt(6), RequestsAt(2));

            Assert.Equal(8, new PedMetric(repository).SumByPhase(LocationWith(), 4, HourBins((int)PedDataTypes.PedRequests)));
        }

        // Split Monitor

        [Fact]
        public void EightyFifthPercentileSplit_AveragesRecordsWithCycles()
        {
            // A record with no cycles stores -1.
            var repository = RepositoryOf<IPhaseSplitMonitorAggregationRepository, PhaseSplitMonitorAggregation>(
                new PhaseSplitMonitorAggregation { PhaseNumber = 2, Start = Day.AddHours(7), End = Day.AddHours(7).AddMinutes(15), EightyFifthPercentileSplit = 20 },
                new PhaseSplitMonitorAggregation { PhaseNumber = 2, Start = Day.AddHours(7).AddMinutes(15), End = Day.AddHours(7).AddMinutes(30), EightyFifthPercentileSplit = -1 },
                new PhaseSplitMonitorAggregation { PhaseNumber = 2, Start = Day.AddHours(7).AddMinutes(30), End = Day.AddHours(7).AddMinutes(45), EightyFifthPercentileSplit = 30 });
            var options = new PhaseSplitMonitorAggregationOptions(repository, NoLocations, NullLogger<PhaseSplitMonitorAggregationOptions>.Instance);

            var splits = new PhaseSplitMonitorAggregationBySignal(options, LocationWith(), repository,
                HourBins((int)SplitMonitorDataTypes.EightyFifthPercentileSplit));

            Assert.Equal(25, BinAt(splits.BinsContainers, 7).Sum);
        }

        [Fact]
        public void SkippedCount_CountsAPhaseTwoApproachesShareOnce()
        {
            var (start, end) = QuarterHour();
            PhaseSplitMonitorAggregation Skipped() => new() { PhaseNumber = 4, Start = start, End = end, SkippedCount = 3 };
            var repository = RepositoryOf<IPhaseSplitMonitorAggregationRepository, PhaseSplitMonitorAggregation>(Skipped(), Skipped());
            var options = new PhaseSplitMonitorAggregationOptions(repository, NoLocations, NullLogger<PhaseSplitMonitorAggregationOptions>.Instance);

            var splits = new PhaseSplitMonitorAggregationBySignal(options, LocationWith(), 4, repository, HourBins((int)SplitMonitorDataTypes.SkippedCount));

            Assert.Equal(3, splits.Total);
        }

        [Fact]
        public void SkippedCount_LeavesOutPhaseZero()
        {
            // A permissive-only approach stores phase 0, whose skips are every cycle of the busiest phase.
            var (start, end) = QuarterHour();
            PhaseSplitMonitorAggregation SkippedAt(int phaseNumber, int skipped) => new() { PhaseNumber = phaseNumber, Start = start, End = end, SkippedCount = skipped };
            var repository = RepositoryOf<IPhaseSplitMonitorAggregationRepository, PhaseSplitMonitorAggregation>(SkippedAt(0, 10), SkippedAt(2, 1));
            var location = LocationWith(ApproachOf(1, DirectionTypes.NB, 2), ApproachOf(2, DirectionTypes.NB, 0, permissivePhase: 2));
            var metric = new PhaseSplitMonitorAggregationOptions(repository, NoLocations, NullLogger<PhaseSplitMonitorAggregationOptions>.Instance);
            var options = HourBins((int)SplitMonitorDataTypes.SkippedCount);

            Assert.Equal(1, new PhaseSplitMonitorAggregationBySignal(metric, location, repository, options).Total);
            Assert.Equal("Phase 2", metric.GetPhaseXAxisPhaseSeries(location, options).DataPoints.Single().Identifier);
        }

        // Time Of Day

        [Fact]
        public void SetTimeOfDayWindow_RunsToTheEndOfTheDay()
        {
            var options = HourBins(0, hours: 48);
            options.SelectedXAxisType = XAxisType.TimeOfDay;

            SignalAggregationMetricOptions.SetTimeOfDayWindow(options);

            Assert.Equal(0, options.TimeOptions.TimeOfDayEndHour);
            Assert.Equal(0, options.TimeOptions.TimeOfDayEndMinute);
            Assert.Contains(BinFactory.GetBins(options.TimeOptions).Single().Bins, bin => bin.Start == Day.AddHours(23));
        }

        [Fact]
        public void TimeOfDay_ChartsOnlyWholeBinsBeforeTheEndTime()
        {
            // 06:00 to 08:30 in hour bins holds the 06:00 and 07:00 bins only.
            var options = HourBins(0, hours: 48);
            options.SelectedXAxisType = XAxisType.TimeOfDay;
            options.TimeOptions.TimeOption = TimeOptions.TimePeriodOptions.TimePeriod;
            options.TimeOptions.TimeOfDayStartHour = 6;
            options.TimeOptions.TimeOfDayStartMinute = 0;
            options.TimeOptions.TimeOfDayEndHour = 8;
            options.TimeOptions.TimeOfDayEndMinute = 30;
            var metric = new PhasePedAggregationOptions(
                RepositoryOf<IPhasePedAggregationRepository, PhasePedAggregation>(), NoLocations, NullLogger<PhasePedAggregationOptions>.Instance);

            var series = new Series();
            metric.SetTimeAggregateSeries(series, BinFactory.GetBins(options.TimeOptions), options);

            Assert.Equal(new[] { 6, 7 }, series.DataPoints.Select(point => point.Start.Hour));
        }

        [Fact]
        public void TimeOfDay_CombinesEachDaysBinAsItsValuesAllow()
        {
            // The highest pedestrian delay at 07:00 over two days, one of them without a delay.
            var options = HourBins((int)PedDataTypes.MaxPedDelay, hours: 48);
            options.SelectedXAxisType = XAxisType.TimeOfDay;
            SignalAggregationMetricOptions.SetTimeOfDayWindow(options);
            var binsContainers = BinFactory.GetBins(options.TimeOptions);
            binsContainers.Single().Combination = BinCombination.Max;
            binsContainers.Single().Bins.Single(bin => bin.Start == Day.AddHours(7)).Sum = 30;
            binsContainers.Single().Bins.Single(bin => bin.Start == Day.AddHours(7)).Weight = 1;
            var metric = new PhasePedAggregationOptions(
                RepositoryOf<IPhasePedAggregationRepository, PhasePedAggregation>(), NoLocations, NullLogger<PhasePedAggregationOptions>.Instance);

            var series = new Series();
            metric.SetTimeAggregateSeries(series, binsContainers, options);
            var averageSeries = new Series();
            options.SelectedAggregationType = AggregationCalculationType.Average;
            metric.SetTimeAggregateSeries(averageSeries, binsContainers, options);

            Assert.Equal(30, series.DataPoints.Single(point => point.Start.Hour == 7).Value);
            Assert.Equal(30, averageSeries.DataPoints.Single(point => point.Start.Hour == 7).Value);
        }
    }
}
