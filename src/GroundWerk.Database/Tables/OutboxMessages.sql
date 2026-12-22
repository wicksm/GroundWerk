-- Each row is an event saved in the same transaction as the change it reports, which OutboxRelay
-- sends to Event Hubs and then marks sent (docs/adr/0027-events-go-through-an-outbox-and-are-sent-at-least-once.md).
-- Position is an IDENTITY rather than a HiLo ID, since it orders the rows by insert, and the table
-- clusters on it so each insert appends, rather than splitting pages on the event IDs, which SQL
-- Server doesn't sort in the order they're made.
CREATE TABLE dbo.OutboxMessages
(
    Position bigint IDENTITY(1, 1) NOT NULL,
    EventId uniqueidentifier NOT NULL,
    Type varchar(100) NOT NULL,
    OrganizationId bigint NOT NULL,
    Body nvarchar(max) NOT NULL,
    TraceParent varchar(55) NULL,
    TraceState varchar(512) NULL,
    CreatedAt datetime2 NOT NULL,
    SentAt datetime2 NULL,
    CONSTRAINT PK_OutboxMessages PRIMARY KEY NONCLUSTERED (EventId),
    CONSTRAINT UQ_OutboxMessages_Position UNIQUE CLUSTERED (Position)
);
GO

-- OutboxRelay reads the unsent rows in Position order, so this index holds only those.
CREATE NONCLUSTERED INDEX IX_OutboxMessages_Unsent
    ON dbo.OutboxMessages (Position)
    WHERE SentAt IS NULL;
