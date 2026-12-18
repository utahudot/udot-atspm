using Moq;
using Utah.Udot.Atspm.ConfigApi.Services;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Extensions;
using Utah.Udot.Atspm.Repositories.ConfigurationRepositories;
using Utah.Udot.Atspm.Repositories.EventLogRepositories;
using Utah.Udot.Atspm.ValueObjects;
namespace ConfigApiTests.Services;
[TestClass]
public class SignalTemplateServiceTests
{
    private static Location Site(params Approach[] approaches) => new() { Id = 1, LocationIdentifier = "Mock", Approaches = approaches.ToList() };
    private static IndianaEvent E(short code, short number) => new() { EventCode = code, EventParam = number };

    [TestMethod]
    public void ConfiguredOverlapWithoutOverlapEventsIsNamedButCannotBeRemoved()
    {
        var site = Site(new Approach { Id = 11, Description = "SBL", ProtectedPhaseNumber = 4, IsProtectedPhaseOverlap = true });
        var report = SignalTemplateService.ModifyLocationWithEvents(site, new[] { E(1, 4) });

        Assert.AreEqual(ComparisonStatus.NoData, report.CategoryStatus.VehicleOverlaps);
        StringAssert.Contains(report.ReconciliationWarnings.Single(), "SBL has configured protected overlap 4");
        StringAssert.Contains(report.ReconciliationWarnings.Single(), "Phase 4 was observed");
        Assert.AreEqual(0, report.MissingPhaseAssignments.Count);
        Assert.AreEqual(0, report.RemovedApproachIds.Count);
    }

    [DataTestMethod]
    [DataRow(DirectionTypes.NB, DirectionTypes.SB)]
    [DataRow(DirectionTypes.EB, DirectionTypes.WB)]
    [DataRow(DirectionTypes.NE, DirectionTypes.SW)]
    [DataRow(DirectionTypes.NW, DirectionTypes.SE)]
    [DataRow(DirectionTypes.NA, DirectionTypes.NA)]
    public void OpposingDirectionsAreReciprocal(DirectionTypes direction, DirectionTypes opposite)
    {
        Assert.AreEqual(opposite, direction.GetOpposingDirection());
        Assert.AreEqual(direction, opposite.GetOpposingDirection());
    }

    [DataTestMethod]
    [DataRow(32, true, false, true)]
    [DataRow(33, true, false, true)]
    [DataRow(32, false, false, false)]
    [DataRow(32, true, true, false)]
    [DataRow(90, true, false, false)]
    public void ObservedLeftTurnReviewIsSeparateFromMissingAssignments(
        int code, bool active, bool configured, bool expectReview)
    {
        var turn = new Approach
        {
            Id = 11, ProtectedPhaseNumber = 1, DirectionTypeId = DirectionTypes.SB,
            PermissivePhaseNumber = configured ? 6 : null,
            Detectors = [new Detector { DetectorChannel = 38, MovementType = MovementTypes.L }]
        };
        var through = new Approach
        {
            Id = 12, ProtectedPhaseNumber = 6, DirectionTypeId = DirectionTypes.SB,
            Detectors = [new Detector { DetectorChannel = 36, MovementType = MovementTypes.T }]
        };
        var events = new List<IndianaEvent> { E(1, 1), E(1, 6), E(82, 36), E((short)code, 9) };
        if (active) events.Add(E(82, 38));
        var report = SignalTemplateService.ModifyLocationWithEvents(Site(turn, through), events);

        Assert.AreEqual(ComparisonStatus.Matched, report.CategoryStatus.VehiclePhases);
        Assert.AreEqual(0, report.MissingPhaseAssignments.Count);
        Assert.AreEqual(0, report.RemovedApproachIds.Count);
        Assert.AreEqual(expectReview, report.PermissiveReviews != null);
        if (expectReview)
        {
            var review = report.PermissiveReviews!.Single();
            Assert.AreEqual(11, review.ApproachId);
            Assert.AreEqual(1, review.PhaseNumber);
            Assert.AreEqual(12, review.PermissiveConversion.DefaultApproachId);
            Assert.IsTrue(review.PermissiveConversion.FyaDetected);
            Assert.IsNull(review.PermissiveConversion.OpposingApproachId);
        }
    }

