using Microsoft.EntityFrameworkCore;
using System.Data;
using Utah.Udot.Atspm.Data;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.TempExtensions;

namespace Utah.Udot.Atspm.ConfigApi.Services;

public sealed class PermissiveDetectorTransferService(ConfigContext db)
{
    public async Task<bool> TransferPermissiveDetectorsAsync(int sourceApproachId, int sourcePhase,
        int targetApproachId, int targetPhase, int opposingPhase, int[] detectorIds, string modifiedBy, CancellationToken cancellationToken,
        int[]? detectorIdsToDelete = null)
    {
        detectorIdsToDelete ??= Array.Empty<int>();
        var reviewedIds = detectorIds.Concat(detectorIdsToDelete).ToHashSet();
        if (sourceApproachId == targetApproachId || opposingPhase <= 0 || opposingPhase == targetPhase || detectorIds.Length == 0 ||
            reviewedIds.Count != detectorIds.Length + detectorIdsToDelete.Length)
            return false;

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var source = await db.Set<Approach>()
            .Where(approach => approach.Id == sourceApproachId && approach.ProtectedPhaseNumber == sourcePhase &&
                !approach.IsProtectedPhaseOverlap)
            .Select(approach => new { approach.LocationId })
            .SingleOrDefaultAsync(cancellationToken);
        if (source == null)
            return false;

        var detectors = db.Set<Detector>();
        var throughApproaches = db.Set<Approach>().Where(approach =>
            approach.LocationId == source.LocationId && approach.ProtectedPhaseNumber > 0 && !approach.IsProtectedPhaseOverlap &&
            detectors.Any(detector => detector.ApproachId == approach.Id && detector.DateDisabled == null &&
                (detector.MovementType == MovementTypes.T || detector.MovementType == MovementTypes.TR ||
                 detector.MovementType == MovementTypes.TL || detector.MovementType == MovementTypes.LTR)));
        if (await throughApproaches.AnyAsync(approach => approach.Id == sourceApproachId, cancellationToken))
            return false;

        var targetDirection = await throughApproaches
            .Where(approach => approach.Id == targetApproachId && approach.ProtectedPhaseNumber == targetPhase)
            .Select(approach => (DirectionTypes?)approach.DirectionTypeId).SingleOrDefaultAsync(cancellationToken);
        var opposingDirection = targetDirection?.GetOpposingDirection() ?? DirectionTypes.NA;
        if (opposingDirection == DirectionTypes.NA)
            return false;

        var opposingPhases = await throughApproaches.Where(approach => approach.DirectionTypeId == opposingDirection)
            .Select(approach => approach.ProtectedPhaseNumber).Distinct().Take(2).ToListAsync(cancellationToken);
        if (opposingPhases.Count != 1 || opposingPhases[0] != opposingPhase)
            return false;

        var sourceDetectors = await detectors.Where(detector => detector.ApproachId == sourceApproachId)
            .Select(detector => new { detector.Id, detector.DetectorChannel, detector.MovementType, detector.DateDisabled })
            .ToListAsync(cancellationToken);
        var channels = sourceDetectors.Where(detector => detectorIds.Contains(detector.Id))
            .Select(detector => detector.DetectorChannel).ToArray();
        if (!reviewedIds.SetEquals(sourceDetectors.Select(detector => detector.Id)) ||
            channels.Distinct().Count() != channels.Length ||
            !sourceDetectors.Any(detector => detector.MovementType == MovementTypes.L && detector.DateDisabled == null))
            return false;

        var modified = DateTimeOffset.UtcNow;
        var changed = await throughApproaches
            .Where(approach => approach.Id == targetApproachId && approach.ProtectedPhaseNumber == targetPhase &&
                (approach.PermissivePhaseNumber == null || approach.PermissivePhaseNumber == 0 ||
                    (approach.PermissivePhaseNumber == opposingPhase && !approach.IsPermissivePhaseOverlap)) &&
                !detectors.Any(detector => detector.ApproachId == targetApproachId && channels.Contains(detector.DetectorChannel)))
            .ExecuteUpdateAsync(update => update
                .SetProperty(approach => approach.PermissivePhaseNumber, opposingPhase)
                .SetProperty(approach => approach.IsPermissivePhaseOverlap, false)
                .SetProperty(approach => approach.Modified, modified)
                .SetProperty(approach => approach.ModifiedBy, modifiedBy), cancellationToken);
        if (changed != 1)
            return false;

        var moved = await detectors.Where(detector => detector.ApproachId == sourceApproachId && detectorIds.Contains(detector.Id))
            .ExecuteUpdateAsync(update => update
                .SetProperty(detector => detector.ApproachId, targetApproachId)
                .SetProperty(detector => detector.Modified, modified)
                .SetProperty(detector => detector.ModifiedBy, modifiedBy), cancellationToken);
        if (moved != detectorIds.Length)
            return false;

        if (detectorIdsToDelete.Length > 0)
        {
            var deleted = await detectors.Where(detector => detector.ApproachId == sourceApproachId &&
                    detectorIdsToDelete.Contains(detector.Id)).ExecuteDeleteAsync(cancellationToken);
            if (deleted != detectorIdsToDelete.Length)
                return false;
        }

        var removed = await db.Set<Approach>()
            .Where(approach => approach.Id == sourceApproachId &&
                !detectors.Any(detector => detector.ApproachId == approach.Id))
            .ExecuteDeleteAsync(cancellationToken);
        if (removed != 1)
            return false;

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
