using FluentValidation;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TideBid.Landing.Application.CorrectLanding;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.RecordLanding;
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
        services.AddScoped<ILandingRepository>(serviceProvider =>
            new MartenLandingRepository(serviceProvider.GetRequiredService<IDocumentSession>()));
        services.AddScoped<IValidator<RecordLandingCommand>, RecordLandingValidator>();
        services.AddScoped<IValidator<CorrectLandingCommand>, CorrectLandingValidator>();

        return services;
    }
}
