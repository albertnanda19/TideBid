# TideBid

Real-time fish auction and traceability platform for a fish auction house, built with .NET 10.

TideBid sells fish lots through a descending-price Dutch clock auction: the price of a lot drops automatically at regular intervals, and the first buyer to take the lot wins it at the current price. The sale is settled through a double-entry ledger, the fisher is paid, and every lot receives a public QR page showing its vessel, catch zone, landing time, and cold-chain temperature history from the quay to the buyer.

## The problem

At many fish auction houses, sales still rely on shouted bids, paper records, and payments that can be delayed for days. Fishers cannot be sure they received a fair price, buyers outside the harbour cannot take part, and the origin of the fish is lost once it leaves the quay.

TideBid addresses three problems at once:

- **Fast, fair price discovery.** A descending clock sells a lot in seconds, and every buyer — on site or remote — sees the same price at the same time.
- **Payment certainty.** Buyers must hold a deposit before joining a session, so funds are reserved before bidding starts and the fisher is paid without delay after a sale.
- **Traceability from quay to plate.** Each lot carries an identity, a temperature history, and an ownership chain that anyone can verify by scanning a public QR code.

The hard part is concurrency: many buyers can take the same lot in the same millisecond, but exactly one of them may win each unit and overselling must never happen. Server time is the only source of price truth, so the clock cannot depend on client clocks.

## Project status

TideBid is in an early foundation stage. The repository scaffold is in place: the full solution layout, shared building blocks (result handling, strongly typed identifiers, aggregate base types), and the HTTP host of the API. Vessel landing recording is implemented: `POST /api/v1/landings` (officer role, `Idempotency-Key` required), `GET /api/v1/landings/{landingId}` (officer or admin), and `PUT /api/v1/landings/{landingId}` (officer, `If-Match` required), with strong `ETag` versioning and RFC 9457 ProblemDetails errors carrying a stable `code`. The remaining business features — lot creation and grading, the auction clock itself, wallet and settlement, traceability pages, and the Blazor feature screens — are planned but not implemented yet. Several infrastructure packages are already pinned in central package management for the upcoming feature work.

There are no benchmark results or screenshots yet, and none are claimed here.

## Architecture

TideBid is a modular monolith with one separate service. The modules `Landing`, `Wallet`, `Settlement`, and `Traceability` live inside `TideBid.Api` behind strict module boundaries. Only the auction clock runs separately in `TideBid.AuctionEngine`, because it alone needs millisecond-level responsiveness, horizontal scaling, and per-lot failover. Clients talk only to the API and its SignalR hub; the API calls Orleans grains, and grains stream price ticks back through the API to connected clients.

```mermaid
flowchart TB
    subgraph Clients
        WEB["TideBid.Web (Blazor)<br/>auction room, auctioneer console, public QR page"]
        BOTS["Bidder bots<br/>load simulator"]
        SENSOR["Temperature sensor simulator<br/>publishes readings per lot"]
    end

    subgraph Application
        API["TideBid.Api (modular monolith)<br/>Landing - Wallet - Settlement - Traceability<br/>Minimal API + SignalR hub<br/>Wolverine commands, sagas, outbox"]
        ENGINE["TideBid.AuctionEngine (Orleans)<br/>one LotClock grain per lot<br/>price ticks and take validation<br/>failover across silos"]
    end

    subgraph Infrastructure["Shared infrastructure (containers via Aspire)"]
        PG[("PostgreSQL<br/>Marten, EF Core")]
        MQ["RabbitMQ<br/>Wolverine bus"]
        VK["Valkey<br/>SignalR backplane, cache"]
        KC["Keycloak<br/>OIDC sign-in"]
        MQTT["Mosquitto<br/>MQTT broker"]
    end

    WEB -- "HTTPS + SignalR" --> API
    BOTS -- "SignalR" --> API
    API <-- "Orleans grains and streams" --> ENGINE
    SENSOR -- "MQTT" --> MQTT
    API --> PG
    API --> MQ
    API --> VK
    API --> KC
    API --> MQTT
    ENGINE --> PG
    ENGINE --> VK
```

Key architectural choices are recorded as Architecture Decision Records in [`docs/adr/`](docs/adr/):

- [0001 Modular monolith](docs/adr/0001-modular-monolith.md)
- [0002 Orleans for the auction clock](docs/adr/0002-orleans-for-auction-clock.md)
- [0003 Limited event sourcing](docs/adr/0003-limited-event-sourcing.md)
- [0004 Wolverine and Marten transactional outbox](docs/adr/0004-wolverine-marten-transactional-outbox.md)
- [0006 Orleans ADO.NET provider on PostgreSQL](docs/adr/0006-orleans-adonet-postgres-provider.md)
- [0007 Idempotency-Key request ledger](docs/adr/0007-idempotency-key-request-ledger.md)
- [0008 Event-sourced landing record](docs/adr/0008-event-sourced-landing-record.md)
- [0009 Strong ETag and If-Match](docs/adr/0009-etag-if-match-optimistic-concurrency.md)

## Tech stack

| Area | Choice |
|---|---|
| Runtime and language | .NET 10 LTS, C# 14 |
| Local orchestration | Aspire AppHost, ServiceDefaults, Aspire dashboard |
| API | ASP.NET Core Minimal API, built-in OpenAPI + Scalar UI, Asp.Versioning |
| Real-time | SignalR with a Valkey backplane |
| Auction engine | Microsoft Orleans (one grain per lot) |
| Event store and documents | Marten on PostgreSQL |
| Relational read models | EF Core with Npgsql |
| Messaging, mediation, sagas, outbox | Wolverine with RabbitMQ |
| Cache | HybridCache backed by Valkey |
| Identity | Keycloak (OIDC), JWT Bearer tokens |
| Frontend | Blazor Web App (Interactive Server + WebAssembly), MudBlazor |
| IoT telemetry | MQTTnet with Eclipse Mosquitto |
| Validation and mapping | FluentValidation, Mapperly |
| Resilience | Microsoft.Extensions.Resilience (Polly v8) |
| PDF and local mail | QuestPDF, Mailpit |
| Observability | OpenTelemetry to the Aspire dashboard |
| Testing | xUnit v3, Shouldly, NSubstitute, Testcontainers, Aspire.Hosting.Testing, FsCheck, Verify, Bogus |
| Load testing | NBomber with a .NET bidder-bot simulator |

