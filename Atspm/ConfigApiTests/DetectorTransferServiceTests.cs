using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Utah.Udot.Atspm.ConfigApi.Services;
using Utah.Udot.Atspm.Data;
using Utah.Udot.Atspm.Data.Models;

namespace ConfigApiTests.Services;

[TestClass]
public class DetectorTransferServiceTests
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=True");
    private ConfigContext context = null!;
    private DetectorTransferService service = null!;

    [TestInitialize]
    public async Task Initialize()
    {
        await connection.OpenAsync();
        context = new ConfigContext(new DbContextOptionsBuilder<ConfigContext>().UseSqlite(connection).Options);
        service = new DetectorTransferService(context);
        await context.Database.ExecuteSqlRawAsync("""
            CREATE TABLE Approaches (
                Id INTEGER PRIMARY KEY, LocationId INTEGER, ProtectedPhaseNumber INTEGER, DirectionTypeId INTEGER,
                IsProtectedPhaseOverlap INTEGER, PermissivePhaseNumber INTEGER,
                IsPermissivePhaseOverlap INTEGER, Modified TEXT, ModifiedBy TEXT
            );
            CREATE TABLE Detectors (
                Id INTEGER PRIMARY KEY, ApproachId INTEGER REFERENCES Approaches(Id) ON DELETE CASCADE,
                DetectorChannel INTEGER, MovementType INTEGER,
                DateDisabled TEXT, Modified TEXT, ModifiedBy TEXT
            );
            INSERT INTO Approaches VALUES
                (1, 100, 1, 2, 0, NULL, 0, NULL, NULL),
                (2, 100, 6, 2, 0, NULL, 0, NULL, NULL),
                (3, 100, 8, 4, 0, NULL, 0, NULL, NULL),
                (4, 100, 2, 1, 0, 4, 0, NULL, NULL),
                (5, 101, 6, 2, 0, NULL, 0, NULL, NULL),
                (6, 100, 4, 3, 0, NULL, 0, NULL, NULL);
            INSERT INTO Detectors (Id, ApproachId, DetectorChannel, MovementType) VALUES
                (10, 1, 338, 3), (11, 1, 38, 3), (12, 2, 33, 1),
                (13, 3, 338, 1), (14, 4, 1, 1), (15, 5, 34, 1), (16, 6, 17, 1);
            """);
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        await context.DisposeAsync();
        await connection.DisposeAsync();
    }

    private Task<bool> TransferAsync(DetectorTransferRequest request) =>
        service.TransferDetectorsAsync(request, "Reviewer", CancellationToken.None);

    private Task<bool> ConvertAsync(DetectorTransferRequest request, int targetPhase = 6, int opposingPhase = 2) =>
        service.ConvertToPermissiveAsync(request, new PermissivePhases(1, targetPhase, opposingPhase),
            "Reviewer", CancellationToken.None);

    [TestMethod]
    public async Task ReassignmentPreservesOtherDetectorsAndPhaseSettings()
    {
        Assert.IsTrue(await TransferAsync(new(1, 4, [10])));
        Assert.IsFalse(await TransferAsync(new(1, 2, [10])));
        var moved = await context.Set<Detector>().Where(d => d.Id == 10)
            .Select(d => new { d.ApproachId, d.DetectorChannel, d.Modified, d.ModifiedBy, d.Approach.PermissivePhaseNumber })
            .SingleAsync();
        Assert.AreEqual(4, moved.ApproachId);
        Assert.AreEqual(338, moved.DetectorChannel);
        Assert.AreEqual("Reviewer", moved.ModifiedBy);
        Assert.IsNotNull(moved.Modified);
        Assert.AreEqual(4, moved.PermissivePhaseNumber);
        Assert.IsTrue(await context.Set<Detector>().AnyAsync(d => d.Id == 11 && d.ApproachId == 1));
    }

    [TestMethod]
    public async Task BulkTransferKeepsEmptySourceByDefault()
    {
        Assert.IsTrue(await TransferAsync(new(1, 2, [10, 11])));
        Assert.AreEqual(3, await context.Set<Detector>().CountAsync(d => d.ApproachId == 2));
        Assert.IsTrue(await context.Set<Approach>().AnyAsync(a => a.Id == 1));
        Assert.IsNull(await context.Set<Approach>().Where(a => a.Id == 2).Select(a => a.PermissivePhaseNumber).SingleAsync());
    }

    [TestMethod]
    public async Task SourceRemovalRequiresReviewOfEveryDetector()
    {
        Assert.IsFalse(await TransferAsync(new(1, 2, [10], RemoveSource: true)));
        Assert.AreEqual(2, await context.Set<Detector>().CountAsync(d => d.ApproachId == 1));
        Assert.IsTrue(await TransferAsync(new(1, 2, [10], [11], RemoveSource: true)));
        Assert.IsFalse(await context.Set<Approach>().AnyAsync(a => a.Id == 1));
        Assert.IsFalse(await context.Set<Detector>().AnyAsync(d => d.Id == 11));
    }

    [TestMethod]
    public async Task RejectsInvalidOwnershipLocationsAndChannelsWithoutWriting()
    {
        Assert.IsFalse(await TransferAsync(new(1, 1, [10])));
        Assert.IsFalse(await TransferAsync(new(1, 5, [10])));
        Assert.IsFalse(await TransferAsync(new(1, 3, [10, 11])));
        Assert.IsFalse(await TransferAsync(new(1, 2, [10, 10])));
        Assert.IsFalse(await TransferAsync(new(1, 2, [10], [10])));
        Assert.IsFalse(await TransferAsync(new(1, 2, [10], [12])));
        Assert.IsFalse(await TransferAsync(new(1, 2, [10, 12])));
        Assert.AreEqual(2, await context.Set<Detector>().CountAsync(d => d.ApproachId == 1));
        Assert.IsTrue(await context.Set<Detector>().AnyAsync(d => d.Id == 12 && d.ApproachId == 2));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task TransferPreservesReviewedPermissiveAssignment(bool overlap)
    {
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Approaches SET IsPermissivePhaseOverlap = {overlap} WHERE Id = 4");
        var request = new DetectorTransferRequest(1, 4, [10, 11]);
        Task<bool> Move(PermissivePhases phases) =>
            service.ConvertToPermissiveAsync(request, phases, "Reviewer", CancellationToken.None);

        Assert.IsFalse(await Move(new(1, 2, null, new(6, overlap))));
        Assert.IsFalse(await Move(new(1, 2, null, new(4, !overlap))));
        Assert.IsFalse(await Move(new(1, 2, 6, new(4, overlap))));
        Assert.IsTrue(await Move(new(1, 2, null, new(4, overlap))));
        Assert.AreEqual(3, await context.Set<Detector>().CountAsync(d => d.ApproachId == 4));
        Assert.IsFalse(await context.Set<Approach>().AnyAsync(a => a.Id == 1));
        Assert.IsTrue(await context.Set<Approach>().AnyAsync(a => a.Id == 4 &&
            a.PermissivePhaseNumber == 4 && a.IsPermissivePhaseOverlap == overlap && a.ModifiedBy == null));
    }

    [TestMethod]
    public async Task ConversionRejectsStaleOrConflictingAssignments()
    {
        var request = new DetectorTransferRequest(1, 2, [10, 11]);
        Assert.IsFalse(await ConvertAsync(request with { TargetApproachId = 3 }, 8, 4));
        Assert.IsFalse(await ConvertAsync(request with { TargetApproachId = 4 }, 2, 6));
        Assert.IsFalse(await ConvertAsync(request with { TargetApproachId = 5 }));
        Assert.IsFalse(await ConvertAsync(request, opposingPhase: 8));
        Assert.IsFalse(await ConvertAsync(new(1, 2, [10])));
        Assert.IsFalse(await ConvertAsync(new(1, 2, [10, 11], [11])));
        await context.Database.ExecuteSqlRawAsync("UPDATE Detectors SET MovementType = 1 WHERE Id = 11");
        Assert.IsFalse(await ConvertAsync(request));
        Assert.IsFalse(await ConvertAsync(new(1, 2, [10], [11])));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task MovesSavedDetectorsAndSetsDestinationPermissivePhaseTogether(bool deleteInactive)
    {
        var request = deleteInactive
            ? new DetectorTransferRequest(1, 2, [10], [11])
            : new DetectorTransferRequest(1, 2, [10, 11]);
        await context.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER SkipOneMove BEFORE UPDATE OF ApproachId ON Detectors WHEN OLD.Id = 10
            BEGIN SELECT RAISE(IGNORE); END;
            """);
        Assert.IsFalse(await ConvertAsync(request));
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM Detectors WHERE Id IN (10,11) AND ApproachId = 1";
        Assert.AreEqual(2L, await command.ExecuteScalarAsync());
        command.CommandText = "SELECT PermissivePhaseNumber FROM Approaches WHERE Id = 2";
        Assert.AreEqual(System.DBNull.Value, await command.ExecuteScalarAsync());
        await context.Database.ExecuteSqlRawAsync("DROP TRIGGER SkipOneMove");

        await context.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER KeepSource BEFORE DELETE ON Approaches WHEN OLD.Id = 1
            BEGIN SELECT RAISE(IGNORE); END;
            """);
        Assert.IsFalse(await ConvertAsync(request));
        command.CommandText = "SELECT count(*) FROM Detectors WHERE Id IN (10,11) AND ApproachId = 1";
        Assert.AreEqual(2L, await command.ExecuteScalarAsync());
        command.CommandText = "SELECT PermissivePhaseNumber FROM Approaches WHERE Id = 2";
        Assert.AreEqual(System.DBNull.Value, await command.ExecuteScalarAsync());
        await context.Database.ExecuteSqlRawAsync("DROP TRIGGER KeepSource");

        Assert.IsTrue(await ConvertAsync(request));
        Assert.IsFalse(await ConvertAsync(request));

        command.CommandText = "SELECT count(*) FROM Detectors WHERE Id IN (10,11) AND ApproachId = 2 AND MovementType = 3";
        Assert.AreEqual((long)request.DetectorIds.Length, await command.ExecuteScalarAsync());
        command.CommandText = "SELECT count(*) FROM Detectors WHERE Id = 11";
        Assert.AreEqual(deleteInactive ? 0L : 1L, await command.ExecuteScalarAsync());
        command.CommandText = "SELECT PermissivePhaseNumber FROM Approaches WHERE Id = 2 AND ProtectedPhaseNumber = 6";
        Assert.AreEqual(2L, await command.ExecuteScalarAsync());
        command.CommandText = "SELECT count(*) FROM Approaches WHERE Id = 1";
        Assert.AreEqual(0L, await command.ExecuteScalarAsync());
        command.CommandText = "SELECT count(*) FROM Approaches WHERE Id IN (3,5) AND PermissivePhaseNumber IS NULL";
        Assert.AreEqual(2L, await command.ExecuteScalarAsync());
    }
}
