# 0002: Orleans for the auction clock

## Status

Accepted

## Context

The descending-price clock is the most demanding part of TideBid. Every lot in a session ticks independently, price steps occur every few hundred milliseconds, and many buyers may attempt to take the same lot at the same moment. Exactly one buyer may win each unit; overselling is never acceptable. The outcome must be decided fairly from a single authoritative server time, regardless of client clocks or display delays.

A conventional request-handling design would need explicit locking or database transactions around each lot to serialize competing takes, and would couple clock fairness to database contention on the hottest path of the system.

## Decision

The auction clock runs on Microsoft Orleans in `TideBid.AuctionEngine`, separate from the modular monolith.

Each lot is represented by a single grain that owns the clock state for that lot. A grain processes its messages one at a time, so competing take requests for a lot are serialized by the grain itself — no database locks are involved on the take path. When a grain accepts a take, the result is persisted before it is confirmed to the buyer.

The server is the only source of time and price. Tick times and prices are computed inside the grain from an injected `TimeProvider`; clients only display values and send back the tick they saw when taking a lot. Because price is a deterministic function of elapsed time, ticks themselves are derived by calculation rather than stored as events. Grain state is sufficient to resume a clock on another silo after a failure, so a lot can fail over without losing its place in the auction.

This record decides the use of Orleans and the grain-per-lot model. Clustering and grain storage use the ADO.NET provider on PostgreSQL as recorded in [ADR 0006](0006-orleans-adonet-postgres-provider.md); the streaming provider remains a separate decision.

## Consequences

Positive:

- Correctness under concurrent takes follows from the actor model: one grain per lot serializes takes without locks or optimistic-concurrency retries on the hot path.
- Fairness rests on one authoritative server time source, and the same logic is testable with a fake time source.
- Clocks can fail over between silos and the engine can scale out as the number of concurrent lots grows.

Negative:

- The engine is a separate service with its own operational surface, and the API depends on it for the core auction interaction.
- Developers must reason in terms of grain activations, message ordering, and at-least-once delivery rather than plain request handling.
- The streaming provider choice still needs a dedicated decision; clustering and grain storage are settled by ADR 0006.