All components are free and open source and run locally. Payments are simulated with virtual deposit balances; there is no payment gateway.

## Repository structure

The solution contains 34 projects with central package management (`Directory.Packages.props`) and shared build settings (`Directory.Build.props`).

```text
tidebid/
├── src/
│   ├── TideBid.AppHost/                 Aspire orchestration
│   ├── TideBid.ServiceDefaults/         OpenTelemetry, health checks, resilience
│   ├── TideBid.Api/                     Modular monolith host + SignalR hub
│   ├── TideBid.AuctionEngine/           Orleans silo for the auction clock
│   ├── TideBid.AuctionEngine.Contracts/ Grain interfaces and serializable messages
│   ├── TideBid.Web/                     Blazor Web App
│   ├── TideBid.Web.Client/              Blazor WebAssembly client
│   ├── Modules/
│   │   ├── Landing/                     Domain, Application, Infrastructure, Contracts
│   │   ├── Wallet/                      Domain, Application, Infrastructure, Contracts
│   │   ├── Settlement/                  Domain, Application, Infrastructure, Contracts
│   │   └── Traceability/                Domain, Application, Infrastructure, Contracts
│   ├── BuildingBlocks/                  Shared foundations (Result, typed IDs, aggregates)
│   └── Simulators/
│       ├── TideBid.Simulator.Fleet/     Vessels, landings, lots
│       ├── TideBid.Simulator.Bidders/   SignalR bidder bots
│       └── TideBid.Simulator.ColdChain/ MQTT temperature sensors
├── tests/                               Unit, Integration, EndToEnd, Architecture, Property, Load
├── docs/
│   └── adr/                             Architecture Decision Records
├── infra/                               Keycloak realm export, Mosquitto configuration
└── TideBid.slnx                         Solution file
```

## Prerequisites

- .NET 10 SDK (the version is pinned in `global.json`)
- Aspire CLI (`dotnet tool install -g Aspire.Cli`)
- A Docker-compatible container runtime for the infrastructure containers managed by Aspire

## Quick start

Configure the AppHost parameters through the Aspire CLI secret store. Replace the placeholders with your own local values; never commit real secrets.

```bash
aspire secret set "Parameters:postgres-password" "<value>"
aspire secret set "Parameters:keycloak-admin-password" "<value>"
aspire secret set "Parameters:keycloak-test-password" "<value>"
```

Then start the whole system:

```bash
aspire run
```

Aspire shows a dashboard with the URL, logs, traces, and metrics of every resource. Alternatively, run the AppHost project directly with `dotnet run --project src/TideBid.AppHost`.

To build and run the test suite:

```bash
dotnet build TideBid.slnx
dotnet test TideBid.slnx
```

## End-to-end smoke tests

`tests/EndToEnd/TideBid.EndToEndTests` starts the full Aspire stack once (via `Aspire.Hosting.Testing`) and verifies that every resource starts, the HTTP services report healthy, and the API authentication gate behaves correctly: the system probe and the auction hub negotiation reject anonymous calls and accept tokens issued to `tidebid-simulator` (client credentials) and `tidebid-dev-cli` (password grant for test user `buyer01`). The tests only read; they do not write business data. They are not run by CI because they need a container runtime and the full stack.

The test fixture reads the AppHost parameter values from `Parameters__<name>` environment variables, fails fast with a clear message when they are missing, and refuses to run while another TideBid stack is already using the container runtime. Provide the values from your local secret store (never print or commit them), make sure no TideBid containers are running, then run only this project:

```bash
env \
  "Parameters__postgres-password=<value-from-your-secret-store>" \
  "Parameters__keycloak-admin-password=<value-from-your-secret-store>" \
  "Parameters__keycloak-test-password=<value-from-your-secret-store>" \
  dotnet test tests/EndToEnd/TideBid.EndToEndTests/TideBid.EndToEndTests.csproj
```

## How the auction works

1. A lot is registered at the quay, weighed, and graded.
2. The auctioneer schedules lots into a session and starts the descending clock.
3. The price per kilogram steps down at fixed intervals. The current price is always computed on the server from a single authoritative clock; clients only display it.
4. A buyer presses **TAKE**. The take request carries the tick the buyer saw; the server validates the tick, the buyer's reserved spending limit, and the remaining quantity, and accepts at most one winner per unit.
5. After a partial take the clock pauses briefly, steps back up, and descends again for the remaining quantity. A lot that reaches its reserve price unsold can be rescheduled.
6. Settlement captures the reserved funds, deducts the auction house fee, issues an invoice, and pays the fisher. The lot's public QR page then shows the new owner and the full temperature history.

## Contributing

Contributions are welcome. Please keep changes small and focused, and follow the principles already used in the codebase:

- Full English in code, tests, and messages.
- No comments in source files; clarity comes from naming, types, and structure.
- Business failures are returned as results, not thrown as exceptions, and are mapped to ProblemDetails responses.
- Time is read through an injected `TimeProvider`, never from the system clock directly, so time-dependent logic stays testable.
- Modules communicate through their public contracts and integration events; a module never references another module's internals.

## License

Released under the [MIT License](LICENSE).
