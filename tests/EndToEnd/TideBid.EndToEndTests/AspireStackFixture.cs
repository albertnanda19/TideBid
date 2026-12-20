using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

namespace TideBid.EndToEndTests;

[SuppressMessage("Performance", "CA1515:Consider making public types internal", Justification = "xUnit discovers collection fixtures and injects them into test classes by reflection, so the fixture type must be public.")]
public sealed class AspireStackFixture : IAsyncLifetime
{
    private const string PostgresPasswordVariable = "Parameters__postgres-password";
    private const string KeycloakAdminPasswordVariable = "Parameters__keycloak-admin-password";
    private const string KeycloakTestPasswordVariable = "Parameters__keycloak-test-password";

    private static readonly string[] _infrastructureResources =
    [
        "postgres", "rabbitmq", "valkey", "keycloak", "mosquitto", "mailpit"
    ];

    private static readonly string[] _httpResources = ["api", "auction-engine", "web"];

    private static readonly string[] _simulatorResources =
    [
        "simulator-fleet", "simulator-bidders", "simulator-coldchain"
    ];

    private IDistributedApplicationTestingBuilder? _builder;
    private DistributedApplication? _app;
    private string _keycloakTestPassword = string.Empty;

    public DistributedApplication App =>
        _app ?? throw new InvalidOperationException("The Aspire stack has not been initialized.");

    public async ValueTask InitializeAsync()
    {
        _keycloakTestPassword = RequireSecretVariables();
        await InitializeStackAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync().ConfigureAwait(false);
            _app = null;
        }

