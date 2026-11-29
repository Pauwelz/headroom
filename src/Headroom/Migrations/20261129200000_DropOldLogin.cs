using System;
using Headroom.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Headroom.Migrations
{
    // Hand-written: the model no longer maps these objects, so `dotnet ef migrations add` does not generate the drops.
    // One-way door: 0.5.0 maps the Smtp* columns, so a rollback to 0.5.0 needs a database restore.
    /// <inheritdoc />
    [DbContext(typeof(HeadroomDbContext))]
    [Migration("20261129200000_DropOldLogin")]
    public partial class DropOldLogin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Raw SQL for IF EXISTS: DropTable and DropColumn fail when the object is already gone.
            migrationBuilder.Sql("""
                DROP TABLE IF EXISTS "LoginCodes";
                DROP TABLE IF EXISTS "Passkeys";
                ALTER TABLE "InstanceSettings"
                    DROP COLUMN IF EXISTS "SmtpHost",
                    DROP COLUMN IF EXISTS "SmtpPort",
                    DROP COLUMN IF EXISTS "SmtpUsername",
                    DROP COLUMN IF EXISTS "SmtpPassword",
                    DROP COLUMN IF EXISTS "SmtpFromAddress";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LoginCodes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false, collation: "case_insensitive"),
                    CodeHash = table.Column<byte[]>(type: "bytea", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoginCodes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LoginCodes_Email",
                table: "LoginCodes",
                column: "Email");

            migrationBuilder.CreateTable(
                name: "Passkeys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                    CredentialId = table.Column<byte[]>(type: "bytea", maxLength: 1024, nullable: false),
                    PublicKey = table.Column<byte[]>(type: "bytea", nullable: false),
                    SignCount = table.Column<long>(type: "bigint", nullable: false),
                    UserHandle = table.Column<byte[]>(type: "bytea", nullable: false),
                    Transports = table.Column<string[]>(type: "text[]", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastUsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastChangedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    DateModified = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Passkeys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Passkeys_People_PersonId",
                        column: x => x.PersonId,
                        principalTable: "People",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Passkeys_CredentialId",
                table: "Passkeys",
                column: "CredentialId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Passkeys_PersonId",
                table: "Passkeys",
                column: "PersonId");

            migrationBuilder.AddColumn<string>(name: "SmtpFromAddress", table: "InstanceSettings", type: "text", nullable: true);
            migrationBuilder.AddColumn<string>(name: "SmtpHost", table: "InstanceSettings", type: "text", nullable: true);
            migrationBuilder.AddColumn<string>(name: "SmtpPassword", table: "InstanceSettings", type: "text", nullable: true);
            migrationBuilder.AddColumn<int>(name: "SmtpPort", table: "InstanceSettings", type: "integer", nullable: true);
            migrationBuilder.AddColumn<string>(name: "SmtpUsername", table: "InstanceSettings", type: "text", nullable: true);
        }
    }
}
