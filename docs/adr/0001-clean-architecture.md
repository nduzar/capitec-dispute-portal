# ADR 0001 — Clean Architecture with a rich domain model

**Status:** Accepted

## Context

Disputes are a regulated, rules-heavy part of banking: eligibility windows, an explicit lifecycle,
an audit trail and refunds that must stay consistent with the ledger. These rules change more slowly than
the web framework, the database or the UI, and they must be testable in isolation.

## Decision

The backend is split into four projects with dependencies pointing inwards only:

| Layer | Responsibility | Depends on |
| --- | --- | --- |
| `Domain` | Entities, the `Dispute` aggregate and its state machine, eligibility and adjudication policies, domain events. No framework references. | — |
| `Application` | Use cases (one handler per operation), DTOs, validation, read models, background-processing services. | Domain |
| `Infrastructure` | EF Core persistence, migrations, domain-event dispatch, password hashing, the simulated e-mail channel, hosted workers, demo seed. | Application |
| `Api` | HTTP: minimal-API endpoints, auth, ProblemDetails, rate limiting, security headers, OpenAPI. | Application, Infrastructure (composition root only) |

Business rules live on the aggregate (`Dispute.Open`, `StartReview`, `Resolve`, `Reject`, `Withdraw`) and
return a `Result` for expected failures instead of throwing. Exceptions are reserved for programming errors
and infrastructure faults.

The dependency rule is enforced by `DisputePortal.ArchitectureTests` (NetArchTest), so it cannot erode silently.

## Consequences

- Domain rules are unit-tested without a database or web host (40 fast tests).
- Swapping SQLite for SQL Server/PostgreSQL, or the simulated e-mail for a real provider, touches only Infrastructure.
- More projects than a single-assembly API; for a codebase this size it is a deliberate trade for clarity.
