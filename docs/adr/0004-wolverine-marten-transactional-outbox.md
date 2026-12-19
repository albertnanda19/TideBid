# 0004: Wolverine and Marten transactional outbox

## Status

Proposed

## Context

The modular monolith host (`TideBid.Api`) must route commands and events inside each module, exchange asynchronous messages between modules, run long-lived settlement sagas, and publish integration events without losing them when the process or a broker fails. Those messages originate from state changes in PostgreSQL, so a state commit and its outgoing message must succeed or fail together. That atomicity requirement is the transactional outbox problem.

Two licensing facts constrained the mediator and messaging choice. MediatR releases from version 13 and MassTransit releases from version 9 are commercially licensed, while TideBid is a free, self-hosted project that cannot take on commercial licences. Wolverine (`WolverineFx` 7.2.0), Marten (10.4.0), and their PostgreSQL and RabbitMQ integrations are MIT-licensed. AutoMapper from version 15 and FluentAssertions from version 8 are likewise commercial and are not used.

One shared Marten document store was compared with one store per module. Marten's Wolverine integration targets a single main store: its outbox storage, transactions, and message schema attach to that store. A per-module store layout would need a main store plus ancillary stores, separate connection pools, and transaction enlistment for stores the integration does not manage as primary, none of which is proven for this pairing. Module isolation on a shared store is still achievable: each module's document types are mapped to their own PostgreSQL schema, so tables never mix across modules even though the event store schema is shared by design between Landing and Wallet.

A further measured constraint appeared at runtime verification time. The pinned Npgsql driver is 10.0.4, aligned with the EF Core PostgreSQL provider and the Aspire Npgsql client for .NET 10. Marten 10.4.0 reaches Npgsql through Weasel.Postgresql, which is compiled against Npgsql 11.0.0 and requires Npgsql 11.0.0 or newer. On .NET 10 the Api host therefore fails during startup while registering the Marten store, before any schema is created or message is handled. This is a package-pin incompatibility, not a design defect in the outbox approach, but it is unresolved at the time of writing.

## Decision

Messaging, mediation, saga persistence, and the transactional outbox use Wolverine on RabbitMQ, integrated with Marten:

- One shared Marten store serves the host from the Aspire `tidebid` connection. Event storage lives in the `events` schema. The Wolverine message storage (inbox, outbox, dead letters) lives in the `wolverine` schema of the same database, through `IntegrateWithWolverine` with durable local queues and automatic transaction application. Module document types map per type to the `landing` and `wallet` schemas when the first types are introduced; no document tables exist before then.
- RabbitMQ is the external transport (Aspire connection `rabbitmq`), with automatic provisioning of exchanges and queues and dead-letter queue recovery into durable storage. Database and timeout failures retry with cooldown and full jitter, then move to the error queue.
- Schema creation is applied on startup in Development only; production schemas are created by the deployment process.
- Readiness health checks cover PostgreSQL, RabbitMQ, and Valkey as one set.
- Rejected alternatives: MediatR (commercial licence from version 13) and MassTransit (commercial licence from version 9) for mediation and messaging; one Marten store per module, because only the main store receives proven Wolverine outbox and transaction integration, and the added pools and ancillary-store enlistment buy isolation that per-schema document mapping already provides for tables.

## Consequences

Positive:

- A state change and its integration events commit in one PostgreSQL transaction; a crash after commit cannot lose the outgoing message, and the durable outbox retries delivery after restart.
- One mediator, bus, and saga model covers in-process commands, cross-module messages, and RabbitMQ delivery, with dead letters recoverable instead of silently dropped.
- All components are free licences and run locally under the application host.

Negative:

- The decision is not yet runtime-proven. Host startup currently fails before Marten registration completes because Weasel-based Marten binaries require the Npgsql 11.0.0 assembly while the pinned driver is 10.0.4. Until that pin conflict is resolved by an explicit decision, the `events` and `wolverine` schemas are not created, no RabbitMQ objects are provisioned by the host, and HybridCache, SignalR backplane, hub authentication, and readiness behavior remain unverified at runtime even though they compile and pass container-free tests.
- Resolving the pin conflict has three candidate directions, each needing its own review: raising the Npgsql pin to a release that provides a .NET 10 dependency group (11.0.0 does) while the EF Core PostgreSQL provider's last .NET 10 release targets the 10.0.x driver line and Aspire's Npgsql client builds against 10.0.4; moving the Marten and Wolverine stack to releases built against the 10.0.x driver, which do not exist in the current major lines; or waiting for upstream releases that reconcile the driver lines. The choice also reopens the driver alignment recorded for the EF Core provider and the Aspire client.
- One shared store means module teams share one connection pool and one schema-creation lifecycle; per-type schema mapping is a standing obligation for every new document type, and forgetting it would silently land documents in the default schema.
- Wolverine's main-store integration fixes the message storage schema of the application as a whole, so a future extraction of a module into a service must re-decide its store and outbox ownership.

This record moves from Proposed to Accepted only after the pin conflict is resolved and runtime verification shows startup schema creation, RabbitMQ provisioning with dead-letter recovery, the cache and backplane round trips, hub authentication with real tokens, and readiness transitions against live infrastructure.
