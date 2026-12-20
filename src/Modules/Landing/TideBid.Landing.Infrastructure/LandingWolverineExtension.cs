using TideBid.Landing.Application.RecordLanding;
using Wolverine;

namespace TideBid.Landing.Infrastructure;

public sealed class LandingWolverineExtension : IWolverineExtension
{
    public void Configure(WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Discovery.IncludeAssembly(typeof(RecordLandingCommand).Assembly);
    }
}
