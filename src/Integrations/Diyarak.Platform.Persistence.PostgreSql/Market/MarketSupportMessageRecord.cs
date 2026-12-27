using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>An open message from the contact page (ADR-0206).</summary>
internal sealed class MarketSupportMessageRecord
{
    public Guid Id { get; set; }

    public int Topic { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Contact { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}

internal sealed class MarketSupportMessageRecordConfiguration
    : IEntityTypeConfiguration<MarketSupportMessageRecord>
{
    public void Configure(EntityTypeBuilder<MarketSupportMessageRecord> builder)
    {
        builder.ToTable(
            "support_messages",
            "market",
            tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("ck_market_support_messages_topic", "topic BETWEEN 1 AND 5");
                tableBuilder.HasCheckConstraint(
                    "ck_market_support_messages_lengths",
                    "char_length(name) BETWEEN 1 AND 100 AND char_length(contact) BETWEEN 1 AND 100 AND char_length(text) BETWEEN 1 AND 2000");
            });
        builder.HasKey(record => record.Id).HasName("pk_market_support_messages");
        builder.HasIndex(record => record.CreatedAt).HasDatabaseName("ix_market_support_messages_created_at");
        builder.HasIndex(record => record.Contact).HasDatabaseName("ix_market_support_messages_contact");
        builder.Property(record => record.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.Topic).HasColumnName("topic").HasColumnType("integer");
        builder.Property(record => record.Name).HasColumnName("name").HasColumnType("text");
        builder.Property(record => record.Contact).HasColumnName("contact").HasColumnType("text");
        builder.Property(record => record.Text).HasColumnName("text").HasColumnType("text");
        builder.Property(record => record.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
    }
}
