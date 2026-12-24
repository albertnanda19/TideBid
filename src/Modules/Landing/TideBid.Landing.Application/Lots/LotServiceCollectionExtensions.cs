using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TideBid.Landing.Application.CreateLot;
using TideBid.Landing.Contracts.Lots;

namespace TideBid.Landing.Application.Lots;

public static class LotServiceCollectionExtensions
{
    public static IServiceCollection AddLotValidators(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IValidator<CreateLotCommand>, CreateLotValidator>();
        return services;
    }
}
