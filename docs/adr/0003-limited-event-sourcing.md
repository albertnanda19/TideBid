# 0003: Limited event sourcing for lots and the ledger

## Status

Accepted

## Context

Two kinds of data in TideBid must withstand scrutiny long after the fact. A lot's history — registration, grading, scheduling, sale, partial sale — explains how a price was reached and who owned the fish at each step. The ledger records every rupiah that moves: deposits, holds, captures, fees, and payouts. Both are subject to disputes and audits, so every change must be replayable and attributable.

Other modules have no comparable requirement. A settlement saga's current step, or a temperature reading, is operational state; keeping full history for everything would add complexity without a corresponding benefit.

## Decision

Event sourcing is applied only where audit and replay are required, using Marten on PostgreSQL as the event store:

- **Landing** — the `Lot` aggregate is event sourced. Lot lifecycle facts are stored as events and state is rebuilt from them.
- **Wallet** — the ledger (`Account`, `LedgerTransaction`) is event sourced. Balances are projections of the entry history, never mutable amounts edited in place.

All other modules are state-based: Settlement stores saga state in PostgreSQL, and Traceability stores readings and projections in relational read models.

Stored events are immutable. Corrections are expressed as new compensating events, never by editing or deleting history. Event schemas evolve through upcasters so old streams remain readable as new versions are added.

## Consequences

Positive:

- Every lot price change and every ledger movement can be reconstructed and audited, event by event.
- Replay rebuilds projections after a failure or a projection bug fix, without manual data repair.
- Limiting event sourcing to lots and the ledger keeps the rest of the system free of event-store complexity.

Negative:

- Two storage styles coexist, so developers must be deliberate about which one a new aggregate needs.
- Event schema evolution becomes a permanent obligation for the event sourced aggregates; upcasters must be maintained as versions accumulate.
- Immutability means mistakes are corrected forward with compensating events, which reads less simply than an update and must be explained to anyone auditing the stream.
