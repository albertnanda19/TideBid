using System.Data.Common;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using RabbitMQ.Client;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.RabbitMQ;

namespace TideBid.IntegrationTests.Messaging;

internal static class OutboxTestHost
{
    internal const string PostgresEnvironmentVariable = "TIDEBID_TEST_POSTGRESQL_CONNECTION";

    internal const string RabbitMqEnvironmentVariable = "TIDEBID_TEST_RABBITMQ_CONNECTION";

    private static readonly TimeSpan[] _retryDelays =
    [
        TimeSpan.FromMilliseconds(100),
        TimeSpan.FromMilliseconds(500),
        TimeSpan.FromMilliseconds(2000)
    ];

    public static (string PostgresConnectionString, string RabbitMqConnectionString) RequireConnections()
    {
        string? postgres = Environment.GetEnvironmentVariable(PostgresEnvironmentVariable);
        string? rabbitMq = Environment.GetEnvironmentVariable(RabbitMqEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(postgres) || string.IsNullOrWhiteSpace(rabbitMq))
        {
            Assert.Skip($"Environment variables {PostgresEnvironmentVariable} and {RabbitMqEnvironmentVariable} must contain the AppHost PostgreSQL and RabbitMQ connection strings to run this infrastructure test.");
        }

        return (postgres, rabbitMq);
    }

    public static string NewSuffix() => Guid.NewGuid().ToString("N")[..8];

    public static IHost CreateHost(
        string postgresConnectionString,
        string rabbitMqConnectionString,
        string eventsSchemaName,
        string wolverineSchemaName,
        Action<WolverineOptions> configureWolverine)
    {
        ArgumentNullException.ThrowIfNull(configureWolverine);
        return Host.CreateDefaultBuilder()
            .UseEnvironment("Development")
            .ConfigureServices(services =>
            {
                var marten = services.AddMarten(options =>
                    {
                        options.Connection(postgresConnectionString);
                        options.Events.DatabaseSchemaName = eventsSchemaName;
                        options.Schema.For<OutboxProbeDocument>().UniqueIndex(document => document.Code);
                        options.Schema.For<OutboxProbeDocument>().DatabaseSchemaName(eventsSchemaName);
                        options.Schema.For<OutboxProcessedDocument>().DatabaseSchemaName(eventsSchemaName);
                    })
                    .IntegrateWithWolverine(integration =>
                    {
                        integration.MainDatabaseConnectionString = postgresConnectionString;
                        integration.MessageStorageSchemaName = wolverineSchemaName;
                    });
                marten.UseLightweightSessions();
                marten.ApplyAllDatabaseChangesOnStartup();
            })
            .UseWolverine(options =>
            {
                options.Policies.AutoApplyTransactions();
                options.Policies.UseDurableLocalQueues();
                options.Policies.OnException<DbException>()
                    .RetryWithCooldown(_retryDelays)
                    .WithFullJitter()
                    .Then.MoveToErrorQueue();
                options.Policies.OnException<TimeoutException>()
                    .RetryWithCooldown(_retryDelays)
                    .WithFullJitter()
                    .Then.MoveToErrorQueue();
                options.Policies.OnException<Exception>()
                    .RetryWithCooldown(_retryDelays)
                    .WithFullJitter()
                    .Then.MoveToErrorQueue();
                options.UseRabbitMq(new Uri(rabbitMqConnectionString))
                    .AutoProvision()
                    .EnableDeadLetterQueueRecovery();
                options.Discovery.IncludeAssembly(typeof(OutboxProbeEvent).Assembly);
                configureWolverine(options);
            })
            .Build();
    }

    [SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "The command only drops schemas whose generated names are validated against the test-owned prefix before use; identifiers cannot be sent as parameters.")]
    public static async Task DropSchemasAsync(string postgresConnectionString, string eventsSchemaName, string wolverineSchemaName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(postgresConnectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventsSchemaName);
        ArgumentException.ThrowIfNullOrWhiteSpace(wolverineSchemaName);
        if (!IsTestSchemaName(eventsSchemaName) || !IsTestSchemaName(wolverineSchemaName))
        {
            throw new InvalidOperationException("Refusing to drop schemas outside the outbox test namespace.");
        }

        using var connection = new NpgsqlConnection(postgresConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        using var command = connection.CreateCommand();
        command.CommandText = $"DROP SCHEMA IF EXISTS \"{eventsSchemaName}\" CASCADE";
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        command.CommandText = $"DROP SCHEMA IF EXISTS \"{wolverineSchemaName}\" CASCADE";
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static bool IsTestSchemaName(string schemaName) =>
        schemaName.StartsWith("outbox_test_", StringComparison.Ordinal)
        && schemaName.All(character => char.IsLetterOrDigit(character) || character == '_');

    public static async Task<int> QueueMessageCountAsync(string rabbitMqConnectionString, string queueName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rabbitMqConnectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(queueName);
        var factory = new ConnectionFactory { Uri = new Uri(rabbitMqConnectionString) };
        using var connection = await factory.CreateConnectionAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        using var channel = await connection.CreateChannelAsync(cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(false);
        var queue = await channel.QueueDeclareAsync(queueName, durable: true, exclusive: false, autoDelete: false, passive: true, cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(false);
        return (int)queue.MessageCount;
    }

    public static async Task<string?> BasicGetBodyAsync(string rabbitMqConnectionString, string queueName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rabbitMqConnectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(queueName);
        var factory = new ConnectionFactory { Uri = new Uri(rabbitMqConnectionString) };
        using var connection = await factory.CreateConnectionAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        using var channel = await connection.CreateChannelAsync(cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(false);
        var result = await channel.BasicGetAsync(queueName, autoAck: true, cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(false);
        return result is null ? null : Encoding.UTF8.GetString(result.Body.Span);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Cleanup deletes queues that may already be absent after a failed start; absence is success for cleanup.")]
    public static async Task DeleteQueueIfExistsAsync(string rabbitMqConnectionString, string queueName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rabbitMqConnectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(queueName);
        try
        {
            var factory = new ConnectionFactory { Uri = new Uri(rabbitMqConnectionString) };
            using var connection = await factory.CreateConnectionAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
            using var channel = await connection.CreateChannelAsync(cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(false);
            await channel.QueueDeleteAsync(queueName, ifUnused: false, ifEmpty: false, cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(false);
        } catch (Exception)
        {
        }
    }

    public static async Task WaitUntilAsync(Func<bool> condition, string because, int timeoutSeconds = 30)
    {
        ArgumentNullException.ThrowIfNull(condition);
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.Elapsed > TimeSpan.FromSeconds(timeoutSeconds))
            {
                Assert.Fail($"Timed out waiting: {because}");
            }

            await Task.Delay(100, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task WaitUntilAsync(Func<Task<bool>> condition, string because, int timeoutSeconds = 30)
    {
        ArgumentNullException.ThrowIfNull(condition);
        var stopwatch = Stopwatch.StartNew();
        while (!await condition().ConfigureAwait(false))
        {
            if (stopwatch.Elapsed > TimeSpan.FromSeconds(timeoutSeconds))
            {
                Assert.Fail($"Timed out waiting: {because}");
            }

            await Task.Delay(100, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}
