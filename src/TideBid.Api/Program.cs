using System.Diagnostics.CodeAnalysis;
using Asp.Versioning;
using TideBid.Api.Endpoints;
using TideBid.Api.Endpoints.Auction;
using TideBid.Api.Endpoints.Landing;
using TideBid.Api.Errors;
using TideBid.Api.Http;
using TideBid.Api.Idempotency;
using TideBid.Api.Persistence;
using TideBid.Api.Realtime;
using TideBid.Api.Security;
using TideBid.Api.Versioning;
using TideBid.Auction.Infrastructure;
using TideBid.Landing.Infrastructure;
using TideBid.ServiceDefaults;
using TideBid.Settlement.Infrastructure;
using TideBid.Traceability.Infrastructure;
using TideBid.Wallet.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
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
builder.Services.AddAuctionModule(builder.Configuration);
builder.Services.AddWalletModule(builder.Configuration);
builder.Services.AddSettlementModule(builder.Configuration);
builder.Services.AddTraceabilityModule(builder.Configuration);

var app = builder.Build();

app.UseApiProblemHandling();
app.UseCors(ApiHttpExtensions.CorsPolicyName);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseApiIdempotency();

var version1 = app.NewVersionedApi().MapGroup("/api/v{version:apiVersion}").HasApiVersion(1.0);
version1.MapSystemProbe();
version1.MapLandings();
version1.MapLots();
version1.MapAuctionSessions();

app.MapVersionedDocumentation();
app.MapAuctionHub();
app.MapDefaultEndpoints();

app.Run();

[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "WebApplicationFactory in the integration tests requires a public entry point type.")]
public partial class Program;
