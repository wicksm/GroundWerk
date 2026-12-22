using GroundWerk.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GroundWerk.Infrastructure.Configurations;

/// <summary>
/// Maps dbo.OutboxMessages as the dacpac defines it. Position is the table's IDENTITY, an exception
/// to HiLo IDs, since it records the order rows were inserted in
/// (docs/adr/0027-events-go-through-an-outbox-and-are-sent-at-least-once.md).
/// </summary>
public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public const string Schema = "dbo";
    public const string Table = "OutboxMessages";

    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(Table, Schema);

        builder.HasKey(message => message.EventId)
            .HasName("PK_OutboxMessages")
            .IsClustered(false);

        builder.Property(message => message.EventId)
            .HasColumnType("uniqueidentifier")
            .ValueGeneratedNever();

        builder.Property(message => message.Position)
            .HasColumnType("bigint")
            .UseIdentityColumn();

        builder.HasAlternateKey(message => message.Position)
            .HasName("UQ_OutboxMessages_Position")
            .IsClustered();

        builder.HasIndex(message => message.Position, "IX_OutboxMessages_Unsent")
            .HasFilter("[SentAt] IS NULL");

        builder.Property(message => message.Type)
            .HasColumnType("varchar(100)")
            .HasMaxLength(100)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(message => message.OrganizationId)
            .HasColumnType("bigint");

        builder.Property(message => message.Body)
            .HasColumnType("nvarchar(max)")
            .IsUnicode()
            .IsRequired();

        builder.Property(message => message.TraceParent)
            .HasColumnType("varchar(55)")
            .HasMaxLength(55)
            .IsUnicode(false);

        builder.Property(message => message.TraceState)
            .HasColumnType("varchar(512)")
            .HasMaxLength(512)
            .IsUnicode(false);

        builder.Property(message => message.CreatedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(message => message.SentAt)
            .HasColumnType("datetime2");
    }
}
