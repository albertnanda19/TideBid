using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TideBid.Api.Idempotency;
using TideBid.IntegrationTests.Api;
using TideBid.IntegrationTests.Idempotency;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Infrastructure;
using Wolverine;

namespace TideBid.IntegrationTests.Landing;

internal sealed class LandingTestApiFactory : TideBidApiFactory
{
    public static readonly DateTimeOffset InitialNow = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    public InMemoryLandingRepository LandingRepository { get; } = new();

    public InMemoryLotRepository LotRepository { get; }

    public InMemoryLotListRepository LotListRepository { get; }

    private readonly string _publicWebBaseUrl;

    private readonly string? _lotLabelTimeZone;

    public LandingTestApiFactory(string publicWebBaseUrl = "https://example.org", string? lotLabelTimeZone = null)
    {
        ArgumentNullException.ThrowIfNull(publicWebBaseUrl);
        _publicWebBaseUrl = publicWebBaseUrl;
        _lotLabelTimeZone = lotLabelTimeZone;
        LotRepository = new InMemoryLotRepository(LandingRepository);
        LotListRepository = new InMemoryLotListRepository(LotRepository, LandingRepository);
    }

    public InMemoryIdempotencyStore IdempotencyStore { get; } = new();

    public MutableTimeProvider TimeProvider { get; } = new(InitialNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.ConfigureWebHost(builder);
        builder.UseSetting(PublicWebOptions.SectionName + ":BaseUrl", _publicWebBaseUrl);
        if (_lotLabelTimeZone is not null)
        {
            builder.UseSetting(LotLabelOptions.SectionName + ":TimeZone", _lotLabelTimeZone);
        }
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILandingRepository>();
            services.AddSingleton<ILandingRepository>(LandingRepository);
            services.RemoveAll<ILotRepository>();
            services.AddSingleton<ILotRepository>(LotRepository);
            services.RemoveAll<ILotListRepository>();
            services.AddSingleton<ILotListRepository>(LotListRepository);
            services.RemoveAll<IIdempotencyStore>();
            services.AddSingleton<IIdempotencyStore>(IdempotencyStore);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(TimeProvider);
            services.AddAuthentication(LandingTestAuthenticationHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, LandingTestAuthenticationHandler>(LandingTestAuthenticationHandler.SchemeName, _ => { });
            services.PostConfigure<AuthenticationOptions>(options =>
            {
                options.DefaultScheme = LandingTestAuthenticationHandler.SchemeName;
                options.DefaultAuthenticateScheme = LandingTestAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = LandingTestAuthenticationHandler.SchemeName;
                options.DefaultForbidScheme = LandingTestAuthenticationHandler.SchemeName;
            });
            services.AddWolverine(options => options.Discovery.IncludeAssembly(typeof(ILandingRepository).Assembly));
        });
    }
}
