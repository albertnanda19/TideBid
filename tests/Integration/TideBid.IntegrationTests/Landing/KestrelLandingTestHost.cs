using System.Diagnostics.CodeAnalysis;
using Asp.Versioning;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using TideBid.Api.Endpoints;
using TideBid.Api.Endpoints.Landing;
using TideBid.Api.Errors;
using TideBid.Api.Http;
using TideBid.Api.Idempotency;
using TideBid.Api.Persistence;
using TideBid.Api.Realtime;
using TideBid.Api.Security;
using TideBid.Api.Versioning;
using TideBid.IntegrationTests.Idempotency;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Infrastructure;
using TideBid.Settlement.Infrastructure;
using TideBid.Traceability.Infrastructure;
using TideBid.Wallet.Infrastructure;
using Wolverine;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Usage", "CA2213:Disposables should be disposed", Justification = "WebApplication exposes only DisposeAsync, which Dispose calls.")]
internal sealed class KestrelLandingTestHost : IDisposable
{
    private readonly WebApplication _app;

    private bool _started;

    public KestrelLandingTestHost(string? environment = null)
    {
        environment ??= Environments.Development;
        LandingRepository = new InMemoryLandingRepository();
        LotRepository = new InMemoryLotRepository(LandingRepository);
        LotListRepository = new InMemoryLotListRepository(LotRepository, LandingRepository);
        IdempotencyStore = new InMemoryIdempotencyStore();
        TimeProvider = new MutableTimeProvider(LandingTestApiFactory.InitialNow);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseKestrel();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [KeycloakOptions.SectionName + ":" + nameof(KeycloakOptions.Authority)] = "https://keycloak.test/realms/tidebid",
            [KeycloakOptions.SectionName + ":" + nameof(KeycloakOptions.RequireHttpsMetadata)] = "false",
            [KeycloakOptions.SectionName + ":" + nameof(KeycloakOptions.Audience)] = KeycloakOptions.DefaultAudience,
            [InfrastructureOptions.SectionName + ":" + nameof(InfrastructureOptions.Enabled)] = "false",
            [PublicWebOptions.SectionName + ":BaseUrl"] = "https://example.org",
            [LotLabelOptions.SectionName + ":TimeZone"] = "Asia/Jakarta"
        });
        builder.ConfigureApiRequestLimits();
        builder.Services.AddApiJsonOptions();
        builder.Services.AddApiProblemHandling();
        builder.Services.AddVersionedApi();
        builder.Services.AddKeycloakAuthentication(builder.Configuration);
        builder.Services.AddApiCors(builder.Configuration);
        builder.Services.AddApiRateLimiting();
        builder.Services.AddApiIdempotency(builder.Configuration);
        bool infrastructureEnabled = builder.AddApiInfrastructure();
        builder.Services.AddApiRealtime(builder.Configuration, infrastructureEnabled);
        builder.Services.AddLandingModule(builder.Configuration);
        builder.Services.AddWalletModule(builder.Configuration);
        builder.Services.AddSettlementModule(builder.Configuration);
        builder.Services.AddTraceabilityModule(builder.Configuration);
        builder.Services.RemoveAll<ILandingRepository>();
        builder.Services.AddSingleton<ILandingRepository>(LandingRepository);
        builder.Services.RemoveAll<ILotRepository>();
        builder.Services.AddSingleton<ILotRepository>(LotRepository);
        builder.Services.RemoveAll<ILotListRepository>();
        builder.Services.AddSingleton<ILotListRepository>(LotListRepository);
        builder.Services.RemoveAll<IIdempotencyStore>();
        builder.Services.AddSingleton<IIdempotencyStore>(IdempotencyStore);
        builder.Services.RemoveAll<TimeProvider>();
        builder.Services.AddSingleton<TimeProvider>(TimeProvider);
        builder.Services.AddAuthentication(LandingTestAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, LandingTestAuthenticationHandler>(LandingTestAuthenticationHandler.SchemeName, _ => { });
        builder.Services.PostConfigure<AuthenticationOptions>(options =>
        {
            options.DefaultScheme = LandingTestAuthenticationHandler.SchemeName;
            options.DefaultAuthenticateScheme = LandingTestAuthenticationHandler.SchemeName;
            options.DefaultChallengeScheme = LandingTestAuthenticationHandler.SchemeName;
            options.DefaultForbidScheme = LandingTestAuthenticationHandler.SchemeName;
        });
        builder.Services.AddWolverine(options => options.Discovery.IncludeAssembly(typeof(ILandingRepository).Assembly));

        _app = builder.Build();
        _app.UseApiProblemHandling();
        _app.UseCors(ApiHttpExtensions.CorsPolicyName);
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.UseRateLimiter();
        _app.UseApiIdempotency();
        var version1 = _app.NewVersionedApi().MapGroup("/api/v{version:apiVersion}").HasApiVersion(1.0);
        version1.MapSystemProbe();
        version1.MapLandings();
        version1.MapLots();
        _app.MapVersionedDocumentation();
        _app.MapAuctionHub();
    }

    public InMemoryLandingRepository LandingRepository { get; }

    public InMemoryLotRepository LotRepository { get; }

    public InMemoryLotListRepository LotListRepository { get; }

    public InMemoryIdempotencyStore IdempotencyStore { get; }

    public MutableTimeProvider TimeProvider { get; }

    public HttpClient Client { get; private set; } = null!;

    public async Task StartAsync()
    {
        await _app.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        _started = true;
        Client = new HttpClient { BaseAddress = new Uri(_app.Urls.Single(), UriKind.Absolute) };
    }

    [SuppressMessage("Review", "CA1031:Do not catch general exception types", Justification = "Disposing a host that failed to start must not mask the startup failure.")]
    public void Dispose()
    {
        Client?.Dispose();
        try
        {
            Task.Run(() => _app.DisposeAsync().AsTask()).GetAwaiter().GetResult();
        } catch (Exception) when (!_started)
        {
        }
    }
}
