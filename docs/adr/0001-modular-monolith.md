# 0001: Modular monolith with one separate auction service

## Status

Accepted

## Context

TideBid consists of four business modules — Landing, Wallet, Settlement, and Traceability — plus a real-time auction clock. The modules interact constantly: a lot sale triggers fund capture, fee deduction, invoicing, and traceability updates as one business flow. Only the auction clock has distinct operational needs: millisecond-level responsiveness under many simultaneous buyers, horizontal scaling, and failover per lot without affecting sales in progress.

The alternative considered was a full microservices architecture, with every module deployed as an independent service communicating over the network.

## Decision

TideBid is built as a modular monolith: Landing, Wallet, Settlement, and Traceability run inside a single host (`TideBid.Api`) as separate modules with strict boundaries. Modules expose public contracts and exchange integration events; no module references another module's internals, and no database tables or contexts are shared across modules. Module boundaries are part of the architecture and must be verified by architecture tests.

The auction clock is the one exception: it runs as a separate service (`TideBid.AuctionEngine`) because it alone requires the latency, scaling, and failover characteristics described above. Splitting additional services out of the monolith requires a new decision record with measured justification, such as scaling or latency evidence.

## Consequences

Positive:

- One deployment unit for most of the system keeps local development, debugging, and demonstrations simple: a single command starts everything.
- Business flows that span modules stay within one process, avoiding network timeouts and partial failures between modules that change together.
- Module boundaries still preserve the option to extract a module later if measured needs appear.

Negative:

- Modules share one runtime and one release cycle, so a fault in one module can affect the whole host.
- Boundary discipline is a convention that must be actively enforced; without tests and review it erodes into a conventional monolith.
- Scaling is all-or-nothing for the monolith part, except for the separately deployed auction engine.
