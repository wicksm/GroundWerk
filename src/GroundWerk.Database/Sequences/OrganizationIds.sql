-- EF Core reads IDs from this sequence in blocks with HiLo, so INCREMENT BY must equal the
-- HiLo block size in OrganizationConfiguration (AGENTS.md).
CREATE SEQUENCE dbo.OrganizationIds
    AS bigint
    START WITH 1
    INCREMENT BY 10;
