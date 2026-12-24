using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TideBid.Landing.Application.GetLotLabel;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;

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
            options.Events.AddEventType<LotRegistered>();
            options.Events.AddEventType<LotGraded>();
        });
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(PublicWebOptions.FromConfiguration(configuration));
        services.AddSingleton(LotLabelOptions.FromConfiguration(configuration));
        services.AddSingleton<ILotLabelRenderer, QuestPdfLotLabelRenderer>();
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IDocumentStore)))
        {
            services.AddScoped<ILandingRepository, MartenLandingRepository>();
            services.AddScoped<ILotRepository, MartenLotRepository>();
        }
        services.AddLandingValidators();
        services.AddLotValidators();

        return services;
    }
}
