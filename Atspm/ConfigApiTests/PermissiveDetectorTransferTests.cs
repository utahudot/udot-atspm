using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Utah.Udot.Atspm.ConfigApi.Services;
using Utah.Udot.Atspm.Data;

namespace ConfigApiTests.Services;

[TestClass]
public class PermissiveDetectorTransferTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task MovesSavedDetectorsAndSetsDestinationPermissivePhaseTogether(bool deleteInactive)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        await using var context = new ConfigContext(new DbContextOptionsBuilder<ConfigContext>().UseSqlite(connection).Options);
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
        var service = new PermissiveDetectorTransferService(context);
        var ids = new[] { 10, 11 };
        var movingIds = deleteInactive ? new[] { 10 } : ids;
        var deletingIds = deleteInactive ? new[] { 11 } : Array.Empty<int>();
        var token = CancellationToken.None;
        // A movement edit after review can make the source a through approach without changing detector IDs.
        await context.Database.ExecuteSqlRawAsync("UPDATE Detectors SET MovementType = 1 WHERE Id = 11");
        Assert.IsFalse(await service.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, movingIds, "Reviewer", token, deletingIds));
        await context.Database.ExecuteSqlRawAsync("UPDATE Detectors SET MovementType = 3 WHERE Id = 11");
        Assert.IsFalse(await service.TransferPermissiveDetectorsAsync(1, 1, 3, 8, 4, ids, "Reviewer", token));
        Assert.IsFalse(await service.TransferPermissiveDetectorsAsync(1, 1, 4, 2, 6, ids, "Reviewer", token));
        Assert.IsFalse(await service.TransferPermissiveDetectorsAsync(1, 1, 5, 6, 2, ids, "Reviewer", token));
        Assert.IsFalse(await service.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 8, ids, "Reviewer", token));
        Assert.IsFalse(await service.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, new[] { 10 }, "Reviewer", token));
        Assert.IsFalse(await service.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, ids, "Reviewer", token, new[] { 11 }));
        await context.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER SkipOneMove BEFORE UPDATE OF ApproachId ON Detectors WHEN OLD.Id = 10
            BEGIN SELECT RAISE(IGNORE); END;
            """);
        Assert.IsFalse(await service.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, movingIds, "Reviewer", token, deletingIds));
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
        Assert.IsFalse(await service.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, movingIds, "Reviewer", token, deletingIds));
        command.CommandText = "SELECT count(*) FROM Detectors WHERE Id IN (10,11) AND ApproachId = 1";
        Assert.AreEqual(2L, await command.ExecuteScalarAsync());
        command.CommandText = "SELECT PermissivePhaseNumber FROM Approaches WHERE Id = 2";
        Assert.AreEqual(System.DBNull.Value, await command.ExecuteScalarAsync());
        await context.Database.ExecuteSqlRawAsync("DROP TRIGGER KeepSource");

        Assert.IsTrue(await service.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, movingIds, "Reviewer", token, deletingIds));
        Assert.IsFalse(await service.TransferPermissiveDetectorsAsync(1, 1, 2, 6, 2, ids, "Reviewer", token));

        command.CommandText = "SELECT count(*) FROM Detectors WHERE Id IN (10,11) AND ApproachId = 2 AND MovementType = 3";
        Assert.AreEqual((long)movingIds.Length, await command.ExecuteScalarAsync());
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
