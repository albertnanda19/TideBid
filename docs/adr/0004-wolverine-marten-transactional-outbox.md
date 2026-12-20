# 0004: Wolverine and Marten transactional outbox

## Status

Accepted

## Context

The modular monolith host (`TideBid.Api`) must route commands and events inside each module, exchange asynchronous messages between modules, run long-lived settlement sagas, and publish integration events without losing them when the process or a broker fails. Those messages originate from state changes in PostgreSQL, so a state commit and its outgoing message must succeed or fail together. That atomicity requirement is the transactional outbox problem.

Two licensing facts constrained the mediator and messaging choice. MediatR releases from version 13 and MassTransit releases from version 9 are commercially licensed, while TideBid is a free, self-hosted project that cannot take on commercial licences. Wolverine (`WolverineFx` 7.2.0), Marten (10.4.0), and their PostgreSQL and RabbitMQ integrations are MIT-licensed. AutoMapper from version 15 and FluentAssertions from version 8 are likewise commercial and are not used.

One shared Marten document store was compared with one store per module. Marten's Wolverine integration targets a single main store: its outbox storage, transactions, and message schema attach to that store. A per-module store layout would need a main store plus ancillary stores, separate connection pools, and transaction enlistment for stores the integration does not manage as primary, none of which is proven for this pairing. Module isolation on a shared store is still achievable: each module's document types are mapped to their own PostgreSQL schema, so tables never mix across modules even though the event store schema is shared by design between Landing and Wallet.

A further measured constraint appeared at runtime verification time. The previously pinned Npgsql driver was 10.0.4, aligned with the EF Core PostgreSQL provider and the Aspire Npgsql client for .NET 10. Marten 10.4.0 reaches Npgsql through Weasel.Postgresql, which is compiled against Npgsql 11.0.0 and requires Npgsql 11.0.0 or newer, so the Api host failed during startup while registering the Marten store. The pin conflict was resolved by raising the central Npgsql pin to 11.0.0, the first stable 11.x release providing a net10.0 dependency group, while keeping Npgsql.EntityFrameworkCore.PostgreSQL at 10.0.4 (the last release providing a net10.0 group; its 11.0.0 release targets net11.0 only and the 10.0.4 provider declares Npgsql 10.0.4 as a minimum version). Runtime compatibility of the 10.0.4 EF Core provider on the 11.0.0 driver was proven in an isolated sandbox against the running database (insert into a session temporary table, parameterized LINQ query, and scalar query all succeeded), and the Aspire Npgsql client, the Orleans ADO.NET provider, Marten, and Weasel were all proven against the 11.0.0 driver by the full application host. One further startup requirement surfaced after the pin change: Wolverine 7.2.0 runs in dynamic code-generation mode by default and refuses to start without a runtime Roslyn compiler, so the host references WolverineFx.RuntimeCompilation 7.2.0.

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

- Runtime verification after the pin change proved startup schema creation for the Wolverine message storage (`wolverine` schema with inbox, outbox, dead-letter, and agent tables), RabbitMQ provisioning (dead-letter exchange and queues declared by the host), HybridCache over the Valkey L2 store, hub authentication with real tokens including the per-user connection limit, and readiness transitions when a dependency is stopped and started. The EF Core PostgreSQL provider remains on the 10.0.4 line for .NET 10 while the driver is 11.0.0; that pairing is proven by the sandbox check described in the context, but the first production read model must still re-prove it under its own queries and migrations.
- Three behaviors remain unproven because no business message type or hub client method exists yet: an actual outbox message round trip (the outbox and inbox tables exist and the durability agents start without errors, and the exchanges are provisioned, but no message has been sent), dead-letter recovery of a real failed message (configuration and durable storage are in place; nothing has dead-lettered), and SignalR backplane delivery between two Api instances (both instances negotiate and connect against the shared Valkey backplane, but the shell hub sends no server-to-client messages to forward). Each must be re-verified when the first message type and hub method land.
- The `events` schema is not created at startup while no event or document types are registered; startup creates the Wolverine message storage and Marten's default document storage instead. The first event-sourcing type must prove event schema creation and must map its documents to the `landing` or `wallet` schema as recorded in the decision.
- The host runs Wolverine in dynamic code-generation mode with the runtime compilation package referenced. Static pre-generated code remains the follow-up when the first handler lands, so production hosts can ship without Roslyn.
- One shared store means module teams share one connection pool and one schema-creation lifecycle; per-type schema mapping is a standing obligation for every new document type, and forgetting it would silently land documents in the default schema.
- Wolverine's main-store integration fixes the message storage schema of the application as a whole, so a future extraction of a module into a service must re-decide its store and outbox ownership.

This record was Accepted after the pin conflict was resolved and runtime verification against live infrastructure showed startup schema creation, RabbitMQ provisioning, the cache round trip, hub authentication with real tokens and the per-user connection limit, and readiness transitions. The unproven behaviors listed above are consequences of having no message types or hub methods yet, not open questions about the outbox design itself.
