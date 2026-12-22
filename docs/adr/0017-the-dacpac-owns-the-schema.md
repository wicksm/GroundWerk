# 17. The dacpac owns the schema, and EF Core maps it without migrations

Status: Accepted, amended by [ADR 0027](0027-events-go-through-an-outbox-and-are-sent-at-least-once.md), for the outbox table

## Context

The organizations table is the first the app saves to, so the schema needs one owner, and conventions, before it grows. GroundWerk.Database is an SQL project that builds a dacpac, and the app reads and writes through EF Core, which can also own a schema through its migrations. If both changed the schema, the two would drift apart, and no one place would say what the database holds. [ADR 0004](0004-tests-make-their-own-always-encrypted-keys.md) has the dacpac's pre-deployment script create each environment's Always Encrypted keys before any column uses them.

## Decision

- The dacpac owns the schema. src/GroundWerk.Database holds one file per object, such as Tables/Organizations.sql and Sequences/OrganizationIds.sql, and build.cs builds them into the dacpac. A deploy compares the dacpac with the database and works out each change itself.
- EF Core only maps that schema, by written configuration that matches it: one IEntityTypeConfiguration per entity in Infrastructure, with its table, schema, column types and lengths spelled out (AGENTS.md). There are no migrations, and nothing calls EnsureCreated or Database.Migrate.
- IDs come from a sequence in the dacpac, such as dbo.OrganizationIds, which EF Core reads in blocks with HiLo, so an ID is known before its insert. GroundWerkDbContext declares each sequence once, in OnModelCreating, with the dacpac's START WITH and INCREMENT BY, so HiLo's block size is the sequence's increment, and a unit test checks both numbers against the file.
  *Amended by [ADR 0027](0027-events-go-through-an-outbox-and-are-sent-at-least-once.md): dbo.OutboxMessages is keyed by each event's own ID, which the app makes, in a nonclustered primary key, and ordered by Position, the database's IDENTITY, which the table is clustered on.*
- A status is stored as its name, in varchar, with a check constraint that lists the names, and a unit test checks that the list matches the enum.
- Names are PascalCase, the same as the C# names, such as dbo.Organizations and its CreatedAt column, and every constraint is named, such as PK_Organizations and CK_Organizations_Status.
- Times are datetime2, in UTC. The app sets them from TimeProvider, and GroundWerkDbContext's conventions mark every time read back as UTC, since datetime2 keeps no kind.
- Each table has a rowversion column, which EF Core uses as the concurrency token, so an update to a row that changed since it was read fails rather than overwriting it.
  *Amended by [ADR 0027](0027-events-go-through-an-outbox-and-are-sent-at-least-once.md): dbo.OutboxMessages has no rowversion column, since its one update, OutboxRelay's mark, sets SentAt only where it's still NULL, so a second mark changes nothing.*
- The dacpac targets Azure SQL Database, where phase 3 deploys it. The AppHost deploys it to SQL Server 2025 instead, so its deploy sets AllowIncompatiblePlatform.

## Alternatives considered

- EF Core migrations, which generate C# from the model and keep a history of steps. A schema change is then a generated diff rather than the object itself, the tables, keys and constraints only show in full in a model snapshot, and nothing creates [ADR 0004](0004-tests-make-their-own-always-encrypted-keys.md)'s keys before the first encrypted column.
- Ordered change scripts, such as DbUp, which run each new script once. Every script stays forever, so seeing what a table holds means reading them all in order, and each change is written by hand rather than worked out from the object.
- A status stored as an int, which is smaller, but whose meaning lives only in the code, so a query or report has to know the enum, and reordering the enum's members silently changes what stored rows mean.
- snake_case names, which suit PostgreSQL rather than SQL Server, and which need a naming convention in EF Core to translate every name, so a name in the code and in SQL would differ.
- datetimeoffset, which keeps each time's offset. Every time here is UTC, so the offset would always be +00:00, and it takes more space than datetime2 for nothing that UTC doesn't already give.
- No concurrency token, so the last write wins and silently undoes a change made since its read, or a version number the app increments, which every update path has to remember to do.

## Consequences

- Each table, sequence and constraint is one file, reviewed in a PR like code, and the build fails on an object that doesn't resolve.
- The same dacpac deploys to the AppHost's SQL Server now, to container tests from a later story, and to each environment from phase 3. Its pre-deployment script arrives with the tax ID's Always Encrypted keys ([ADR 0004](0004-tests-make-their-own-always-encrypted-keys.md), Feature 39), and then runs on each of those deploys.
- A deploy can't tell a rename from a drop and an add, so a rename goes through the SQL project's refactor log, or it loses the column's data.
- A change to the data, such as filling a new column that can't be null, goes in a pre- or post-deployment script, which has to be safe to run on every deploy.
- EF Core's mapping and the dacpac can drift apart, since nothing yet checks one against the other beyond unit tests such as the sequence's and the status check's. Story 30 adds a check that compares them.
- HiLo's IDs have gaps, and since each process takes its own block, they don't follow creation order across processes. Lists sort by CreatedAt, never by ID.
- IDs are small numbers in order, so they can be guessed. Reads rely on authorization and row-level security, never on a key being hard to guess.
- AllowIncompatiblePlatform lets the dacpac deploy to SQL Server 2025, so a local deploy won't catch what only Azure SQL Database refuses. That shows only in a deploy to Azure SQL Database.
- A status's name can't be renamed in code alone: the rows and the check constraint change with it, in a deployment script.
