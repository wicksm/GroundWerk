CREATE TABLE dbo.Organizations
(
    Id bigint NOT NULL,
    Name nvarchar(200) NOT NULL,
    Status varchar(20) NOT NULL,
    CreatedAt datetime2 NOT NULL,
    UpdatedAt datetime2 NOT NULL,
    RowVersion rowversion NOT NULL,
    CONSTRAINT PK_Organizations PRIMARY KEY (Id),
    CONSTRAINT CK_Organizations_Status CHECK (Status IN ('Active', 'Inactive'))
);
