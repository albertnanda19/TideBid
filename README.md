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

TideBid is in an early foundation stage. The repository scaffold is in place: the full solution layout, shared building blocks (result handling, strongly typed identifiers, aggregate base types), and the HTTP host of the API. Vessel landing recording is implemented: `POST /api/v1/landings` (officer role, `Idempotency-Key` required), `GET /api/v1/landings/{landingId}` (officer or admin), and `PUT /api/v1/landings/{landingId}` (officer, `If-Match` required), with strong `ETag` versioning and RFC 9457 ProblemDetails errors carrying a stable `code`. Lot creation and grading is implemented: `POST /api/v1/landings/{landingId}/lots` (officer role, `Idempotency-Key` required), `GET /api/v1/lots/{lotId}` (officer or admin), and `GET /api/v1/lots/{lotId}/label` (officer or admin), with the same `ETag` versioning and ProblemDetails errors. Auction session composition is also implemented: an auctioneer can list lots (`GET /api/v1/lots`, auctioneer or admin), compose a session (`POST /api/v1/auction-sessions`, auctioneer only, `Idempotency-Key` required), read a session (`GET /api/v1/auction-sessions/{sessionId}`, auctioneer or admin), and cancel a session (`POST /api/v1/auction-sessions/{sessionId}/cancel`, auctioneer only, `Idempotency-Key` required); the auctioneer can also read a single lot (`GET /api/v1/lots/{lotId}`, officer, auctioneer, or admin). The remaining business features — starting a session and running the auction clock itself (including TAKE and auction SignalR notifications), wallet and settlement, traceability pages, and the Blazor feature screens — are planned but not implemented yet. Several infrastructure packages are already pinned in central package management for the upcoming feature work.

There are no benchmark results or screenshots yet, and none are claimed here.

## Architecture

TideBid is a modular monolith with one separate service. The modules `Landing`, `Auction`, `Wallet`, `Settlement`, and `Traceability` live inside `TideBid.Api` behind strict module boundaries. Only the auction clock runs separately in `TideBid.AuctionEngine`, because it alone needs millisecond-level responsiveness, horizontal scaling, and per-lot failover. Clients talk only to the API and its SignalR hub; the API calls Orleans grains, and grains stream price ticks back through the API to connected clients.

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
- [0010 Atomic lot creation and landing seal](docs/adr/0010-atomic-lot-creation-and-landing-seal.md)
- [0011 Transactional outbox foundation](docs/adr/0011-transactional-outbox-foundation.md)
- [0012 Auction session module](docs/adr/0012-auction-session-module.md)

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

The solution contains 38 projects with central package management (`Directory.Packages.props`) and shared build settings (`Directory.Build.props`).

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
│   │   ├── Auction/                     Domain, Application, Infrastructure, Contracts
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

## Creating and grading a lot

A sale lot is created from a recorded landing and graded in the same officer action: registration and grading are stored as two facts (`LotRegistered`, then `LotGraded`), so the lot stream version reported by the API is always `2`. The creator identity is taken from the authenticated subject claim, never from the request body.

| Endpoint | Role | Required headers | Success |
|---|---|---|---|
| `POST /api/v1/landings/{landingId}/lots` | `officer` | `Authorization: Bearer <token>`, `Idempotency-Key: <key>`, `Content-Type: application/json` | `201 Created` with `Location: /api/v1/lots/{lotId}` and strong `ETag: "2"` |
| `GET /api/v1/lots/{lotId}` | `officer`, `auctioneer`, or `admin` | `Authorization: Bearer <token>` | `200 OK` with strong `ETag: "2"` |
| `GET /api/v1/lots/{lotId}/label` | `officer` or `admin` | `Authorization: Bearer <token>` (no idempotency key) | `200 OK`, `application/pdf` download named `lot-{lotId}-label.pdf` |

```bash
curl -s -X POST "<api-base-url>/api/v1/landings/<landing-id>/lots" \
  -H "Authorization: Bearer <access-token>" \
  -H "Idempotency-Key: <idempotency-key>" \
  -H "Content-Type: application/json" \
  -d '{"speciesCode":"SKJ","grade":"A","weightKg":25.5,"reservePricePerKg":15000}'
```

