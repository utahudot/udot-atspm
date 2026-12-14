#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Utah.Udot.Atspm.Business.TurningMovementCounts;

namespace Utah.Udot.Atspm.Infrastructure.Services.TurningMovementCounts;

internal sealed class TmcSourceRegistry(IServiceProvider services) : ITmcSourceRegistry
{
    public ITurningMovementCountSource? FindSource(string name) =>
        services.GetKeyedService<ITurningMovementCountSource>(name);

    public ITurningMovementCountDecoder? FindDecoder(string name) =>
        services.GetKeyedService<ITurningMovementCountDecoder>(name);
}
