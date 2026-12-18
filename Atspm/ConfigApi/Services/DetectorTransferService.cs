using Microsoft.EntityFrameworkCore;
using System.Data;
using Utah.Udot.Atspm.Data;
using Utah.Udot.Atspm.Data.Models;

namespace Utah.Udot.Atspm.ConfigApi.Services;

public sealed record DetectorTransferRequest(int SourceApproachId, int TargetApproachId, int[] DetectorIds);

public sealed class DetectorTransferService(ConfigContext db)
{
    public async Task<bool> TransferDetectorsAsync(DetectorTransferRequest request,
        string modifiedBy, CancellationToken cancellationToken)
    {
        var (sourceId, targetId, detectorIds) = request;
        if (sourceId <= 0 || targetId <= 0 || sourceId == targetId ||
            detectorIds is not { Length: > 0 } || detectorIds.Any(id => id <= 0))
            return false;

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var approaches = db.Set<Approach>();
        var sameLocation = await approaches.AnyAsync(a => a.Id == sourceId &&
            approaches.Any(target => target.Id == targetId && target.LocationId == a.LocationId), cancellationToken);
        if (!sameLocation)
            return false;

        var detectors = db.Set<Detector>();
        var selected = detectors.Where(d => d.ApproachId == sourceId && detectorIds.Contains(d.Id));
        var channels = await selected.Select(d => d.DetectorChannel).Distinct().ToArrayAsync(cancellationToken);
        // Each requested ID must resolve to a distinct channel on the source approach.
        if (channels.Length != detectorIds.Length ||
            await detectors.AnyAsync(d => d.ApproachId == targetId && channels.Contains(d.DetectorChannel), cancellationToken))
            return false;

        var modified = DateTimeOffset.UtcNow;
        var moved = await selected
            .ExecuteUpdateAsync(update => update
                .SetProperty(d => d.ApproachId, targetId)
                .SetProperty(d => d.Modified, modified)
                .SetProperty(d => d.ModifiedBy, modifiedBy), cancellationToken);
        if (moved != detectorIds.Length)
            return false;

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