    private static Approach ApproachFor(int phase, DirectionTypes direction, MovementTypes movement, int? id = null) =>
        new()
        {
            Id = id ?? phase, ProtectedPhaseNumber = phase, DirectionTypeId = direction,
            Detectors = [new Detector { DetectorChannel = id ?? phase, MovementType = movement }]
        };

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void OneToOneWithoutPedestrianCallsStillReviewsActiveTurnsAndUnusedApproaches(bool protectedObserved)
    {
        var site = Site(ApproachFor(1, DirectionTypes.SB, MovementTypes.L),
            ApproachFor(6, DirectionTypes.SB, MovementTypes.T),
            ApproachFor(3, DirectionTypes.WB, MovementTypes.L));
        site.PedsAre1to1 = true;
        var events = new List<IndianaEvent> { E(1, 6), E(32, 9), E(82, 1), E(82, 6) };
        if (protectedObserved) events.Add(E(1, 1));

        var report = SignalTemplateService.ModifyLocationWithEvents(site, events);
        var conversion = protectedObserved
            ? report.PermissiveReviews?.Single().PermissiveConversion
            : report.MissingPhaseAssignments.Single(a => a.ApproachId == 1).PermissiveConversion;

        Assert.AreEqual(6, conversion?.DefaultApproachId);
        CollectionAssert.AreEqual(new[] { 3 }, report.RemovedApproachIds);
    }

    [TestMethod]
    public void SeparatePedestrianAssignmentStillRequiresEvidenceForRemoval()
    {
        var site = Site(new Approach { Id = 1, ProtectedPhaseNumber = 1, PedestrianPhaseNumber = 3 });
        site.PedsAre1to1 = false;
        var report = SignalTemplateService.ModifyLocationWithEvents(site, new[] { E(1, 6) });

        Assert.AreEqual(0, report.RemovedApproachIds.Count);
        Assert.AreEqual(ComparisonStatus.NoData, report.CategoryStatus.PedestrianPhases);
    }

    [TestMethod]
    public void SharedThroughPhasesSupplyOneOptionAndDefaultPerDirection()
    {
        var site = Site(ApproachFor(1, DirectionTypes.SB, MovementTypes.L),
            ApproachFor(6, DirectionTypes.SB, MovementTypes.T),
            ApproachFor(6, DirectionTypes.SB, MovementTypes.TR, 16),
            ApproachFor(2, DirectionTypes.NB, MovementTypes.T),
            ApproachFor(2, DirectionTypes.NB, MovementTypes.TR, 12));
        var report = SignalTemplateService.ModifyLocationWithEvents(site,
            new[] { E(1, 1), E(1, 2), E(1, 6), E(32, 9), E(82, 1) });
        var conversion = report.PermissiveReviews!.Single().PermissiveConversion;

        Assert.AreEqual(2, conversion.Options.Count);
        Assert.AreEqual(6, conversion.Options.Single(o => o.ApproachId == conversion.DefaultApproachId).PhaseNumber);
        Assert.AreEqual(2, conversion.Options.Single(o => o.ApproachId == conversion.OpposingApproachId).PhaseNumber);
    }

    [TestMethod]
    public void AmbiguousThroughPhasesRequireAnExplicitChoice()
    {
        var approaches = new[] { 1, 6, 10 }.Select(phase => new Approach
        {
            Id = phase, ProtectedPhaseNumber = phase, DirectionTypeId = DirectionTypes.SB,
            Detectors = [new Detector { DetectorChannel = phase, MovementType = phase == 1 ? MovementTypes.L : MovementTypes.T }]
        }).ToArray();
        var report = SignalTemplateService.ModifyLocationWithEvents(Site(approaches),
            new[] { E(1, 6), E(1, 10), E(82, 1), E(82, 6), E(82, 10) });
        var conversion = report.MissingPhaseAssignments.Single().PermissiveConversion!;
        Assert.IsNull(conversion.DefaultApproachId);
        CollectionAssert.AreEqual(new[] { 6, 10 }, conversion.Options.Select(o => o.PhaseNumber).ToArray());
    }

