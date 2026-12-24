# 0009: Strong ETag and If-Match for versioned resource updates

## Status

Accepted

## Context

Corrections to a vessel landing must never silently overwrite a concurrent change. The landing record is event sourced: its stream version counts its events, starting at 1 for the recorded event, and a correction either appends one compensating event (the version grows by one) or is a no-op success when the new values are identical (the version is unchanged). A sealed landing rejects every correction, including an identical one.

The HTTP interface needs a way for clients to state the version they read and for the server to answer with the current version, so a client can detect that the resource moved between read and write. HTTP provides this with the `ETag` response header and the `If-Match` request header, but the general syntax also allows forms that carry no single version here: the `*` wildcard, weak entity tags, and comma-separated lists.

## Decision

- Every successful response that carries a landing includes a strong quoted `ETag` whose value is the stream version, for example `ETag: "3"`. Created and corrected responses include the new version; an identical correction returns 200 with the unchanged version and entity tag.
- Correction requests (`PUT`) must carry `If-Match` with exactly that one strong quoted form holding a non-negative integer. A missing header is rejected with 428 (`Landing.IfMatchRequired`); any other shape — wildcard, weak tag, unquoted, negative, non-numeric, or overflowing the version type — is rejected with 400 (`Landing.IfMatchInvalid`). The parsed integer becomes the expected stream version for the optimistic-concurrency check.
- A parsed version that no longer matches the stream is rejected with 409 (`Landing.VersionConflict`); a sealed landing is rejected with 409 (`Landing.Sealed`) even when the values are identical and the version matches. A correction whose values are identical to the current state succeeds without appending an event.
- Corrections do not use an idempotency key. Repeating a correction with the previously read entity tag is safe because the version check rejects it after the first successful correction moved the stream forward.
- The server never retries a version conflict on the client's behalf. When parallel corrections race on the same version, exactly one append succeeds; each loser is reported inside its handler as a version conflict (409), so the client re-reads the current entity tag before correcting again. Retrying server-side would silently apply the correction on top of a version the client never saw, which is exactly the overwrite this contract exists to prevent.

## Consequences

- Clients only need to keep the entity tag from the last response to make the next correction; no separate version field is required in request or response bodies.
- Rejecting the wildcard and weak forms deliberately narrows general HTTP conditional-request syntax: this API versions resources by one integer stream version, and a unconditional overwrite is never a legitimate correction here, so refusing `If-Match: *` is a feature, not a limitation.
- Error responses use the shared ProblemDetails shape with a stable `code` extension, so clients can distinguish a missing precondition (428), a malformed precondition (400), and a version conflict (409) without parsing messages.
- The same convention is intended for later versioned resources (for example a locally mutable lot draft before it is sealed into the auction), so the parsing rules — one strong quoted non-negative integer, nothing else — should be reused rather than reinvented per endpoint.
