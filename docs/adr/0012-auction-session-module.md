# 0012: Manage auction sessions in a dedicated Auction module

## Status

Accepted

## Context

Feature FR-03 lets an auctioneer compose an auction session: an ordered set of lots with a starting price and a price step per lot, plus one tick interval for the whole session. This is session management inside the API monolith, not clock execution. The clock itself (price countdown, take handling, failover per lot) stays in the separate Orleans service, as established by ADR 0001 and ADR 0002.

Two boundaries need an explicit decision before the module exists:

- The Landing module owns lots and their reserve prices. A session must not reference Landing aggregates, tables, or event streams, yet each session lot carries a snapshot of the lot reserve price at composition time. Later changes to a lot must never rewrite a composed session.
- The AuctionEngine service owns the running clock. Session composition and cancellation happen before a session starts, in the API, so the engine must not become the owner of session CRUD. Any grain interface sketch that suggests otherwise is not a commitment; the engine contract is decided when clock execution work starts.

Session state also needs a persistence shape. Event sourcing is reserved for lots and the ledger (ADR 0003); a session is a small, immutable composition that is cancelled at most once, so an event stream per session would buy audit history the product does not require here.

## Decision

Auction sessions are managed by a new `Auction` module (`TideBid.Auction.Domain`, `.Application`, `.Infrastructure`, `.Contracts`) inside the `TideBid.Api` modular monolith, following the same layering as the other modules:

- The `AuctionSession` domain aggregate is state-based, consistent with ADR 0003. It stores the ordered lot entries (lot identifier, reserve price snapshot, starting price, price step — all whole rupiah per kilogram), one tick interval, the composer identity, and the composition time taken from `TimeProvider`. A composed session is immutable; the only transition is cancellation. A session that has not been cancelled is active, and cancelling an already cancelled session is a conflict.
- Composition rules: 1–100 lots, no duplicates, list order is execution order (one active lot at a time when the session runs). Per lot, the starting price must exceed the reserve price snapshot and must not exceed 20,000,000 rupiah per kilogram; the price step must be positive and must not exceed the drop from starting price to reserve price. The tick interval is required (no default) and must be between 100 and 5000 milliseconds. All violations are collected and returned together as `Result` errors with stable `AuctionSession.*` codes.
- Public contracts use primitives only (identifiers as `Guid`, prices as whole-rupiah `long`, tick as milliseconds): `ComposeAuctionSessionCommand`, `CancelAuctionSessionCommand`, `GetAuctionSessionQuery`, and `AuctionSessionResponse`. Each lot entry in `ComposeAuctionSessionCommand` carries only the lot identifier, the starting price, and the price step; it never carries a reserve price, so a client cannot supply or influence the reserve price through the composition contract. `AuctionSessionResponse` carries the reserve price snapshot per lot. Integration events `AuctionSessionComposed` and `AuctionSessionCancelled` live in the versioned `Contracts.V1` namespace and carry the session identifier plus the ordered lot identifiers.
- Boundary with Landing: the Auction module never references Landing domain, application, or infrastructure types. The future composition handler obtains each lot reserve price server-side through the public Landing contracts and copies it into the session snapshot; the domain validates the starting price and price step against that server-provided snapshot. After composition the session is independent of the lot.
- Boundary with AuctionEngine: the engine owns clock execution only. It consumes the composed-session contract (and, later, the tick stream published by the API) and never owns session composition or cancellation. No grain interface is committed by this decision; `IAuctionSessionGrain` remains a sketch in internal documentation until the clock execution feature defines its contract.

## Consequences

Positive:

- Session management and clock execution evolve independently: composition rules can change without touching the Orleans service, and the clock can scale without dragging CRUD concerns into grains.
- The reserve price snapshot makes a composed session self-contained and immune to later lot corrections, which is exactly what a predictable auction run needs.
- State-based persistence keeps the aggregate small: one row per session, cancellation as a single state transition, integration events emitted through the transactional outbox by the future handler.

Negative:

- Composition needs the reserve price of every selected lot, so the future handler performs one public-contract read per lot (or a batch read when Landing offers one) and must fail the whole composition if any lot is missing.
- Because the session is not event-sourced, there is no per-session replay; audit of composition and cancellation relies on the integration events and on the stored composer/canceller identities and timestamps.
- The engine boundary is deliberately deferred: until the clock feature lands, nothing proves the `Contracts.V1` events are sufficient for the engine to start a session, and the first grain contract may require a `V2` if that proves false.
