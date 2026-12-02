# ADR 0002 — Persistence: EF Core on SQLite; money in cents, time in UTC ticks

**Status:** Accepted

## Context

The solution must run end to end from a single `docker run`, with no external services for a reviewer to
provision. It still needs a real relational database with migrations, constraints and transactions.

## Decision

- **EF Core 10 with SQLite**, schema managed by **migrations** (applied at start-up, see below).
- **Money is stored as integer minor units (cents)** via a value converter. Amounts are exact, sortable and
  summable in SQL, with no floating-point or provider-specific decimal behaviour. The domain still works in
  `decimal` with at most two decimal places, enforced by `Money.EnsureValidAmount`.
- **Instants are stored as UTC ticks** (`DateTimeOffset` → `long`). Normalising to UTC makes ordering and range
  filters correct in SQL regardless of the offset a value was created with (e.g. a `+02:00` date-range filter).
- **Enums are stored as strings** for readable data and safe re-ordering of enum members.
- **Invariants are also enforced by the database**:
  - a *filtered unique index* guarantees at most one non-withdrawn dispute per transaction, closing the race
    between two concurrent "create dispute" requests;
  - `Dispute.Version` is an optimistic-concurrency token, so a customer withdrawing while the back-office
    decides cannot silently overwrite either change (the loser gets `409 Conflict`).
- **Ids are UUIDv7**, generated in the domain: entities are complete before persistence, and ids sort by time.
- **WAL journal mode** lets the background workers write while API requests read.

## Consequences

- Zero-dependency local and container runs; integration tests use the real provider and the real migrations.
- SQLite is single-node. A multi-instance production deployment would move to SQL Server or PostgreSQL:
  change the provider, regenerate migrations (the model and converters are provider-agnostic), and run
  migrations as a pipeline step (`dotnet ef migrations bundle`) rather than at start-up.
