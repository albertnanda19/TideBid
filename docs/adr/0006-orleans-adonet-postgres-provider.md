# 0006: Orleans ADO.NET provider on PostgreSQL

## Status

Accepted

## Context

Orleans needs a clustering provider for silo membership and a grain storage provider for persisted grain state. Two candidates were available from TideBid's existing infrastructure: the ADO.NET provider on PostgreSQL (`Microsoft.Orleans.Clustering.AdoNet` and `Microsoft.Orleans.Persistence.AdoNet` 10.4.2, invariant `Npgsql`), and a Valkey/Redis provider.

Three measured facts drove the comparison. The Redis-based Orleans providers are stable for clustering and persistence at 10.4.2, but `Microsoft.Orleans.Streaming.Redis` exists only as an alpha build (`10.4.2-alpha.1`), so a Valkey deployment would still leave streaming unresolved. Valkey in TideBid also carries SignalR backplane and cache traffic, where an eviction policy can discard keys; cluster membership and grain state must not depend on eviction behaviour or on cache persistence settings. PostgreSQL, by contrast, is already operated for the application databases, and membership rows plus grain state stored there survive cache flushes and evictions.

The ADO.NET provider at 10.4.2 exposes no schema option. PostgreSQL isolation therefore comes from the `orleans` schema selected through `search_path`, and the vendor scripts (`PostgreSQL-Main.sql`, `PostgreSQL-Clustering.sql`, `PostgreSQL-Persistence.sql`) must create their tables there before the first silo joins a cluster. The vendor scripts are not idempotent as published and contain comments, while TideBid requires comment-free files in the repository. The PostgreSQL data volume used in development is persistent, so container init scripts mounted into the database image would run only when a fresh volume is created: an existing volume would never receive the tables, and a partially provisioned schema would stay broken.

## Decision

Clustering and grain storage use the ADO.NET provider on PostgreSQL. The silo host (`TideBid.AuctionEngine`) configures `UseAdoNetClustering` and `AddAdoNetGrainStorage` with invariant `Npgsql` and the Aspire connection named `tidebid`. The connection string handed to the provider carries `SearchPath=orleans`, so every unqualified Orleans table name resolves inside the `orleans` schema.

Schema provisioning is placed in two locations, using the same three script files:

- In Development, the engine ensures the schema programmatically before the silo starts. It creates the schema when missing, serializes concurrent first starts with a PostgreSQL advisory lock, checks for the core tables (`OrleansQuery`, `OrleansMembershipTable`, `OrleansStorage`), and runs the embedded scripts only when a core table is missing. A partially provisioned schema is repaired because all three scripts then run. Outside Development the engine never executes DDL.
- In production, the deployment bundle runs the same three files once against the target database with `search_path` set to `orleans`, before the first silo starts. The engine process is not the provisioning path there.

The committed scripts are comment-free copies of the vendor scripts for Orleans 10.4.2 with idempotence added: `CREATE TABLE IF NOT EXISTS`, `CREATE INDEX IF NOT EXISTS`, `CREATE OR REPLACE FUNCTION`, and `INSERT ... ON CONFLICT (QueryKey) DO UPDATE` for the `OrleansQuery` rows. Re-running them is safe; on an upgraded Orleans version the bundle run refreshes the stored query texts, with all silos stopped during the run and restarted afterwards. Manual DDL against a live database and PostgreSQL container init scripts were rejected: the former is not repeatable or part of any deployment, and the latter silently does nothing on the persistent development volume once it exists.

The application host supplies the cluster identity (`ClusterId`, `ServiceId`) and allocates the silo and gateway ports through named Aspire TCP endpoints, passing the allocated ports to the engine as configuration instead of relying on provider defaults. Multiple local silos therefore never collide on fixed ports.

## Consequences

Positive:

- Membership and grain state are durable in the same PostgreSQL that TideBid already backs up, independent of Valkey eviction or flushes.
- Local development needs no manual database step: the first engine start through the application host provisions the schema, and later starts find the tables and skip the scripts.
- The exact, cleaned scripts are versioned with the code and tied to the pinned Orleans version, so provisioning is reviewable and repeatable in every environment.
- The chosen providers are stable releases; the only alpha Orleans provider (Redis streaming) is not in the critical path.

Negative:

- Production provisioning is an explicit deployment-bundle step. Deploying the engine without running the scripts against a fresh database fails silo startup.
- Upgrading Orleans requires re-creating the cleaned script copies and re-verifying them; the Development ensure step deliberately creates only missing schemas, so query-text refresh after an upgrade is the bundle run's job, with silos stopped.
- PostgreSQL briefly stores membership heartbeats that a cache provider would hold in memory; this is accepted because the take decision itself never waits on storage.

The streaming provider is not decided here and remains a separate decision.
