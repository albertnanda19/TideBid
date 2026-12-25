# 0011: Transactional outbox foundation proven against live infrastructure

## Status

Accepted

## Context

ADR 0004 accepted the Wolverine and Marten transactional outbox design, but its own consequences recorded that no message had ever completed the round trip: the outbox and inbox tables existed and the durability agents started, yet no business or test message type had been sent, consumed, retried, or dead-lettered. The first cross-module consumer (FR-03: the Auction module recording a session that the Landing module must react to) cannot be built safely on an unproven path, because a lost or duplicated session event would corrupt later settlement steps silently.

The host already registers the pieces from ADR 0004: one shared Marten store with the Wolverine message storage in a dedicated schema, automatic transaction application, durable local queues, RabbitMQ auto-provisioning with dead-letter queue recovery, and retry-with-cooldown policies for database and timeout failures using the configured delays. Three facts needed measurement before any handler relies on them. First, whether a handler that stores state and publishes an integration event really commits both in one PostgreSQL transaction under the pinned versions (WolverineFx 7.2.0, Marten 10.4.0). Second, what the pinned Wolverine version does by default when a consumer throws a non-database exception: runtime measurement showed a single attempt followed by a move to the error queue, so the existing retry policies did not cover generic consumer failures. Third, how version conflicts and unique violations escaping a transactional handler surface at the HTTP boundary: they reached the global exception handler as unhandled (500), even though the Landing module already maps the same conflict family to result conflicts inside its repositories.

## Decision

The transactional outbox is the only sanctioned path for cross-module integration events, and the foundation is proven with test-only message types against the live PostgreSQL and RabbitMQ resources before the first business event lands:

- A publishing handler receives the transactional document session and the message bus, stores state, and publishes the integration event through the bus. It never calls `SaveChangesAsync` itself; the transactional middleware commits state and outgoing envelopes in one transaction, so a failed commit persists neither. Handlers that need read-only access use the operations view without a commit method.
- A consuming handler runs in its own transaction and records a processed marker keyed by the business event identity before applying its effect, so a redelivered intent applies its effect once. Transport-level duplicates of the same envelope are additionally discarded by the durable inbox. At-least-once delivery plus consumer-side idempotency is the contract; exactly-once transport is not assumed.
- Failure handling is one policy set in the host messaging registration: database failures, timeouts, and — added by this decision — any other consumer exception retry with cooldown using the configured delays and full jitter, then move to the error queue (dead letter). Business failures stay results and never reach these policies.
- Conflict translation has two layers that must not be conflated. Module repositories keep mapping the conflict family (optimistic-concurrency failures, stream identity collisions, and PostgreSQL unique violations, including wrapped forms) to conflict results inside the handler. Conflicts that escape a transactional handler on the HTTP path are mapped by the host global exception handler to the same conflict shape (HTTP 409 with a stable code) instead of an unhandled 500; unrelated exceptions remain 500. There is no silent server-side retry of a conflict at the HTTP layer beyond the bus failure policies: a caller that receives 409 re-reads state and decides again.

Rejected alternatives: publishing after an explicit commit (the crash window between state commit and publish loses the event), relying on consumer-side deduplication alone without the transactional commit (a crash after publish but before the state commit delivers events for state that does not exist), and retrying version conflicts at the HTTP layer (a stale expected version fails identically on every retry and hides the need to re-read).

## Consequences

Positive:

- Verified end to end against the application host PostgreSQL and RabbitMQ with isolated test schemas and queues: store-and-publish commits together and delivers; a unique violation in the same handler rolls back both the new document and the message; a message committed before the publisher stops is delivered after restart exactly once; a duplicated business event applies its effect once; a permanently failing consumer is retried and then dead-lettered; a stale stream version and a duplicate unique value both surface as HTTP 409 at the host boundary while unrelated failures remain 500.
- The first business integration event (FR-03) now has a proven recipe instead of a design diagram, and its consumer can be built against measured behavior for commit, restart, duplication, retry, and dead-lettering.

Negative:

- The host still runs Wolverine in dynamic code-generation mode with the runtime compilation package referenced. Static pre-generated code remains backlog, exactly as ADR 0004 recorded; a production host therefore still ships a Roslyn compiler until that follow-up lands.
- Intent deduplication is a standing obligation for every consumer handler: the transport discards redeliveries of the same envelope, but a second send of the same business event is a new envelope and only the processed-marker check in the handler prevents a double effect.
- Bus-level retries also apply before a transactional HTTP handler's exception reaches the host conflict mapping, so a conflicting write may be attempted several times within the configured cooldowns before the caller sees 409. The attempts are transactional and leave no partial state, but they add latency to the conflict path.
- Dead letters still need a human-owned replay practice: this foundation proves arrival in the error queue, not an operational replay procedure, and the production dead-letter queue keeps its default shared name until a naming decision is recorded.
