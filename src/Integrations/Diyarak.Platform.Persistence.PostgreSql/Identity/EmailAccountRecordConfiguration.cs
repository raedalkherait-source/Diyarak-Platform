using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

internal sealed class EmailAccountRecordConfiguration
    : IEntityTypeConfiguration<EmailAccountRecord>
{
    public void Configure(
        EntityTypeBuilder<EmailAccountRecord> builder)
    {
        builder.ToTable(
            "email_accounts",
            "identity",
            tableBuilder =>
            {
                tableBuilder.HasCheckConstraint(
                    "ck_email_accounts_user_id_non_empty",
                    "user_id <> '00000000-0000-0000-0000-000000000000'::uuid");
            });

        builder.HasKey(record => record.Email)
            .HasName("pk_email_accounts");

        builder.HasIndex(record => record.UserId)
            .IsUnique()
            .HasDatabaseName("ux_email_accounts_user_id");

        builder.Property(record => record.Email)
            .HasColumnName("email")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(record => record.UserId)
            .HasColumnName("user_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(record => record.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone");
    }
}
