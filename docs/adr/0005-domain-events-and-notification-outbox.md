# ADR 0005 — Domain events in the same transaction; notifications as an outbox

**Status:** Accepted

## Context

Every dispute state change must produce a customer confirmation (in-app and "e-mail"). Two failure modes
must be impossible:

1. a confirmation for a change that was rolled back, and
2. a committed change whose confirmation is silently lost because the e-mail provider was down.

## Decision

- The `Dispute` aggregate raises `DisputeSubmitted` / `DisputeStatusChanged` events.
- `AppDbContext.SaveChangesAsync` dispatches these events **before** committing. Handlers (for example
  `DisputeNotificationHandler`) run in the same DI scope and add `Notification` rows to the same unit of
  work, so the state change and its notification commit **atomically**.
- A `Notification` doubles as an **outbox record** (`DeliveryStatus = Pending`). `NotificationDispatchWorker`
  relays pending notifications to `INotificationChannel` (here `SimulatedEmailChannel`, which writes a
  structured, PII-masked log entry), marks them `Sent`, and retries failures up to five attempts before
  parking them as `Failed`.
- The simulated back-office (`DisputeAdjudicationService`, driven by `DisputeProcessingWorker`) moves disputes
  `Submitted → UnderReview → Resolved | Rejected` after configurable delays. It processes each dispute in its own
  unit of work, so one concurrency conflict (e.g. the customer withdrawing at that moment) never blocks the
  batch; the dispute is simply retried on the next tick. Upheld disputes create a compensating credit
  transaction (the refund) and credit the account in the same transaction.

## Consequences

- At-least-once delivery. A real channel should be idempotent on `NotificationId` (the interface documents this).
- The in-app notification centre and delivery status ("E-mail sent") come from the same records.
- The workers run in-process for a single-instance deployment. With multiple instances they would move to a
  dedicated worker service or take a distributed lease, and the outbox would be read with row locking
  (`SELECT … FOR UPDATE SKIP LOCKED` on PostgreSQL).
