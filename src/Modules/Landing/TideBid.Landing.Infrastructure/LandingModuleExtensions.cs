using JasperFx.Events.Projections;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TideBid.Landing.Application.GetLotLabel;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Application.LotScheduling;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;
using TideBid.Landing.Infrastructure.Projections;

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
            options.Events.AddEventType<LotScheduled>();
            options.Events.AddEventType<LotDescheduled>();
            options.Projections.Add<LotListProjection>(ProjectionLifecycle.Inline);
            options.Projections.Add<LandingSummaryProjection>(ProjectionLifecycle.Inline);
            var lotListSchema = options.Schema.For<LotListItem>();
            lotListSchema.DatabaseSchemaName(LandingReadModelSchema.Name);
            lotListSchema.Index(item => item.Status);
            lotListSchema.Index(item => item.CreatedAtUtc);
            options.Schema.For<LandingSummary>().DatabaseSchemaName(LandingReadModelSchema.Name);
            options.Schema.For<LotSchedulingState>().DatabaseSchemaName(LandingReadModelSchema.Name);
            options.Schema.For<LotSchedulingCancellation>().DatabaseSchemaName(LandingReadModelSchema.Name);
            options.Schema.For<ProcessedAuctionSessionEvent>().DatabaseSchemaName(LandingReadModelSchema.Name);
        });
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(PublicWebOptions.FromConfiguration(configuration));
        services.AddSingleton(LotLabelOptions.FromConfiguration(configuration));
        services.AddSingleton<ILotLabelRenderer, QuestPdfLotLabelRenderer>();
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IDocumentStore)))
        {
            services.AddScoped<ILandingRepository, MartenLandingRepository>();
            services.AddScoped<ILotRepository, MartenLotRepository>();
            services.AddScoped<ILotListRepository, MartenLotListRepository>();
        }
        services.AddLandingValidators();
        services.AddLotValidators();

        return services;
    }
}
