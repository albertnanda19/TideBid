using TideBid.Landing.Application.Landings;
using Wolverine;

namespace TideBid.Landing.Infrastructure;

public sealed class LandingWolverineExtension : IWolverineExtension
{
    public void Configure(WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Discovery.IncludeAssembly(typeof(ILandingRepository).Assembly);
    }
}