```json
{
  "lotId": "<lot-id>",
  "landingId": "<landing-id>",
  "speciesCode": "SKJ",
  "speciesEnglishName": "Skipjack Tuna",
  "speciesScientificName": "Katsuwonus pelamis",
  "grade": "A",
  "weightKg": 25.5,
  "reservePricePerKgRupiah": 15000,
  "version": 2,
  "createdAtUtc": "2026-01-01T00:00:00+00:00"
}
```

Note the field naming: the request carries `reservePricePerKg`, the response carries `reservePricePerKgRupiah`.

Validation rules (all violations are collected and returned together as a `400` ProblemDetails response with stable `Lot.*` codes):

- **Species** (`speciesCode`): required, and one of nine closed FAO codes — `SKJ` Skipjack Tuna, `YFT` Yellowfin Tuna, `BET` Bigeye Tuna, `KAW` Kawakawa, `LOT` Longtail Tuna, `FRI` Frigate Tuna, `COM` Narrow-Barred Spanish Mackerel, `RAG` Indian Mackerel, `RUS` Indian Scad (`Lot.SpeciesRequired`, `Lot.SpeciesUnsupported`). Input is trimmed and upper-cased.
- **Grade** (`grade`): required, one of `A`, `B`, or `C` (`Lot.GradeRequired`, `Lot.GradeUnsupported`). Input is trimmed and upper-cased.
- **Weight** (`weightKg`): greater than zero, at most 10000 kg, and at most two decimal places — values are never rounded (`Lot.WeightNotPositive`, `Lot.WeightTooLarge`, `Lot.WeightInvalidScale`).
- **Reserve price** (`reservePricePerKg`): a whole-rupiah amount greater than zero and at most 10000000 rupiah per kilogram (`Lot.ReservePriceNotPositive`, `Lot.ReservePriceTooLarge`).

The first lot created for a landing seals that landing atomically in the same commit as the lot itself: either both the seal and the lot are stored, or neither is. A sealed landing can no longer be corrected. Later lots for an already sealed landing are created normally without writing another seal event.

Idempotency follows the same ledger as landing creation. Repeating a successful request with the same key and body replays the stored `201` response with `Idempotency-Replayed: true`. If creation fails with `409` (`Lot.VersionConflict`, for example when two officers create the first lot concurrently), that conflict is stored too: retrying with the same key and body replays the same `409`. To retry after a `409`, send the request again with a **new** `Idempotency-Key`.

The label endpoint returns a one-page 100 × 70 mm PDF showing a QR code, the lot id, species code and names, grade, weight, landing time, and vessel name and registration number. The QR code encodes `{PublicWeb:BaseUrl}/qr/{lotId}`. `PublicWeb:BaseUrl` must be an absolute `http` or `https` URL; under Aspire the AppHost supplies it to the API as `PublicWeb__BaseUrl` from the web project's `http` endpoint. If the value is missing or invalid, the label endpoint returns `500` with code `Lot.LabelBaseUrlInvalid` and never exposes the configured value.

The landing time on the label is shown in the auction house time zone, together with that zone's UTC offset. Configure it with `LotLabel:TimeZone` (environment variable `LotLabel__TimeZone`): an IANA time zone identifier such as `Asia/Jakarta`, `Asia/Makassar`, or `Asia/Jayapura`. When the value is empty or unset, `Asia/Jakarta` is used. Conversion happens only while the label is rendered — the stored landing time, domain events, database values, and API responses remain in UTC — so a landing recorded at `2026-12-23T23:00:00Z` is printed as `2026-12-24T06:00:00+07:00` under the default. If the configured zone is unknown to the operating system, the label endpoint returns `500` with code `Lot.LabelTimeZoneInvalid` and never exposes the configured value.

Two honest limitations: the public `/qr/{lotId}` page does not exist yet, so the QR code currently points to a future page (FR-15); and a lot cannot be corrected after creation — there is no lot update endpoint.

## Composing an auction session