        if (_builder is IAsyncDisposable disposable)
        {
            await disposable.DisposeAsync().ConfigureAwait(false);
            _builder = null;
        }
    }

    public async Task<string> GetSimulatorAccessTokenAsync(CancellationToken cancellationToken)
    {
        return await RequestAccessTokenAsync(
            [
                new KeyValuePair<string, string>("grant_type", "client_credentials"),
                new KeyValuePair<string, string>("client_id", "tidebid-simulator"),
                new KeyValuePair<string, string>("client_secret", _keycloakTestPassword)
            ],
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<string> GetDevCliAccessTokenAsync(CancellationToken cancellationToken)
    {
        return await RequestAccessTokenAsync(
            [
                new KeyValuePair<string, string>("grant_type", "password"),
                new KeyValuePair<string, string>("client_id", "tidebid-dev-cli"),
                new KeyValuePair<string, string>("username", "buyer01"),
                new KeyValuePair<string, string>("password", _keycloakTestPassword)
            ],
            cancellationToken).ConfigureAwait(false);
    }

    public async Task WaitForRunningAsync(string resourceName, CancellationToken cancellationToken)
    {
        await App.ResourceNotifications.WaitForResourceAsync(
            resourceName,
            KnownResourceStates.Running,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task WaitForHealthyAsync(string resourceName, CancellationToken cancellationToken)
    {
        await App.ResourceNotifications.WaitForResourceHealthyAsync(resourceName, cancellationToken).ConfigureAwait(false);
    }

    public static IReadOnlyList<string> ExpectedInfrastructureResources => _infrastructureResources;

    public static IReadOnlyList<string> ExpectedHttpResources => _httpResources;

    public static IReadOnlyList<string> ExpectedSimulatorResources => _simulatorResources;

    private async Task InitializeStackAsync()
    {
        await EnsureNoRunningStackAsync().ConfigureAwait(false);

        using var startupTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var token = startupTimeout.Token;

        _builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.TideBid_AppHost>(token).ConfigureAwait(false);
        _app = await _builder.BuildAsync(token).ConfigureAwait(false);
        await _app.StartAsync(token).ConfigureAwait(false);

        foreach (string resource in _infrastructureResources)
        {
            await WaitForRunningAsync(resource, token).ConfigureAwait(false);
        }

        foreach (string resource in _httpResources)
        {
            await WaitForHealthyAsync(resource, token).ConfigureAwait(false);
        }

        foreach (string resource in _simulatorResources)
        {
            await WaitForRunningAsync(resource, token).ConfigureAwait(false);
        }

        await WaitForKeycloakRealmAsync(token).ConfigureAwait(false);
    }

    private static string RequireSecretVariables()
    {
        string? postgresPassword = Environment.GetEnvironmentVariable(PostgresPasswordVariable);
        string? keycloakAdminPassword = Environment.GetEnvironmentVariable(KeycloakAdminPasswordVariable);
        string? keycloakTestPassword = Environment.GetEnvironmentVariable(KeycloakTestPasswordVariable);

        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(postgresPassword))
        {
            missing.Add(PostgresPasswordVariable);
        }

        if (string.IsNullOrWhiteSpace(keycloakAdminPassword))
        {
            missing.Add(KeycloakAdminPasswordVariable);
        }

        if (string.IsNullOrWhiteSpace(keycloakTestPassword))
        {
            missing.Add(KeycloakTestPasswordVariable);
        }

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                "EndToEnd stack tests require these environment variables, set from the Aspire secret store "
                + "(aspire secret set Parameters:<name>) before running: "
                + string.Join(", ", missing)
                + ".");
        }

        return keycloakTestPassword!;
    }

    private static async Task EnsureNoRunningStackAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = timeout.Token;

        var startInfo = new ProcessStartInfo("docker")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add("ps");
        startInfo.ArgumentList.Add("--format");
        startInfo.ArgumentList.Add("{{.Names}}");

        Process? process;
        try
        {
            process = Process.Start(startInfo);
        } catch (Win32Exception exception)
        {
            throw new InvalidOperationException(
                "Docker CLI is not available. Start the local container runtime (Colima) before running EndToEnd tests.",
                exception);
        }

        if (process is null)
        {
            throw new InvalidOperationException(
                "Docker CLI could not be started. Start the local container runtime (Colima) before running EndToEnd tests.");
        }

        using (process)
        {
            string names;
            try
            {
                names = await process.StandardOutput.ReadToEndAsync(token).ConfigureAwait(false);
                await process.WaitForExitAsync(token).ConfigureAwait(false);
            } catch (OperationCanceledException exception)
            {
                throw new InvalidOperationException(
                    "Docker CLI did not respond within 15 seconds. Start the local container runtime (Colima) before running EndToEnd tests.",
                    exception);
            }

            if (process.ExitCode != 0)
            {
                string error = (await process.StandardError.ReadToEndAsync(token).ConfigureAwait(false)).Trim();
                throw new InvalidOperationException(
                    "Docker daemon is not reachable. Start the local container runtime (Colima) before running EndToEnd tests. "
                    + error);
            }

            string[] running = names
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(name => name.Contains("tidebid", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (running.Length > 0)
            {
                throw new InvalidOperationException(
                    "Another TideBid stack is already running (containers: "
                    + string.Join(", ", running)
                    + "). Stop it before running EndToEnd tests; the tests own the AppHost exclusively.");
            }
        }
    }

    private async Task WaitForKeycloakRealmAsync(CancellationToken cancellationToken)
    {
        using var client = App.CreateHttpClient("keycloak");
        var realmUri = new Uri("/realms/tidebid", UriKind.Relative);

        while (!cancellationToken.IsCancellationRequested)
        {
            bool realmReady;
            try
            {
                using var response = await client.GetAsync(realmUri, cancellationToken).ConfigureAwait(false);
                realmReady = response.StatusCode == HttpStatusCode.OK;
            } catch (HttpRequestException)
            {
                realmReady = false;
            }

            if (realmReady)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<string> RequestAccessTokenAsync(
        IReadOnlyList<KeyValuePair<string, string>> form,
        CancellationToken cancellationToken)
    {
        using var client = App.CreateHttpClient("keycloak");
        using var content = new FormUrlEncodedContent(form);
        var tokenUri = new Uri("/realms/tidebid/protocol/openid-connect/token", UriKind.Relative);

        using var response = await client.PostAsync(tokenUri, content, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new InvalidOperationException(
                $"Keycloak token request failed with status {(int)response.StatusCode}.");
        }

        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        using var document = JsonDocument.Parse(body);
        string? accessToken = document.RootElement.GetProperty("access_token").GetString();
        return accessToken
            ?? throw new InvalidOperationException("Keycloak token response did not contain an access token.");
    }
}
