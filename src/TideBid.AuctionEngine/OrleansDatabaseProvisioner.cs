using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace TideBid.AuctionEngine;

internal static class OrleansDatabaseProvisioner
{
    internal const string SchemaName = "orleans";

    private const string MainScriptResourceName = "TideBid.AuctionEngine.Database.PostgreSQL-Main.sql";
    private const string ClusteringScriptResourceName = "TideBid.AuctionEngine.Database.PostgreSQL-Clustering.sql";
    private const string PersistenceScriptResourceName = "TideBid.AuctionEngine.Database.PostgreSQL-Persistence.sql";
    private const string CreateSchemaSql = "CREATE SCHEMA IF NOT EXISTS " + SchemaName + ";";
    private const string SetSearchPathSql = "SET search_path TO " + SchemaName + ";";
    private const string AcquireProvisioningLockSql = "SELECT pg_advisory_lock(hashtext('tidebid.orleans.provisioning'));";
    private const string ReleaseProvisioningLockSql = "SELECT pg_advisory_unlock(hashtext('tidebid.orleans.provisioning'));";
    private const string TablesExistSql =
        "SELECT to_regclass('OrleansQuery') IS NOT NULL "
        + "AND to_regclass('OrleansMembershipTable') IS NOT NULL "
        + "AND to_regclass('OrleansStorage') IS NOT NULL;";

    private static readonly Action<ILogger, bool, Exception?> _logProvisioningCompleted = LoggerMessage.Define<bool>(
        LogLevel.Information,
        new EventId(2001, "OrleansDatabaseProvisioningCompleted"),
        "Orleans database schema ensured in Development. ScriptsExecuted: {ScriptsExecuted}.");

    private static readonly string[] _scriptResourceNames =
    [
        MainScriptResourceName,
        ClusteringScriptResourceName,
        PersistenceScriptResourceName
    ];

    internal static async Task EnsureSchemaAsync(string connectionString, ILogger logger, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(logger);

        var connection = new NpgsqlConnection(connectionString);

        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await ExecuteSqlAsync(connection, CreateSchemaSql, cancellationToken).ConfigureAwait(false);
            await ExecuteSqlAsync(connection, SetSearchPathSql, cancellationToken).ConfigureAwait(false);
            await ExecuteSqlAsync(connection, AcquireProvisioningLockSql, cancellationToken).ConfigureAwait(false);

            bool scriptsExecuted = false;

            try
            {
                if (!await TablesExistAsync(connection, cancellationToken).ConfigureAwait(false))
                {
                    foreach (string scriptResourceName in _scriptResourceNames)
                    {
                        string script = await ReadEmbeddedScriptAsync(scriptResourceName, cancellationToken).ConfigureAwait(false);
                        await ExecuteSqlAsync(connection, script, cancellationToken).ConfigureAwait(false);
                    }

                    scriptsExecuted = true;
                }
            } finally
            {
                await ExecuteSqlAsync(connection, ReleaseProvisioningLockSql, CancellationToken.None).ConfigureAwait(false);
            }

            _logProvisioningCompleted(logger, scriptsExecuted, null);
        }
    }

    private static async Task<bool> TablesExistAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        using var command = new NpgsqlCommand(TablesExistSql, connection);
        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return result is true;
    }

    private static async Task<string> ReadEmbeddedScriptAsync(string resourceName, CancellationToken cancellationToken)
    {
        var assembly = typeof(OrleansDatabaseProvisioner).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded Orleans database script '{resourceName}' is missing.");

        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
    }

    [SuppressMessage("Security", "CA2100", Justification = "SQL text comes only from embedded Orleans scripts and internal constants, never from user input.")]
    private static async Task ExecuteSqlAsync(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
