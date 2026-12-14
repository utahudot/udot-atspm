#nullable enable

namespace Utah.Udot.Atspm.Business.TurningMovementCounts;

public interface ITmcSourceRegistry
{
    ITurningMovementCountSource? FindSource(string name);
    ITurningMovementCountDecoder? FindDecoder(string name);
}
