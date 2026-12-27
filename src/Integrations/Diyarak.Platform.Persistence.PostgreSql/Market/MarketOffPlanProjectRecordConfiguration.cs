using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketOffPlanProjectRecordConfiguration
    : IEntityTypeConfiguration<MarketOffPlanProjectRecord>
{
    public void Configure(EntityTypeBuilder<MarketOffPlanProjectRecord> builder)
    {
        builder.ToTable(
            "off_plan_projects",
            "market",
            tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("ck_market_off_plan_projects_name_length", "char_length(name) BETWEEN 3 AND 120");
                tableBuilder.HasCheckConstraint("ck_market_off_plan_projects_total_units", "total_units > 0");
                tableBuilder.HasCheckConstraint("ck_market_off_plan_projects_price_range", "min_price_usd IS NULL OR max_price_usd IS NULL OR min_price_usd <= max_price_usd");
                tableBuilder.HasCheckConstraint("ck_market_off_plan_projects_suspension", "suspension_reason IS NULL OR (NOT is_published AND char_length(suspension_reason) BETWEEN 1 AND 500)");
                tableBuilder.HasCheckConstraint("ck_market_off_plan_projects_review_request", "review_requested_at IS NULL OR suspension_reason IS NOT NULL OR NOT was_published");
                tableBuilder.HasCheckConstraint("ck_market_off_plan_projects_rejection", "rejection_reason IS NULL OR (NOT was_published AND review_requested_at IS NULL AND char_length(rejection_reason) BETWEEN 1 AND 500)");
                tableBuilder.HasCheckConstraint("ck_market_off_plan_projects_was_published", "was_published OR (NOT is_published AND suspension_reason IS NULL)");
                tableBuilder.HasCheckConstraint("ck_market_off_plan_projects_changes", "(changed_what IS NULL AND previous_name IS NULL AND changed_first_at IS NULL AND changed_last_at IS NULL) OR (changed_what IS NOT NULL AND changed_what BETWEEN 1 AND 31 AND changed_first_at IS NOT NULL AND changed_last_at IS NOT NULL)");
            });

        builder.HasKey(record => record.Id).HasName("pk_market_off_plan_projects");

        builder.HasIndex(record => record.AgencyId).HasDatabaseName("ix_market_off_plan_projects_agency_id");
        builder.HasIndex(record => new { record.IsPublished, record.CreatedAt }).HasDatabaseName("ix_market_off_plan_projects_published");

        builder.Property(record => record.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.AgencyId).HasColumnName("agency_id").HasColumnType("uuid");
        builder.Property(record => record.Version).HasColumnName("version").HasColumnType("bigint").IsConcurrencyToken();
        builder.Property(record => record.Name).HasColumnName("name").HasColumnType("text");
        builder.Property(record => record.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(record => record.Governorate).HasColumnName("governorate").HasColumnType("text");
        builder.Property(record => record.District).HasColumnName("district").HasColumnType("text");
        builder.Property(record => record.ConstructionStatus).HasColumnName("construction_status").HasColumnType("integer");
        builder.Property(record => record.TotalUnits).HasColumnName("total_units").HasColumnType("integer");
        builder.Property(record => record.MinPriceUsd).HasColumnName("min_price_usd").HasColumnType("numeric");
        builder.Property(record => record.MaxPriceUsd).HasColumnName("max_price_usd").HasColumnType("numeric");
        builder.Property(record => record.ExpectedCompletion).HasColumnName("expected_completion").HasColumnType("date");
        builder.Property(record => record.IsPublished).HasColumnName("is_published").HasColumnType("boolean");
        builder.Property(record => record.SuspensionReason).HasColumnName("suspension_reason").HasColumnType("text");
        builder.Property(record => record.ReviewRequestedAt).HasColumnName("review_requested_at").HasColumnType("timestamp with time zone");
        builder.Property(record => record.RejectionReason).HasColumnName("rejection_reason").HasColumnType("text");
        builder.Property(record => record.WasPublished).HasColumnName("was_published").HasColumnType("boolean");
        builder.Property(record => record.ChangedWhat).HasColumnName("changed_what").HasColumnType("integer");
        builder.Property(record => record.PreviousName).HasColumnName("previous_name").HasColumnType("text");
        builder.Property(record => record.ChangedFirstAt).HasColumnName("changed_first_at").HasColumnType("timestamp with time zone");
        builder.Property(record => record.ChangedLastAt).HasColumnName("changed_last_at").HasColumnType("timestamp with time zone");
        builder.Property(record => record.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
    }
}
