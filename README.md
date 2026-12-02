# Transactions Dispute Portal

A full-stack portal where bank customers **view their transactions, dispute the ones that are wrong, get a
simulated confirmation, track each dispute through to its outcome, and browse a history of every dispute
they have raised**.

**Stack:** .NET 10 (ASP.NET Core minimal APIs, EF Core) · React 19 + TypeScript (Vite, TanStack Query,
React Router, React Hook Form + Zod, Tailwind CSS) · SQLite · Docker.

| Sign in | Overview |
| --- | --- |
| ![Sign in](docs/screenshots/01-sign-in.png) | ![Overview](docs/screenshots/02-overview.png) |
| **Transactions** | **Raise a dispute** |
| ![Transactions](docs/screenshots/03-transactions.png) | ![Raise a dispute](docs/screenshots/04-raise-dispute.png) |
| **Dispute detail & timeline** | **Dispute history** |
| ![Dispute detail](docs/screenshots/05-dispute-detail.png) | ![Dispute history](docs/screenshots/06-dispute-history.png) |

---

## Contents

- [Quick start](#quick-start)
- [What it does](#what-it-does)
- [Try it in two minutes](#try-it-in-two-minutes)
- [Architecture](#architecture)
- [Running locally for development](#running-locally-for-development)
- [Testing](#testing)
- [API](#api)
- [Security](#security)
- [Configuration](#configuration)
- [Design decisions](#design-decisions)
- [Production considerations and next steps](#production-considerations-and-next-steps)
- [Assumptions](#assumptions)

---

## Quick start

**Prerequisite:** Docker.

```bash
docker compose up --build
```

Open **http://localhost:8080**. The single image contains the API and the compiled SPA. The database is
created, migrated and seeded with demo data on first start, and persists in a named volume.

Without Compose:

```bash
docker build -t dispute-portal .
docker run --rm -p 8080:8080 dispute-portal
```

### Demo customers

All three use the password **`Passw0rd!`** (the sign-in page has one-click buttons that fill these in).

| Customer | E-mail | Starting point |
| --- | --- | --- |
| Thandi Mokoena | `thandi.mokoena@example.com` | History of resolved, declined and withdrawn disputes |
| Johan van der Merwe | `johan.vandermerwe@example.com` | One resolved dispute |
| Ayesha Patel | `ayesha.patel@example.com` | No disputes yet |

Each customer has an everyday and a savings account and about six months of realistic transactions,
including scenarios that exercise every rule: a **duplicate charge**, an **unrecognised online payment**,
a **high-value purchase**, **pending** items, and a transaction **too old to dispute**.

Interactive API documentation is at **http://localhost:8080/scalar** (OpenAPI document at `/openapi/v1.json`).

---

## What it does

| Brief requirement | How it is met |
| --- | --- |
| Customers view transactions | Searchable, filterable, paginated transaction list (search, account, money in/out, date range, "disputed only"). Filters live in the URL, so views can be bookmarked and Back works. |
| …and dispute them | Each transaction says whether it can be disputed and, if not, **why** (the server evaluates the rules). The dispute form offers reason codes, a description and a declaration. |
| Historic view of disputed transactions | Disputes page with **Open / History / All** views and totals. Each dispute has a full **status timeline** (who did what, when) built from an append-only audit table. |
| Simulated confirmation | Every state change creates a notification **in the same database transaction**, shown in the in-app notification centre. An outbox relay "e-mails" it (a structured log entry with the recipient masked) and records delivery status, with retries. |

Beyond the brief:

- **A simulated back-office.** New disputes are picked up for review and then decided automatically, using
  deterministic rules that mirror real policy. Upheld disputes are **refunded** with a compensating credit
  transaction, and the dispute page updates live while a dispute is open.
- Customers can **withdraw** an open dispute, then dispute the transaction again later if they need to.

### Business rules

A transaction can be disputed only if:

1. it belongs to the signed-in customer (otherwise it is reported as *not found*);
2. it is a **debit** (money out);
3. it has **cleared** (not pending);
4. it is within the **120-day** dispute window; and
5. it has no other **active** dispute (enforced in the domain *and* by a filtered unique index).

Dispute lifecycle:

```mermaid
stateDiagram-v2
    [*] --> Submitted: customer raises dispute
    Submitted --> UnderReview: analyst picks it up
    Submitted --> Withdrawn: customer withdraws
    UnderReview --> Resolved: upheld → refund issued
    UnderReview --> Rejected: declined
    UnderReview --> Withdrawn: customer withdraws
    Resolved --> [*]
    Rejected --> [*]
    Withdrawn --> [*]
```

Simulated adjudication (`DisputeAdjudicationPolicy`):

| Reason | Outcome |
| --- | --- |
| Unauthorised transaction | Upheld (refund; replacement card noted) |
| Duplicate charge | Upheld **only if** a matching charge (same merchant and amount, within ±3 days) exists |
| Any other reason ≤ R 1 500 | Upheld via fast-track refund |
| Any other reason > R 1 500 | Declined (merchant evidence) |

---

## Try it in two minutes

1. Sign in as **Ayesha**. Go to **Transactions**, search `PAYPAL`, and select **Dispute** on *PAYPAL \*GLOBALTECHLTD*.
2. Choose **"I didn't make this transaction"**, describe the problem, tick the declaration, and **Submit**.
3. You get a reference number (e.g. `DSP-261202-7KQ2M`), a toast, and a confirmation in the 🔔 notification centre.
4. Stay on the dispute page: within about a minute it moves to **Under review** and then **Resolved**, with no reload
   needed. A **Dispute refund** credit appears on the account.
5. Sign in as **Thandi** and open **Disputes → History** to see declined and withdrawn disputes and their timelines.

The back-office timings default to 20 s and 40 s. They can be changed in configuration (see [Configuration](#configuration)).

---

## Architecture

```mermaid
flowchart LR
    subgraph Browser
        SPA["React SPA<br/>TanStack Query · React Router"]
    end
    subgraph Container["Docker image (non-root, distroless)"]
        direction TB
        API["Api<br/>minimal APIs · auth · ProblemDetails<br/>rate limiting · security headers"]
        APP["Application<br/>use-case handlers · validation · read models"]
        DOM["Domain<br/>Dispute aggregate · rules · events"]
        INF["Infrastructure<br/>EF Core · migrations · outbox relay<br/>back-office worker · e-mail channel"]
        DB[("SQLite<br/>(volume)")]
        API --> APP --> DOM
        API -. composition root .-> INF
        INF --> APP
        INF --> DB
    end
    SPA -- "same-origin JSON + HttpOnly cookie" --> API
```

**Clean Architecture** (dependencies point inwards; enforced by architecture tests):

- **Domain**: `Dispute` is the aggregate root and owns its state machine. Every transition is validated, appended
  to an immutable history, versioned for optimistic concurrency, and raises a domain event. Business failures
  return a `Result` with a stable error code rather than throwing.
- **Application**: one small, sealed handler per use case with explicit dependencies (no mediator). Reads
  project straight to DTOs; ownership is enforced inside the queries.
- **Infrastructure**: EF Core model and migrations, money stored as cents and time as UTC ticks, domain-event
  dispatch inside `SaveChangesAsync`, the notification outbox relay and the simulated back-office worker.
- **Api**: thin endpoints that map `Result` to HTTP (`400/401/404/409/422`) as RFC 9457 problem details, each
  carrying a correlation id.

How a dispute confirmation is produced, atomically:

```mermaid
sequenceDiagram
    autonumber
    participant UI as React SPA
    participant API as POST /api/v1/disputes
    participant H as CreateDisputeHandler
    participant D as Dispute (aggregate)
    participant DB as AppDbContext / SQLite
    participant W as NotificationDispatchWorker
    UI->>API: { transactionId, reason, description }
    API->>H: validated request + customer id (from cookie)
    H->>DB: load transaction (scoped to customer)
    H->>D: Dispute.Open(...) — eligibility rules
    D-->>H: dispute + DisputeSubmitted event
    H->>DB: SaveChanges
    Note over DB: events dispatched before commit →<br/>Notification row added →<br/>dispute + history + notification commit together
    API-->>UI: 201 Created (Location, dispute details)
    W->>DB: poll pending notifications
    W->>W: send via channel (simulated e-mail, retries)
    W->>DB: mark Sent
```

### Project layout

```
├── src/
│   ├── DisputePortal.Domain/          # Entities, Dispute aggregate, rules, events (no dependencies)
│   ├── DisputePortal.Application/     # Use cases, DTOs, validators, back-office & outbox services
│   ├── DisputePortal.Infrastructure/  # EF Core, migrations, seeding, workers, security, e-mail channel
│   └── DisputePortal.Api/             # Endpoints, pipeline, auth, OpenAPI, composition root
├── tests/
│   ├── DisputePortal.Domain.Tests/          # 40 unit tests: state machine, eligibility, adjudication
│   ├── DisputePortal.Application.Tests/     # 24 use-case tests on real EF Core + SQLite, fake clock
│   ├── DisputePortal.Api.IntegrationTests/  # 32 HTTP tests through the full pipeline
│   └── DisputePortal.ArchitectureTests/     # 5 dependency-rule tests (NetArchTest)
├── web/
│   ├── src/{features,components,lib,test}   # Feature-sliced React app + Vitest/MSW tests
│   └── e2e/                                 # Playwright end-to-end tests
├── docs/adr/                          # Architecture decision records
├── Dockerfile · docker-compose.yml · .github/workflows/ci.yml
```

---

## Running locally for development

**Prerequisites:** .NET 10 SDK, Node.js 24.

```bash
# Terminal 1: API on http://localhost:5080 (creates .data/dispute-portal.db on first run)
dotnet run --project src/DisputePortal.Api

# Terminal 2: SPA with hot reload on http://localhost:5173 (proxies /api to the API)
cd web
npm ci
npm run dev
```

Open **http://localhost:5173**. The Vite proxy keeps the browser on a single origin, so the session cookie
behaves exactly as in production.

Useful commands:

```bash
dotnet tool restore                                    # dotnet-ef (pinned in dotnet-tools.json)
dotnet ef migrations add <Name> --project src/DisputePortal.Infrastructure \
  --startup-project src/DisputePortal.Infrastructure --output-dir Persistence/Migrations
```

To reset the demo data, delete `src/DisputePortal.Api/.data/` (local) or run `docker compose down -v` (Docker).

---

## Testing

| Suite | Tool | What it covers | Command |
| --- | --- | --- | --- |
| Domain (40) | xUnit v3, Shouldly | State machine, eligibility window boundaries, adjudication policy, money and ledger rules | `dotnet test --solution DisputePortal.slnx` |
| Application (24) | xUnit v3, EF Core + SQLite in-memory, `FakeTimeProvider` | Use cases end to end below HTTP: ownership, conflicts, re-dispute after withdrawal, back-office progression and refunds, outbox delivery and retries, LIKE-wildcard escaping, login timing-safe failure | ″ |
| API integration (32) | `WebApplicationFactory`, real migrations and seed | Auth cookie flags, 401/400/404/409/422 problem details, IDOR protection, validation, rate limiting (429 + `Retry-After`), security headers, correlation ids, OpenAPI | ″ |
| Architecture (5) | NetArchTest | Layer dependency rule, sealed entities and handlers | ″ |
| Frontend (36) | Vitest, Testing Library, MSW | Pages as a user sees them, via accessible roles: login and redirects, filters synced to the URL, form validation, submit and error flows, withdraw dialog, notifications | `cd web && npm test` |
| End-to-end (5) | Playwright (Chromium) | Real browser → Vite → real API → fresh database, with a fast back-office: dispute → live resolution → notification → refund; withdraw → history; auth redirects | `cd web && npm run test:e2e` |

Coverage: `dotnet test --solution DisputePortal.slnx --coverage --coverage-output-format cobertura`
and `cd web && npm run test:coverage`. The API integration suite alone covers about 93% of Domain, 86% of
Application and 95% of Infrastructure lines.

The whole backend suite also runs inside the image build: `docker build --target test .`

> **Note:** the first `npm run test:e2e` needs a browser: `npx playwright install chromium`.
> The e2e run starts the API (`dotnet run`) and the Vite dev server itself, on ports 5180 and 5174.

**CI** (`.github/workflows/ci.yml`) runs backend build and tests with coverage, frontend lint, format check,
type-check, tests and build, the Playwright suite, and a Docker build with a container smoke test.

---

## API

All endpoints are under `/api/v1` and require a session except `POST /auth/login` and `POST /auth/logout`.

| Method | Path | Purpose |
| --- | --- | --- |
| `POST` | `/auth/login` | Sign in (sets the session cookie); rate-limited |
| `POST` | `/auth/logout` | Sign out |
| `GET` | `/auth/me` | Current customer |
| `GET` | `/accounts` | Accounts and balances |
| `GET` | `/transactions?search=&accountId=&direction=&from=&to=&disputed=&page=&pageSize=` | Search transactions; each carries `canDispute` and `disputeBlockedReason` |
| `GET` | `/transactions/{id}` | One transaction |
| `GET` | `/disputes?status=Open\|Closed\|All&page=&pageSize=` | Dispute list and history |
| `GET` | `/disputes/summary` | Counts by status and total refunded |
| `GET` | `/disputes/reasons` | Reason codes for the form |
| `GET` | `/disputes/{id}` | Dispute with full status history |
| `POST` | `/disputes` | Raise a dispute → `201 Created` with `Location` |
| `POST` | `/disputes/{id}/withdraw` | Withdraw an open dispute |
| `GET` | `/notifications` | Latest notifications and unread count |
| `POST` | `/notifications/{id}/read`, `/notifications/read-all` | Mark as read |
| `GET` | `/health/live`, `/health/ready` | Liveness and readiness (database) probes |

Errors are RFC 9457 problem details with a stable `code` and a `correlationId` (also returned in the
`X-Correlation-ID` header and attached to every log entry):

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "detail": "This transaction already has a dispute. You can track its progress on the Disputes page.",
  "code": "dispute.already_exists",
  "correlationId": "4bf92f3577b34da6a3ce929d0e0e4736"
}
```

---

## Security

- **Session:** HttpOnly, SameSite=Strict cookie. No token is ever readable by JavaScript ([ADR 0004](docs/adr/0004-cookie-session-authentication.md)).
- **Authorisation by construction:** every query is scoped to the signed-in customer. Other customers' data
  returns `404`, never `403`, so ids cannot be probed.
- **Credentials:** PBKDF2 (ASP.NET Core Identity) hashing. Login timing and messages don't reveal which e-mails exist. Login is rate-limited per IP.
- **Headers:** strict Content-Security-Policy, `X-Frame-Options: DENY`, `nosniff`, `Referrer-Policy`,
  `Permissions-Policy`, COOP, and `Cache-Control: no-store` on all API responses.
- **Input:** FluentValidation on every request, LIKE wildcards escaped in search, no open redirects (`returnTo`
  must be a same-site path).
- **Logging:** structured JSON in production; e-mail addresses masked; no secrets or credentials logged.
- **Container:** distroless (chiseled) runtime image with no shell or package manager, running as non-root UID 1654.

---

## Configuration

Settings come from `appsettings.json` and can be overridden with environment variables (`Section__Key`).

| Setting | Default | Purpose |
| --- | --- | --- |
| `ConnectionStrings__Default` | `Data Source=.data/dispute-portal.db` (Docker: `/app/data/…`) | SQLite database |
| `Database__MigrateOnStartup` / `Database__SeedDemoData` | `true` / `true` | Apply migrations and seed demo customers on start |
| `DisputeProcessing__Enabled` | `true` | Run the simulated back-office |
| `DisputeProcessing__ReviewAfter` / `DecisionAfter` | `00:00:20` / `00:00:40` | How long before review and decision |
| `DisputeProcessing__FastTrackRefundLimit` | `1500` | Auto-refund threshold (R) |
| `Notifications__DispatchEnabled` / `PollInterval` | `true` / `00:00:03` | Outbox relay |
| `Auth__SessionMinutes` | `20` | Sliding session length |
| `RateLimiting__LoginPermitsPerMinute` / `ApiPermitsPerMinute` | `10` / `300` | Throttling |
| `ApiDocs__Enabled` | `true` | Serve `/openapi/v1.json` and `/scalar` |
| `DataProtection__KeysDirectory` | Docker: `/app/data/keys` | Persist cookie-encryption keys |

---

## Design decisions

Recorded as ADRs in [`docs/adr`](docs/adr):

1. [Clean Architecture with a rich domain model](docs/adr/0001-clean-architecture.md)
2. [EF Core on SQLite; money in cents, time in UTC ticks; DB-level invariants](docs/adr/0002-persistence-sqlite-money-and-time.md)
3. [Explicit use-case handlers; DbContext as the unit of work](docs/adr/0003-explicit-use-cases-no-mediator-no-repository.md)
4. [Same-origin cookie session instead of a JWT in browser storage](docs/adr/0004-cookie-session-authentication.md)
5. [Domain events in the same transaction; notifications as an outbox](docs/adr/0005-domain-events-and-notification-outbox.md)

Frontend choices:

- **TanStack Query** for server state (caching, polling open disputes, invalidation after mutations).
- **URL as state** for filters, tabs and pagination.
- **React Hook Form + Zod** for client validation that mirrors, but never replaces, the server rules.
- **Route-level code splitting**, an accessible component set (labelled controls, focus-trapped dialog,
  live regions, skip link, `prefers-reduced-motion`), and tests written against accessible roles.

---

## Production considerations and next steps

This is a complete, runnable system. Taking it to production at bank scale would involve:

- **Database:** move to SQL Server or PostgreSQL and run migrations as a pipeline step (migration bundle), not at start-up.
- **Identity:** replace demo credentials with the bank's OIDC identity provider (same cookie/BFF session model), plus step-up auth for sensitive actions.
- **Workers:** move the back-office and outbox relay to a separate worker service or use a distributed lease, so the API can scale horizontally. Replace the simulated channel with the real e-mail/SMS/push gateway (idempotent on notification id).
- **Real case management:** attachments (evidence uploads), analyst tooling, chargeback integration with card schemes, SLA timers and regulatory reporting.
- **Observability:** OpenTelemetry traces and metrics (dispute volumes, time-to-resolution, outbox lag) exported to the bank's APM.
- **API hardening:** idempotency keys on `POST /disputes`, antiforgery tokens as defence in depth, and contract-generated TypeScript types from the OpenAPI document.

---

## Assumptions

- A single currency (ZAR). Amounts are positive, and the direction (debit/credit) is explicit.
- Transactions are read-only and come from the core banking ledger (seeded here). Refunds are new credit transactions; nothing is ever edited.
- One active dispute per transaction. A withdrawn dispute allows a new one; a declined dispute is final within the portal.
- The dispute window is 120 days from the transaction date (a common card-scheme guideline).
- "Simulated confirmation" means an in-app notification plus a logged e-mail with tracked delivery status; no real messages are sent.