    [TestMethod]
    public void MissingLeftTurnDefaultsToItsObservedSameDirectionThroughPhase()
    {
        var turn = ApproachFor(7, DirectionTypes.EB, MovementTypes.L);
        var site = Site(turn, ApproachFor(10, DirectionTypes.EB, MovementTypes.T),
            ApproachFor(12, DirectionTypes.WB, MovementTypes.TR),
            ApproachFor(14, DirectionTypes.NB, MovementTypes.T),
            ApproachFor(16, DirectionTypes.SB, MovementTypes.T));
        var report = SignalTemplateService.ModifyLocationWithEvents(site,
            new[] { E(1, 10), E(1, 12), E(1, 14), E(82, 7), E(82, 10), E(82, 12), E(82, 14) });
        var partial = SignalTemplateService.ModifyLocationWithEvents(site, new[] { E(1, 10) });
        Assert.AreEqual(ComparisonStatus.Discrepancies, partial.CategoryStatus.VehiclePhases);
        Assert.AreEqual(ComparisonStatus.NoData, partial.CategoryStatus.DetectorChannels);
        Assert.AreEqual(0, partial.DetectorActivationCounts.Count);
        Assert.AreEqual(0, partial.RemovedDetectors.Count);
        Assert.AreEqual(0, partial.RemovedApproachIds.Count);
        Assert.IsNull(partial.MissingPhaseAssignments.Single(a => a.ApproachId == 7).PermissiveConversion);

        var conversion = report.MissingPhaseAssignments.Single(item => item.ApproachId == 7).PermissiveConversion!;

        Assert.AreEqual(10, conversion.DefaultApproachId);
        Assert.IsFalse(conversion.FyaDetected);
        Assert.AreEqual(12, conversion.OpposingApproachId);
        var withFya = SignalTemplateService.ModifyLocationWithEvents(site,
            new[] { E(1, 10), E(1, 12), E(32, 9), E(82, 7) });
        var review = withFya.MissingPhaseAssignments.Single(a => a.ApproachId == 7).PermissiveConversion!;
        Assert.IsTrue(review.FyaDetected);
        Assert.AreEqual(10, review.DefaultApproachId);
        Assert.AreEqual(12, review.OpposingApproachId);
        Assert.AreEqual(10, conversion.Options.Single(o => o.ApproachId == conversion.DefaultApproachId).PhaseNumber);
        CollectionAssert.AreEqual(new[] { 10, 12, 14 }, conversion.Options.Select(option => option.PhaseNumber).ToArray());
        Assert.IsNull(report.MissingPhaseAssignments.Single(item => item.ApproachId == 16).PermissiveConversion);
    }

    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task SelectedDateFiltersControllerEventsToTheDay(bool hasData)
    {
        var start = new DateTime(2026, 12, 12);
        var end = start.AddDays(1);
        var location = Site(new Approach { Id = 1, ProtectedPhaseNumber = 2 });
        var locations = new Mock<ILocationRepository>();
        locations.Setup(r => r.GetVersionByIdDetached(location.Id)).Returns(location);
        var events = new Mock<IEventLogRepository>(MockBehavior.Strict);
        var block = new CompressedEventLogs<IndianaEvent>
        {
            Data = new List<IndianaEvent>
            {
                new() { Timestamp = start.AddSeconds(-1), EventCode = 82, EventParam = 10 },
                new() { Timestamp = end, EventCode = 82, EventParam = 12 },
            }
        };
        if (hasData)
            block.Data = block.Data.Append(new IndianaEvent { Timestamp = start, EventCode = 82, EventParam = 11 }).ToList();
        events.Setup(r => r.GetData<IndianaEvent>(location.LocationIdentifier, start, end))
            .Returns(new[] { block }.ToAsyncEnumerable());
        var service = new SignalTemplateService(locations.Object, Mock.Of<IApproachRepository>(),
            Mock.Of<IDetectionTypeRepository>(), events.Object);

        var report = await service.SyncNewLocationDetectorsAndApproaches(location.Id, DateOnly.FromDateTime(start));
        events.Verify(r => r.GetData<IndianaEvent>(location.LocationIdentifier, start, end), Times.Once);

        CollectionAssert.AreEqual(hasData ? new short[] { 11 } : Array.Empty<short>(),
            report.LoggedButUnusedDetectorChannels);
        Assert.AreEqual(!hasData, report.NoControllerEvents);
        Assert.AreEqual(hasData, report.CategoryStatus is not null);
        if (!hasData)
        {
            Assert.AreEqual(0, report.RemovedApproachIds.Count);
            Assert.AreEqual(0, report.MissingPhaseAssignments.Count);
            Assert.AreEqual(0, report.RemovedDetectors.Count);
            StringAssert.Contains(report.ReconciliationWarnings.Single(), "No controller events");
        }
    }

