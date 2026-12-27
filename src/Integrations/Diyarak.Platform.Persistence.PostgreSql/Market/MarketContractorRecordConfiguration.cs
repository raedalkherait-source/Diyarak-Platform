using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketContractorRecordConfiguration
    : IEntityTypeConfiguration<MarketContractorRecord>
{
    public void Configure(EntityTypeBuilder<MarketContractorRecord> builder)
    {
        builder.ToTable(
            "contractors",
            "market",
            tableBuilder =>
            {
                tableBuilder.HasCheckConstraint(
                    "ck_market_contractors_name_length",
                    "char_length(name) BETWEEN 2 AND 100");
                tableBuilder.HasCheckConstraint(
                    "ck_market_contractors_suspension",
                    "suspension_reason IS NULL OR (NOT is_published AND char_length(suspension_reason) BETWEEN 1 AND 500)");
                tableBuilder.HasCheckConstraint(
                    "ck_market_contractors_review_request",
                    "review_requested_at IS NULL OR suspension_reason IS NOT NULL OR NOT was_published");
                tableBuilder.HasCheckConstraint(
                    "ck_market_contractors_rejection",
                    "rejection_reason IS NULL OR (NOT was_published AND review_requested_at IS NULL AND char_length(rejection_reason) BETWEEN 1 AND 500)");
                tableBuilder.HasCheckConstraint(
                    "ck_market_contractors_was_published",
                    "was_published OR (NOT is_published AND suspension_reason IS NULL)");
                tableBuilder.HasCheckConstraint("ck_market_contractors_changes", "(changed_what IS NULL AND previous_name IS NULL AND changed_first_at IS NULL AND changed_last_at IS NULL) OR (changed_what IS NOT NULL AND changed_what BETWEEN 1 AND 15 AND changed_first_at IS NOT NULL AND changed_last_at IS NOT NULL)");
            });

        builder.HasKey(record => record.Id)
            .HasName("pk_market_contractors");

        builder.Property(record => record.Id).HasColumnName("id");
        builder.Property(record => record.OwnerUserId).HasColumnName("owner_user_id");
        builder.Property(record => record.Version).HasColumnName("version").IsConcurrencyToken();
        builder.Property(record => record.Name).HasColumnName("name");
        builder.Property(record => record.Description).HasColumnName("description");
        builder.Property(record => record.Governorate).HasColumnName("governorate");
        builder.Property(record => record.District).HasColumnName("district");
        builder.Property(record => record.Specialty).HasColumnName("specialty");
        builder.Property(record => record.Phone).HasColumnName("phone");
        builder.Property(record => record.IsPublished).HasColumnName("is_published");
        // The default lets the previous release keep inserting while an update rolls out.
        builder.Property(record => record.PhoneConfirmedByCode).HasColumnName("phone_confirmed_by_code").HasDefaultValue(false);
        builder.Property(record => record.SuspensionReason).HasColumnName("suspension_reason");
        builder.Property(record => record.RejectionReason).HasColumnName("rejection_reason").HasColumnType("text");
        builder.Property(record => record.WasPublished).HasColumnName("was_published").HasColumnType("boolean").HasDefaultValue(false);
        builder.Property(record => record.ReviewRequestedAt).HasColumnName("review_requested_at");
        builder.Property(record => record.ChangedWhat).HasColumnName("changed_what").HasColumnType("integer");
        builder.Property(record => record.PreviousName).HasColumnName("previous_name").HasColumnType("text");
        builder.Property(record => record.ChangedFirstAt).HasColumnName("changed_first_at").HasColumnType("timestamp with time zone");
        builder.Property(record => record.ChangedLastAt).HasColumnName("changed_last_at").HasColumnType("timestamp with time zone");
        builder.Property(record => record.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(record => record.OwnerUserId)
            .HasDatabaseName("ix_market_contractors_owner_user_id")
            .IsUnique();

        builder.HasIndex(record => new { record.IsPublished, record.CreatedAt })
            .HasDatabaseName("ix_market_contractors_published");
    }
}
