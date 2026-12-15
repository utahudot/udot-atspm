using Microsoft.EntityFrameworkCore;
using System.Data;
using Utah.Udot.Atspm.Data;
using Utah.Udot.Atspm.Data.Models;

namespace Utah.Udot.Atspm.ConfigApi.Services;

public sealed record DetectorTransferRequest(int SourceApproachId, int TargetApproachId,
    int[] DetectorIds, int[]? DetectorIdsToDelete = null, bool RemoveSource = false);

public sealed class DetectorTransferService(ConfigContext db)
{
    public async Task<bool> TransferDetectorsAsync(DetectorTransferRequest request,
        string modifiedBy, CancellationToken cancellationToken)
    {
        var (sourceId, targetId, moving, deleting, removeSource) = request;
        deleting ??= [];
        if (sourceId <= 0 || targetId <= 0 || sourceId == targetId || moving is not { Length: > 0 })
            return false;

        var reviewed = moving.Concat(deleting).ToHashSet();
        if (reviewed.Count != moving.Length + deleting.Length || reviewed.Any(id => id <= 0))
            return false;

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var approaches = db.Set<Approach>();
        var locationId = await approaches.Where(a => a.Id == sourceId &&
                approaches.Any(target => target.Id == targetId && target.LocationId == a.LocationId))
            .Select(a => (int?)a.LocationId).SingleOrDefaultAsync(cancellationToken);
        if (locationId == null)
            return false;

        var detectors = db.Set<Detector>();
        var source = detectors.Where(d => d.ApproachId == sourceId);
        var candidates = removeSource ? source : source.Where(d => reviewed.Contains(d.Id));
        var selected = await candidates
            .Select(d => new { d.Id, d.DetectorChannel }).ToListAsync(cancellationToken);
        if (!reviewed.SetEquals(selected.Select(d => d.Id)))
            return false;

        var channels = selected.Where(d => moving.Contains(d.Id)).Select(d => d.DetectorChannel).Distinct().ToArray();
        if (channels.Length != moving.Length ||
            await detectors.AnyAsync(d => d.ApproachId == targetId && channels.Contains(d.DetectorChannel), cancellationToken))
            return false;

        var modified = DateTimeOffset.UtcNow;
        var moved = await source.Where(d => moving.Contains(d.Id))
            .ExecuteUpdateAsync(update => update
                .SetProperty(d => d.ApproachId, targetId)
                .SetProperty(d => d.Modified, modified)
                .SetProperty(d => d.ModifiedBy, modifiedBy), cancellationToken);
        if (moved != moving.Length)
            return false;

        if (deleting.Length > 0 &&
            await source.Where(d => deleting.Contains(d.Id)).ExecuteDeleteAsync(cancellationToken) != deleting.Length)
            return false;

        if (removeSource && await approaches.Where(a => a.Id == sourceId && !a.Detectors.Any())
                .ExecuteDeleteAsync(cancellationToken) != 1)
            return false;

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
