using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Headroom.Migrations
{
    /// <inheritdoc />
    public partial class OpenIddict8 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            JsonTextToArray(migrationBuilder, "OpenIddictScopes", "Resources");
            JsonTextToArray(migrationBuilder, "OpenIddictAuthorizations", "Scopes");
            JsonTextToArray(migrationBuilder, "OpenIddictApplications", "Requirements");
            JsonTextToArray(migrationBuilder, "OpenIddictApplications", "RedirectUris");
            JsonTextToArray(migrationBuilder, "OpenIddictApplications", "PostLogoutRedirectUris");
            JsonTextToArray(migrationBuilder, "OpenIddictApplications", "Permissions");

            migrationBuilder.AlterColumn<string>(
                name: "AuthorizationId",
                table: "OpenIddictTokens",
                type: "character varying(100)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ApplicationId",
                table: "OpenIddictTokens",
                type: "character varying(100)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Id",
                table: "OpenIddictTokens",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<string>(
                name: "SessionId",
                table: "OpenIddictTokens",
                type: "character varying(100)",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Id",
                table: "OpenIddictScopes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "ApplicationId",
                table: "OpenIddictAuthorizations",
                type: "character varying(100)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Id",
                table: "OpenIddictAuthorizations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Id",
                table: "OpenIddictApplications",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.CreateTable(
                name: "OpenIddictResources",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ConcurrencyToken = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Description = table.Column<string>(type: "text", nullable: true),
                    Descriptions = table.Column<string>(type: "text", nullable: true),
                    DisplayName = table.Column<string>(type: "text", nullable: true),
                    DisplayNames = table.Column<string>(type: "text", nullable: true),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Properties = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictResources", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OpenIddictSessions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ApplicationId = table.Column<string>(type: "character varying(100)", nullable: true),
                    AuthorizationId = table.Column<string>(type: "character varying(100)", nullable: true),
                    ConcurrencyToken = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LoginId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Subject = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenIddictSessions_OpenIddictApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "OpenIddictApplications",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OpenIddictSessions_OpenIddictAuthorizations_AuthorizationId",
                        column: x => x.AuthorizationId,
                        principalTable: "OpenIddictAuthorizations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_SessionId",
                table: "OpenIddictTokens",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictResources_Name",
                table: "OpenIddictResources",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictSessions_ApplicationId",
                table: "OpenIddictSessions",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictSessions_AuthorizationId",
                table: "OpenIddictSessions",
                column: "AuthorizationId");

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictSessions_LoginId",
                table: "OpenIddictSessions",
                column: "LoginId");

            migrationBuilder.AddForeignKey(
                name: "FK_OpenIddictTokens_OpenIddictSessions_SessionId",
                table: "OpenIddictTokens",
                column: "SessionId",
                principalTable: "OpenIddictSessions",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OpenIddictTokens_OpenIddictSessions_SessionId",
                table: "OpenIddictTokens");

            migrationBuilder.DropTable(
                name: "OpenIddictResources");

            migrationBuilder.DropTable(
                name: "OpenIddictSessions");

            migrationBuilder.DropIndex(
                name: "IX_OpenIddictTokens_SessionId",
                table: "OpenIddictTokens");

            migrationBuilder.DropColumn(
                name: "SessionId",
                table: "OpenIddictTokens");

            migrationBuilder.AlterColumn<string>(
                name: "AuthorizationId",
                table: "OpenIddictTokens",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ApplicationId",
                table: "OpenIddictTokens",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Id",
                table: "OpenIddictTokens",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.Sql("""ALTER TABLE "OpenIddictScopes" ALTER COLUMN "Resources" TYPE text USING array_to_json("Resources")::text;""");

            migrationBuilder.AlterColumn<string>(
                name: "Id",
                table: "OpenIddictScopes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.Sql("""ALTER TABLE "OpenIddictAuthorizations" ALTER COLUMN "Scopes" TYPE text USING array_to_json("Scopes")::text;""");

            migrationBuilder.AlterColumn<string>(
                name: "ApplicationId",
                table: "OpenIddictAuthorizations",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Id",
                table: "OpenIddictAuthorizations",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.Sql("""ALTER TABLE "OpenIddictApplications" ALTER COLUMN "Requirements" TYPE text USING array_to_json("Requirements")::text;""");

            migrationBuilder.Sql("""ALTER TABLE "OpenIddictApplications" ALTER COLUMN "RedirectUris" TYPE text USING array_to_json("RedirectUris")::text;""");

            migrationBuilder.Sql("""ALTER TABLE "OpenIddictApplications" ALTER COLUMN "PostLogoutRedirectUris" TYPE text USING array_to_json("PostLogoutRedirectUris")::text;""");

            migrationBuilder.Sql("""ALTER TABLE "OpenIddictApplications" ALTER COLUMN "Permissions" TYPE text USING array_to_json("Permissions")::text;""");

            migrationBuilder.AlterColumn<string>(
                name: "Id",
                table: "OpenIddictApplications",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);
        }

        // OpenIddict 7 stored these lists as JSON text. PostgreSQL cannot cast that to text[], and USING allows no subquery.
        private static void JsonTextToArray(MigrationBuilder migrationBuilder, string table, string column) =>
            migrationBuilder.Sql($"""
                ALTER TABLE "{table}" ADD COLUMN "Converted" text[];
                UPDATE "{table}" SET "Converted" = ARRAY(SELECT jsonb_array_elements_text("{column}"::jsonb)) WHERE NULLIF("{column}", '') IS NOT NULL;
                ALTER TABLE "{table}" DROP COLUMN "{column}";
                ALTER TABLE "{table}" RENAME COLUMN "Converted" TO "{column}";
                """);
    }
}
