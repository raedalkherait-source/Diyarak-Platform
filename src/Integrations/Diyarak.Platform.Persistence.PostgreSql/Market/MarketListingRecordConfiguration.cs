using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketListingRecordConfiguration
    : IEntityTypeConfiguration<MarketListingRecord>
{
    public void Configure(
        EntityTypeBuilder<MarketListingRecord> builder)
    {
        builder.ToTable(
            "listings",
            "market",
            tableBuilder =>
            {
                tableBuilder.HasCheckConstraint(
                    "ck_market_listings_description",
                    "char_length(description) BETWEEN 1 AND 3000");

                tableBuilder.HasCheckConstraint(
                    "ck_market_listings_contact_options",
                    "(contact_allow_calls IS NULL) = (contact_allow_whatsapp IS NULL) AND " +
                    "(contact_allow_calls IS NULL OR contact_allow_calls OR contact_allow_whatsapp)");
                tableBuilder.HasCheckConstraint(
                    "ck_market_listings_closure_reason",
                    "(status = 4) = (closure_reason IS NOT NULL)");
                tableBuilder.HasCheckConstraint(
                    "ck_market_listings_closed_at",
                    "status = 4 OR closed_at IS NULL");
                tableBuilder.HasCheckConstraint(
                    "ck_market_listings_moderation_note",
                    "(status <> 5 OR moderation_note IS NOT NULL) AND (status IN (1, 5) OR moderation_note IS NULL)");
                tableBuilder.HasCheckConstraint(
                    "ck_market_listings_review_requested_at",
                    "(status IN (5, 6) OR review_requested_at IS NULL) AND (status <> 6 OR review_requested_at IS NOT NULL)");
                tableBuilder.HasCheckConstraint(
                    "ck_market_listings_first_published_at",
                    "(status IN (1, 6)) = (first_published_at IS NULL)");
                tableBuilder.HasCheckConstraint(
                    "ck_market_listings_confirmed_at",
                    "(status IN (1, 6)) = (confirmed_at IS NULL)");
                tableBuilder.HasCheckConstraint(
                    "ck_market_listings_expired_at",
                    "status = 3 OR expired_at IS NULL");
                tableBuilder.HasCheckConstraint(
                    "ck_market_listings_confirmation_requested_at",
                    "status = 2 OR confirmation_requested_at IS NULL");
            });

        builder.HasKey(record => record.Id);

        builder.HasIndex(
                record => new
                {
                    record.Status,
                    record.Id,
                })
            .HasDatabaseName(
                "ix_market_listings_status_id");

        // Newest-first public search and "new since" counts for saved searches.
        builder.HasIndex(
                record => new
                {
                    record.Status,
                    record.FirstPublishedAt,
                    record.Id,
                })
            .IsDescending(false, true, false)
            .HasDatabaseName(
                "ix_market_listings_status_first_published_at");

        builder.HasIndex(
                record => new
                {
                    record.PublisherUserId,
                    record.Id,
                })
            .HasDatabaseName(
                "ix_market_listings_publisher_user_id");

        // Published listings nobody confirmed for longest come first (ADR-0110).
        builder.HasIndex(
                record => new
                {
                    record.Status,
                    record.ConfirmedAt,
                })
            .HasDatabaseName(
                "ix_market_listings_status_confirmed_at");

        builder.Property(record => record.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(record => record.PublisherUserId)
            .HasColumnName("publisher_user_id")
            .HasColumnType("uuid")
            .IsRequired();

        // The domain does not know this time, so saving a listing again must leave it alone.
        builder.Property(record => record.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("now()")
            .ValueGeneratedOnAdd()
            .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);

        builder.Property(record => record.SubjectId)
            .HasColumnName("subject_id")
            .HasColumnType("uuid");

        builder.Property(record => record.SubjectType)
            .HasColumnName("subject_type")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(record => record.Status)
            .HasColumnName("status")
            .HasColumnType("integer");

        builder.Property(record => record.Version)
            .HasColumnName("version")
            .HasColumnType("bigint")
            .IsConcurrencyToken();

        builder.Property(record => record.PublishingRole)
            .HasColumnName("publishing_role")
            .HasColumnType("integer");

        builder.Property(record => record.TransactionIntent)
            .HasColumnName("transaction_intent")
            .HasColumnType("integer");

        builder.Property(record => record.Headline)
            .HasColumnName("headline")
            .HasColumnType("text");

        builder.Property(record => record.Description)
            .HasColumnName("description")
            .HasColumnType("text");

        builder.Property(record => record.TextWords)
            .HasColumnName("text_words")
            .HasColumnType("text[]")
            .IsRequired();

        builder.HasIndex(record => record.TextWords)
            .HasDatabaseName("ix_market_listings_text_words")
            .HasMethod("gin");

        builder.Property(record => record.PriceIsOnRequest)
            .HasColumnName("price_is_on_request")
            .HasColumnType("boolean");

        builder.Property(record => record.PriceAmount)
            .HasColumnName("price_amount")
            .HasColumnType("numeric");

        builder.Property(record => record.PriceCurrency)
            .HasColumnName("price_currency")
            .HasColumnType("text");

        builder.Property(record => record.PricePeriod)
            .HasColumnName("price_period")
            .HasColumnType("integer");

        // The version before knows nothing of it, and still writes while an update runs.
        builder.Property(record => record.PriceIsNegotiable)
            .HasColumnName("price_is_negotiable")
            .HasColumnType("boolean")
            .HasDefaultValue(false);

        builder.Property(record => record.PriceCompared)
            .HasColumnName("price_compared")
            .HasColumnType("numeric");

        builder.Property(record => record.AvailableFromDate)
            .HasColumnName("available_from_date")
            .HasColumnType("date");

        builder.Property(record => record.ContactAllowCalls)
            .HasColumnName("contact_allow_calls")
            .HasColumnType("boolean");

        builder.Property(record => record.ContactAllowWhatsApp)
            .HasColumnName("contact_allow_whatsapp")
            .HasColumnType("boolean");

        builder.Property(record => record.ClosureReason)
            .HasColumnName("closure_reason")
            .HasColumnType("integer");

        builder.Property(record => record.ModerationNote)
            .HasColumnName("moderation_note")
            .HasColumnType("text");

        builder.Property(record => record.ReviewRequestedAt)
            .HasColumnName("review_requested_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(record => record.FirstPublishedAt)
            .HasColumnName("first_published_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(record => record.ConfirmedAt)
            .HasColumnName("confirmed_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(record => record.ClosedAt)
            .HasColumnName("closed_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(record => record.ExpiredAt)
            .HasColumnName("expired_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(record => record.ConfirmationRequestedAt)
            .HasColumnName("confirmation_requested_at")
            .HasColumnType("timestamp with time zone");
    }
}
