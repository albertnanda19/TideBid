# 0010: Create lots atomically with the landing seal

## Status

Accepted

## Context

Feature FR-02 creates a sale lot from a recorded landing. A lot is a separate event-sourced aggregate with its own stream; registration and grading are two facts (`LotRegistered`, then `LotGraded`) recorded by one officer action. The first lot created from a landing seals that landing forever: after a lot exists, the landing declaration can never change (ADR 0008).

Two consistency requirements follow. Landing creation and lot creation touch different streams, yet must succeed or fail together — a sealed landing without its lot, or a lot pointing at a still-correctable landing, would both break the rule that a lot freezes its landing. Concurrent first-lot creations against the same landing must also produce exactly one seal: every parallel attempt after the winner must be answered with a conflict the caller can retry, never with a partial write or an internal error.

The landing write path already established the pattern for conflict handling in this module: appends happen in a session owned by the repository, the expected stream version guards every append, version conflicts are returned as results, and the server never retries silently — the caller re-reads state and decides again.

## Decision

Lot creation is one atomic append across both streams:

- The lot is its own event-sourced aggregate in the Landing module. One command registers and grades it, so its stream always contains `LotRegistered` followed by `LotGraded` with primitive payloads (species code, grade letter, exact decimal weight, whole-rupiah reserve price, timestamps, actor identities).
- When the landing is not yet sealed, the handler seals it in memory with the lot creator as the sealing actor, then appends the `LandingSealed` event to the landing stream and both lot events to the new lot stream in a single session with a single commit. The expected landing version guards the seal; the lot append expects a brand-new stream. A failure anywhere in that commit persists nothing on either stream.
- When the landing is already sealed, no seal event is written; only the new lot stream is appended.
- Version conflicts from the append are returned to the caller as a conflict result. There is no server-side retry: a failed parallel first-lot creation is retried by the caller, whose next load observes the sealed landing and simply appends its lot.
- The reserve price is carried by a shared whole-rupiah money value object in the building blocks, so wallet and settlement code can reuse the same type without crossing module boundaries. Public contracts carry plain identifiers and primitives only; translation to domain types happens inside the module.
- Species form a closed list of nine FAO codes with English and scientific names; grades are A, B, or C; weight is an exact decimal of at most two places. All validation errors are collected and returned together with stable codes.

Rejected alternatives: appending the seal and the lot in two commits (a crash between them leaves either a sealed landing without a lot or an orphan lot), and sealing through a separate command issued before lot creation (the same partial-write window, plus a race where two first lots both pass the unsealed check).

## Consequences

Positive:

- A landing is sealed exactly when its first lot exists; neither fact can be observed without the other.
- Parallel first-lot creation has a deterministic outcome: one winner, conflicts for the rest, and a clean caller retry that succeeds.
- Lot history remains fully replayable: registration facts and grading facts are separate events with their own actor and timestamp.
- The shared money type gives later wallet and settlement work a single validated representation of rupiah amounts.

Negative:

- Lot creation couples two streams in one transaction, so the lot repository must know about the landing append; future lot-only operations should not reuse this combined path.
- Because the append session is owned by the repository rather than enrolled in the messaging transaction, lot creation does not publish integration events in the same commit; the first cross-module event on lot creation must revisit this boundary.
- Species remain a closed code list in the domain; adding a species is a code change with snapshot updates, not data configuration.
