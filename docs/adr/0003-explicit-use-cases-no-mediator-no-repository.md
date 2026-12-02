# ADR 0003 — Explicit use-case handlers; DbContext as the unit of work

**Status:** Accepted

## Context

Common .NET templates add a mediator library and a generic repository over EF Core. Both add indirection:
a mediator hides which code a request runs, and a repository over `DbSet<T>` re-implements what EF Core
already provides (and usually leaks `IQueryable` anyway). Several popular libraries in this space have also
moved to commercial licences.

## Decision

- Each use case is a small, sealed handler class with explicit constructor dependencies
  (`CreateDisputeHandler`, `WithdrawDisputeHandler`, `GetTransactionsHandler`, …), registered explicitly
  in `AddApplication()` and injected straight into the endpoint. "Go to definition" from an endpoint lands
  on the code that runs.
- Cross-cutting concerns use framework features rather than pipeline behaviours: validation is an endpoint
  filter (`ValidationFilter<T>` + FluentValidation), errors are ProblemDetails, logging is the source-generated
  `[LoggerMessage]`.
- `IApplicationDbContext` exposes the `DbSet`s and `SaveChangesAsync`, so EF Core *is* the repository and unit
  of work. Reads project straight into DTOs (no tracking); writes load the aggregate, call a domain method and
  save.
- **Ownership is enforced inside queries** (e.g. `TransactionReader.QueryForCustomer`): another customer's
  record is indistinguishable from a missing one (`404`), preventing IDOR by construction.

## Consequences

- Less code and no reflection-driven dispatch. Handlers are trivially testable with a real SQLite context.
- The Application layer references EF Core abstractions. That is a pragmatic coupling, and the architecture
  tests still forbid any dependency on a concrete provider.
