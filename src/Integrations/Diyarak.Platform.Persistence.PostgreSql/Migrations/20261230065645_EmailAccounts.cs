using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>Accounts open with an email address instead of a phone number (ADR-0290).</summary>
public partial class EmailAccounts : Migration
{
    private static readonly string[] EmailAndIssuedAt = ["email", "issued_at"];
    private static readonly string[] PhoneNumberAndIssuedAt = ["phone_number", "issued_at"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "contact_phones",
            schema: "market",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                phone_number = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contact_phones", x => x.user_id);
            });

        // Nothing says which address belongs to a number, so these accounts open no more. What they show to visitors stays.
        migrationBuilder.Sql(
            "INSERT INTO market.contact_phones (user_id, phone_number) SELECT user_id, phone_number FROM identity.phone_accounts;");

        migrationBuilder.DropTable(
            name: "phone_accounts",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "phone_transfers",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "phone_verification_challenges",
            schema: "identity");

        migrationBuilder.DropColumn(
            name: "phone_confirmed_by_code",
            schema: "market",
            table: "contractors");

        migrationBuilder.CreateTable(
            name: "email_accounts",
            schema: "identity",
            columns: table => new
            {
                email = table.Column<string>(type: "text", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_email_accounts", x => x.email);
                table.CheckConstraint("ck_email_accounts_user_id_non_empty", "user_id <> '00000000-0000-0000-0000-000000000000'::uuid");
            });

        migrationBuilder.CreateTable(
            name: "email_transfers",
            schema: "identity",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                new_email = table.Column<string>(type: "text", nullable: false),
                requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_email_transfers", x => x.user_id);
            });

        migrationBuilder.CreateTable(
            name: "email_verification_challenges",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                email = table.Column<string>(type: "text", nullable: false),
                code_hash = table.Column<string>(type: "text", nullable: false),
                issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                failed_attempts = table.Column<int>(type: "integer", nullable: false),
                consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                delivery_failed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_email_verification_challenges", x => x.id);
                table.CheckConstraint("ck_email_verification_challenges_expiry_after_issue", "expires_at > issued_at");
                table.CheckConstraint("ck_email_verification_challenges_failed_attempts_range", "failed_attempts >= 0 AND failed_attempts <= 5");
            });

        migrationBuilder.CreateIndex(
            name: "ux_email_accounts_user_id",
            schema: "identity",
            table: "email_accounts",
            column: "user_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_email_transfers_new_email",
            schema: "identity",
            table: "email_transfers",
            column: "new_email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_email_verification_challenges_email_issued_at",
            schema: "identity",
            table: "email_verification_challenges",
            columns: EmailAndIssuedAt);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "contact_phones",
            schema: "market");

        migrationBuilder.DropTable(
            name: "email_accounts",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "email_transfers",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "email_verification_challenges",
            schema: "identity");

        migrationBuilder.AddColumn<bool>(
            name: "phone_confirmed_by_code",
            schema: "market",
            table: "contractors",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "phone_accounts",
            schema: "identity",
            columns: table => new
            {
                phone_number = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_phone_accounts", x => x.phone_number);
                table.CheckConstraint("ck_phone_accounts_user_id_non_empty", "user_id <> '00000000-0000-0000-0000-000000000000'::uuid");
            });

        migrationBuilder.CreateTable(
            name: "phone_transfers",
            schema: "identity",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                new_phone_number = table.Column<string>(type: "text", nullable: false),
                requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_phone_transfers", x => x.user_id);
            });

        migrationBuilder.CreateTable(
            name: "phone_verification_challenges",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code_hash = table.Column<string>(type: "text", nullable: false),
                consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                delivery_failed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                failed_attempts = table.Column<int>(type: "integer", nullable: false),
                issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                phone_number = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_phone_verification_challenges", x => x.id);
                table.CheckConstraint("ck_phone_verification_challenges_expiry_after_issue", "expires_at > issued_at");
                table.CheckConstraint("ck_phone_verification_challenges_failed_attempts_range", "failed_attempts >= 0 AND failed_attempts <= 5");
            });

        migrationBuilder.CreateIndex(
            name: "ux_phone_accounts_user_id",
            schema: "identity",
            table: "phone_accounts",
            column: "user_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_phone_transfers_new_phone_number",
            schema: "identity",
            table: "phone_transfers",
            column: "new_phone_number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_phone_verification_challenges_phone_number_issued_at",
            schema: "identity",
            table: "phone_verification_challenges",
            columns: PhoneNumberAndIssuedAt);
    }
}