An auctioneer builds an auction session from existing lots: an ordered list of lots, each with a starting price and a price step in whole rupiah per kilogram, plus one tick interval for the whole session. Session management lives in the `Auction` module inside `TideBid.Api` ([ADR 0012, Auction session module](docs/adr/0012-auction-session-module.md)); executing the descending clock in `TideBid.AuctionEngine` is separate future work. The composer and canceller identities are taken from the authenticated subject claim, never from the request body. The reserve price is never supplied by the client: it is read server-side from the Landing module at composition time and snapshotted into the session, so later changes to a lot never rewrite a composed session. A composed session is immutable — the only transition is cancellation, which releases its lots so they can be composed again.

| Endpoint | Role | Required headers | Success |
|---|---|---|---|
| `GET /api/v1/lots` | `auctioneer` or `admin` | `Authorization: Bearer <token>` | `200 OK` with one page of lots (`page`, `pageSize`, `totalCount`, `items`) |
| `POST /api/v1/auction-sessions` | `auctioneer` | `Authorization: Bearer <token>`, `Idempotency-Key: <key>`, `Content-Type: application/json` | `201 Created` with `Location: /api/v1/auction-sessions/{sessionId}` and strong `ETag: "1"` |
| `GET /api/v1/auction-sessions/{sessionId}` | `auctioneer` or `admin` | `Authorization: Bearer <token>` | `200 OK` with strong `ETag: "1"` (active) or `"2"` (cancelled) |
| `POST /api/v1/auction-sessions/{sessionId}/cancel` | `auctioneer` | `Authorization: Bearer <token>`, `Idempotency-Key: <key>` (no request body) | `200 OK` with strong `ETag: "2"` and `isCancelled: true` |
| `GET /api/v1/lots/{lotId}` | `officer`, `auctioneer`, or `admin` | `Authorization: Bearer <token>` | `200 OK` with strong `ETag` carrying the lot stream version |

The list endpoint accepts `page` (starts at 1, default 1), `pageSize` (default 20, maximum 100), `sort` (`createdAtUtc` ascending or `-createdAtUtc` descending, default descending), and an optional `status` filter (`Available` or `Scheduled`). Invalid values return `400` with a stable `Lot.*` code. The lot detail endpoint returns the same lot fields as lot creation, including `reservePricePerKgRupiah` and `version`; it carries no scheduling status — use the list endpoint for `status`. The PDF label endpoint remains `officer` or `admin` only.

```bash
curl -s "<api-base-url>/api/v1/lots?page=1&pageSize=20&sort=-createdAtUtc&status=Available" \
  -H "Authorization: Bearer <access-token>"
```

```json
{
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "items": [
    {
      "lotId": "<lot-id>",
      "landingId": "<landing-id>",
      "speciesCode": "SKJ",
      "speciesEnglishName": "Skipjack Tuna",
      "speciesScientificName": "Katsuwonus pelamis",
      "grade": "A",
      "weightKg": 25.5,
      "reservePricePerKgRupiah": 30000,
      "version": 2,
      "createdAtUtc": "2026-01-01T00:00:00+00:00",
      "status": "Available",
      "vesselName": "KM Sinar",
      "catchZoneCode": "571",
      "landedAtUtc": "2026-01-01T00:00:00+00:00"
    }
  ]
}
```

```bash
curl -s -X POST "<api-base-url>/api/v1/auction-sessions" \
  -H "Authorization: Bearer <access-token>" \
  -H "Idempotency-Key: <idempotency-key>" \
  -H "Content-Type: application/json" \
  -d '{"lots":[{"lotId":"<lot-id>","startingPricePerKgRupiah":50000,"priceStepPerKgRupiah":5000}],"tickIntervalMilliseconds":1000}'
```

```json
{
  "auctionSessionId": "<session-id>",
  "lots": [
    {
      "lotId": "<lot-id>",
      "reservePricePerKgRupiah": 30000,
      "startingPricePerKgRupiah": 50000,
      "priceStepPerKgRupiah": 5000
    }
  ],
  "tickIntervalMilliseconds": 1000,
  "composedBy": "<composer-subject>",
  "composedAtUtc": "2026-01-01T00:00:00+00:00",
  "isCancelled": false,
  "cancelledBy": null,
  "cancelledAtUtc": null
}
```

