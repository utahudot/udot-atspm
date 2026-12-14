using Microsoft.EntityFrameworkCore;
using System.Data;
using Utah.Udot.Atspm.Data;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Extensions;

namespace Utah.Udot.Atspm.ConfigApi.Services;

public sealed record DetectorTransferRequest(int SourceApproachId, int TargetApproachId,
    int[] DetectorIds, int[]? DetectorIdsToDelete = null, bool RemoveSource = false);

public sealed record ExistingPermissive(int Number, bool IsOverlap);

public readonly record struct PermissivePhases(int SourcePhase, int TargetPhase, int? OpposingPhase,
    ExistingPermissive? KeepPermissive = null)
{
    public bool IsValid => SourcePhase > 0 && TargetPhase > 0 && (KeepPermissive is null
        ? OpposingPhase > 0 && OpposingPhase != TargetPhase
        : KeepPermissive.Number > 0 && OpposingPhase is null);
}

public sealed class DetectorTransferService(ConfigContext db)
{
    public Task<bool> TransferDetectorsAsync(DetectorTransferRequest request, string modifiedBy, CancellationToken cancellationToken) =>
        ExecuteAsync(request, null, modifiedBy, cancellationToken);

    public Task<bool> ConvertToPermissiveAsync(DetectorTransferRequest request, PermissivePhases phases,
        string modifiedBy, CancellationToken cancellationToken) =>
        ExecuteAsync(request with { RemoveSource = true }, phases, modifiedBy, cancellationToken);

    private async Task<bool> ExecuteAsync(DetectorTransferRequest request, PermissivePhases? phases,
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
        if (phases is { } conversion &&
            !await EnsurePermissivePhaseAsync(request, conversion, locationId.Value, modified, modifiedBy, cancellationToken))
            return false;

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

    private async Task<bool> EnsurePermissivePhaseAsync(DetectorTransferRequest request, PermissivePhases phases,
        int locationId, DateTimeOffset modified, string modifiedBy, CancellationToken cancellationToken)
    {
        var (sourcePhase, targetPhase, opposingPhase, keep) = phases;
        if (!phases.IsValid)
            return false;

        var approaches = db.Set<Approach>().Where(a => a.LocationId == locationId &&
            a.ProtectedPhaseNumber > 0 && !a.IsProtectedPhaseOverlap);
        var through = approaches.Where(a => a.Detectors.Any(d => d.DateDisabled == null &&
            (d.MovementType == MovementTypes.T || d.MovementType == MovementTypes.TR ||
             d.MovementType == MovementTypes.TL || d.MovementType == MovementTypes.LTR)));

        if (!await approaches.AnyAsync(a => a.Id == request.SourceApproachId && a.ProtectedPhaseNumber == sourcePhase &&
                a.Detectors.Any(d => d.DateDisabled == null && d.MovementType == MovementTypes.L), cancellationToken) ||
            await through.AnyAsync(a => a.Id == request.SourceApproachId, cancellationToken))
            return false;

        var target = through.Where(a => a.Id == request.TargetApproachId && a.ProtectedPhaseNumber == targetPhase);
        if (keep is not null)
            return await target.AnyAsync(a => a.PermissivePhaseNumber == keep.Number &&
                a.IsPermissivePhaseOverlap == keep.IsOverlap, cancellationToken);

        var direction = await target.Select(a => (DirectionTypes?)a.DirectionTypeId).SingleOrDefaultAsync(cancellationToken);
        var opposite = direction?.GetOpposingDirection() ?? DirectionTypes.NA;
        if (opposite == DirectionTypes.NA)
            return false;

        var opposingPhases = await through.Where(a => a.DirectionTypeId == opposite)
            .Select(a => a.ProtectedPhaseNumber).Distinct().Take(2).ToListAsync(cancellationToken);
        if (opposingPhases.Count != 1 || opposingPhases[0] != opposingPhase)
            return false;

        return await target.Where(a => a.PermissivePhaseNumber == null || a.PermissivePhaseNumber == 0 ||
                (a.PermissivePhaseNumber == opposingPhase && !a.IsPermissivePhaseOverlap))
            .ExecuteUpdateAsync(update => update
                .SetProperty(a => a.PermissivePhaseNumber, opposingPhase)
                .SetProperty(a => a.IsPermissivePhaseOverlap, false)
                .SetProperty(a => a.Modified, modified)
                .SetProperty(a => a.ModifiedBy, modifiedBy), cancellationToken) == 1;
    }
}
