using System.Diagnostics.CodeAnalysis;
using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Shouldly;
using TideBid.Api.Persistence;
using TideBid.Api.Realtime;

namespace TideBid.IntegrationTests.Api;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Api")]
public sealed class InfrastructureWiringTests
{
    [Fact]
    public async Task PostNegotiate_WithoutToken_Returns401()
    {
        using var factory = new TideBidApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/hubs/auction/negotiate?negotiateVersion=1", UriKind.Relative));

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public void CreateClient_WhenInfrastructureDisabledWithConnectionStrings_ThrowsOptionsValidation()
    {
        using var factory = new TideBidApiFactory(Environments.Production, infrastructureEnabled: false, configureConnectionStrings: true);

        var exception = Record.Exception(() => factory.CreateClient());

        exception.ShouldNotBeNull();
        exception.ToString().ShouldContain("Infrastructure:Enabled cannot be false when infrastructure connection strings are configured.");
    }

    [Fact]
    public void AddInfrastructureHealthChecks_RegistersReadinessChecks()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:" + InfrastructureConnectionNames.RabbitMq] = "amqp://guest:guest@localhost:5672/"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddInfrastructureHealthChecks(configuration);
        using var provider = services.BuildServiceProvider();

        var registrations = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;

        registrations.Select(registration => registration.Name).ShouldContain("postgresql");
        registrations.Select(registration => registration.Name).ShouldContain("rabbitmq");
        registrations.Select(registration => registration.Name).ShouldContain("valkey");
        registrations.ShouldAllBe(registration => registration.Tags.Contains(InfrastructureHealthCheckExtensions.ReadinessTag));
    }

    [Fact]
    public void TryAcquire_WhenUserReachesConnectionLimit_ReturnsFalseUntilRelease()
    {
        var tracker = new UserConnectionTracker(maxConnectionsPerUser: 2);

        tracker.TryAcquire("user-1").ShouldBeTrue();
        tracker.TryAcquire("user-1").ShouldBeTrue();
        tracker.TryAcquire("user-1").ShouldBeFalse();
        tracker.TryAcquire("user-2").ShouldBeTrue();

        tracker.Release("user-1");

        tracker.TryAcquire("user-1").ShouldBeTrue();
    }
}