The request carries no reserve price — that field is not part of the contract, and any value sent is ignored; the response always shows the server-side snapshot. Cancelling sends no body:

```bash
curl -s -X POST "<api-base-url>/api/v1/auction-sessions/<session-id>/cancel" \
  -H "Authorization: Bearer <access-token>" \
  -H "Idempotency-Key: <idempotency-key>"
```

The successful cancel response is the session representation above with `isCancelled: true`, `cancelledBy` and `cancelledAtUtc` filled in, and `ETag: "2"`.

Composition rules (all violations are collected and returned together as `400` ProblemDetails with stable `AuctionSession.*` codes):

- **Lots:** 1 to 100 lots, no duplicates, every `lotId` present (`AuctionSession.LotsRequired`, `AuctionSession.TooManyLots`, `AuctionSession.LotIdRequired`, `AuctionSession.DuplicateLotId`). List order is preserved in the response and is the execution order when the clock runs.
- **Tick interval** (`tickIntervalMilliseconds`): required, no default, between 100 and 5000 milliseconds inclusive (`AuctionSession.TickIntervalTooSmall`, `AuctionSession.TickIntervalTooLarge`).
- **Starting price** (`startingPricePerKgRupiah`): greater than the lot reserve price snapshot and at most 20000000 rupiah per kilogram (`AuctionSession.StartingPriceNotAboveReservePrice`, `AuctionSession.StartingPriceTooLarge`).
- **Price step** (`priceStepPerKgRupiah`): greater than zero and at most the difference between the starting price and the reserve price snapshot (`AuctionSession.PriceStepNotPositive`, `AuctionSession.PriceStepTooLarge`).

Main errors:

- **Compose:** `400` for the validation rules above and `Idempotency.KeyMissing` when the header is absent; `401` unauthenticated; `403` for any role other than `auctioneer` (including `admin`); `404` with `AuctionSession.LotNotFound` when any lot does not exist — the whole composition fails and nothing is stored; `409` with `AuctionSession.LotAlreadyInActiveSession` when any lot is already in an active session — again, nothing is stored.
- **Get session:** `400` with `AuctionSession.IdInvalid` for a non-Guid id; `401`/`403` (`auctioneer` or `admin` only); `404` with `AuctionSession.NotFound`.
- **Cancel:** `400` with `AuctionSession.IdInvalid` or `Idempotency.KeyMissing`; `401`/`403` (`auctioneer` only, including `admin`); `404` with `AuctionSession.NotFound`; `409` with `AuctionSession.AlreadyCancelled` when the session was already cancelled.
- **List lots:** `400` with `Lot.PageInvalid`, `Lot.PageSizeInvalid`, `Lot.SortInvalid`, or `Lot.StatusInvalid`; `401`/`403` (`auctioneer` or `admin` only).
- **Lot detail:** `400` with `Lot.IdInvalid`; `401`/`403` (`officer`, `auctioneer`, or `admin` only); `404` with `Lot.NotFound`.

Idempotency follows the same ledger as the other POST endpoints: repeating a request with the same key and body replays the stored response with `Idempotency-Replayed: true` — including a stored `201` or `409` — so after a conflict, a genuinely new attempt must use a new `Idempotency-Key`.

Lot scheduling status is eventual. Composition stores the session and publishes `AuctionSessionComposed` through the transactional outbox in the same transaction ([ADR 0011, Transactional outbox foundation](docs/adr/0011-transactional-outbox-foundation.md)); the Landing consumer then schedules each lot, and the list projection flips its `status` from `Available` to `Scheduled`. Cancellation publishes `AuctionSessionCancelled` the same way, and the lots eventually return to `Available`. A list query issued immediately after a `201` or a cancel `200` may therefore still show the previous status briefly. The list `status` is a filter, not a lock: composition itself enforces one active session per lot and answers `409 AuctionSession.LotAlreadyInActiveSession` even if a stale list still shows `Available`.

Composing a session does not start it. Starting a session, the descending clock, TAKE, auction SignalR notifications, and any auctioneer UI are not implemented yet, and there is intentionally no start or take endpoint in this section.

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
