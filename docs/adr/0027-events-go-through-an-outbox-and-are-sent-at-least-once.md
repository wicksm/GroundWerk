# 27. Events go through an outbox, and OutboxRelay sends each at least once

Status: Accepted

## Context

An organization saved to SQL Server should reach other services as an event on Event Hubs, with no moment where the save succeeds and the event is lost. SQL Server and Event Hubs can't commit together: Event Hubs doesn't take part in a SQL Server transaction, so whichever is written first can succeed while the second fails, or the process can stop between the two.

The first event is OrganizationCreated, which POST /organizations raises through CreateOrganizationHandler, which saves through one unit of work ([ADR 0018](0018-how-a-handler-validates-saves-and-is-traced.md)). The dacpac owns the schema, and EF Core maps it ([ADR 0017](0017-the-dacpac-owns-the-schema.md)). [ADR 0017](0017-the-dacpac-owns-the-schema.md) has each table's IDs come from a sequence through HiLo, a rule AGENTS.md's mapping rules repeat, and gives each table a rowversion column as its concurrency token. The outbox table departs from both, as the Decision says. The AppHost runs the solution locally, and phase 2 adds the Event Hubs emulator and Azurite to it ([ADR 0003](0003-run-locally-with-the-apphost.md)).

This ADR amends [ADR 0017](0017-the-dacpac-owns-the-schema.md).

## Decision

- A handler adds each event to an outbox through IOutbox, in Application, in the same unit of work as the change it reports. OutboxWriter, in Infrastructure, adds it as a row of dbo.OutboxMessages to the same DbContext, so the unit of work's one save writes the organization and its event in one transaction, or neither. A request that saves no organization, such as one with a blank name, returns before the event is made, so it writes no row.
- dbo.OutboxMessages holds the event's ID, its type name, the organization's ID, the event as JSON, the W3C traceparent and tracestate of the activity that saved it, when it was saved and when it was sent. The event ID is a nonclustered primary key, and the table clusters on Position, a bigint IDENTITY, so each insert appends rather than splitting pages on the event IDs, which SQL Server doesn't sort in the order they're made. A filtered index on the unsent rows keys on Position.
- Position is the database's IDENTITY rather than a HiLo ID, since it records the order rows were inserted in. That's the insert order, not the commit order: a transaction that inserted first can commit after one that inserted later, so OutboxRelay can read the later row first. That's enough for one organization. It has one event now, OrganizationCreated, and once the rename story's row-version check lands, a change made from a stale version can't commit, so each organization's outbox rows are inserted in the order its changes commit. Order across organizations doesn't matter.
- dbo.OutboxMessages has no rowversion column. Its rows are written once, with the change they report, and OutboxRelay's mark, the one update, sets SentAt only where it's still NULL, so a second mark, such as a resend's, changes nothing and needs no concurrency check.
- An event's type is a fixed name with a version, such as organization.created.v1, kept as a constant on its type in Contracts, and each event is a plain type there, written as JSON with the web's camelCase names. Its status is the status's name, a plain string, since Contracts references nothing.
- OutboxRelay, in src/GroundWerk.Workers.OutboxRelay, is the kit's first worker. It reads up to 100 unsent rows, oldest first by Position, each second, both from configuration, with Microsoft.Data.SqlClient, and never references Infrastructure or its DbContext. It sends each event on its own to the organizations event hub, with the organization's ID as the partition key, the event's ID as the message ID, application/json as the content type and the type name as an application property, and marks it sent only once Event Hubs accepts it. A failed send stops the pass, so no later event gets ahead of it, and so does a failed mark, so the next pass sends that event again. Every event is sent at least once.
- Each send is a producer span whose parent is the row's stored traceparent, so one trace runs from the request that saved the organization, through its SQL, to the send, and the mark's UPDATE runs inside it. OutboxRelay turns on the Azure SDK's ActivitySource support, which is experimental, so the Event Hubs SDK's own spans sit under the send. The poll's SELECT runs with instrumentation suppressed, so a poll that finds nothing adds no trace, even with SQL command tracing on.
- The AppHost runs the Event Hubs emulator, with the organizations hub, and the Azurite the emulator keeps its state in, and starts OutboxRelay with the database and the hub once the dacpac is deployed and the emulator is up. Aspire accepts the emulator's license, and its connection string holds only the emulator's fixed placeholder key, so a fresh clone runs it with no sign-in and no secret.

## Alternatives considered

- Sending from the request after the commit, which loses the event if the process stops between the commit and the send, or if Event Hubs is down then. Sending before the commit instead publishes an event for a save that may still roll back.
- A distributed transaction across SQL Server and Event Hubs, which Event Hubs doesn't join.
- Change data capture on the organizations table, read by a connector that publishes each change. It needs more infrastructure, change data capture turned on and a connector to run and watch, and it publishes table rows rather than the events in Contracts.
- A HiLo ID for the order. Each process takes its own block of IDs, so one process's later event can get a lower ID than another's earlier one.
- Domain events raised by the organization and written to the outbox by a SaveChanges interceptor. One event doesn't need that plumbing yet, and the handler that saves the change can add its event as plainly.
- A messaging library's outbox, such as MassTransit's, which by default wraps each message in its own envelope, while Contracts stay plain types (AGENTS.md), so consumers read the event itself.
- The C# type's name as the event's type, which would change what consumers read whenever the type is renamed or moved, rather than only when a new version is made on purpose.
- A batch per partition key in each send, which takes fewer round trips, but a batch is accepted or refused whole, and marking a batch in step with it is harder to get right. One event at a time keeps each organization's order and each mark simple, and is fast enough for now.

## Consequences

What it costs:

- A possible duplicate. If marking a row fails after its send, or the process stops between the two, the next pass sends the event again, so consumers must make a duplicate harmless, such as by its message ID, the event's ID.
- A delay of up to one poll, a second by default, between the save and the send, and more behind a backlog, since events go one at a time.
- One OutboxRelay at a time until phase 4's worker kit. Two would read the same unsent rows, send each twice, and could send one organization's events out of order.
- Sent rows are kept until a story trims them, so the table grows. The filtered index keeps each poll's read to the unsent rows.

And beyond those:

- A send that keeps failing holds back every later event, not only its organization's, until it succeeds, and its warning in the logs carries the event's and the organization's IDs.
- The Azure SDK's ActivitySource support is experimental, so an SDK upgrade can rename or move its spans.
- The integration tests run the Event Hubs emulator and Azurite in containers for the relay's test, so the PR build pulls two more images, of about 310 MB and 430 MB, beside SQL Server's 2.2 GB, on an agent [ADR 0026](0026-integration-tests-run-sql-server-in-a-container.md) found short of disk space.
- A new event type adds its contract, its type name and an outbox method, until enough events arrive to justify a general one.