    [DataTestMethod]
    [DataRow(1, "Mock1", "New01")]
    [DataRow(9, "Mock09", "New09")]
    [DataRow(10, "Mock10", "New10")]
    [DataRow(63, " ", "New63")]
    [DataRow(64, "Mock64", "New64")]
    [DataRow(7, "NB-Through", "NB-Through")]
    [DataRow(8, "Mock09", "Mock09")]
    [DataRow(65, "Mock65", "Mock65")]
    [DataRow(338, "L11", "L11")]
    public async Task TemplateCopyUpdatesOnlyDefaultControllerIdentifiers(int channel, string identifier, string expected)
    {
        var template = Site(new Approach
        {
            Id = 12,
            Detectors = new List<Detector> { new() { Id = 42, DetectorChannel = channel, DectectorIdentifier = identifier } }
        });
        var repository = new Mock<ILocationRepository>();
        repository.Setup(r => r.GetVersionByIdDetached(template.Id)).Returns(template);

        var created = await repository.Object.SaveTemplatedLocation(template.Id,
            new TemplateLocationDto { LocationIdentifier = "New" });

        var detector = created.Approaches.Single().Detectors.Single();
        Assert.AreSame(created, detector.Approach.Location);
        Assert.AreEqual(0, detector.Id);
        Assert.AreEqual(channel, detector.DetectorChannel);
        Assert.AreEqual(expected, detector.DectectorIdentifier);
        Assert.AreEqual(12, template.Approaches.Single().Id);
        Assert.AreEqual(42, template.Approaches.Single().Detectors.Single().Id);
        Assert.AreEqual(identifier, template.Approaches.Single().Detectors.Single().DectectorIdentifier);
    }

    [TestMethod]
    public void FyaAloneCannotEstablishMatchesOrRemovals()
    {
        var site = Site(new Approach { Id = 1, ProtectedPhaseNumber = 2,
            Detectors = new List<Detector> { new() { DetectorChannel = 118 } } });
        var report = SignalTemplateService.ModifyLocationWithEvents(site, new[] { E(32, 2) });

        const ComparisonStatus none = ComparisonStatus.NoData;
        Assert.AreEqual(new ReconciliationStatus(none, none, none, none, none), report.CategoryStatus);
        Assert.AreEqual(1, report.ReconciliationWarnings.Count);
        Assert.AreEqual(0, report.MissingPhaseAssignments.Count);
        Assert.AreEqual(0, report.RemovedApproachIds.Count);
        Assert.AreEqual(0, report.RemovedDetectors.Count);
    }

