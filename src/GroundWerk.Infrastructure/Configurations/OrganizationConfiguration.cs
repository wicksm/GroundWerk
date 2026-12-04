using GroundWerk.Domain.Organizations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GroundWerk.Infrastructure.Configurations;

/// <summary>Maps dbo.Organizations as the dacpac defines it, with IDs from dbo.OrganizationIds.</summary>
public sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public const string Schema = "dbo";
    public const string Table = "Organizations";
    public const string IdSequence = "OrganizationIds";

    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(Table, Schema);

        builder.HasKey(organization => organization.Id).HasName("PK_Organizations");

        builder.Property(organization => organization.Id)
            .HasColumnType("bigint")
            .UseHiLo(IdSequence, Schema);

        builder.Property(organization => organization.Name)
            .HasColumnType("nvarchar(200)")
            .HasMaxLength(Organization.MaxNameLength)
            .IsUnicode()
            .IsRequired();

        builder.Property(organization => organization.Status)
            .HasConversion<string>()
            .HasColumnType("varchar(20)")
            .HasMaxLength(20)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(organization => organization.CreatedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(organization => organization.UpdatedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(organization => organization.RowVersion)
            .HasColumnType("rowversion")
            .IsRowVersion();
    }
}
