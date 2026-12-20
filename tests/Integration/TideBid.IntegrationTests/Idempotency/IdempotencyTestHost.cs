using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TideBid.Api.Errors;
using TideBid.Api.Idempotency;
using TideBid.Api.Security;

namespace TideBid.IntegrationTests.Idempotency;

[SuppressMessage("Usage", "CA2213:Disposables should be disposed", Justification = "WebApplication exposes only DisposeAsync, which Dispose calls.")]
internal sealed class IdempotencyTestHost : IDisposable
{
    private static readonly DateTimeOffset InitialNow = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly WebApplication _app;

    private bool _started;

    public IdempotencyTestHost(IReadOnlyDictionary<string, string?>? configurationOverrides = null, bool mapGetWithIdempotency = false)
    {
        Store = new InMemoryIdempotencyStore();
        State = new IdempotencyTestEndpointState();
        TimeProvider = new MutableTimeProvider(InitialNow);
        LogProvider = new CapturingLogProvider();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseTestServer();
        if (configurationOverrides is not null)
        {
            builder.Configuration.AddInMemoryCollection(configurationOverrides);
        }

        builder.Logging.AddProvider(LogProvider);
        builder.Services.AddSingleton(State);
        builder.Services.AddSingleton<IIdempotencyStore>(Store);
        builder.Services.AddSingleton<TimeProvider>(TimeProvider);
        builder.Services.AddApiIdempotency(builder.Configuration);
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<IdempotencyTestExceptionHandler>();
        builder.Services.AddOpenApi();
        builder.Services.AddAuthentication(IdempotencyTestAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, IdempotencyTestAuthenticationHandler>(IdempotencyTestAuthenticationHandler.SchemeName, _ => { });
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(ApiRoles.Buyer, policy => policy.RequireRole(ApiRoles.Buyer).AddAuthenticationSchemes(IdempotencyTestAuthenticationHandler.SchemeName))
            .AddPolicy(ApiRoles.Fisher, policy => policy.RequireRole(ApiRoles.Fisher).AddAuthenticationSchemes(IdempotencyTestAuthenticationHandler.SchemeName));

        _app = builder.Build();
        _app.UseExceptionHandler();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.UseApiIdempotency();
        _app.MapOpenApi();

        _app.MapPost("/test/items", (HttpContext context, IdempotencyTestEndpointState state) => HandleItemAsync(context, state, name: null))
            .WithName("CreateTestItem")
            .WithSummary("Creates a test item.")
            .RequireAuthorization(ApiRoles.Buyer)
            .RequireIdempotencyKey();
        _app.MapPost("/test/items/{name}", (string name, HttpContext context, IdempotencyTestEndpointState state) => HandleItemAsync(context, state, name))
            .WithName("CreateNamedTestItem")
            .WithSummary("Creates a named test item.")
            .RequireAuthorization(ApiRoles.Buyer)
            .RequireIdempotencyKey();
        if (mapGetWithIdempotency)
        {
            _app.MapGet("/test/items", () => TypedResults.Ok("ok"))
                .WithName("GetTestItems")
                .RequireIdempotencyKey();
        }
    }

    public InMemoryIdempotencyStore Store { get; }

    public IdempotencyTestEndpointState State { get; }

    public MutableTimeProvider TimeProvider { get; }

    public CapturingLogProvider LogProvider { get; }

    public HttpClient Client { get; private set; } = null!;

    public async Task StartAsync()
    {
        await _app.StartAsync().ConfigureAwait(false);
        _started = true;
        Client = _app.GetTestServer().CreateClient();
    }

    [SuppressMessage("Review", "CA1031:Do not catch general exception types", Justification = "Disposing a host that failed to start must not mask the startup failure.")]
    public void Dispose()
    {
        Client?.Dispose();
        try
        {
            Task.Run(() => _app.DisposeAsync().AsTask()).GetAwaiter().GetResult();
        }
        catch (Exception) when (!_started)
        {
        }
    }

    private static async Task<IResult> HandleItemAsync(HttpContext httpContext, IdempotencyTestEndpointState state, string? name)
    {
        int execution = state.RecordExecution();
        switch (state.Mode)
        {
            case IdempotencyTestMode.Throwing:
                throw new InvalidOperationException("Test endpoint failure.");
            case IdempotencyTestMode.ServerError:
                return TypedResults.Problem(ProblemDetailsFactory.Create(httpContext, StatusCodes.Status500InternalServerError, "Test server error.", "Test.ServerError"));
            case IdempotencyTestMode.ValidationProblem:
                return TypedResults.Problem(ProblemDetailsFactory.Create(httpContext, StatusCodes.Status400BadRequest, "Test validation failed.", "Test.Validation"));
            case IdempotencyTestMode.Gated:
                state.SignalStarted();
                await state.ReleaseGate.WaitAsync(httpContext.RequestAborted).ConfigureAwait(false);
                break;
        }

        string id = $"item-{execution}";
        httpContext.Response.Headers.ETag = $"\"{id}\"";
        string location = name is null ? $"/test/items/{id}" : $"/test/items/{name}";
        return TypedResults.Created(location, new TestItemResponse(id, name ?? "default"));
    }
}