    [DataTestMethod]
    [DataRow((short)32)] [DataRow((short)33)]
    public void FyaWarnsWithoutInferringProtectedService(short code)
    {
        var site = Site(new Approach { Id = 1, ProtectedPhaseNumber = 1, PermissivePhaseNumber = 2 });
        var r = SignalTemplateService.ModifyLocationWithEvents(site, new[] { E(code, 5), E(code, 5), E(1, 2) });
        Assert.AreEqual(1, r.ReconciliationWarnings.Count);
        StringAssert.Contains(r.ReconciliationWarnings[0], "identifiers 5");
        StringAssert.Contains(r.ReconciliationWarnings[0], "Review the left-turn configuration manually");
        Assert.AreEqual(1, site.Approaches.First().ProtectedPhaseNumber);
        Assert.AreEqual(0, r.LoggedButUnusedProtectedOrPermissivePhases.Count);
        Assert.AreEqual(0, r.LoggedButUnusedOverlapPhases.Count);
    }
    [DataTestMethod]
    [DataRow((short)61)] [DataRow((short)62)] [DataRow((short)63)]
    [DataRow((short)64)]
    public void VehicleOverlapEventsAreRecognized(short code)
    {
        var r = SignalTemplateService.ModifyLocationWithEvents(Site(), new[] { E(code, 3) });
        CollectionAssert.AreEqual(new short[] { 3 }, r.LoggedButUnusedOverlapPhases);
        Assert.AreEqual(0, r.LoggedButUnusedProtectedOrPermissivePhases.Count);
        Assert.AreEqual(0, r.ReconciliationWarnings.Count);
    }
    [DataTestMethod]
    [DataRow(false, (short)61)] [DataRow(true, (short)1)]
    public void OppositeNamespaceDoesNotValidateAssignment(bool overlap, short code)
    {
        var r = SignalTemplateService.ModifyLocationWithEvents(Site(new Approach { Id = 10, ProtectedPhaseNumber = 3, IsProtectedPhaseOverlap = overlap }), new[] { E(code, 3), E((short)(overlap ? 61 : 1), 4) });
        CollectionAssert.AreEqual(new[] { 10 }, r.RemovedApproachIds);
        Assert.AreEqual(0, r.ReconciliationWarnings.Count);
        Assert.IsTrue(r.MissingPhaseAssignments.Any(a => a.PhaseNumber == 3 && a.IsOverlap == overlap));
        CollectionAssert.AreEqual(new short[] { 3 }, overlap
            ? r.LoggedButUnusedProtectedOrPermissivePhases : r.LoggedButUnusedOverlapPhases);
    }
    [TestMethod]
    public void EachSlotUsesItsOwnOverlapFlag()
    {
        var site = Site(new Approach { Id = 1, ProtectedPhaseNumber = 1, PermissivePhaseNumber = 2, IsPermissivePhaseOverlap = true });
        var r = SignalTemplateService.ModifyLocationWithEvents(site, new[] { E(1, 1), E(1, 2), E(61, 1), E(61, 2) });
        CollectionAssert.AreEqual(new short[] { 2 }, r.LoggedButUnusedProtectedOrPermissivePhases);
        CollectionAssert.AreEqual(new short[] { 1 }, r.LoggedButUnusedOverlapPhases);
        Assert.AreEqual(0, r.RemovedApproachIds.Count);
        Assert.AreEqual(0, r.ReconciliationWarnings.Count);
    }
    [DataTestMethod]
    [DataRow((short)67)] [DataRow((short)68)] [DataRow((short)69)]
    public void PedestrianOverlapsAreNotOfferedAsVehiclePhases(short code)
    {
        var r = SignalTemplateService.ModifyLocationWithEvents(Site(), new[] { E(code, 4) });
        Assert.AreEqual(0, r.LoggedButUnusedOverlapPhases.Count);
        StringAssert.Contains(r.ReconciliationWarnings.Single(), "Pedestrian overlap 4");
        r = SignalTemplateService.ModifyLocationWithEvents(Site(new Approach { Id = 1, PedestrianPhaseNumber = 4, IsPedestrianPhaseOverlap = true }), new[] { E(code, 4) });
        Assert.AreEqual(0, r.RemovedApproachIds.Count);
        Assert.AreEqual(0, r.ReconciliationWarnings.Count);
    }
    [TestMethod]
    public void PedestrianAndVehicleOverlapWithSameNumberRemainSeparate()
    {
        var r = SignalTemplateService.ModifyLocationWithEvents(Site(new Approach { Id = 1, PedestrianPhaseNumber = 4, IsPedestrianPhaseOverlap = true }), new[] { E(67, 4), E(61, 4) });
        CollectionAssert.AreEqual(new short[] { 4 }, r.LoggedButUnusedOverlapPhases);
    }
    [TestMethod]
    public void DetectorActivityStillRetainsApproachWithoutPhaseTransitions()
    {
        var r = SignalTemplateService.ModifyLocationWithEvents(Site(new Approach
        {
            Id = 1, ProtectedPhaseNumber = 2,
            Detectors = new List<Detector> { new() { Id = 1, DetectorChannel = 118 }, new() { Id = 2, DetectorChannel = 119 } }
        }), new[] { E(82, 118), E(82, 118), E(81, 119) });
        Assert.AreEqual(0, r.RemovedApproachIds.Count);
        CollectionAssert.AreEqual(new[] { "119" }, r.RemovedDetectors);
        Assert.AreEqual(0, r.LoggedButUnusedDetectorChannels.Count);
        Assert.AreEqual(2, r.DetectorActivationCounts[118]);
        Assert.AreEqual(0, r.DetectorActivationCounts[119]);
        Assert.AreEqual(0, r.MissingPhaseAssignments.Count);
        Assert.AreEqual(ComparisonStatus.NoData, r.CategoryStatus.VehiclePhases);
        Assert.AreEqual(ComparisonStatus.Discrepancies, r.CategoryStatus.DetectorChannels);
    }

