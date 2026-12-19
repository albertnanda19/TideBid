using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TideBid.Api.Persistence;

[SuppressMessage("Review", "CA1031:Do not catch general exception types", Justification = "A health check must report Unhealthy instead of throwing when a dependency is unavailable.")]
internal sealed class ValkeyHealthCheck(IDistributedCache cache) : IHealthCheck
{
    private const string ProbeKey = "tidebid:health-probe";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            _ = await cache.GetAsync(ProbeKey, cancellationToken).ConfigureAwait(false);
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy(exception: exception);
        }
    }
}
