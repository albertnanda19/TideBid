# 0008: Event-source the landing record in the Landing module

## Status

Accepted

## Context

Feature FR-01 records a vessel landing at the fish auction site: vessel name and registration, skipper, fishing zone, and landing time declared by an officer. That record is the identity root for everything that follows — lots are created from a landing, the public QR page shows the landing's vessel, zone, and time, and once a lot exists the landing can no longer change.

ADR 0003 limits event sourcing to lot history and the ledger, where audit and replay are required. A landing has the same property in miniature: officers correct declarations (a mistyped vessel name, a wrong zone), and the correction must be attributable — who changed what, and when — without rewriting the original declaration. A landing is eventually sealed, after which it is immutable evidence for the lots created from it. The full audit timeline (FR-17) will be built on this history.

The alternatives were a mutable landing row with an updated-at audit column, or a fully event-sourced landing. A mutable row cannot show the original declaration after a correction, and a separate audit table would duplicate the stream. Only the landing record needs this treatment; lot creation, grading, and pricing remain separate aggregates and concerns.

## Decision

The `Landing` aggregate in the Landing module is event sourced on the shared Marten store (ADR 0004), one stream per landing:

- Recording a landing emits `LandingRecorded`; correcting an unsealed landing emits a compensating `LandingCorrected` carrying the new values plus who corrected and when; sealing emits `LandingSealed`. Stored events are immutable; the original record is never edited.
- A correction is rejected once the landing is sealed, requires the caller's expected stream version (optimistic concurrency), and is a no-op success when the new values are identical to the current state. Sealing is idempotent.
- Aggregate state is rebuilt only by replaying its events. The stream version is the event count, starting at 1 for the first event.
- Event payloads carry plain values (strings and UTC timestamps). The payload shape is locked by snapshot tests; changing it later requires upcasters, per ADR 0003.

The landing deliberately carries no species, weight, grade, or price — those belong to the lot aggregate created later (FR-02), which references the landing by ID.

## Consequences

Positive:

- Every landing declaration, correction, and sealing can be reconstructed and attributed after the fact, which the QR page and future audit views rely on.
- Corrections never rewrite history, so disputes about what was originally declared are answerable from the stream.
- Sealing gives FR-02 a precise immutability gate: a lot can only be created from a sealed landing.

Negative:

- The Landing module now carries event-schema evolution obligations (payload versioning and upcasters) that a plain row would not.
- Reading a landing requires replaying its stream; landings are short-lived streams, so this is acceptable, but list views will need projections later.
- Event-store schema creation in PostgreSQL must be proven at runtime once the first event types are registered; that proof belongs to the end-to-end verification task, not to unit tests.