    [TestMethod]
    public void MissingAssignmentsAreIndependentAndDoNotMutateConfiguration()
    {
        var approach = new Approach { Id = 1, ProtectedPhaseNumber = 1,
            PermissivePhaseNumber = 2, IsPermissivePhaseOverlap = true,
            PedestrianPhaseNumber = 3, IsPedestrianPhaseOverlap = true,
            Detectors = new List<Detector> { new() { Id = 1, DetectorChannel = 118 } } };
        var result = SignalTemplateService.ModifyLocationWithEvents(Site(approach), new[] { E(1, 1), E(82, 118), E(61, 5), E(67, 5) });
        Assert.AreEqual(0, result.RemovedApproachIds.Count);
        Assert.AreEqual(2, result.MissingPhaseAssignments.Count);
        Assert.IsTrue(result.MissingPhaseAssignments.Any(a => a.ApproachId == 1 && a.Role == "permissive" && a.PhaseNumber == 2 && a.IsOverlap));
        Assert.IsTrue(result.MissingPhaseAssignments.Any(a => a.Role == "pedestrian" && a.PhaseNumber == 3 && a.IsOverlap));
        Assert.AreEqual(2, approach.PermissivePhaseNumber);
        Assert.AreEqual(1, approach.Detectors.Count);
    }

    [TestMethod]
    public void ZeroAndNullAreNotMissingAssignments()
    {
        var result = SignalTemplateService.ModifyLocationWithEvents(Site(new Approach { Id = 1, ProtectedPhaseNumber = 0 }), new[] { E(1, 2) });
        Assert.AreEqual(0, result.MissingPhaseAssignments.Count);
    }

    [DataTestMethod]
    [DataRow((short)21)] [DataRow((short)22)] [DataRow((short)23)]
    public void PedestrianEventsValidateOnlyPedestrianAssignments(short code)
    {
        var site = Site(new Approach { Id = 1, ProtectedPhaseNumber = 4, PedestrianPhaseNumber = 4 });
        var result = SignalTemplateService.ModifyLocationWithEvents(site, new[] { E(code, 4) });
        Assert.IsFalse(result.MissingPhaseAssignments.Any(a => a.Role == "pedestrian"));
        Assert.AreEqual(ComparisonStatus.Matched, result.CategoryStatus.PedestrianPhases);
        Assert.AreEqual(ComparisonStatus.NoData, result.CategoryStatus.VehiclePhases);
        Assert.AreEqual(0, result.MissingPhaseAssignments.Count);
    }
    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void OneToOneModeControlsPedestrianFindingsAndRetainsVehicleFindings(bool oneToOne)
    {
        var site = Site(
            new Approach { Id = 1, ProtectedPhaseNumber = 2, PermissivePhaseNumber = 3, PedestrianPhaseNumber = 4 },
            new Approach { Id = 2, ProtectedPhaseNumber = 6, PedestrianPhaseNumber = 5, IsPedestrianPhaseOverlap = true });
        site.PedsAre1to1 = oneToOne;
        var result = SignalTemplateService.ModifyLocationWithEvents(site,
            new[] { E(1, 2), E(1, 6), E(21, 7), E(67, 8) });

        Assert.IsTrue(result.MissingPhaseAssignments.Any(a => a.Role == "permissive" && a.PhaseNumber == 3));
        Assert.AreEqual(oneToOne ? 0 : 2, result.MissingPhaseAssignments.Count(a => a.Role == "pedestrian"));
        Assert.AreEqual(oneToOne ? 0 : 1, result.LoggedButUnusedPedestrianPhases.Count);
        CollectionAssert.AreEqual(oneToOne ? null : new List<short> { 8 }, result.LoggedButUnusedPedestrianOverlaps);
        Assert.AreEqual(!oneToOne, result.ReconciliationWarnings.Any(w => w.StartsWith("Pedestrian phase 7")));
        Assert.AreEqual(!oneToOne, result.ReconciliationWarnings.Any(w => w.StartsWith("Pedestrian overlap 8")));
        Assert.AreEqual(4, site.Approaches.First().PedestrianPhaseNumber);
    }

