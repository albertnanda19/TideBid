using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Domain.Landings;

namespace TideBid.Landing.Infrastructure;

public static class LandingModuleExtensions
{
    public static IServiceCollection AddLandingModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.ConfigureMarten(options =>
        {
            options.Events.AddEventType<LandingRecorded>();
            options.Events.AddEventType<LandingCorrected>();
            options.Events.AddEventType<LandingSealed>();
        });
        services.TryAddSingleton(TimeProvider.System);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IDocumentSession)))
        {
            services.AddScoped<ILandingRepository, MartenLandingRepository>();
        }
        services.AddLandingValidators();

        return services;
    }
}
