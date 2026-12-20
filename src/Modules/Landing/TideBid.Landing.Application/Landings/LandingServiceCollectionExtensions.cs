using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TideBid.Landing.Application.CorrectLanding;
using TideBid.Landing.Application.RecordLanding;
using TideBid.Landing.Contracts.Landings;

namespace TideBid.Landing.Application.Landings;

public static class LandingServiceCollectionExtensions
{
    public static IServiceCollection AddLandingValidators(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IValidator<RecordLandingCommand>, RecordLandingValidator>();
        services.AddScoped<IValidator<CorrectLandingCommand>, CorrectLandingValidator>();
        return services;
    }
}