    [TestMethod]
    public void PedestrianDetectorDoesNotValidatePedestrianPhase()
    {
        var result = SignalTemplateService.ModifyLocationWithEvents(Site(new Approach { Id = 1, ProtectedPhaseNumber = 2, PedestrianPhaseNumber = 4 }), new[] { E(90, 4), E(1, 2) });
        Assert.AreEqual(ComparisonStatus.NoData, result.CategoryStatus.PedestrianPhases);
        Assert.AreEqual(0, result.MissingPhaseAssignments.Count);
        Assert.AreEqual(0, result.LoggedButUnusedPedestrianPhases.Count);
    }

    [DataTestMethod]
    [DataRow((short)65)] [DataRow((short)66)] [DataRow((short)70)]
    public void OffAndDarkEventsDoNotEstablishActiveOverlaps(short code)
    {
        var result = SignalTemplateService.ModifyLocationWithEvents(Site(), new[] { E(code, 3) });
        Assert.AreEqual(0, result.LoggedButUnusedOverlapPhases.Count);
        Assert.AreEqual(0, result.ReconciliationWarnings.Count);
        var configured = Site(new Approach { Id = 1, ProtectedPhaseNumber = 3, IsProtectedPhaseOverlap = true,
            PedestrianPhaseNumber = 3, IsPedestrianPhaseOverlap = true });
        result = SignalTemplateService.ModifyLocationWithEvents(configured, new[] { E(code, 3) });
        Assert.AreEqual(0, result.MissingPhaseAssignments.Count);
        Assert.AreEqual(0, result.RemovedApproachIds.Count);
        Assert.AreEqual(ComparisonStatus.NoData, result.CategoryStatus.VehicleOverlaps);
        Assert.AreEqual(ComparisonStatus.NoData, result.CategoryStatus.PedestrianOverlaps);
    }
    [TestMethod]
    public void OneToOneNullPedestrianPhaseUsesProtectedFallback()
    {
        var site = Site(new Approach { Id = 1, ProtectedPhaseNumber = 2 });
        site.PedsAre1to1 = true;
        var result = SignalTemplateService.ModifyLocationWithEvents(site, new[] { E(1, 2) });
        Assert.IsFalse(result.ReconciliationWarnings.Any(w => w.Contains("one-to-one")));
    }

    [DataTestMethod]
    [DataRow(true, false)]
    [DataRow(false, false)]
    [DataRow(true, true)]
    public void OneToOneRegularPhaseInheritanceStillRetainsAnApproach(bool oneToOne, bool protectedOverlap)
    {
        var site = Site(new Approach { Id = 1, ProtectedPhaseNumber = 2, IsProtectedPhaseOverlap = protectedOverlap });
        site.PedsAre1to1 = oneToOne;
        // Pedestrian-only evidence must also retain the approach when inherited.
        var result = SignalTemplateService.ModifyLocationWithEvents(site, new[] { E(21, 2), E(1, 6), E(61, 6) });
        var inherited = oneToOne && !protectedOverlap;
        Assert.AreEqual(oneToOne ? 0 : 1, result.LoggedButUnusedPedestrianPhases.Count);
        Assert.AreEqual(!oneToOne, result.ReconciliationWarnings.Any(w => w.Contains("without a configured pedestrian")));
        Assert.AreEqual(inherited ? 0 : 1, result.RemovedApproachIds.Count);
    }
}
